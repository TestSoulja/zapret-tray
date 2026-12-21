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

        public AppSettings()
        {
            Schema = SettingsStore.CurrentSchema;
            ZapretDir = "";
            SelectedConfig = "";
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
                obj.TryGetValue("zapretDir", out dirValue);
                obj.TryGetValue("selectedConfig", out cfgValue);
                if (dirValue != null && !(dirValue is string)) throw new FormatException("zapretDir");
                if (cfgValue != null && !(cfgValue is string)) throw new FormatException("selectedConfig");

                AppSettings settings = new AppSettings();
                settings.Schema = schema;
                settings.ZapretDir = dirValue == null ? "" : ((string)dirValue).Trim();
                settings.SelectedConfig = cfgValue == null ? "" : ((string)cfgValue).Trim();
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
            obj["schema"] = CurrentSchema;
            obj["zapretDir"] = settings.ZapretDir ?? "";
            obj["selectedConfig"] = settings.SelectedConfig ?? "";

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
