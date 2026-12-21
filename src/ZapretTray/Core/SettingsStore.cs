using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace ZapretTray.Core
{
    public sealed class AppSettings
    {
        public int Schema { get; set; }
        public string ZapretDir { get; set; }
        public string SelectedConfig { get; set; }
        // 0.5.0: ручная фиксация ALT (пусто = не закреплён).
        public string PinnedConfig { get; set; }
        // 0.6.0: настройки запуска; по умолчанию обе включены. Отсутствие полей в старом файле = true.
        public bool AutostartWithWindows { get; set; }
        public bool AutoConnectOnStart { get; set; }
        // 0.6.0: в загруженном старом файле не было хотя бы одного из полей запуска (нужна миграция).
        public bool HadMissingLaunchSettings { get; set; }
        // 1.1.0: opt-in watchdog обрывов Discord; по умолчанию выключен, старые файлы читаются как false.
        public bool DiscordWatchdogEnabled { get; set; }
        // 1.1.0: «не напоминать больше о hosts»; по умолчанию false, старые файлы читаются как false.
        public bool HostsReminderDisabled { get; set; }
        // Неизвестные поля из settings.json: сохраняются при записи, схема не ломается.
        internal Dictionary<string, object> ExtraFields { get; set; }

        public AppSettings()
        {
            Schema = SettingsStore.CurrentSchema;
            ZapretDir = "";
            SelectedConfig = "";
            PinnedConfig = "";
            AutostartWithWindows = true;
            AutoConnectOnStart = true;
            HadMissingLaunchSettings = false;
            DiscordWatchdogEnabled = false;
            HostsReminderDisabled = false;
            ExtraFields = new Dictionary<string, object>(StringComparer.Ordinal);
        }
    }

    internal static class JsonUtil
    {
        public static string GetString(IDictionary<string, object> obj, string key)
        {
            object value;
            if (obj == null || !obj.TryGetValue(key, out value) || value == null) return "";
            return Convert.ToString(value) ?? "";
        }

        public static int GetInt(IDictionary<string, object> obj, string key)
        {
            object value;
            if (obj == null || !obj.TryGetValue(key, out value) || value == null) return 0;
            return Convert.ToInt32(value);
        }

        public static DateTime GetUtcDate(IDictionary<string, object> obj, string key)
        {
            string text = GetString(obj, key);
            if (string.IsNullOrEmpty(text)) throw new FormatException("missing date " + key);
            DateTime parsed = DateTime.Parse(text, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.RoundtripKind);
            return parsed.ToUniversalTime();
        }
    }

    public sealed class SettingsStore
    {
        public const int CurrentSchema = 1;
        public string FilePath { get; private set; }
        public string BadFilePath { get { return FilePath + ".bad"; } }

        public SettingsStore(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData)) throw new ArgumentException("localAppData");
            FilePath = Path.Combine(localAppData, "ZapretTray", "settings.json");
        }

        public AppSettings Load(out bool wasCorrupt)
        {
            wasCorrupt = false;
            if (!File.Exists(FilePath)) return null;

            try
            {
                string text = File.ReadAllText(FilePath, new UTF8Encoding(false));
                if (string.IsNullOrWhiteSpace(text)) throw new FormatException("empty settings");
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                object raw = serializer.DeserializeObject(text);
                IDictionary<string, object> obj = raw as IDictionary<string, object>;
                if (obj == null) throw new FormatException("settings root");
                int schema = JsonUtil.GetInt(obj, "schema");
                if (schema != CurrentSchema) throw new FormatException("settings schema");

                object dirValue;
                object cfgValue;
                object pinValue;
                object autoStartValue;
                object autoConnectValue;
                object watchdogValue;
                object hostsReminderValue;
                obj.TryGetValue("zapretDir", out dirValue);
                obj.TryGetValue("selectedConfig", out cfgValue);
                obj.TryGetValue("pinnedConfig", out pinValue);
                obj.TryGetValue("autostartWithWindows", out autoStartValue);
                obj.TryGetValue("autoConnectOnStart", out autoConnectValue);
                obj.TryGetValue("discordWatchdogEnabled", out watchdogValue);
                obj.TryGetValue("hostsReminderDisabled", out hostsReminderValue);
                if (dirValue != null && !(dirValue is string)) throw new FormatException("zapretDir");
                if (cfgValue != null && !(cfgValue is string)) throw new FormatException("selectedConfig");
                if (pinValue != null && !(pinValue is string)) throw new FormatException("pinnedConfig");
                if (autoStartValue != null && !(autoStartValue is bool)) throw new FormatException("autostartWithWindows");
                if (autoConnectValue != null && !(autoConnectValue is bool)) throw new FormatException("autoConnectOnStart");
                if (watchdogValue != null && !(watchdogValue is bool)) throw new FormatException("discordWatchdogEnabled");
                if (hostsReminderValue != null && !(hostsReminderValue is bool)) throw new FormatException("hostsReminderDisabled");

                AppSettings settings = new AppSettings();
                settings.Schema = schema;
                settings.ZapretDir = dirValue == null ? "" : ((string)dirValue).Trim();
                settings.SelectedConfig = cfgValue == null ? "" : ((string)cfgValue).Trim();
                // Старые settings.json без pinnedConfig читаются: поле пустое.
                settings.PinnedConfig = pinValue == null ? "" : ((string)pinValue).Trim();
                // 0.6.0: старые файлы без полей запуска читаются как включённые; факт миграции запоминаем.
                settings.AutostartWithWindows = autoStartValue == null ? true : (bool)autoStartValue;
                settings.AutoConnectOnStart = autoConnectValue == null ? true : (bool)autoConnectValue;
                settings.HadMissingLaunchSettings = autoStartValue == null || autoConnectValue == null;
                // 1.1.0: старые файлы без watchdog читаются как false; на миграцию launch-полей не влияет.
                settings.DiscordWatchdogEnabled = watchdogValue == null ? false : (bool)watchdogValue;
                // 1.1.0: старые файлы без hostsReminderDisabled читаются как false; на миграцию launch-полей не влияет.
                settings.HostsReminderDisabled = hostsReminderValue == null ? false : (bool)hostsReminderValue;
                foreach (KeyValuePair<string, object> pair in obj)
                {
                    if (pair.Key == "schema" || pair.Key == "zapretDir" || pair.Key == "selectedConfig" || pair.Key == "pinnedConfig" ||
                        pair.Key == "autostartWithWindows" || pair.Key == "autoConnectOnStart" ||
                        pair.Key == "discordWatchdogEnabled" || pair.Key == "hostsReminderDisabled") continue;
                    settings.ExtraFields[pair.Key] = pair.Value;
                }
                return settings;
            }
            catch (Exception)
            {
                wasCorrupt = true;
                TryMoveToBad();
                return null;
            }
        }

        private void TryMoveToBad()
        {
            try
            {
                if (File.Exists(BadFilePath)) File.Delete(BadFilePath);
                File.Move(FilePath, BadFilePath);
            }
            catch (Exception)
            {
                // Если файл занят или каталог недоступен, первый запуск всё равно покажется.
            }
        }

        public void Save(AppSettings settings)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            string dir = Path.GetDirectoryName(FilePath);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

            Dictionary<string, object> obj = new Dictionary<string, object>();
            if (settings.ExtraFields != null)
            {
                foreach (KeyValuePair<string, object> pair in settings.ExtraFields) obj[pair.Key] = pair.Value;
            }
            obj["schema"] = CurrentSchema;
            obj["zapretDir"] = settings.ZapretDir ?? "";
            obj["selectedConfig"] = settings.SelectedConfig ?? "";
            obj["pinnedConfig"] = settings.PinnedConfig ?? "";
            obj["autostartWithWindows"] = settings.AutostartWithWindows;
            obj["autoConnectOnStart"] = settings.AutoConnectOnStart;
            obj["discordWatchdogEnabled"] = settings.DiscordWatchdogEnabled;
            obj["hostsReminderDisabled"] = settings.HostsReminderDisabled;

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            string json = serializer.Serialize(obj);
            string temp = FilePath + ".tmp";
            try
            {
                File.WriteAllText(temp, json, new UTF8Encoding(false));
                if (File.Exists(FilePath))
                {
                    try
                    {
                        File.Replace(temp, FilePath, null, true);
                    }
                    catch (Exception)
                    {
                        // Запасной путь для нестандартных файловых систем.
                        File.Delete(FilePath);
                        File.Move(temp, FilePath);
                    }
                }
                else
                {
                    File.Move(temp, FilePath);
                }
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); }
                catch (Exception) { }
            }
        }
    }
}
