using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ZapretTray.Core
{
    public sealed class HostsBlockStatus
    {
        public bool Available { get; set; }
        public string Error { get; set; }
        public bool HasBlock { get; set; }
        public int BlockCount { get; set; }
        public int HostLineCount { get; set; }
        public List<string> Addresses { get; set; }
        public List<string> HostNames { get; set; }

        public HostsBlockStatus()
        {
            Available = true;
            Error = "";
            Addresses = new List<string>();
            HostNames = new List<string>();
        }
    }

    /// <summary>Только читает hosts и ищет блок пинов движка; никогда не пишет файл.</summary>
    public sealed class HostsInspector
    {
        // Маркеры совпадают с $pinStart/$pinEnd движка v1.12.0.
        public const string PinStart = "# >>> discord-media-pin (auto) >>>";
        public const string PinEnd = "# <<< discord-media-pin (auto) <<<";

        public string HostsPath { get; private set; }
        // 0.6.0: счётчик фактических чтений файла hosts (для проверки фонового кэша).
        public int ReadCalls { get; private set; }

        public HostsInspector(string hostsPath)
        {
            HostsPath = hostsPath;
        }

        public static string SystemHostsPath()
        {
            string root = Environment.GetEnvironmentVariable("SystemRoot");
            if (string.IsNullOrEmpty(root)) root = @"C:\Windows";
            return Path.Combine(root, @"System32\drivers\etc\hosts");
        }

        public HostsBlockStatus Inspect()
        {
            ReadCalls++;
            return InspectFile(HostsPath);
        }

        public static HostsBlockStatus InspectFile(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return new HostsBlockStatus { Available = false, Error = "путь к hosts не задан" };
            }
            try
            {
                byte[] bytes;
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (MemoryStream memory = new MemoryStream())
                {
                    stream.CopyTo(memory);
                    bytes = memory.ToArray();
                }

                string text;
                if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                    text = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
                else
                    text = Encoding.Default.GetString(bytes);
                return InspectText(text);
            }
            catch (Exception ex)
            {
                return new HostsBlockStatus { Available = false, Error = ex.Message };
            }
        }

        public static HostsBlockStatus InspectText(string text)
        {
            HostsBlockStatus status = new HostsBlockStatus();
            if (string.IsNullOrEmpty(text)) return status;

            bool inBlock = false;
            HashSet<string> addresses = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> addressOrder = new List<string>();
            List<string> nameOrder = new List<string>();

            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            foreach (string line in lines)
            {
                string trimmed = line.Trim();
                if (string.Equals(trimmed, PinStart, StringComparison.OrdinalIgnoreCase))
                {
                    if (!inBlock) inBlock = true;
                    continue;
                }
                if (string.Equals(trimmed, PinEnd, StringComparison.OrdinalIgnoreCase))
                {
                    if (inBlock)
                    {
                        inBlock = false;
                        status.BlockCount++;
                    }
                    continue;
                }
                if (!inBlock) continue;
                if (trimmed.Length == 0 || trimmed.StartsWith("#", StringComparison.Ordinal)) continue;

                string content = line;
                int comment = content.IndexOf('#');
                if (comment >= 0) content = content.Substring(0, comment);
                string[] tokens = content.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (tokens.Length < 2) continue;

                status.HostLineCount++;
                string address = tokens[0];
                if (addresses.Add(address)) addressOrder.Add(address);
                for (int i = 1; i < tokens.Length; i++)
                {
                    string host = tokens[i];
                    if (names.Add(host)) nameOrder.Add(host);
                }
            }

            status.HasBlock = status.BlockCount > 0;
            status.Addresses = addressOrder;
            status.HostNames = nameOrder;
            return status;
        }
    }
}
