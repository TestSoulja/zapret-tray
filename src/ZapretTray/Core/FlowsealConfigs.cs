using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ZapretTray.Core
{
    /// <summary>Натуральная сортировка имён: ALT2 идёт раньше ALT10, регистр не важен.</summary>
    public sealed class NaturalStringComparer : IComparer<string>
    {
        public static readonly NaturalStringComparer Instance = new NaturalStringComparer();

        public int Compare(string x, string y)
        {
            if (ReferenceEquals(x, y)) return 0;
            if (x == null) return -1;
            if (y == null) return 1;

            int i = 0;
            int j = 0;
            while (i < x.Length && j < y.Length)
            {
                bool dx = IsDigit(x[i]);
                bool dy = IsDigit(y[j]);
                if (dx && dy)
                {
                    int si = i;
                    int sj = j;
                    while (i < x.Length && IsDigit(x[i])) i++;
                    while (j < y.Length && IsDigit(y[j])) j++;
                    string nx = x.Substring(si, i - si).TrimStart('0');
                    string ny = y.Substring(sj, j - sj).TrimStart('0');
                    if (nx.Length != ny.Length) return nx.Length < ny.Length ? -1 : 1;
                    int cmp = string.CompareOrdinal(nx, ny);
                    if (cmp != 0) return cmp < 0 ? -1 : 1;
                    if ((i - si) != (j - sj)) return (i - si) < (j - sj) ? -1 : 1;
                }
                else
                {
                    char cx = char.ToUpperInvariant(x[i]);
                    char cy = char.ToUpperInvariant(y[j]);
                    if (cx != cy) return cx < cy ? -1 : 1;
                    i++;
                    j++;
                }
            }
            if (x.Length - i != y.Length - j) return (x.Length - i) < (y.Length - j) ? -1 : 1;
            return string.CompareOrdinal(x, y);
        }

        private static bool IsDigit(char c)
        {
            return c >= '0' && c <= '9';
        }
    }

    public static class FlowsealConfigs
    {
        // Те же два шаблона, что в Get-ZapretConfigs движка v1.12.0.
        public const string SkipPattern = @"(?i)^(service|install|uninstall|remove|stop|remove_service|update|check)";
        public const string ExcludePattern = @"(?i)vpn-guard|discord-media|start-discord";

        private static readonly Regex SkipRegex = new Regex(SkipPattern, RegexOptions.Compiled);
        private static readonly Regex ExcludeRegex = new Regex(ExcludePattern, RegexOptions.Compiled);

        public static bool IsConfigName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (!name.EndsWith(".bat", StringComparison.OrdinalIgnoreCase)) return false;
            if (name.IndexOfAny(new[] { '\\', '/', ':' }) >= 0) return false;
            if (SkipRegex.IsMatch(name)) return false;
            if (ExcludeRegex.IsMatch(name)) return false;
            return true;
        }

        public static List<string> List(string zapretDir)
        {
            List<string> result = new List<string>();
            if (string.IsNullOrEmpty(zapretDir) || !Directory.Exists(zapretDir)) return result;
            try
            {
                foreach (string file in Directory.GetFiles(zapretDir, "*.bat", SearchOption.TopDirectoryOnly))
                {
                    string name = Path.GetFileName(file);
                    if (IsConfigName(name)) result.Add(name);
                }
            }
            catch (Exception)
            {
                return result;
            }
            result.Sort(NaturalStringComparer.Instance);
            return result;
        }

        /// <summary>Возвращает null для валидной папки Flowseal 2.0.0, иначе текст причины.</summary>
        public static string ValidateFolder(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "Путь к папке не указан.";
            string full;
            try { full = Path.GetFullPath(path.Trim().Trim('"')); }
            catch (Exception) { return "Некорректный путь к папке."; }
            if (!Directory.Exists(full)) return "Папка не найдена: " + full;
            if (!File.Exists(Path.Combine(Path.Combine(full, "bin"), "winws2.exe")))
                return "Не найден bin\\winws2.exe — это не папка Flowseal 2.0.0.";
            if (List(full).Count == 0)
                return "В папке не найдено ALT-конфигов general*.bat.";
            return null;
        }

        /// <summary>Если exe лежит внутри папки Flowseal 2.0.0 — вернуть эту папку, иначе null.</summary>
        public static string FindContainingBundle(string exePath)
        {
            if (string.IsNullOrWhiteSpace(exePath)) return null;
            string dir;
            try { dir = Path.GetDirectoryName(Path.GetFullPath(exePath)); }
            catch (Exception) { return null; }
            while (!string.IsNullOrEmpty(dir))
            {
                if (ValidateFolder(dir) == null) return dir;
                DirectoryInfo parent = Directory.GetParent(dir);
                if (parent == null) break;
                dir = parent.FullName;
            }
            return null;
        }

        /// <summary>last-config.txt → general.bat → первый по списку.</summary>
        public static string ResolveDefault(IList<string> configs, string lastChoice)
        {
            if (configs == null || configs.Count == 0) return "";
            string last = FindIgnoreCase(configs, lastChoice);
            if (last != null) return last;
            string general = FindIgnoreCase(configs, "general.bat");
            if (general != null) return general;
            return configs[0];
        }

        /// <summary>Сохранённый выбор (если ещё есть в папке) → ResolveDefault.</summary>
        public static string ResolveSelected(IList<string> configs, string savedSelected, string lastChoice)
        {
            if (configs == null || configs.Count == 0) return "";
            string saved = FindIgnoreCase(configs, savedSelected);
            if (saved != null) return saved;
            return ResolveDefault(configs, lastChoice);
        }

        public static string FindIgnoreCase(IList<string> configs, string name)
        {
            if (configs == null || string.IsNullOrEmpty(name)) return null;
            foreach (string item in configs)
            {
                if (string.Equals(item, name, StringComparison.OrdinalIgnoreCase)) return item;
            }
            return null;
        }

        public static string ReadLastChoice(string localAppData)
        {
            try
            {
                if (string.IsNullOrEmpty(localAppData)) return "";
                string path = Path.Combine(Path.Combine(localAppData, "discord-media-hosts-fix"), "last-config.txt");
                if (!File.Exists(path)) return "";
                // Движок пишет файл в [Text.Encoding]::Default (ANSI), поэтому читаем так же.
                return File.ReadAllText(path, Encoding.Default).Trim().Trim('\uFEFF');
            }
            catch (Exception)
            {
                return "";
            }
        }

        public static string LastChoicePath(string localAppData)
        {
            return Path.Combine(Path.Combine(localAppData, "discord-media-hosts-fix"), "last-config.txt");
        }
    }
}
