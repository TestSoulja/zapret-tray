using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace ZapretTray.Core
{
    public sealed class ActiveProcessInfo
    {
        public string Name { get; set; }
        public int Pid { get; set; }
        public DateTime StartTimeUtc { get; set; }
    }

    public sealed class ActiveRun
    {
        public int Schema { get; set; }
        public string Config { get; set; }
        public string Source { get; set; }
        public DateTime StartedAtUtc { get; set; }
        public List<ActiveProcessInfo> Processes { get; set; }

        public ActiveRun()
        {
            Schema = 1;
            Config = "";
            Source = "manual";
            StartedAtUtc = DateTime.UtcNow;
            Processes = new List<ActiveProcessInfo>();
        }
    }

    public sealed class ActiveRunStore
    {
        public const int CurrentSchema = 1;
        public string FilePath { get; private set; }

        public ActiveRunStore(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData)) throw new ArgumentException("localAppData");
            FilePath = Path.Combine(localAppData, "ZapretTray", "active.json");
        }

        public ActiveRun Load()
        {
            if (!File.Exists(FilePath)) return null;
            try
            {
                string text = File.ReadAllText(FilePath, new UTF8Encoding(false));
                if (string.IsNullOrWhiteSpace(text)) return null;
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                IDictionary<string, object> obj = serializer.DeserializeObject(text) as IDictionary<string, object>;
                if (obj == null) return null;
                if (JsonUtil.GetInt(obj, "schema") != CurrentSchema) return null;

                ActiveRun run = new ActiveRun();
                run.Schema = CurrentSchema;
                run.Config = JsonUtil.GetString(obj, "config").Trim();
                run.Source = JsonUtil.GetString(obj, "source").Trim().ToLowerInvariant();
                if (run.Config.Length == 0) return null;
                if (run.Source != "manual" && run.Source != "auto") return null;
                run.StartedAtUtc = JsonUtil.GetUtcDate(obj, "startedAtUtc");

                object processesValue;
                if (!obj.TryGetValue("processes", out processesValue) || processesValue == null) return null;
                object[] rawProcesses = processesValue as object[];
                if (rawProcesses == null || rawProcesses.Length == 0) return null;
                foreach (object item in rawProcesses)
                {
                    IDictionary<string, object> p = item as IDictionary<string, object>;
                    if (p == null) return null;
                    ActiveProcessInfo info = new ActiveProcessInfo();
                    info.Name = JsonUtil.GetString(p, "name").Trim();
                    info.Pid = JsonUtil.GetInt(p, "pid");
                    info.StartTimeUtc = JsonUtil.GetUtcDate(p, "startTimeUtc");
                    if (info.Name.Length == 0 || info.Pid <= 0) return null;
                    run.Processes.Add(info);
                }
                return run;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public void Save(ActiveRun run)
        {
            if (run == null) throw new ArgumentNullException("run");
            if (string.IsNullOrEmpty(run.Config)) throw new ArgumentException("config");
            if (run.Processes == null || run.Processes.Count == 0) throw new ArgumentException("processes");

            string dir = Path.GetDirectoryName(FilePath);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

            Dictionary<string, object> root = new Dictionary<string, object>();
            root["schema"] = CurrentSchema;
            root["config"] = run.Config;
            root["source"] = string.IsNullOrEmpty(run.Source) ? "manual" : run.Source;
            root["startedAtUtc"] = run.StartedAtUtc.ToUniversalTime().ToString("o", System.Globalization.CultureInfo.InvariantCulture);

            List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
            foreach (ActiveProcessInfo process in run.Processes.OrderBy(p => p.Pid))
            {
                Dictionary<string, object> item = new Dictionary<string, object>();
                item["name"] = process.Name;
                item["pid"] = process.Pid;
                item["startTimeUtc"] = process.StartTimeUtc.ToUniversalTime().ToString("o", System.Globalization.CultureInfo.InvariantCulture);
                list.Add(item);
            }
            root["processes"] = list;

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            string json = serializer.Serialize(root);
            string temp = FilePath + ".tmp";
            try
            {
                File.WriteAllText(temp, json, new UTF8Encoding(false));
                if (File.Exists(FilePath))
                {
                    try { File.Replace(temp, FilePath, null, true); }
                    catch (Exception)
                    {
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

        public void Clear()
        {
            try
            {
                if (File.Exists(FilePath)) File.Delete(FilePath);
            }
            catch (Exception)
            {
                // Устаревший active.json всё равно не будет принят при несовпадении PID.
            }
        }

        public static bool Matches(ActiveRun run, IList<BypassProcessInfo> processes)
        {
            if (run == null || run.Processes == null || run.Processes.Count == 0) return false;
            if (processes == null || processes.Count == 0) return false;
            if (run.Processes.Count != processes.Count) return false;

            List<ActiveProcessInfo> left = run.Processes.OrderBy(p => p.Pid).ToList();
            List<BypassProcessInfo> right = processes.OrderBy(p => p.Pid).ToList();
            for (int i = 0; i < left.Count; i++)
            {
                if (left[i].Pid != right[i].Pid) return false;
                if (!string.Equals(left[i].Name, right[i].Name, StringComparison.OrdinalIgnoreCase)) return false;
                if (left[i].StartTimeUtc.Ticks != right[i].StartTimeUtc.Ticks) return false;
            }
            return true;
        }
    }
}
