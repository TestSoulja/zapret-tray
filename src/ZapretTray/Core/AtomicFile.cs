using System;
using System.IO;

namespace ZapretTray.Core
{
    /// <summary>
    /// 1.2.1: атомарная замена файла через уникальный временный файл в том же каталоге.
    /// При отказе замены оригинал остаётся нетронутым (никакого delete+move), временный файл убирается.
    /// </summary>
    public static class AtomicFile
    {
        public static void Write(string path, byte[] data)
        {
            Write(path, data, null);
        }

        public static void Write(string path, byte[] data, Action beforeReplace)
        {
            Write(path, data, beforeReplace, null);
        }

        internal static void Write(string path, byte[] data, Action beforeReplace, bool? expectedExisting)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("path");
            if (data == null) throw new ArgumentNullException("data");
            string full = Path.GetFullPath(path);
            string dir = Path.GetDirectoryName(full);
            if (string.IsNullOrEmpty(dir)) dir = ".";
            string temp = Path.Combine(dir, Path.GetFileName(full) + ".zaprettray-" + Guid.NewGuid().ToString("N") + ".tmp");
            bool written = false;
            try
            {
                using (FileStream stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(data, 0, data.Length);
                    stream.Flush(true);
                }
                if (beforeReplace != null) beforeReplace();
                if (expectedExisting ?? File.Exists(full))
                {
                    // File.Replace сохраняет оригинал при любом отказе. Запасной delete+move не используется:
                    // он мог оставить целевой путь без файла.
                    File.Replace(temp, full, null, true);
                }
                else
                {
                    File.Move(temp, full);
                }
                written = true;
            }
            finally
            {
                if (!written)
                {
                    try { if (File.Exists(temp)) File.Delete(temp); }
                    catch (Exception) { }
                }
            }
        }
    }
}
