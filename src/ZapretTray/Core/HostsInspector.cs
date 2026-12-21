using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ZapretTray.Core
{
    public sealed class HostsProblemLine
    {
        // 1-based номер строки в файле hosts.
        public int LineNumber { get; set; }
        public string Text { get; set; }
        // raw_github — запись raw.githubusercontent.com (ломает обновление Flowseal);
        // ytimg_pin — чужой/устаревший пин ytimg.com/ggpht.com вне блока движка.
        public string Kind { get; set; }
        public string Hosts { get; set; }

        public HostsProblemLine()
        {
            LineNumber = 0;
            Text = "";
            Kind = "";
            Hosts = "";
        }
    }

    public sealed class HostsBlockStatus
    {
        public bool Available { get; set; }
        public string Error { get; set; }
        public bool HasBlock { get; set; }
        public int BlockCount { get; set; }
        public int HostLineCount { get; set; }
        public List<string> Addresses { get; set; }
        public List<string> HostNames { get; set; }
        // 1.1.0: проблемные записи вне блока движка (только чтение; чистятся лишь по «Да»).
        public List<HostsProblemLine> Problems { get; set; }
        public int RawGithubCount { get; set; }
        public int YtimgPinCount { get; set; }

        public bool HasProblems { get { return Problems != null && Problems.Count > 0; } }
        public int ProblemCount { get { return Problems == null ? 0 : Problems.Count; } }

        public HostsBlockStatus()
        {
            Available = true;
            Error = "";
            Addresses = new List<string>();
            HostNames = new List<string>();
            Problems = new List<HostsProblemLine>();
            RawGithubCount = 0;
            YtimgPinCount = 0;
        }
    }

    /// <summary>Только читает hosts и ищет блок пинов движка и проблемные записи; никогда не пишет файл.</summary>
    public sealed class HostsInspector
    {
        // Маркеры совпадают с $pinStart/$pinEnd движка v1.12.0.
        public const string PinStart = "# >>> discord-media-pin (auto) >>>";
        public const string PinEnd = "# <<< discord-media-pin (auto) <<<";
        public const string ProblemRawGithub = "raw_github";
        public const string ProblemYtimgPin = "ytimg_pin";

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

        public static bool IsRawGithubHost(string host)
        {
            return string.Equals(host, "raw.githubusercontent.com", StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith(".raw.githubusercontent.com", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsYtimgOrGgphtHost(string host)
        {
            string h = host.ToLowerInvariant();
            return h == "ytimg.com" || h.EndsWith(".ytimg.com") ||
                h == "ggpht.com" || h.EndsWith(".ggpht.com");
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

            string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] lines = normalized.Split('\n');
            for (int index = 0; index < lines.Length; index++)
            {
                string line = lines[index];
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
                if (inBlock)
                {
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
                    continue;
                }

                // Вне блока движка: ищем raw.githubusercontent.com и чужие/устаревшие пины ytimg/ggpht.
                if (trimmed.Length == 0 || trimmed.StartsWith("#", StringComparison.Ordinal)) continue;
                string outside = line;
                int hash = outside.IndexOf('#');
                if (hash >= 0) outside = outside.Substring(0, hash);
                string[] parts = outside.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2) continue;
                bool raw = false;
                bool pin = false;
                List<string> matched = new List<string>();
                for (int i = 1; i < parts.Length; i++)
                {
                    string host = parts[i];
                    if (IsRawGithubHost(host))
                    {
                        if (!raw) matched.Add(host);
                        raw = true;
                    }
                    else if (IsYtimgOrGgphtHost(host))
                    {
                        if (!matched.Contains(host)) matched.Add(host);
                        pin = true;
                    }
                }
                if (!raw && !pin) continue;
                if (raw) status.RawGithubCount++;
                if (pin) status.YtimgPinCount++;
                HostsProblemLine problem = new HostsProblemLine();
                problem.LineNumber = index + 1;
                problem.Text = line;
                problem.Kind = raw ? ProblemRawGithub : ProblemYtimgPin;
                problem.Hosts = string.Join(", ", matched.ToArray());
                status.Problems.Add(problem);
            }

            status.HasBlock = status.BlockCount > 0;
            status.Addresses = addressOrder;
            status.HostNames = nameOrder;
            return status;
        }
    }
}
