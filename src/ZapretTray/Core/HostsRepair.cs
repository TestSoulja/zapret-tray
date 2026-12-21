using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ZapretTray.Core
{
    public sealed class HostsFixResult
    {
        public bool Ok { get; set; }
        public string Error { get; set; }
        public string BackupPath { get; set; }
        public string RestoredFrom { get; set; }
        public List<string> RemovedLines { get; set; }
        public int RemovedCount { get { return RemovedLines == null ? 0 : RemovedLines.Count; } }

        public HostsFixResult()
        {
            Ok = false;
            Error = "";
            BackupPath = "";
            RestoredFrom = "";
            RemovedLines = new List<string>();
        }
    }

    /// <summary>
    /// 1.1.0: аккуратная починка hosts только по решению владельца (диалог «Да/Нет»).
    /// Удаляет только найденные проблемные строки вне блока движка, предварительно сохраняя
    /// резервную копию hosts.bak-YYYYMMDD-HHMMSS рядом с файлом hosts; блок движка не трогает.
    /// </summary>
    public static class HostsRepair
    {
        public const string BackupPrefix = "hosts.bak-";
        public const string BackupTimeFormat = "yyyyMMdd-HHmmss";

        public static string BackupName(DateTime localNow)
        {
            return BackupPrefix + localNow.ToString(BackupTimeFormat, System.Globalization.CultureInfo.InvariantCulture);
        }

        public static string BackupDirectory(string hostsPath)
        {
            string full = Path.GetFullPath(hostsPath);
            return Path.GetDirectoryName(full) ?? "";
        }

        public static string LatestBackupPath(string hostsPath)
        {
            if (string.IsNullOrEmpty(hostsPath)) return null;
            try
            {
                string dir = BackupDirectory(hostsPath);
                if (!Directory.Exists(dir)) return null;
                List<string> files = Directory.GetFiles(dir, BackupPrefix + "*")
                    .Where(p => File.Exists(p))
                    .OrderByDescending(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
                    .ThenByDescending(p => p, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                return files.Count > 0 ? files[0] : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Удаляет проблемные строки (raw.githubusercontent.com, пины ytimg/ggpht вне блока движка).</summary>
        public static HostsFixResult Fix(string hostsPath, DateTime localNow)
        {
            HostsFixResult result = new HostsFixResult();
            if (string.IsNullOrEmpty(hostsPath))
            {
                result.Error = "путь к hosts не задан";
                return result;
            }
            HostsBlockStatus before = HostsInspector.InspectFile(hostsPath);
            if (!before.Available)
            {
                result.Error = "не удалось прочитать hosts: " + (before.Error ?? "");
                return result;
            }
            if (!before.HasProblems)
            {
                result.Error = "проблемных записей в hosts не найдено";
                return result;
            }

            byte[] bytes;
            try
            {
                bytes = File.ReadAllBytes(hostsPath);
            }
            catch (Exception ex)
            {
                result.Error = "не удалось прочитать hosts: " + ex.Message;
                return result;
            }
            bool bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
            string text = bom
                ? Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3)
                : Encoding.Default.GetString(bytes);

            HashSet<int> removeLines = new HashSet<int>();
            foreach (HostsProblemLine problem in before.Problems) removeLines.Add(problem.LineNumber);

            string[] rawLines = SplitLinesKeepEndings(text);
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < rawLines.Length; i++)
            {
                if (removeLines.Contains(i + 1))
                {
                    result.RemovedLines.Add((rawLines[i] ?? "").TrimEnd('\r', '\n'));
                    continue;
                }
                sb.Append(rawLines[i]);
            }

            // Резервная копия строго до изменения; без неё починка не выполняется.
            string backupPath;
            try
            {
                backupPath = CreateBackup(hostsPath, bytes, localNow);
            }
            catch (Exception ex)
            {
                result.Error = "не удалось создать резервную копию hosts: " + ex.Message;
                return result;
            }
            result.BackupPath = backupPath;

            try
            {
                Encoding encoding = bom ? new UTF8Encoding(true) : Encoding.Default;
                WriteAtomic(hostsPath, sb.ToString(), encoding);
            }
            catch (Exception ex)
            {
                result.Error = "не удалось записать hosts (нужны права администратора?): " + ex.Message;
                return result;
            }

            HostsBlockStatus after = HostsInspector.InspectFile(hostsPath);
            if (!after.Available || after.HasProblems)
            {
                result.Error = !after.Available
                    ? "после записи hosts не читается: " + (after.Error ?? "")
                    : "после записи в hosts остались проблемные записи";
                return result;
            }
            result.Ok = true;
            return result;
        }

        /// <summary>Откат: возвращает hosts из последней резервной копии hosts.bak-*, созданной треем.</summary>
        public static HostsFixResult RestoreLatest(string hostsPath)
        {
            HostsFixResult result = new HostsFixResult();
            if (string.IsNullOrEmpty(hostsPath))
            {
                result.Error = "путь к hosts не задан";
                return result;
            }
            string latest = LatestBackupPath(hostsPath);
            if (string.IsNullOrEmpty(latest))
            {
                result.Error = "резервная копия hosts не найдена";
                return result;
            }
            try
            {
                byte[] bytes = File.ReadAllBytes(latest);
                bool bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
                string text = bom
                    ? Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3)
                    : Encoding.Default.GetString(bytes);
                Encoding encoding = bom ? new UTF8Encoding(true) : Encoding.Default;
                WriteAtomic(hostsPath, text, encoding);
                result.RestoredFrom = latest;
                result.BackupPath = latest;
                result.Ok = true;
                return result;
            }
            catch (Exception ex)
            {
                result.Error = "не удалось восстановить hosts из копии: " + ex.Message;
                return result;
            }
        }

        private static string CreateBackup(string hostsPath, byte[] bytes, DateTime localNow)
        {
            string dir = BackupDirectory(hostsPath);
            string baseName = BackupName(localNow);
            string path = Path.Combine(dir, baseName);
            int suffix = 2;
            while (File.Exists(path))
            {
                path = Path.Combine(dir, baseName + "-" + suffix.ToString(System.Globalization.CultureInfo.InvariantCulture));
                suffix++;
            }
            File.WriteAllBytes(path, bytes);
            return path;
        }

        private static string[] SplitLinesKeepEndings(string text)
        {
            List<string> lines = new List<string>();
            if (string.IsNullOrEmpty(text)) return lines.ToArray();
            int start = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n')
                {
                    lines.Add(text.Substring(start, i - start + 1));
                    start = i + 1;
                }
            }
            if (start < text.Length) lines.Add(text.Substring(start));
            return lines.ToArray();
        }

        private static void WriteAtomic(string path, string text, Encoding encoding)
        {
            string temp = path + ".zaprettray.tmp";
            File.WriteAllText(temp, text, encoding);
            try
            {
                if (File.Exists(path))
                {
                    try
                    {
                        File.Replace(temp, path, null, true);
                    }
                    catch (Exception)
                    {
                        // Запасной путь для нестандартных файловых систем; если файл только для чтения —
                        // исключение уходит наверх, оригинал остаётся нетронутым.
                        File.Delete(path);
                        File.Move(temp, path);
                    }
                }
                else
                {
                    File.Move(temp, path);
                }
            }
            catch (Exception)
            {
                try
                {
                    if (File.Exists(temp)) File.Delete(temp);
                }
                catch (Exception) { }
                throw;
            }
        }
    }
}
