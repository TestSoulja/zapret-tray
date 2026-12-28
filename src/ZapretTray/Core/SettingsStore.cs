using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        public bool AutoSelectIncludeYoutube { get; set; }
        // Неизвестные поля из settings.json: сохраняются при записи, схема не ломается.
        internal Dictionary<string, object> ExtraFields { get; set; }

        internal AppSettings Copy()
        {
            AppSettings copy = (AppSettings)MemberwiseClone();
            copy.ExtraFields = new Dictionary<string, object>(ExtraFields, StringComparer.Ordinal);
            return copy;
        }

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
            AutoSelectIncludeYoutube = true;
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

    public enum SettingsLoadStatus
    {
        NotLoaded, Missing, Loaded, Unavailable, UnsupportedSchema, CorruptArchived, CorruptNotArchived
    }

    public sealed class SettingsStore
    {
        public const int CurrentSchema = 1;
        public string FilePath { get; private set; }
        public string BadFilePath { get { return FilePath + ".bad"; } }
        public SettingsLoadStatus LastLoadStatus { get; private set; }
        public string ArchivedPath { get; private set; }
        public string LoadError { get; private set; }
        private byte[] _snapshotBytes;
        private bool _tracked;

        public SettingsStore(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData)) throw new ArgumentException("localAppData");
            FilePath = Path.Combine(localAppData, "ZapretTray", "settings.json");
        }

        public AppSettings Load(out bool wasCorrupt)
        {
            wasCorrupt = false;
            ArchivedPath = null;
            LoadError = null;
            _snapshotBytes = null;
            _tracked = false;
            LastLoadStatus = SettingsLoadStatus.Unavailable;

            byte[] bytes;
            try { bytes = ReadCurrentBytes(); }
            catch (Exception ex)
            {
                // 1.2.1: временная недоступность (занятый файл, права) — не повреждение, файл не трогаем.
                LoadError = string.Format(Strings.SettingsReadErrorFormat, ex.Message);
                _tracked = true; // сохранять поверх непрочитанного файла нельзя
                return null;
            }
            if (bytes == null)
            {
                LastLoadStatus = SettingsLoadStatus.Missing;
                return null;
            }
            _snapshotBytes = bytes;
            _tracked = true;

            try
            {
                string text = Decode(bytes);
                if (string.IsNullOrWhiteSpace(text)) throw new FormatException("empty settings");
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                object raw = serializer.DeserializeObject(text);
                IDictionary<string, object> obj = raw as IDictionary<string, object>;
                if (obj == null) throw new FormatException("settings root");
                object schema;
                if (!obj.TryGetValue("schema", out schema) || schema == null) throw new FormatException("settings schema");
                if (!(schema is int)) throw new FormatException("settings schema");
                if ((int)schema != CurrentSchema)
                {
                    // 1.2.1: неизвестная версия схемы — не повреждение; файл не переименовываем и не перезаписываем.
                    LastLoadStatus = SettingsLoadStatus.UnsupportedSchema;
                    LoadError = Strings.SettingsUnsupportedSchema;
                    return null;
                }

                object dirValue;
                object cfgValue;
                object pinValue;
                object autoStartValue;
                object autoConnectValue;
                object watchdogValue;
                object hostsReminderValue;
                object youtubeValue;
                obj.TryGetValue("autoSelectIncludeYoutube", out youtubeValue);
                if (youtubeValue != null && !(youtubeValue is bool)) throw new FormatException("autoSelectIncludeYoutube");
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
                settings.AutoSelectIncludeYoutube = youtubeValue == null || (bool)youtubeValue;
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
                        pair.Key == "discordWatchdogEnabled" || pair.Key == "hostsReminderDisabled" ||
                        pair.Key == "autoSelectIncludeYoutube") continue;
                    settings.ExtraFields[pair.Key] = pair.Value;
                }
                LastLoadStatus = SettingsLoadStatus.Loaded;
                return settings;
            }
            catch (Exception)
            {
                // Неверный JSON/типы/кодировка — подтверждённое повреждение: уникальная копия .bad.
                wasCorrupt = true;
                _snapshotBytes = bytes;
                TryMoveToBad();
                return null;
            }
        }

        private static string Decode(byte[] bytes)
        {
            using (MemoryStream stream = new MemoryStream(bytes))
            using (StreamReader reader = new StreamReader(stream, new UTF8Encoding(false, true), true))
                return reader.ReadToEnd();
        }

        private byte[] ReadCurrentBytes()
        {
            try { return File.ReadAllBytes(FilePath); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        private void CheckUnchanged()
        {
            byte[] current;
            try { current = ReadCurrentBytes(); }
            catch (Exception ex) { throw new IOException(string.Format(Strings.SettingsReadErrorFormat, ex.Message), ex); }
            bool same = _snapshotBytes == null
                ? current == null
                : (current != null && current.SequenceEqual(_snapshotBytes));
            if (!same) throw new IOException(Strings.SettingsChanged);
        }

        private string UniqueBadPath()
        {
            if (!File.Exists(BadFilePath) && !Directory.Exists(BadFilePath)) return BadFilePath;
            int suffix = 2;
            while (true)
            {
                string candidate = BadFilePath + "." + suffix.ToString(System.Globalization.CultureInfo.InvariantCulture);
                if (!File.Exists(candidate) && !Directory.Exists(candidate)) return candidate;
                suffix++;
            }
        }

        private void TryMoveToBad()
        {
            try
            {
                string target = UniqueBadPath();
                CheckUnchanged();
                File.Move(FilePath, target);
                ArchivedPath = target;
                _snapshotBytes = null;
                LastLoadStatus = SettingsLoadStatus.CorruptArchived;
            }
            catch (Exception ex)
            {
                LastLoadStatus = SettingsLoadStatus.CorruptNotArchived;
                LoadError = string.Format(Strings.SettingsArchiveErrorFormat, ex.Message);
            }
        }

        public void Save(AppSettings settings)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            if (LastLoadStatus == SettingsLoadStatus.Unavailable)
                throw new IOException(LoadError);
            if (settings.Schema != CurrentSchema) throw new InvalidOperationException(Strings.SettingsUnsupportedSchema);
            if (LastLoadStatus == SettingsLoadStatus.UnsupportedSchema)
                throw new IOException(Strings.SettingsUnsupportedSchema);
            if (LastLoadStatus == SettingsLoadStatus.CorruptNotArchived)
                throw new IOException(string.IsNullOrEmpty(LoadError) ? Strings.SettingsCorruptNotArchived : LoadError);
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
            obj["autoSelectIncludeYoutube"] = settings.AutoSelectIncludeYoutube;

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            string json = serializer.Serialize(obj);
            byte[] data = new UTF8Encoding(false).GetBytes(json);
            if (_tracked && _snapshotBytes != null)
            {
                // Keep competing writers out from comparison through replacement.
                // Delete sharing permits our atomic rename. Never truncate the old file.
                using (FileStream current = new FileStream(FilePath, FileMode.Open,
                    FileAccess.ReadWrite, FileShare.Read | FileShare.Delete))
                {
                    AtomicFile.Write(FilePath, data, delegate
                    {
                        if (current.Length != _snapshotBytes.Length) throw new IOException(Strings.SettingsChanged);
                        using (MemoryStream actual = new MemoryStream())
                        {
                            current.CopyTo(actual);
                            if (!actual.ToArray().SequenceEqual(_snapshotBytes)) throw new IOException(Strings.SettingsChanged);
                        }
                    }, true);
                }
            }
            else
            {
                // A competing creation must never turn a first save into an overwrite.
                AtomicFile.Write(FilePath, data, delegate
                {
                    if (File.Exists(FilePath)) throw new IOException(Strings.SettingsChanged);
                }, false);
            }
            _snapshotBytes = data;
            _tracked = true;
            if (LastLoadStatus == SettingsLoadStatus.Missing || LastLoadStatus == SettingsLoadStatus.CorruptArchived)
                LastLoadStatus = SettingsLoadStatus.Loaded;
        }
    }
}
