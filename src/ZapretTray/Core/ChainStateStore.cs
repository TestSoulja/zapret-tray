using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace ZapretTray.Core
{
    /// <summary>Состояние продолжения цепочки после self-update: chain.json (schema 1).</summary>
    public sealed class ChainState
    {
        public const int CurrentSchema = 1;
        public const string NextStepChecks = "checks";

        public int Schema { get; set; }
        public string NextStep { get; set; }
        public DateTime StartedAtUtc { get; set; }
        public bool SelfUpdateDone { get; set; }

        public ChainState()
        {
            Schema = CurrentSchema;
            NextStep = NextStepChecks;
            StartedAtUtc = DateTime.UtcNow;
            SelfUpdateDone = true;
        }
    }

    /// <summary>%LOCALAPPDATA%\ZapretTray\chain.json: атомарная запись, строгая проверка, удаление.</summary>
    public sealed class ChainStateStore
    {
        public string FilePath { get; private set; }

        public ChainStateStore(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData)) throw new ArgumentException("localAppData");
            FilePath = Path.Combine(Path.Combine(localAppData, "ZapretTray"), "chain.json");
        }

        /// <summary>Читает chain.json. corrupt=true только если файл есть, но невалиден (его нужно удалить).</summary>
        public ChainState Load(out bool corrupt)
        {
            corrupt = false;
            try
            {
                if (!File.Exists(FilePath)) return null;
                string json = File.ReadAllText(FilePath, Encoding.UTF8);
                ChainState state;
                if (!TryParse(json, out state))
                {
                    corrupt = true;
                    return null;
                }
                return state;
            }
            catch (Exception)
            {
                corrupt = true;
                return null;
            }
        }

        public void Save(ChainState state)
        {
            if (state == null) throw new ArgumentNullException("state");
            string parent = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
            string json = Serialize(state);
            string tmp = FilePath + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllText(tmp, json, new UTF8Encoding(false));
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); }
                catch (Exception) { }
            }
        }

        public bool Delete()
        {
            try
            {
                if (!File.Exists(FilePath)) return false;
                File.Delete(FilePath);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public bool Exists()
        {
            try { return File.Exists(FilePath); }
            catch (Exception) { return false; }
        }

        public static string Serialize(ChainState state)
        {
            Dictionary<string, object> map = new Dictionary<string, object>();
            map["schema"] = ChainState.CurrentSchema;
            map["nextStep"] = ChainState.NextStepChecks;
            map["startedAtUtc"] = state.StartedAtUtc.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
            map["selfUpdateDone"] = true;
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            return serializer.Serialize(map);
        }

        public static bool TryParse(string json, out ChainState state)
        {
            state = null;
            if (string.IsNullOrWhiteSpace(json)) return false;
            try
            {
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                Dictionary<string, object> map = serializer.DeserializeObject(json) as Dictionary<string, object>;
                if (map == null) return false;
                object schemaValue;
                if (!map.TryGetValue("schema", out schemaValue) || schemaValue == null) return false;
                int schema;
                try { schema = Convert.ToInt32(schemaValue, CultureInfo.InvariantCulture); }
                catch (Exception) { return false; }
                if (schema != ChainState.CurrentSchema) return false;

                object nextValue;
                if (!map.TryGetValue("nextStep", out nextValue) || nextValue == null) return false;
                string next = Convert.ToString(nextValue, CultureInfo.InvariantCulture) ?? "";
                if (!string.Equals(next.Trim(), ChainState.NextStepChecks, StringComparison.OrdinalIgnoreCase)) return false;

                object startedValue;
                if (!map.TryGetValue("startedAtUtc", out startedValue) || startedValue == null) return false;
                string startedText = Convert.ToString(startedValue, CultureInfo.InvariantCulture) ?? "";
                DateTime started;
                if (!DateTime.TryParse(startedText, CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out started)) return false;

                object doneValue;
                if (!map.TryGetValue("selfUpdateDone", out doneValue) || doneValue == null) return false;
                bool done;
                try { done = Convert.ToBoolean(doneValue, CultureInfo.InvariantCulture); }
                catch (Exception) { return false; }
                if (!done) return false;

                ChainState result = new ChainState();
                result.Schema = ChainState.CurrentSchema;
                result.NextStep = ChainState.NextStepChecks;
                result.StartedAtUtc = DateTime.SpecifyKind(started, DateTimeKind.Utc);
                result.SelfUpdateDone = true;
                state = result;
                return true;
            }
            catch (Exception)
            {
                state = null;
                return false;
            }
        }
    }
}
