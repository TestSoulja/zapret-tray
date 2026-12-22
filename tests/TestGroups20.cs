using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ZapretTray.Core;

namespace ZapretTray.Tests
{
    internal static partial class TestMain
    {
        private static string Hosts121Dir(string tmp, string name)
        {
            string dir = Path.Combine(tmp, "hosts121-" + name);
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static int Hosts121TempCount(string dir)
        {
            return Directory.GetFiles(dir, "*.tmp").Length;
        }

        // ================================================================ 1.2.1: hosts — один разбор, один снимок, безопасная замена

        private static void TestHosts121(string tmp)
        {
            // ---------- LF: удаляются только проблемные строки, прочие байты не меняются.
            {
                string dir = Hosts121Dir(tmp, "lf");
                string path = Path.Combine(dir, "hosts");
                byte[] original = Encoding.UTF8.GetBytes(
                    "127.0.0.1 localhost\n" +
                    "# raw.githubusercontent.com в комментарии\n" +
                    "185.199.108.133 raw.githubusercontent.com\n" +
                    "142.250.0.1 i.ytimg.com\n" +
                    "1.2.3.4 cdn.discordapp.com\n");
                byte[] expected = Encoding.UTF8.GetBytes(
                    "127.0.0.1 localhost\n" +
                    "# raw.githubusercontent.com в комментарии\n" +
                    "1.2.3.4 cdn.discordapp.com\n");
                File.WriteAllBytes(path, original);
                HostsFixResult result = HostsRepair.Fix(path, new DateTime(2026, 12, 22, 10, 0, 1));
                Check("121 hosts LF fix exact bytes", result.Ok && result.RemovedCount == 2 &&
                    File.ReadAllBytes(path).SequenceEqual(expected) &&
                    File.ReadAllBytes(result.BackupPath).SequenceEqual(original) &&
                    Hosts121TempCount(dir) == 0,
                    result.Ok + "/" + result.RemovedCount + "/" + result.Error);
            }

            // ---------- CRLF: окончания сохраняются побайтно.
            {
                string dir = Hosts121Dir(tmp, "crlf");
                string path = Path.Combine(dir, "hosts");
                byte[] original = Encoding.UTF8.GetBytes(
                    "127.0.0.1 localhost\r\n" +
                    "# c\r\n" +
                    "185.199.108.133 raw.githubusercontent.com\r\n" +
                    "1.2.3.4 cdn.discordapp.com\r\n");
                byte[] expected = Encoding.UTF8.GetBytes(
                    "127.0.0.1 localhost\r\n" +
                    "# c\r\n" +
                    "1.2.3.4 cdn.discordapp.com\r\n");
                File.WriteAllBytes(path, original);
                HostsFixResult result = HostsRepair.Fix(path, new DateTime(2026, 12, 22, 10, 0, 2));
                Check("121 hosts CRLF fix exact bytes", result.Ok &&
                    File.ReadAllBytes(path).SequenceEqual(expected) &&
                    File.ReadAllBytes(result.BackupPath).SequenceEqual(original),
                    result.Ok + "/" + result.Error);
            }

            // ---------- Одиночный CR: инспекция и удаление используют одни границы строк.
            {
                string dir = Hosts121Dir(tmp, "cr");
                string path = Path.Combine(dir, "hosts");
                byte[] original = Encoding.UTF8.GetBytes(
                    "127.0.0.1 localhost\r" +
                    "185.199.108.133 raw.githubusercontent.com\r" +
                    "1.2.3.4 cdn.discordapp.com\r" +
                    "# end");
                byte[] expected = Encoding.UTF8.GetBytes(
                    "127.0.0.1 localhost\r" +
                    "1.2.3.4 cdn.discordapp.com\r" +
                    "# end");
                File.WriteAllBytes(path, original);
                HostsBlockStatus before = HostsInspector.InspectFile(path);
                HostsFixResult result = HostsRepair.Fix(path, new DateTime(2026, 12, 22, 10, 0, 3));
                Check("121 hosts CR fix removes only marked line", before.Available && before.ProblemCount == 1 &&
                    result.Ok && result.RemovedCount == 1 &&
                    File.ReadAllBytes(path).SequenceEqual(expected),
                    before.ProblemCount + "/" + result.Ok + "/" + result.Error);
            }

            // ---------- Случай из аудита A\rB\nC: удаление A не должно уносить B.
            {
                string dir = Hosts121Dir(tmp, "cr-boundary");
                string path = Path.Combine(dir, "hosts");
                byte[] original = Encoding.UTF8.GetBytes(
                    "1.1.1.1 raw.githubusercontent.com\r" +
                    "2.2.2.2 keep.example\n" +
                    "3.3.3.3 keep2.example\n");
                byte[] expected = Encoding.UTF8.GetBytes(
                    "2.2.2.2 keep.example\n" +
                    "3.3.3.3 keep2.example\n");
                File.WriteAllBytes(path, original);
                HostsFixResult result = HostsRepair.Fix(path, new DateTime(2026, 12, 22, 10, 0, 4));
                Check("121 hosts CR line boundary keeps neighbor", result.Ok && result.RemovedCount == 1 &&
                    File.ReadAllBytes(path).SequenceEqual(expected),
                    result.Ok + "/" + result.Error + "/" + Encoding.UTF8.GetString(File.ReadAllBytes(path)));
            }

            // ---------- Смешанные окончания и последняя строка без перевода строки.
            {
                string dir = Hosts121Dir(tmp, "mixed");
                string path = Path.Combine(dir, "hosts");
                byte[] original = Encoding.UTF8.GetBytes(
                    "127.0.0.1 localhost\r\n" +
                    "185.199.108.133 raw.githubusercontent.com\r" +
                    "10.0.0.1 i.ytimg.com\n" +
                    "# keep\r\n" +
                    "127.0.0.2 keep.example");
                byte[] expected = Encoding.UTF8.GetBytes(
                    "127.0.0.1 localhost\r\n" +
                    "# keep\r\n" +
                    "127.0.0.2 keep.example");
                File.WriteAllBytes(path, original);
                HostsFixResult result = HostsRepair.Fix(path, new DateTime(2026, 12, 22, 10, 0, 5));
                Check("121 hosts mixed endings exact bytes", result.Ok && result.RemovedCount == 2 &&
                    File.ReadAllBytes(path).SequenceEqual(expected),
                    result.Ok + "/" + result.Error);
            }

            // ---------- Последняя проблемная строка без перевода строки.
            {
                string dir = Hosts121Dir(tmp, "last-no-eol");
                string path = Path.Combine(dir, "hosts");
                byte[] original = Encoding.UTF8.GetBytes("127.0.0.1 localhost\r\n10.0.0.9 raw.githubusercontent.com");
                byte[] expected = Encoding.UTF8.GetBytes("127.0.0.1 localhost\r\n");
                File.WriteAllBytes(path, original);
                HostsFixResult result = HostsRepair.Fix(path, new DateTime(2026, 12, 22, 10, 0, 6));
                Check("121 hosts last line without ending", result.Ok && result.RemovedCount == 1 &&
                    File.ReadAllBytes(path).SequenceEqual(expected),
                    result.Ok + "/" + result.Error);
            }

            // ---------- UTF-8 BOM не теряется и не считается строкой.
            {
                string dir = Hosts121Dir(tmp, "bom");
                string path = Path.Combine(dir, "hosts");
                byte[] bom = new byte[] { 0xEF, 0xBB, 0xBF };
                byte[] body = Encoding.UTF8.GetBytes("185.199.108.133 raw.githubusercontent.com\n127.0.0.1 localhost\n");
                byte[] original = bom.Concat(body).ToArray();
                byte[] expected = bom.Concat(Encoding.UTF8.GetBytes("127.0.0.1 localhost\n")).ToArray();
                File.WriteAllBytes(path, original);
                HostsFixResult result = HostsRepair.Fix(path, new DateTime(2026, 12, 22, 10, 0, 7));
                byte[] after = File.ReadAllBytes(path);
                Check("121 hosts UTF-8 BOM preserved", result.Ok && result.RemovedCount == 1 &&
                    after.SequenceEqual(expected) && after.Length >= 3 && after[0] == 0xEF && after[1] == 0xBB && after[2] == 0xBF,
                    result.Ok + "/" + result.Error);
            }

            // ---------- Неподдерживаемый формат: отказ без изменений и без резервной копии.
            {
                List<byte[]> samples = new List<byte[]>();
                List<string> labels = new List<string>();
                string text = "# comment\r\n1.2.3.4 raw.githubusercontent.com\r\n";
                samples.Add(Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(text)).ToArray());
                labels.Add("utf16le-bom");
                samples.Add(Encoding.Unicode.GetBytes(text));
                labels.Add("utf16le-nobom");
                samples.Add(Encoding.BigEndianUnicode.GetPreamble().Concat(Encoding.BigEndianUnicode.GetBytes(text)).ToArray());
                labels.Add("utf16be-bom");
                samples.Add(Encoding.UTF32.GetPreamble().Concat(Encoding.UTF32.GetBytes(text)).ToArray());
                labels.Add("utf32le-bom");
                samples.Add(new UTF32Encoding(true, true).GetPreamble()
                    .Concat(new UTF32Encoding(true, true).GetBytes(text)).ToArray());
                labels.Add("utf32be-bom");
                samples.Add(Encoding.UTF8.GetBytes("127.0.0.1 localhost\0\r\n1.2.3.4 raw.githubusercontent.com\r\n"));
                labels.Add("nul-byte");
                for (int i = 0; i < samples.Count; i++)
                {
                    string dir = Hosts121Dir(tmp, "unsupported-" + labels[i]);
                    string path = Path.Combine(dir, "hosts");
                    File.WriteAllBytes(path, samples[i]);
                    HostsBlockStatus inspected = HostsInspector.InspectFile(path);
                    HostsFixResult fixedResult = HostsRepair.Fix(path, new DateTime(2026, 12, 22, 10, 0, 8));
                    Check("121 hosts unsupported format " + labels[i],
                        !inspected.Available && inspected.Error == Strings.HostsUnsupportedFormat &&
                        !fixedResult.Ok && fixedResult.Error == Strings.HostsUnsupportedFormat &&
                        File.ReadAllBytes(path).SequenceEqual(samples[i]) &&
                        Directory.GetFiles(dir, "hosts.bak-*").Length == 0 &&
                        Hosts121TempCount(dir) == 0,
                        inspected.Error + "|" + fixedResult.Error + "|" + fixedResult.Ok);
                }
            }

            // ---------- K2: внешняя правка между снимком и заменой отменяет починку и сохраняется.
            {
                string dir = Hosts121Dir(tmp, "conflict");
                string path = Path.Combine(dir, "hosts");
                byte[] original = Encoding.UTF8.GetBytes(
                    "127.0.0.1 localhost\r\n" +
                    "185.199.108.133 raw.githubusercontent.com\r\n");
                byte[] external = Encoding.UTF8.GetBytes(
                    "127.0.0.1 localhost\r\n" +
                    "# external edit\r\n" +
                    "185.199.108.133 raw.githubusercontent.com\r\n");
                File.WriteAllBytes(path, original);
                bool hookRan = false;
                HostsFixResult conflict = HostsRepair.Fix(path, new DateTime(2026, 12, 22, 10, 0, 9), delegate
                {
                    hookRan = true;
                    File.WriteAllBytes(path, external);
                });
                Check("121 hosts conflict aborts and keeps external edit", hookRan &&
                    !conflict.Ok && conflict.Error == Strings.HostsFixConflict && conflict.RemovedCount == 0 &&
                    File.ReadAllBytes(path).SequenceEqual(external) &&
                    Hosts121TempCount(dir) == 0 &&
                    Directory.GetFiles(dir, "hosts.bak-*").Length == 1 &&
                    File.ReadAllBytes(Directory.GetFiles(dir, "hosts.bak-*")[0]).SequenceEqual(original),
                    conflict.Ok + "/" + conflict.Error + "/" + Encoding.UTF8.GetString(File.ReadAllBytes(path)));
            }

            // ---------- Исчезновение файла перед заменой — тот же конфликт, файл не пересоздаётся.
            {
                string dir = Hosts121Dir(tmp, "conflict-delete");
                string path = Path.Combine(dir, "hosts");
                byte[] original = Encoding.UTF8.GetBytes("185.199.108.133 raw.githubusercontent.com\r\n");
                File.WriteAllBytes(path, original);
                HostsFixResult conflict = HostsRepair.Fix(path, new DateTime(2026, 12, 22, 10, 0, 10), delegate
                {
                    File.Delete(path);
                });
                Check("121 hosts deleted before replace is conflict", !conflict.Ok &&
                    conflict.Error == Strings.HostsFixConflict && !File.Exists(path) &&
                    Hosts121TempCount(dir) == 0 &&
                    Directory.GetFiles(dir, "hosts.bak-*").Length == 1 &&
                    File.ReadAllBytes(Directory.GetFiles(dir, "hosts.bak-*")[0]).SequenceEqual(original),
                    conflict.Error);
            }

            // ---------- K1: отказ замены при откате сохраняет текущий hosts и возвращает ошибку.
            {
                string dir = Hosts121Dir(tmp, "restore-fail");
                string path = Path.Combine(dir, "hosts");
                byte[] current = Encoding.UTF8.GetBytes("current line\r\n");
                byte[] backupBytes = Encoding.UTF8.GetBytes("backup line\r\n");
                File.WriteAllBytes(path, current);
                string backup = Path.Combine(dir, "hosts.bak-20261222-100000");
                File.WriteAllBytes(backup, backupBytes);
                HostsFixResult refused;
                using (FileStream hold = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    refused = HostsRepair.RestoreLatest(path);
                }
                Check("121 hosts restore replace failure keeps current", !refused.Ok &&
                    !string.IsNullOrEmpty(refused.Error) &&
                    File.ReadAllBytes(path).SequenceEqual(current) &&
                    Hosts121TempCount(dir) == 0,
                    refused.Ok + "/" + refused.Error);
                HostsFixResult restored = HostsRepair.RestoreLatest(path);
                Check("121 hosts restore succeeds after failure", restored.Ok &&
                    File.ReadAllBytes(path).SequenceEqual(backupBytes),
                    restored.Ok + "/" + restored.Error);
            }
        }
    }
}
