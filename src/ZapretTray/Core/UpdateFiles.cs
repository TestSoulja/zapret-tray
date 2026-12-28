using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace ZapretTray.Core
{
    /// <summary>Безопасные файловые операции обновлений: только внутри указанной папки, без ссылок и выхода за её пределы.</summary>
    public static class UpdateFiles
    {
        public static string Sha256File(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                byte[] hash = sha.ComputeHash(stream);
                return BitConverter.ToString(hash).Replace("-", "").ToUpperInvariant();
            }
        }

        public static long FileLength(string path)
        {
            try { return new FileInfo(path).Length; }
            catch (Exception) { return -1; }
        }

        public static bool IsValidPeFile(string path)
        {
            try
            {
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (stream.Length < 64) return false;
                    BinaryReader reader = new BinaryReader(stream);
                    if (reader.ReadByte() != (byte)'M' || reader.ReadByte() != (byte)'Z') return false;
                    stream.Position = 0x3C;
                    int peOffset = reader.ReadInt32();
                    if (peOffset < 0 || (long)peOffset + 4 > stream.Length) return false;
                    stream.Position = peOffset;
                    byte[] signature = reader.ReadBytes(4);
                    return signature.Length == 4 && signature[0] == (byte)'P' && signature[1] == (byte)'E' &&
                        signature[2] == 0 && signature[3] == 0;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Проверяет, что в дереве нет символических ссылок/точек повторной обработки; иначе бросает IOException.</summary>
        public static void EnsureNoReparsePoints(string root)
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return;
            Stack<string> pending = new Stack<string>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                string dir = pending.Pop();
                FileAttributes dirAttrs = File.GetAttributes(dir);
                if ((dirAttrs & FileAttributes.ReparsePoint) != 0)
                    throw new IOException(Strings.UpdateErrorReparseFormat.Replace("{0}", dir));
                foreach (string entry in Directory.GetFileSystemEntries(dir))
                {
                    FileAttributes attrs = File.GetAttributes(entry);
                    if ((attrs & FileAttributes.ReparsePoint) != 0)
                        throw new IOException(Strings.UpdateErrorReparseFormat.Replace("{0}", entry));
                    if ((attrs & FileAttributes.Directory) != 0) pending.Push(entry);
                }
            }
        }

        public static bool HasReparsePoints(string root)
        {
            try
            {
                EnsureNoReparsePoints(root);
                return false;
            }
            catch (IOException)
            {
                return true;
            }
        }

        /// <summary>Полный путь назначения строго внутри root; относительный путь с .., :, абсолютными сегментами запрещён.</summary>
        public static string ResolveUnderRoot(string root, string relative)
        {
            if (string.IsNullOrEmpty(root)) throw new ArgumentException("root");
            if (string.IsNullOrEmpty(relative)) throw new IOException(Strings.UpdateErrorUnsafePathFormat.Replace("{0}", "(пусто)"));

            string normalized = relative.Replace('\\', '/');
            if (normalized.IndexOf('\0') >= 0) throw new IOException(Strings.UpdateErrorUnsafePathFormat.Replace("{0}", relative));
            if (normalized.StartsWith("/", StringComparison.Ordinal))
                throw new IOException(Strings.UpdateErrorUnsafePathFormat.Replace("{0}", relative));
            string[] parts = normalized.Split('/');
            foreach (string part in parts)
            {
                if (part.Length == 0) continue;
                if (part == "." || part == ".." || part.IndexOf(':') >= 0)
                    throw new IOException(Strings.UpdateErrorUnsafePathFormat.Replace("{0}", relative));
            }

            string rootFull = Path.GetFullPath(root);
            if (!rootFull.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                rootFull += Path.DirectorySeparatorChar;
            string combined = Path.GetFullPath(Path.Combine(rootFull, normalized.Replace('/', Path.DirectorySeparatorChar)));
            if (!combined.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(combined, rootFull.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
                throw new IOException(Strings.UpdateErrorUnsafePathFormat.Replace("{0}", relative));
            return combined;
        }

        /// <summary>Побайтовое (по SHA-256) сравнение двух файлов.</summary>
        public static bool FilesEqual(string left, string right)
        {
            try
            {
                if (!File.Exists(left) || !File.Exists(right)) return false;
                if (new FileInfo(left).Length != new FileInfo(right).Length) return false;
                return string.Equals(Sha256File(left), Sha256File(right), StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Копирует дерево каталогов без ссылок; назначение создаётся заново или дополняется.</summary>
        public static void CopyDirectory(string source, string destination)
        {
            CopyDirectory(source, destination, null);
        }

        /// <summary>
        /// Копирует дерево каталогов без ссылок; файлы верхнего уровня из skipExistingTopLevelNames
        /// не перезаписываются, если уже существуют в назначении (собственные файлы Zapret Tray).
        /// </summary>
        public static void CopyDirectory(string source, string destination, string[] skipExistingTopLevelNames)
        {
            if (!Directory.Exists(source)) throw new DirectoryNotFoundException(source);
            EnsureNoReparsePoints(source);
            Directory.CreateDirectory(destination);
            foreach (string dir in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
            {
                string rel = MakeRelative(source, dir);
                string target = ResolveUnderRoot(destination, rel);
                Directory.CreateDirectory(target);
            }
            foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                string rel = MakeRelative(source, file);
                string target = ResolveUnderRoot(destination, rel);
                if (IsTopLevelName(rel) && ContainsName(skipExistingTopLevelNames, rel) && File.Exists(target)) continue;
                string parent = Path.GetDirectoryName(target);
                if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                File.Copy(file, target, true);
            }
        }

        /// <summary>Сравнивает деревья по относительным путям файлов и размерам.</summary>
        public static bool TreesHaveSameFiles(string left, string right)
        {
            return TreesHaveSameFiles(left, right, null);
        }

        /// <summary>
        /// Сравнивает деревья по относительным путям и размерам; в right допускаются дополнительные
        /// файлы верхнего уровня из allowedExtraTopLevelNames (собственные файлы Zapret Tray).
        /// </summary>
        public static bool TreesHaveSameFiles(string left, string right, string[] allowedExtraTopLevelNames)
        {
            try
            {
                Dictionary<string, long> a = ListFiles(left);
                Dictionary<string, long> b = ListFiles(right);
                Dictionary<string, long> effective = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
                foreach (KeyValuePair<string, long> pair in b)
                {
                    if (!a.ContainsKey(pair.Key) && IsTopLevelName(pair.Key) && ContainsName(allowedExtraTopLevelNames, pair.Key)) continue;
                    effective[pair.Key] = pair.Value;
                }
                if (a.Count != effective.Count) return false;
                foreach (KeyValuePair<string, long> pair in a)
                {
                    long size;
                    if (!effective.TryGetValue(pair.Key, out size) || size != pair.Value) return false;
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool IsTopLevelName(string relative)
        {
            return !string.IsNullOrEmpty(relative) && relative.IndexOf('\\') < 0 && relative.IndexOf('/') < 0;
        }

        private static bool ContainsName(string[] names, string name)
        {
            if (names == null || string.IsNullOrEmpty(name)) return false;
            foreach (string item in names)
            {
                if (string.Equals(item, name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static Dictionary<string, long> ListFiles(string root)
        {
            Dictionary<string, long> map = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            if (!Directory.Exists(root)) return map;
            foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
            {
                map[MakeRelative(root, file)] = new FileInfo(file).Length;
            }
            return map;
        }

        public static string MakeRelative(string root, string fullPath)
        {
            string rootFull = Path.GetFullPath(root);
            if (!rootFull.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                rootFull += Path.DirectorySeparatorChar;
            string full = Path.GetFullPath(fullPath);
            if (!full.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase))
                throw new IOException(Strings.UpdateErrorUnsafePathFormat.Replace("{0}", fullPath));
            return full.Substring(rootFull.Length);
        }

        /// <summary>Удаляет всё содержимое папки, не выходя за её пределы и не заходя в ссылки.</summary>
        public static void DeleteDirectoryContents(string root)
        {
            DeleteDirectoryContents(root, null);
        }

        /// <summary>
        /// Удаляет содержимое папки, не выходя за её пределы и не заходя в ссылки; файлы верхнего уровня
        /// из keepTopLevelNames не удаляются (собственные файлы Zapret Tray, в т.ч. запущенный exe).
        /// </summary>
        public static void DeleteDirectoryContents(string root, string[] keepTopLevelNames)
        {
            if (!Directory.Exists(root)) return;
            EnsureNoReparsePoints(root);
            foreach (string file in Directory.GetFiles(root))
            {
                if (ContainsName(keepTopLevelNames, Path.GetFileName(file))) continue;
                FileAttributes attrs = File.GetAttributes(file);
                if ((attrs & FileAttributes.ReparsePoint) != 0)
                    throw new IOException(Strings.UpdateErrorReparseFormat.Replace("{0}", file));
                if ((attrs & FileAttributes.ReadOnly) != 0) File.SetAttributes(file, attrs & ~FileAttributes.ReadOnly);
                File.Delete(file);
            }
            foreach (string dir in Directory.GetDirectories(root))
            {
                FileAttributes attrs = File.GetAttributes(dir);
                if ((attrs & FileAttributes.ReparsePoint) != 0)
                    throw new IOException(Strings.UpdateErrorReparseFormat.Replace("{0}", dir));
                DeleteDirectoryContents(dir);
                Directory.Delete(dir, false);
            }
        }

        public static void TryDeleteDirectory(string path)
        {
            try
            {
                if (Directory.Exists(path)) Directory.Delete(path, true);
            }
            catch (Exception)
            {
                // Временная папка не должна ломать операцию.
            }
        }

        public static string SafeFileName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "file.bin";
            string file = name;
            try { file = Path.GetFileName(name); }
            catch (Exception) { }
            if (string.IsNullOrEmpty(file)) return "file.bin";
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                if (file.IndexOf(c) >= 0) return "file.bin";
            }
            if (file == "." || file == "..") return "file.bin";
            return file;
        }
    }

    /// <summary>Подробный лог обновлений: %LOCALAPPDATA%\ZapretTray\logs\update-*.log (ротация 20).</summary>
    public sealed class UpdateLogFile : IDisposable
    {
        private readonly object _gate = new object();
        private StreamWriter _writer;
        public string Path { get; private set; }

        public UpdateLogFile(string logDirectory, DateTime localNow, string prefix = "update")
        {
            Path = "";
            if (string.IsNullOrEmpty(logDirectory)) return;
            try
            {
                Directory.CreateDirectory(logDirectory);
                string stamp = localNow.ToString("yyyyMMdd-HHmmss");
                string basePrefix = string.IsNullOrEmpty(prefix) ? "update" : prefix;
                string path = System.IO.Path.Combine(logDirectory, basePrefix + "-" + stamp + ".log");
                int suffix = 2;
                while (File.Exists(path))
                {
                    path = System.IO.Path.Combine(logDirectory, basePrefix + "-" + stamp + "-" + suffix.ToString() + ".log");
                    suffix++;
                }
                FileStream stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
                _writer = new StreamWriter(stream, new UTF8Encoding(true));
                _writer.AutoFlush = true;
                Path = path;
                Rotate(logDirectory, basePrefix, 20);
            }
            catch (Exception)
            {
                _writer = null;
                Path = "";
            }
        }

        private static void Rotate(string logDirectory, string prefix, int keep)
        {
            try
            {
                List<string> files = Directory.GetFiles(logDirectory, prefix + "-*.log")
                    .OrderByDescending(f => File.GetLastWriteTimeUtc(f))
                    .ThenByDescending(f => System.IO.Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
                    .ToList();
                for (int i = Math.Max(0, keep); i < files.Count; i++)
                {
                    try { File.Delete(files[i]); }
                    catch (Exception) { }
                }
            }
            catch (Exception) { }
        }

        public void Write(string message)
        {
            lock (_gate)
            {
                if (_writer == null) return;
                try
                {
                    _writer.WriteLine("[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + (message ?? ""));
                }
                catch (Exception) { }
            }
        }

        public void Dispose()
        {
            lock (_gate)
            {
                if (_writer != null)
                {
                    try { _writer.Dispose(); }
                    catch (Exception) { }
                    _writer = null;
                }
            }
        }
    }
}
