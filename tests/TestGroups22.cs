using System;
using System.IO;
using System.Text;
using ZapretTray.Core;

namespace ZapretTray.Tests
{
    internal static partial class TestMain
    {
        private sealed class CountingLogStream : Stream
        {
            private readonly Stream _inner;
            public long BytesRead;

            public CountingLogStream(Stream inner)
            {
                _inner = inner;
            }

            public override bool CanRead { get { return _inner.CanRead; } }
            public override bool CanSeek { get { return _inner.CanSeek; } }
            public override bool CanWrite { get { return _inner.CanWrite; } }
            public override long Length { get { return _inner.Length; } }
            public override long Position
            {
                get { return _inner.Position; }
                set { _inner.Position = value; }
            }

            public override void Flush() { _inner.Flush(); }
            public override int Read(byte[] buffer, int offset, int count)
            {
                int read = _inner.Read(buffer, offset, count);
                BytesRead += read;
                return read;
            }
            public override long Seek(long offset, SeekOrigin origin) { return _inner.Seek(offset, origin); }
            public override void SetLength(long value) { _inner.SetLength(value); }
            public override void Write(byte[] buffer, int offset, int count) { _inner.Write(buffer, offset, count); }
            protected override void Dispose(bool disposing)
            {
                if (disposing) _inner.Dispose();
                base.Dispose(disposing);
            }
        }

        private static DiagnosticsContext Log121Context(AppLogResult log)
        {
            DiagnosticsContext ctx = new DiagnosticsContext();
            ctx.AppLogTail = log;
            ctx.GeneratedAtLocal = new DateTime(2026, 12, 22, 12, 0, 0);
            return ctx;
        }

        private static string Log121Section(string report)
        {
            int idx = (report ?? "").IndexOf("== Хвост app.log", StringComparison.Ordinal);
            return idx < 0 ? "" : report.Substring(idx);
        }

        private static string Log121Report(AppLogResult log)
        {
            return DiagnosticsExporter.Build(new AppState(), Log121Context(log)).Text ?? "";
        }

        private static string Log121Lines(string prefix, int count, string ending)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < count; i++)
            {
                sb.Append(prefix).Append('-').Append(i.ToString("00")).Append(ending);
            }
            return sb.ToString();
        }

        private static byte[] Log121WithPreamble(Encoding encoding, string text)
        {
            byte[] preamble = encoding.GetPreamble();
            byte[] body = encoding.GetBytes(text);
            byte[] result = new byte[preamble.Length + body.Length];
            Buffer.BlockCopy(preamble, 0, result, 0, preamble.Length);
            Buffer.BlockCopy(body, 0, result, preamble.Length, body.Length);
            return result;
        }

        private static string Log121OtherSectionsPresent(string report)
        {
            return report.Contains("== Версии ==") && report.Contains("== Окружение ==") &&
                report.Contains("== Обход и служба ==") && report.Contains("== hosts ==") &&
                report.Contains("== VPN и сеть ==") && report.Contains("== Настройки (без секретов) ==") &&
                report.Contains("== Последние пробы ==") && report.Contains("== Что проверка НЕ доказывает")
                ? "yes" : "no";
        }

        // ================================================================ 1.2.1: журнал — состояния и хвост блоками

        private static void TestLog121(string tmp)
        {
            string root = Path.Combine(tmp, "log121");
            string logDir = Path.Combine(root, "logs");
            Directory.CreateDirectory(logDir);
            string logPath = Path.Combine(logDir, "app.log");
            UTF8Encoding utf8 = new UTF8Encoding(false);

            // ---------- Пустой файл и файл только с BOM.
            File.WriteAllBytes(logPath, new byte[0]);
            AppLogResult empty = DiagnosticsExporter.ReadAppLogTail(logDir);
            Check("121 log empty classified", empty.Status == AppLogStatus.Empty && empty.Text == "" && !empty.Truncated,
                empty.Status + "/" + empty.Text);
            string emptyReport = Log121Report(empty);
            string emptySection = Log121Section(emptyReport);
            Check("121 log empty report caption and sections", emptySection.Contains("(app.log: пуст)") &&
                !emptySection.Contains("диагностика неполна") &&
                Log121OtherSectionsPresent(emptyReport) == "yes" &&
                !emptyReport.Contains(logDir), emptySection);

            Encoding[] bomEncodings = new Encoding[]
            {
                new UTF8Encoding(true), Encoding.Unicode, Encoding.BigEndianUnicode,
                Encoding.UTF32, new UTF32Encoding(true, true)
            };
            string[] bomLabels = new string[] { "utf-8", "utf-16le", "utf-16be", "utf-32le", "utf-32be" };
            for (int i = 0; i < bomEncodings.Length; i++)
            {
                File.WriteAllBytes(logPath, bomEncodings[i].GetPreamble());
                AppLogResult bomEmpty = DiagnosticsExporter.ReadAppLogTail(logDir);
                Check("121 log BOM-only empty " + bomLabels[i], bomEmpty.Status == AppLogStatus.Empty &&
                    bomEmpty.Text == "" && !bomEmpty.Truncated, bomEmpty.Status.ToString());
            }

            // ---------- Отсутствующий файл, нет каталога/пустой путь.
            File.Delete(logPath);
            AppLogResult missing = DiagnosticsExporter.ReadAppLogTail(logDir);
            AppLogResult noDir = DiagnosticsExporter.ReadAppLogTail(Path.Combine(root, "missing-dir"));
            AppLogResult noDirEmpty = DiagnosticsExporter.ReadAppLogTail("");
            AppLogResult noDirNull = DiagnosticsExporter.ReadAppLogTail(null);
            Check("121 log missing and no-directory classified",
                missing.Status == AppLogStatus.Missing && missing.Text == "" && !missing.Truncated &&
                noDir.Status == AppLogStatus.NoDirectory &&
                noDirEmpty.Status == AppLogStatus.NoDirectory &&
                noDirNull.Status == AppLogStatus.NoDirectory,
                missing.Status + "/" + noDir.Status + "/" + noDirEmpty.Status + "/" + noDirNull.Status);
            string missingSection = Log121Section(Log121Report(missing));
            string noDirSection = Log121Section(Log121Report(noDir));
            Check("121 log missing report incomplete caption", missingSection.Contains("== Хвост app.log (последние 40 строк) ==") &&
                missingSection.Contains("(app.log: отсутствует; диагностика неполна)") &&
                noDirSection.Contains("(app.log: нет каталога; диагностика неполна)") &&
                !missingSection.Contains(logDir) && !noDirSection.Contains(root),
                missingSection + "|" + noDirSection);

            // ---------- Нет доступа: на месте app.log каталог.
            string deniedDir = Path.Combine(root, "denied");
            Directory.CreateDirectory(Path.Combine(deniedDir, "app.log"));
            AppLogResult denied = DiagnosticsExporter.ReadAppLogTail(deniedDir);
            Check("121 log access denied classified", denied.Status == AppLogStatus.AccessDenied &&
                denied.Text == "" && !denied.Truncated, denied.Status.ToString());
            string deniedSection = Log121Section(Log121Report(denied));
            Check("121 log access denied report caption", deniedSection.Contains("(app.log: нет доступа; диагностика неполна)") &&
                !deniedSection.Contains(deniedDir) && Log121OtherSectionsPresent(Log121Report(denied)) == "yes",
                deniedSection);

            // ---------- Ошибка ввода-вывода: файл занят монопольно.
            string lines50 = Log121Lines("io-line", 50, "\r\n");
            File.WriteAllText(logPath, lines50, utf8);
            AppLogResult io;
            using (FileStream hold = new FileStream(logPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                io = DiagnosticsExporter.ReadAppLogTail(logDir);
            }
            string ioReport = Log121Report(io);
            string ioSection = Log121Section(ioReport);
            Check("121 log io error classified", io.Status == AppLogStatus.IoError && io.Text == "" && !io.Truncated &&
                ioSection.Contains("(app.log: ошибка ввода-вывода; диагностика неполна)") &&
                !ioSection.Contains(logDir) && !ioReport.Contains(logDir) &&
                Log121OtherSectionsPresent(ioReport) == "yes",
                io.Status + "/" + ioSection);

            // ---------- Обычное чтение: последние 40 строк, как TailLines.
            AppLogResult read = DiagnosticsExporter.ReadAppLogTail(logDir);
            string expected50 = DiagnosticsExporter.TailLines(lines50, 40);
            string readReport = Log121Report(read);
            string readSection = Log121Section(readReport);
            Check("121 log read last 40 lines and caption", read.Status == AppLogStatus.Read &&
                read.Text == expected50 && !read.Truncated &&
                read.Text.StartsWith("io-line-10") && read.Text.EndsWith("io-line-49") &&
                readSection.Contains("(app.log: прочитан)") &&
                !readSection.Contains("диагностика неполна") &&
                readSection.Contains("io-line-49") && Log121OtherSectionsPresent(readReport) == "yes",
                read.Status + "/" + read.Text.Length);

            // ---------- Граница 40/41 строк, финальный перевод и CR/LF/CRLF.
            string lines40 = Log121Lines("b40", 40, "\r\n");
            File.WriteAllText(logPath, lines40, utf8);
            AppLogResult r40 = DiagnosticsExporter.ReadAppLogTail(logDir);
            Check("121 log exactly 40 lines kept", r40.Status == AppLogStatus.Read && !r40.Truncated &&
                r40.Text == DiagnosticsExporter.TailLines(lines40, 40) &&
                r40.Text.StartsWith("b40-00") && r40.Text.EndsWith("b40-39"),
                r40.Text.Length.ToString());
            string lines41 = Log121Lines("b41", 41, "\r\n");
            File.WriteAllText(logPath, lines41, utf8);
            AppLogResult r41 = DiagnosticsExporter.ReadAppLogTail(logDir);
            Check("121 log 41 lines drops first", r41.Status == AppLogStatus.Read && !r41.Truncated &&
                r41.Text == DiagnosticsExporter.TailLines(lines41, 40) &&
                !r41.Text.Contains("b41-00") && r41.Text.StartsWith("b41-01") && r41.Text.EndsWith("b41-40"),
                r41.Text.Substring(0, Math.Min(20, r41.Text.Length)));
            string lines40NoEol = Log121Lines("end", 40, "\n").TrimEnd('\n');
            File.WriteAllText(logPath, lines40NoEol, utf8);
            AppLogResult rNoEol = DiagnosticsExporter.ReadAppLogTail(logDir);
            Check("121 log last line without ending", rNoEol.Status == AppLogStatus.Read && !rNoEol.Truncated &&
                rNoEol.Text == DiagnosticsExporter.TailLines(lines40NoEol, 40) &&
                rNoEol.Text.EndsWith("end-39"), rNoEol.Text.Length.ToString());
            string mixed = "alpha\nbeta\r\ngamma\rdelta\r\nepsilon";
            File.WriteAllText(logPath, mixed, utf8);
            AppLogResult rMixed = DiagnosticsExporter.ReadAppLogTail(logDir);
            Check("121 log CRLF/CR/LF mixed normalized", rMixed.Status == AppLogStatus.Read && !rMixed.Truncated &&
                rMixed.Text == "alpha\nbeta\ngamma\ndelta\nepsilon", rMixed.Text);
            string mixedCrlfBig = Log121Lines("crlf", 80, "\r\n");
            File.WriteAllText(logPath, mixedCrlfBig, utf8);
            AppLogResult rCrlfBig = DiagnosticsExporter.ReadAppLogTail(logDir);
            Check("121 log CRLF mixed large tail", rCrlfBig.Text == DiagnosticsExporter.TailLines(mixedCrlfBig, 40) &&
                rCrlfBig.Text.StartsWith("crlf-40") && rCrlfBig.Text.EndsWith("crlf-79") && !rCrlfBig.Truncated);

            // ---------- Сверхдлинная строка: результат ограничен, усечение отмечено.
            string longLine = new string('A', 200000);
            File.WriteAllText(logPath, longLine, utf8);
            AppLogResult rLong = DiagnosticsExporter.ReadAppLogTail(logDir);
            Check("121 log long line bounded and marked", rLong.Status == AppLogStatus.Read && rLong.Truncated &&
                rLong.Text.Length > 1000 && rLong.Text.Length <= DiagnosticsExporter.AppLogReadLimit &&
                rLong.Text == new string('A', rLong.Text.Length),
                rLong.Text.Length + "/" + rLong.Truncated);
            string longSection = Log121Section(Log121Report(rLong));
            Check("121 log truncated caption explains limit", longSection.Contains(
                "(app.log: прочитан, начало усечено по лимиту байтов; диагностика неполна)") &&
                longSection.Contains(new string('A', 100)) && !longSection.Contains(logDir), longSection.Substring(0, Math.Min(120, longSection.Length)));
            using (MemoryStream longMemory = new MemoryStream(Encoding.UTF8.GetBytes(longLine)))
            using (CountingLogStream longCount = new CountingLogStream(longMemory))
            {
                AppLogResult rLongStream = DiagnosticsExporter.ReadLogStream(longCount);
                Check("121 log long line reads at most limit bytes", rLongStream.Status == AppLogStatus.Read &&
                    rLongStream.Truncated && rLongStream.Text == rLong.Text &&
                    longCount.BytesRead <= DiagnosticsExporter.AppLogReadLimit,
                    "read=" + longCount.BytesRead);
            }

            // ---------- Большой синтетический поток: читаются блоки с конца в пределах лимита.
            StringBuilder bigBuilder = new StringBuilder();
            for (int i = 0; i < 600; i++)
            {
                bigBuilder.Append("L").Append(i.ToString("0000")).Append('-')
                    .Append(new string('x', 500)).Append("\r\n");
            }
            string bigText = bigBuilder.ToString();
            byte[] bigBytes = utf8.GetBytes(bigText);
            AppLogResult bigResult;
            long bigRead;
            using (MemoryStream bigMemory = new MemoryStream(bigBytes))
            using (CountingLogStream bigCount = new CountingLogStream(bigMemory))
            {
                bigResult = DiagnosticsExporter.ReadLogStream(bigCount);
                bigRead = bigCount.BytesRead;
            }
            string expectedBig = DiagnosticsExporter.TailLines(bigText, 40);
            Check("121 log large stream tail and byte limit", bigResult.Status == AppLogStatus.Read &&
                !bigResult.Truncated && bigResult.Text == expectedBig &&
                bigResult.Text.StartsWith("L0560-") && bigResult.Text.EndsWith(new string('x', 500)) &&
                bigRead <= DiagnosticsExporter.AppLogReadLimit && bigRead < bigBytes.Length / 4,
                "read=" + bigRead + " total=" + bigBytes.Length + " text=" + bigResult.Text.Length);
            File.WriteAllBytes(logPath, bigBytes);
            AppLogResult bigFile = DiagnosticsExporter.ReadAppLogTail(logDir);
            Check("121 log large file tail equals stream", bigFile.Status == AppLogStatus.Read &&
                !bigFile.Truncated && bigFile.Text == expectedBig);

            // ---------- Кириллица на стыке блоков: нет битых символов и U+FFFD.
            StringBuilder cyrBuilder = new StringBuilder();
            for (int i = 0; i < 2000; i++)
            {
                cyrBuilder.Append("Строка").Append(i.ToString("0000")).Append('-')
                    .Append(new string('ж', 40)).Append("\r\n");
            }
            string cyrText = cyrBuilder.ToString();
            File.WriteAllText(logPath, cyrText, utf8);
            AppLogResult cyrResult = DiagnosticsExporter.ReadAppLogTail(logDir);
            string expectedCyr = DiagnosticsExporter.TailLines(cyrText, 40);
            Check("121 log cyrillic across block boundary", cyrResult.Status == AppLogStatus.Read &&
                !cyrResult.Truncated && cyrResult.Text == expectedCyr &&
                cyrResult.Text.IndexOf('\uFFFD') < 0 &&
                cyrResult.Text.StartsWith("Строка1960-") && cyrResult.Text.EndsWith(new string('ж', 40)),
                "len=" + cyrResult.Text.Length + " first=" + cyrResult.Text.Substring(0, Math.Min(30, cyrResult.Text.Length)));

            string cyrLong = new string('ж', 200000);
            File.WriteAllText(logPath, cyrLong, utf8);
            AppLogResult cyrLongResult = DiagnosticsExporter.ReadAppLogTail(logDir);
            bool cyrLongClean = cyrLongResult.Status == AppLogStatus.Read && cyrLongResult.Truncated &&
                cyrLongResult.Text.Length > 30000 && cyrLongResult.Text.IndexOf('\uFFFD') < 0;
            if (cyrLongClean)
            {
                foreach (char ch in cyrLongResult.Text)
                {
                    if (ch != 'ж') { cyrLongClean = false; break; }
                }
            }
            Check("121 log long cyrillic cut on UTF-8 boundary", cyrLongClean,
                cyrLongResult.Text.Length + "/" + cyrLongResult.Truncated);

            // ---------- BOM UTF-8/UTF-16/UTF-32: текст без BOM, хвост тот же.
            string bomText = Log121Lines("строка", 60, "\r\n");
            string expectedBom = DiagnosticsExporter.TailLines(bomText, 40);
            for (int i = 0; i < bomEncodings.Length; i++)
            {
                File.WriteAllBytes(logPath, Log121WithPreamble(bomEncodings[i], bomText));
                AppLogResult bomResult = DiagnosticsExporter.ReadAppLogTail(logDir);
                Check("121 log BOM text " + bomLabels[i], bomResult.Status == AppLogStatus.Read &&
                    !bomResult.Truncated && bomResult.Text == expectedBom &&
                    bomResult.Text.IndexOf('\uFEFF') < 0 &&
                    bomResult.Text.StartsWith("строка-20") && bomResult.Text.EndsWith("строка-59"),
                    bomResult.Status + "/" + bomResult.Text.Length);
            }

            // UTF-16LE большой поток: чтение блоками с конца с выравниванием по кодовым единицам.
            StringBuilder wideBuilder = new StringBuilder();
            for (int i = 0; i < 1500; i++)
            {
                wideBuilder.Append("Широкая").Append(i.ToString("0000")).Append('-')
                    .Append(new string('ю', 50)).Append("\r\n");
            }
            string wideText = wideBuilder.ToString();
            byte[] wideBytes = Log121WithPreamble(Encoding.Unicode, wideText);
            AppLogResult wideResult;
            long wideRead;
            using (MemoryStream wideMemory = new MemoryStream(wideBytes))
            using (CountingLogStream wideCount = new CountingLogStream(wideMemory))
            {
                wideResult = DiagnosticsExporter.ReadLogStream(wideCount);
                wideRead = wideCount.BytesRead;
            }
            Check("121 log large UTF-16 stream and byte limit", wideResult.Status == AppLogStatus.Read &&
                !wideResult.Truncated && wideResult.Text == DiagnosticsExporter.TailLines(wideText, 40) &&
                wideResult.Text.StartsWith("Широкая1460-") &&
                wideRead <= DiagnosticsExporter.AppLogReadLimit && wideRead < wideBytes.Length / 4,
                "read=" + wideRead + " total=" + wideBytes.Length + " text=" + wideResult.Text.Length);

            // ---------- Ротация: открытый читатель не мешает переименовать app.log, новый файл читается отдельно.
            string rotDir = Path.Combine(root, "rotation");
            Directory.CreateDirectory(rotDir);
            string rotLog = Path.Combine(rotDir, "app.log");
            File.WriteAllText(rotLog, "old-rotation-line\r\n", utf8);
            using (FileStream open = DiagnosticsExporter.OpenAppLog(rotDir))
            {
                AppLogResult beforeRename = DiagnosticsExporter.ReadLogStream(open);
                bool moveOk = true;
                try { File.Move(rotLog, rotLog + ".1"); }
                catch (Exception) { moveOk = false; }
                File.WriteAllText(rotLog, "new-rotation-line\r\n", utf8);
                AppLogResult afterRotation = DiagnosticsExporter.ReadAppLogTail(rotDir);
                AppLogResult sameOpen = moveOk ? DiagnosticsExporter.ReadLogStream(open) : new AppLogResult(AppLogStatus.IoError);
                Check("121 log rotation allows rename while open", moveOk &&
                    beforeRename.Status == AppLogStatus.Read && beforeRename.Text == "old-rotation-line" &&
                    afterRotation.Status == AppLogStatus.Read && afterRotation.Text == "new-rotation-line" &&
                    sameOpen.Status == AppLogStatus.Read && sameOpen.Text == "old-rotation-line" &&
                    File.Exists(rotLog + ".1") &&
                    File.ReadAllText(rotLog + ".1", Encoding.UTF8).Contains("old-rotation-line"),
                    "move=" + moveOk + " before=" + beforeRename.Text + " after=" + afterRotation.Text +
                    " open=" + sameOpen.Text);
            }
        }
    }
}
