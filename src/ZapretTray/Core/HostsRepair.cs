using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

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
            return Fix(hostsPath, localNow, null);
        }

        internal static HostsFixResult Fix(string hostsPath, DateTime localNow, Action beforeSnapshotCheck)
        {
            HostsFixResult result = new HostsFixResult();
            if (string.IsNullOrEmpty(hostsPath))
            {
                result.Error = "путь к hosts не задан";
                return result;
            }
            byte[] bytes;
            List<HostsInspector.FileLine> lines;
            try
            {
                bytes = File.ReadAllBytes(hostsPath);
                lines = HostsInspector.ParseLines(bytes);
            }
            catch (InvalidDataException ex)
            {
                result.Error = ex.Message;
                return result;
            }
            catch (Exception ex)
            {
                result.Error = "не удалось прочитать hosts: " + ex.Message;
                return result;
            }
            HostsBlockStatus before = HostsInspector.InspectLines(lines);
            if (!before.HasProblems)
            {
                result.Error = "проблемных записей в hosts не найдено";
                return result;
            }

            byte[] repaired;
            using (MemoryStream output = new MemoryStream())
            {
                int start = 0;
                foreach (HostsProblemLine problem in before.Problems)
                {
                    HostsInspector.FileLine line = lines[problem.LineNumber - 1];
                    output.Write(bytes, start, line.Start - start);
                    start = line.End;
                }
                output.Write(bytes, start, bytes.Length - start);
                repaired = output.ToArray();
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
                WriteAtomic(hostsPath, repaired, bytes, beforeSnapshotCheck);
            }
            catch (SnapshotConflictException)
            {
                result.Error = Strings.HostsFixConflict;
                return result;
            }
            catch (Exception ex)
            {
                result.Error = "не удалось записать hosts (нужны права администратора?): " + ex.Message;
                return result;
            }

            result.RemovedLines.AddRange(before.Problems.Select(p => p.Text));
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
                AtomicFile.Write(hostsPath, bytes);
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

        private sealed class SnapshotConflictException : IOException { }

        private static void WriteAtomic(string path, byte[] bytes, byte[] snapshot, Action beforeSnapshotCheck)
        {
            AtomicFile.Write(path, bytes, delegate
            {
                if (beforeSnapshotCheck != null) beforeSnapshotCheck();
                try
                {
                    if (!snapshot.SequenceEqual(File.ReadAllBytes(path))) throw new SnapshotConflictException();
                }
                catch (FileNotFoundException) { throw new SnapshotConflictException(); }
            });
        }
    }
}
