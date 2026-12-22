using System;
using System.IO;
using System.Linq;
using System.Text;
using ZapretTray.Core;
using ZapretTray.UI;

namespace ZapretTray.Tests
{
    internal static partial class TestMain
    {
        // ================================================================ 1.2.1: settings — различение ошибок и сохранность

        private static void TestSettings121(string tmp)
        {
            // ---------- К4: отсутствие, загрузка, временная недоступность.
            {
                SettingsStore store = new SettingsStore(Path.Combine(tmp, "settings121-store"));
                bool corrupt = true;
                Check("121 settings initial status not loaded", store.LastLoadStatus == SettingsLoadStatus.NotLoaded);
                Check("121 settings missing is not corrupt", store.Load(out corrupt) == null && !corrupt &&
                    store.LastLoadStatus == SettingsLoadStatus.Missing && !File.Exists(store.BadFilePath));

                AppSettings saved = new AppSettings();
                saved.ZapretDir = "C:\\zapret";
                saved.SelectedConfig = "general.bat";
                store.Save(saved);
                AppSettings loaded = store.Load(out corrupt);
                Check("121 settings loaded status", loaded != null && !corrupt &&
                    store.LastLoadStatus == SettingsLoadStatus.Loaded && loaded.ZapretDir == "C:\\zapret");

                string dir = Path.GetDirectoryName(store.FilePath);
                byte[] before = File.ReadAllBytes(store.FilePath);
                AppSettings blocked;
                SettingsLoadStatus blockedStatus;
                string blockedError;
                bool blockedCorrupt = true;
                bool refused = false;
                using (FileStream hold = new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    blocked = store.Load(out blockedCorrupt);
                    blockedStatus = store.LastLoadStatus;
                    blockedError = store.LoadError;
                    try { store.Save(saved); }
                    catch (IOException) { refused = true; }
                    catch (UnauthorizedAccessException) { refused = true; }
                }
                Check("121 settings locked is unavailable not corrupt", blocked == null && !blockedCorrupt &&
                    blockedStatus == SettingsLoadStatus.Unavailable &&
                    !string.IsNullOrEmpty(blockedError) && !File.Exists(store.BadFilePath) &&
                    File.ReadAllBytes(store.FilePath).SequenceEqual(before) &&
                    Directory.GetFiles(dir, "*.tmp").Length == 0,
                    blockedStatus + "/" + blockedError);
                Check("121 settings unavailable Save refuses and keeps file", refused &&
                    File.ReadAllBytes(store.FilePath).SequenceEqual(before) &&
                    Directory.GetFiles(dir, "*.tmp").Length == 0);
                AppSettings afterUnlock = store.Load(out corrupt);
                Check("121 settings becomes readable later", afterUnlock != null && !corrupt &&
                    store.LastLoadStatus == SettingsLoadStatus.Loaded && afterUnlock.SelectedConfig == "general.bat");
            }

            // ---------- К1: отказ замены в Save сохраняет оригинал и не оставляет временный файл.
            {
                SettingsStore store = new SettingsStore(Path.Combine(tmp, "settings121-save-fail"));
                AppSettings first = new AppSettings();
                first.ZapretDir = "C:\\one";
                first.SelectedConfig = "general.bat";
                store.Save(first);
                byte[] before = File.ReadAllBytes(store.FilePath);
                AppSettings second = new AppSettings();
                second.ZapretDir = "C:\\two";
                second.SelectedConfig = "general.bat";
                bool refused = false;
                string dir = Path.GetDirectoryName(store.FilePath);
                using (FileStream hold = new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    try { store.Save(second); }
                    catch (IOException) { refused = true; }
                    catch (UnauthorizedAccessException) { refused = true; }
                }
                Check("121 settings Save replace failure keeps original", refused &&
                    File.ReadAllBytes(store.FilePath).SequenceEqual(before) &&
                    Directory.GetFiles(dir, "*.tmp").Length == 0 &&
                    Directory.GetFiles(dir).Length == 1,
                    Directory.GetFiles(dir).Length.ToString());
                store.Save(second);
                bool corruptAfter = false;
                AppSettings reloaded = store.Load(out corruptAfter);
                Check("121 settings Save succeeds after failure", reloaded != null && reloaded.ZapretDir == "C:\\two");
            }

            // ---------- К4: неизвестная схема — не повреждение, файл не трогаем, Save отказывает.
            {
                SettingsStore store = new SettingsStore(Path.Combine(tmp, "settings121-schema"));
                string dir = Path.GetDirectoryName(store.FilePath);
                Directory.CreateDirectory(dir);
                string schemaText = "{\"schema\":2,\"zapretDir\":\"C:\\\\z\"}";
                File.WriteAllText(store.FilePath, schemaText, new UTF8Encoding(false));
                bool corrupt = true;
                AppSettings loaded = store.Load(out corrupt);
                Check("121 settings unknown schema preserved", loaded == null && !corrupt &&
                    store.LastLoadStatus == SettingsLoadStatus.UnsupportedSchema &&
                    store.LoadError == Strings.SettingsUnsupportedSchema &&
                    File.ReadAllText(store.FilePath, Encoding.UTF8) == schemaText &&
                    !File.Exists(store.BadFilePath) && Directory.GetFiles(dir).Length == 1,
                    store.LastLoadStatus + "/" + store.LoadError);
                bool refused = false;
                try { store.Save(new AppSettings()); }
                catch (IOException) { refused = true; }
                catch (InvalidOperationException) { refused = true; }
                Check("121 settings unknown schema Save refuses", refused &&
                    File.ReadAllText(store.FilePath, Encoding.UTF8) == schemaText &&
                    Directory.GetFiles(dir).Length == 1 &&
                    Directory.GetFiles(dir, "*.tmp").Length == 0);
            }

            // ---------- К4: неверный JSON архивируется в уникальную копию, прежняя .bad цела.
            {
                SettingsStore store = new SettingsStore(Path.Combine(tmp, "settings121-corrupt"));
                Directory.CreateDirectory(Path.GetDirectoryName(store.FilePath));
                File.WriteAllText(store.FilePath, "{ broken", new UTF8Encoding(false));
                File.WriteAllText(store.BadFilePath, "old-bad-content", new UTF8Encoding(false));
                bool corrupt = false;
                AppSettings loaded = store.Load(out corrupt);
                Check("121 settings corrupt archives to unique bad", loaded == null && corrupt &&
                    store.LastLoadStatus == SettingsLoadStatus.CorruptArchived &&
                    store.ArchivedPath == store.BadFilePath + ".2" &&
                    File.Exists(store.ArchivedPath) && !File.Exists(store.FilePath) &&
                    File.ReadAllText(store.BadFilePath, Encoding.UTF8) == "old-bad-content" &&
                    File.ReadAllText(store.ArchivedPath, Encoding.UTF8) == "{ broken" &&
                    string.IsNullOrEmpty(store.LoadError),
                    store.LastLoadStatus + "/" + store.ArchivedPath);

                File.WriteAllText(store.FilePath, "[1,2,3]", new UTF8Encoding(false));
                loaded = store.Load(out corrupt);
                Check("121 settings second corrupt keeps all bad copies", loaded == null && corrupt &&
                    store.LastLoadStatus == SettingsLoadStatus.CorruptArchived &&
                    store.ArchivedPath == store.BadFilePath + ".3" &&
                    File.ReadAllText(store.BadFilePath, Encoding.UTF8) == "old-bad-content" &&
                    File.ReadAllText(store.BadFilePath + ".2", Encoding.UTF8) == "{ broken" &&
                    File.ReadAllText(store.ArchivedPath, Encoding.UTF8) == "[1,2,3]");
            }

            // ---------- К4: повреждённый, но занятый файл не переносится; Save отказывает.
            {
                SettingsStore store = new SettingsStore(Path.Combine(tmp, "settings121-not-archived"));
                Directory.CreateDirectory(Path.GetDirectoryName(store.FilePath));
                File.WriteAllText(store.FilePath, "{ broken", new UTF8Encoding(false));
                byte[] before = File.ReadAllBytes(store.FilePath);
                bool corrupt = false;
                using (FileStream hold = new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    AppSettings loaded = store.Load(out corrupt);
                    Check("121 settings corrupt but locked is not archived", loaded == null && corrupt &&
                        store.LastLoadStatus == SettingsLoadStatus.CorruptNotArchived &&
                        !string.IsNullOrEmpty(store.LoadError) &&
                        File.Exists(store.FilePath) && !File.Exists(store.BadFilePath) &&
                        File.ReadAllBytes(store.FilePath).SequenceEqual(before),
                        store.LastLoadStatus + "/" + store.LoadError);
                    bool refused = false;
                    try { store.Save(new AppSettings()); }
                    catch (IOException) { refused = true; }
                    Check("121 settings not-archived Save refuses", refused &&
                        File.ReadAllBytes(store.FilePath).SequenceEqual(before) &&
                        !File.Exists(store.BadFilePath));
                }
            }

            // ---------- К4: сообщения контроллера правдивы для повреждения, схемы и недоступности.
            {
                Harness h = new Harness(tmp, "settings121-ctrl-corrupt");
                Directory.CreateDirectory(Path.GetDirectoryName(h.Settings.FilePath));
                File.WriteAllText(h.Settings.FilePath, "{ broken", new UTF8Encoding(false));
                h.AutoRunProbe = false;
                AppController c = h.MakeController();
                string log = ReadAppLog(h.LogDir);
                Check("121 controller corrupt notice names actual copy", c.SettingsWereCorrupt &&
                    c.SettingsLoadStatus == SettingsLoadStatus.CorruptArchived &&
                    c.SettingsLoadNotice == string.Format(Strings.FirstRunCorruptArchivedFormat, "settings.json.bad") &&
                    !c.SettingsLoadNotice.Contains("переименован") &&
                    File.Exists(h.Settings.BadFilePath) &&
                    log.Contains("settings.json.bad") && !log.Contains("переименован"),
                    c.SettingsLoadNotice + "|" + log);
            }
            {
                Harness h = new Harness(tmp, "settings121-ctrl-schema");
                Directory.CreateDirectory(Path.GetDirectoryName(h.Settings.FilePath));
                string schemaText = "{\"schema\":7,\"zapretDir\":\"C:\\\\z\"}";
                File.WriteAllText(h.Settings.FilePath, schemaText, new UTF8Encoding(false));
                h.AutoRunProbe = false;
                AppController c = h.MakeController();
                Check("121 controller unknown schema notice and file kept", !c.SettingsWereCorrupt &&
                    c.SettingsLoadStatus == SettingsLoadStatus.UnsupportedSchema &&
                    c.SettingsLoadNotice == Strings.SettingsUnsupportedSchemaLog &&
                    !c.SettingsLoadNotice.Contains("повреждён") &&
                    File.ReadAllText(h.Settings.FilePath, Encoding.UTF8) == schemaText &&
                    !File.Exists(h.Settings.BadFilePath) &&
                    ReadAppLog(h.LogDir).Contains("версия схемы не поддерживается"),
                    c.SettingsLoadNotice + "|" + ReadAppLog(h.LogDir));
                bool toggled = c.TrySetHostsReminderDisabled(true);
                Check("121 controller schema save error reaches state", !toggled &&
                    !c.State.HostsReminderDisabled &&
                    c.State.HostsReminderErrorText.Contains("Не удалось сохранить настройку напоминаний") &&
                    c.State.HostsReminderErrorText.Contains("settings.json") &&
                    File.ReadAllText(h.Settings.FilePath, Encoding.UTF8) == schemaText,
                    c.State.HostsReminderErrorText);
            }
            {
                Harness h = new Harness(tmp, "settings121-ctrl-unavailable");
                h.SaveSettings("general.bat");
                byte[] before = File.ReadAllBytes(h.Settings.FilePath);
                h.AutoRunProbe = false;
                AppController c;
                using (FileStream hold = new FileStream(h.Settings.FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    c = h.MakeController();
                }
                Check("121 controller unavailable settings not corrupt", !c.SettingsWereCorrupt &&
                    c.SettingsLoadStatus == SettingsLoadStatus.Unavailable &&
                    c.SettingsLoadNotice.Contains("Не удалось прочитать settings.json") &&
                    !c.SettingsLoadNotice.Contains("повреждён") &&
                    !File.Exists(h.Settings.BadFilePath) &&
                    File.ReadAllBytes(h.Settings.FilePath).SequenceEqual(before) &&
                    ReadAppLog(h.LogDir).Contains("Файл не изменён"),
                    c.SettingsLoadNotice + "|" + ReadAppLog(h.LogDir));
                AppController recovered = h.MakeController();
                Check("121 controller settings load after unlock", !recovered.SettingsWereCorrupt &&
                    recovered.SettingsLoadStatus == SettingsLoadStatus.Loaded &&
                    recovered.State.Configured && recovered.State.SelectedConfig == "general.bat");
            }
            {
                string stringsSource = File.ReadAllText(RepoPath("src/ZapretTray/Resources/Strings.cs"), Encoding.UTF8);
                Check("121 settings messages do not claim rename",
                    !Strings.FirstRunCorruptSettings.Contains("переименован") &&
                    !Strings.FirstRunCorruptArchivedFormat.Contains("переименован") &&
                    !Strings.FirstRunCorruptNotArchived.Contains("переименован") &&
                    !Strings.SettingsCorruptLog.Contains("переименован") &&
                    !Strings.SettingsCorruptArchivedLogFormat.Contains("переименован") &&
                    !Strings.SettingsCorruptNotArchivedLogFormat.Contains("переименован") &&
                    stringsSource.Contains("SettingsCorruptArchivedLogFormat") &&
                    stringsSource.Contains("SettingsCorruptNotArchivedLogFormat"));
            }

            // ---------- K5: сбой первой записи не публикует состояние, повтор пишет на диск.
            {
                Harness h = new Harness(tmp, "settings121-reminder-retry");
                h.SaveSettings("general.bat");
                h.AutoRunProbe = false;
                AppController c = h.MakeController();
                byte[] before = File.ReadAllBytes(h.Settings.FilePath);
                string dir = Path.GetDirectoryName(h.Settings.FilePath);
                bool failed;
                using (FileStream hold = new FileStream(h.Settings.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    failed = c.TrySetHostsReminderDisabled(true);
                    Check("121 reminder save failure reported and state unchanged", !failed &&
                        !c.State.HostsReminderDisabled &&
                        c.State.HostsReminderErrorText.Contains("Не удалось сохранить настройку напоминаний") &&
                        File.ReadAllBytes(h.Settings.FilePath).SequenceEqual(before) &&
                        Directory.GetFiles(dir, "*.tmp").Length == 0 &&
                        ReadAppLog(h.LogDir).Contains("Не удалось сохранить настройку напоминаний"),
                        c.State.HostsReminderErrorText);
                }
                bool retried = c.TrySetHostsReminderDisabled(true);
                Check("121 reminder retry writes disk", retried && c.State.HostsReminderDisabled &&
                    c.State.HostsReminderErrorText == "" &&
                    File.ReadAllText(h.Settings.FilePath, Encoding.UTF8).Contains("\"hostsReminderDisabled\":true"),
                    c.State.HostsReminderErrorText + "|" + ReadAppLog(h.LogDir));
                bool corrupt = true;
                AppSettings reloaded = new SettingsStore(h.LocalAppData).Load(out corrupt);
                Check("121 reminder persisted after reload", !corrupt && reloaded != null && reloaded.HostsReminderDisabled);
                AppController restarted = h.MakeController();
                Check("121 reminder persisted after controller reload", restarted.State.HostsReminderDisabled &&
                    !restarted.IsHostsPromptPending);
            }
            {
                Harness h = new Harness(tmp, "settings121-answer-retry");
                File.WriteAllText(h.HostsPath,
                    "127.0.0.1 localhost\r\n185.199.108.133 raw.githubusercontent.com\r\n",
                    new UTF8Encoding(false));
                h.SaveSettings("general.bat");
                h.AutoRunProbe = false;
                AppController c = h.MakeController();
                c.RefreshNow();
                byte[] before = File.ReadAllBytes(h.Settings.FilePath);
                using (FileStream hold = new FileStream(h.Settings.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    c.AnswerHostsPrompt(false, true);
                    string log = ReadAppLog(h.LogDir);
                    Check("121 answer prompt save failure keeps state and reports", !c.State.HostsReminderDisabled &&
                        c.State.HostsReminderErrorText.Contains("Не удалось сохранить настройку напоминаний") &&
                        File.ReadAllBytes(h.Settings.FilePath).SequenceEqual(before) &&
                        log.Contains("напоминание — выбран ответ «Нет»") &&
                        !log.Contains(Strings.HostsPromptMutedSuffix) &&
                        !File.ReadAllText(h.Settings.FilePath, Encoding.UTF8).Contains("\"hostsReminderDisabled\":true"),
                        c.State.HostsReminderErrorText + "|" + log);
                }
                bool retried = c.TrySetHostsReminderDisabled(true);
                bool corrupt = true;
                AppSettings reloaded = new SettingsStore(h.LocalAppData).Load(out corrupt);
                Check("121 answer prompt failure retry persists", retried &&
                    c.State.HostsReminderDisabled && c.State.HostsReminderErrorText == "" &&
                    !corrupt && reloaded != null && reloaded.HostsReminderDisabled &&
                    File.ReadAllText(h.Settings.FilePath, Encoding.UTF8).Contains("\"hostsReminderDisabled\":true"));
            }

            // ---------- K5: ошибка сохранения видна в окне статуса.
            {
                using (StatusForm form = new StatusForm(null, 1.0f, 1.0f))
                {
                    AppState failedState = KnownState();
                    failedState.HostsReminderErrorText = "Не удалось сохранить настройку";
                    form.Bind(failedState);
                    string shown = form.HostsReminderErrorText;
                    form.Bind(KnownState());
                    Check("121 status form shows reminder save error", shown.Contains("Не удалось сохранить настройку") &&
                        form.HostsReminderErrorText == "", shown);
                }
            }
        }
    }
}
