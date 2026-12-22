using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace ZapretTray.Core
{
    public enum AppLogStatus { Read, Empty, Missing, NoDirectory, AccessDenied, IoError }

    public sealed class AppLogResult
    {
        public AppLogStatus Status { get; private set; }
        public string Text { get; private set; }
        public bool Truncated { get; private set; }

        internal AppLogResult(AppLogStatus status, string text = "", bool truncated = false)
        {
            Status = status;
            Text = text;
            Truncated = truncated;
        }
    }

    public sealed class DiagnosticsContext
    {
        public AppSettings Settings { get; set; }
        public string FlowsealVersion { get; set; }
        public string HostsPath { get; set; }
        public ActiveRun ActiveRun { get; set; }
        public string ActiveFilePath { get; set; }
        public string LocalAppData { get; set; }
        public string LogDirectory { get; set; }
        public DateTime GeneratedAtLocal { get; set; }
        public AppLogResult AppLogTail { get; set; }
        public string DefaultDirectory { get; set; }

        public DiagnosticsContext()
        {
            Settings = new AppSettings();
            FlowsealVersion = "";
            HostsPath = "";
            ActiveRun = null;
            ActiveFilePath = "";
            LocalAppData = "";
            LogDirectory = "";
            GeneratedAtLocal = DateTime.MinValue;
            AppLogTail = new AppLogResult(AppLogStatus.NoDirectory);
            DefaultDirectory = "";
        }
    }

    public sealed class DiagnosticsReport
    {
        public string Text { get; set; }
        public string SuggestedFileName { get; set; }
        public string DefaultDirectory { get; set; }

        public DiagnosticsReport()
        {
            Text = "";
            SuggestedFileName = "";
            DefaultDirectory = "";
        }
    }

    /// <summary>
    /// 1.2.0 (S14): сборка одного текстового файла диагностики по уже известному состоянию и
    /// чтению локальных файлов. Сетевых запросов не делает, живые данные/настройки не меняет.
    /// </summary>
    public static class DiagnosticsExporter
    {
        public const int AppLogTailLines = 40;
        public const int AppLogReadLimit = 64 * 1024;
        private const int BlockSize = 4096;

        public static string DefaultDirectory(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData)) return "";
            return Path.Combine(Path.Combine(localAppData, "ZapretTray"), "logs");
        }

        public static string SuggestedFileName(DateTime localNow)
        {
            return "zapret-tray-diagnostics-" + localNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".txt";
        }

        public static string TailLines(string text, int maxLines)
        {
            if (string.IsNullOrEmpty(text) || maxLines <= 0) return "";
            string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] lines = normalized.Split('\n');
            int count = 0;
            int start = lines.Length;
            // Последний элемент после завершающего перевода строки — пустой, его не считаем строкой.
            int end = lines.Length;
            if (end > 0 && lines[end - 1].Length == 0) end--;
            for (int i = end - 1; i >= 0; i--)
            {
                count++;
                start = i;
                if (count >= maxLines) break;
            }
            if (count == 0) return "";
            StringBuilder sb = new StringBuilder();
            for (int i = start; i < end; i++)
            {
                if (i > start) sb.Append('\n');
                sb.Append(lines[i]);
            }
            return sb.ToString();
        }

        internal static FileStream OpenAppLog(string logDirectory)
        {
            // FileShare.Delete позволяет штатной ротации переместить файл, пока мы читаем открытый дескриптор
            // (на Windows открытый с FileShare.ReadWrite без Delete может блокировать перемещение).
            return new FileStream(Path.Combine(logDirectory, "app.log"), FileMode.Open,
                FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1);
        }

        public static AppLogResult ReadAppLogTail(string logDirectory)
        {
            if (string.IsNullOrWhiteSpace(logDirectory)) return new AppLogResult(AppLogStatus.NoDirectory);
            try
            {
                using (FileStream stream = OpenAppLog(logDirectory))
                    return ReadLogStream(stream);
            }
            catch (FileNotFoundException) { return new AppLogResult(AppLogStatus.Missing); }
            catch (DirectoryNotFoundException) { return new AppLogResult(AppLogStatus.NoDirectory); }
            catch (UnauthorizedAccessException) { return new AppLogResult(AppLogStatus.AccessDenied); }
            catch (System.Security.SecurityException) { return new AppLogResult(AppLogStatus.AccessDenied); }
            catch (IOException) { return new AppLogResult(AppLogStatus.IoError); }
            catch (ArgumentException) { return new AppLogResult(AppLogStatus.IoError); }
            catch (NotSupportedException) { return new AppLogResult(AppLogStatus.IoError); }
        }

        private static void ReadAt(Stream stream, long position, byte[] buffer, int offset, int count)
        {
            stream.Position = position;
            while (count > 0)
            {
                int read = stream.Read(buffer, offset, count);
                if (read == 0) throw new EndOfStreamException();
                offset += read;
                count -= read;
            }
        }

        private static int FirstLineBreakEnd(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\r')
                {
                    if (i + 1 < text.Length && text[i + 1] == '\n') return i + 2;
                    return i + 1;
                }
                if (c == '\n') return i + 1;
            }
            return -1;
        }

        internal static AppLogResult ReadLogStream(Stream stream)
        {
            if (stream == null) return new AppLogResult(AppLogStatus.IoError);
            long fileLength;
            try { fileLength = stream.Length; }
            catch (Exception) { return new AppLogResult(AppLogStatus.IoError); }
            if (fileLength <= 0) return new AppLogResult(AppLogStatus.Empty);
            int headerLength = (int)Math.Min(4, fileLength);
            byte[] header = new byte[headerLength];
            ReadAt(stream, 0, header, 0, headerLength);

            Encoding encoding = new UTF8Encoding(false);
            int bom = 0;
            int unit = 1;
            // UTF-32 LE начинается так же, как UTF-16 LE, поэтому проверяем его раньше.
            if (headerLength >= 4 && header[0] == 0xFF && header[1] == 0xFE && header[2] == 0x00 && header[3] == 0x00)
            { encoding = new UTF32Encoding(false, false); bom = 4; unit = 4; }
            else if (headerLength >= 4 && header[0] == 0x00 && header[1] == 0x00 && header[2] == 0xFE && header[3] == 0xFF)
            { encoding = new UTF32Encoding(true, false); bom = 4; unit = 4; }
            else if (headerLength >= 2 && header[0] == 0xFF && header[1] == 0xFE)
            { encoding = new UnicodeEncoding(false, false); bom = 2; unit = 2; }
            else if (headerLength >= 2 && header[0] == 0xFE && header[1] == 0xFF)
            { encoding = new UnicodeEncoding(true, false); bom = 2; unit = 2; }
            else if (headerLength >= 3 && header[0] == 0xEF && header[1] == 0xBB && header[2] == 0xBF)
            { bom = 3; unit = 1; }

            if (fileLength <= bom) return new AppLogResult(AppLogStatus.Empty);
            // Неполный хвостовой байт многобайтной кодировки не декодируем.
            long dataEnd = fileLength - ((fileLength - bom) % unit);
            if (dataEnd <= bom) return new AppLogResult(AppLogStatus.Empty);

            // Читаем не больше AppLogReadLimit байт всего (заголовок + данные).
            int budget = Math.Max(unit, AppLogReadLimit - headerLength);
            budget -= budget % unit;
            if (budget < unit) budget = unit;
            long dataLength = dataEnd - bom;
            int capacity = (int)Math.Min(dataLength, (long)budget);
            capacity -= capacity % unit;
            if (capacity <= 0) return new AppLogResult(AppLogStatus.Empty);

            byte[] buffer = new byte[capacity];
            int filled = 0;
            long readPos = dataEnd;
            int separators = 0;
            char nextChar = '\0';
            bool atEnd = true;
            // Читаем с конца блоками, пока не наберём достаточно разделителей строк или лимит байтов.
            while (filled < capacity && separators < AppLogTailLines)
            {
                int room = capacity - filled;
                int toRead = Math.Min(BlockSize, room);
                toRead -= toRead % unit;
                if (toRead <= 0) toRead = Math.Min(room, unit);
                long blockStart = readPos - toRead;
                int offset = capacity - filled - toRead;
                ReadAt(stream, blockStart, buffer, offset, toRead);
                if (unit == 1)
                {
                    // В UTF-8 байты 0x0A/0x0D не встречаются внутри многобайтных символов.
                    for (int i = offset + toRead - 1; i >= offset; i--)
                    {
                        byte b = buffer[i];
                        if (!atEnd && (b == 0x0A || (b == 0x0D && nextChar != '\n'))) separators++;
                        atEnd = false;
                        nextChar = b == 0x0A ? '\n' : (b == 0x0D ? '\r' : '\0');
                    }
                }
                else
                {
                    // Блоки кратны размеру кодовой единицы, поэтому границы UTF-16/UTF-32 не рвутся.
                    string block = encoding.GetString(buffer, offset, toRead);
                    for (int i = block.Length - 1; i >= 0; i--)
                    {
                        char c = block[i];
                        if (!atEnd && (c == '\n' || (c == '\r' && nextChar != '\n'))) separators++;
                        atEnd = false;
                        nextChar = c;
                    }
                }
                filled += toRead;
                readPos = blockStart;
            }

            int startIndex = capacity - filled;
            bool reachedStart = readPos <= bom;
            if (!reachedStart && unit == 1)
            {
                // Срез мог начаться посреди UTF-8 символа: пропускаем байты-продолжения.
                while (startIndex < capacity && (buffer[startIndex] & 0xC0) == 0x80) startIndex++;
            }
            string suffix = encoding.GetString(buffer, startIndex, capacity - startIndex);
            if (suffix.Length == 0) return new AppLogResult(AppLogStatus.Empty);

            string text;
            bool truncated;
            if (reachedStart)
            {
                text = TailLines(suffix, AppLogTailLines);
                truncated = false;
            }
            else
            {
                int cut = FirstLineBreakEnd(suffix);
                if (cut < 0)
                {
                    // Одна строка длиннее лимита: возвращаем доступный хвост и помечаем усечение.
                    text = suffix;
                    truncated = true;
                }
                else
                {
                    // Первая строка окна может быть неполной — отбрасываем её.
                    string complete = suffix.Substring(cut);
                    text = TailLines(complete, AppLogTailLines);
                    truncated = separators < AppLogTailLines;
                }
            }
            return new AppLogResult(AppLogStatus.Read, text, truncated);
        }

        private static string LogCaption(AppLogResult log)
        {
            switch (log.Status)
            {
                case AppLogStatus.Read: return log.Truncated
                    ? "(app.log: прочитан, начало усечено по лимиту байтов; диагностика неполна)"
                    : "(app.log: прочитан)";
                case AppLogStatus.Empty: return "(app.log: пуст)";
                case AppLogStatus.Missing: return "(app.log: отсутствует; диагностика неполна)";
                case AppLogStatus.NoDirectory: return "(app.log: нет каталога; диагностика неполна)";
                case AppLogStatus.AccessDenied: return "(app.log: нет доступа; диагностика неполна)";
                default: return "(app.log: ошибка ввода-вывода; диагностика неполна)";
            }
        }

        public static void Save(string path, string text)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("path");
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path, text ?? "", new UTF8Encoding(false));
        }

        private static string Bool(bool value) { return value ? "да" : "нет"; }

        private static string OrDash(string value)
        {
            return string.IsNullOrEmpty(value) ? "—" : value;
        }

        private static string FormatUtc(DateTime utc)
        {
            if (utc == default(DateTime) || utc == DateTime.MinValue) return "—";
            return utc.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " UTC";
        }

        public static DiagnosticsReport Build(AppState state, DiagnosticsContext context)
        {
            AppState s = state ?? new AppState();
            DiagnosticsContext ctx = context ?? new DiagnosticsContext();
            AppSettings settings = ctx.Settings ?? new AppSettings();
            DateTime now = ctx.GeneratedAtLocal == default(DateTime) || ctx.GeneratedAtLocal == DateTime.MinValue
                ? DateTime.Now : ctx.GeneratedAtLocal;
            StringBuilder sb = new StringBuilder();

            sb.AppendLine("Zapret Tray — диагностика");
            sb.AppendLine("Сформировано: " + now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " (локальное время)");
            sb.AppendLine("Сборка только читает локальные данные; сетевые запросы не выполняются, настройки и hosts не изменяются.");

            // ----- Версии -----
            sb.AppendLine();
            sb.AppendLine("== Версии ==");
            sb.AppendLine("Zapret Tray: " + AppInfo.Version);
            sb.AppendLine("Движок (встроенный): " + EngineInfo.Version + " (тег " + EngineInfo.Tag + ", sha256 " + EngineInfo.ScriptSha256 + ")");
            sb.AppendLine("Flowseal: " + (string.IsNullOrEmpty(ctx.FlowsealVersion) ? "не определена" : ctx.FlowsealVersion));
            sb.AppendLine("Windows: " + Environment.OSVersion.VersionString + " (" + (Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit") + ", CLR " + Environment.Version + ")");

            // ----- Окружение -----
            sb.AppendLine();
            sb.AppendLine("== Окружение ==");
            sb.AppendLine("Папка Flowseal: " + (string.IsNullOrEmpty(s.ZapretDir) ? "не выбрана" : s.ZapretDir));
            sb.AppendLine("Папка Flowseal настроена: " + Bool(s.Configured));
            sb.AppendLine("ALT-конфигов найдено: " + (s.Configs == null ? 0 : s.Configs.Count));
            sb.AppendLine("Выбранный ALT: " + OrDash(s.SelectedConfig));
            sb.AppendLine("Закреплённый ALT: " + (s.IsPinned ? OrDash(s.PinnedConfig) : "не закреплён"));
            sb.AppendLine("Права администратора: " + Bool(s.IsAdministrator));
            sb.AppendLine("bin\\winws2.exe: " + (s.Winws2Exists ? "есть" : "нет"));
            sb.AppendLine("Метка Zone.Identifier у bin\\winws2.exe: " + (s.Winws2BlockedZone ? "есть" : "нет"));
            if (!string.IsNullOrEmpty(s.StartupReason))
                sb.AppendLine("Диагностика запуска: " + s.StartupReason + (string.IsNullOrEmpty(s.StartupHint) ? "" : " — " + s.StartupHint));
            if (!string.IsNullOrEmpty(s.DriverConflictWarning))
                sb.AppendLine("Предупреждение: " + s.DriverConflictWarning);

            // ----- Обход, служба, active.json -----
            sb.AppendLine();
            sb.AppendLine("== Обход и служба ==");
            sb.AppendLine("Состояние обхода: " + s.BypassKind);
            if (s.Processes == null || s.Processes.Count == 0)
            {
                sb.AppendLine("Процессы winws/winws2: не найдены");
            }
            else
            {
                sb.AppendLine("Процессы winws/winws2: " + s.Processes.Count);
                foreach (BypassProcessInfo p in s.Processes)
                {
                    if (p == null) continue;
                    sb.AppendLine("  - " + (p.Name ?? "") + ", PID " + p.Pid + ", старт " + FormatUtc(p.StartTimeUtc) +
                        ", отвечает: " + Bool(p.Responding));
                }
            }
            sb.AppendLine("Есть неотвечающий процесс: " + Bool(s.HasUnresponsiveProcess));
            sb.AppendLine("Служба zapret: " + (s.InstalledZapretService
                ? ("установлена, состояние " + OrDash(s.ZapretServiceState) + ", PID " + s.ZapretServiceProcessId)
                : "не установлена"));
            sb.AppendLine("ALT (подтверждённый/выбранный): claimed=" + OrDash(s.ClaimedConfig) + ", selected=" + OrDash(s.SelectedConfig) +
                ", configKnown=" + Bool(s.ConfigKnown));

            ActiveRun active = ctx.ActiveRun;
            sb.AppendLine("active.json: " + (string.IsNullOrEmpty(ctx.ActiveFilePath) ? "путь неизвестен" : ctx.ActiveFilePath));
            if (active == null)
            {
                sb.AppendLine("  active.json: не найден или не прочитан (подтверждённого ручного запуска нет)");
            }
            else
            {
                sb.AppendLine("  ALT: " + OrDash(active.Config) + ", источник: " + OrDash(active.Source) + ", старт: " + FormatUtc(active.StartedAtUtc));
                if (active.Processes != null)
                {
                    foreach (ActiveProcessInfo p in active.Processes)
                    {
                        if (p == null) continue;
                        sb.AppendLine("  процесс: " + (p.Name ?? "") + ", PID " + p.Pid + ", старт " + FormatUtc(p.StartTimeUtc));
                    }
                }
            }

            // ----- hosts -----
            sb.AppendLine();
            sb.AppendLine("== hosts ==");
            sb.AppendLine("Путь: " + OrDash(ctx.HostsPath));
            HostsBlockStatus hosts = s.Hosts ?? new HostsBlockStatus();
            if (!hosts.Available)
            {
                sb.AppendLine("Чтение hosts: ошибка — " + OrDash(hosts.Error));
            }
            else
            {
                sb.AppendLine("Чтение hosts: доступно");
                if (!hosts.HasBlock)
                {
                    sb.AppendLine("Блок discord-media-pin: не найден");
                }
                else
                {
                    sb.AppendLine("Блок discord-media-pin: найден (блоков " + hosts.BlockCount + ", строк " + hosts.HostLineCount +
                        ", адресов " + (hosts.Addresses == null ? 0 : hosts.Addresses.Count) + ")");
                    sb.AppendLine("  адреса блока (пины Discord): " + OrDash(hosts.Addresses == null ? "" : string.Join(", ", hosts.Addresses.ToArray())));
                    sb.AppendLine("  имена в блоке: " + OrDash(hosts.HostNames == null ? "" : string.Join(", ", hosts.HostNames.ToArray())));
                }
                sb.AppendLine("Проблемные записи вне блока: raw.githubusercontent.com — " + hosts.RawGithubCount +
                    ", чужие/устаревшие пины ytimg/ggpht — " + hosts.YtimgPinCount);
                if (hosts.Problems != null && hosts.Problems.Count > 0)
                {
                    // Только вид, номер строки и имена хостов: чужие адреса и содержимое строк не выгружаются.
                    foreach (HostsProblemLine p in hosts.Problems)
                    {
                        if (p == null) continue;
                        sb.AppendLine("  - строка " + p.LineNumber + ": " + OrDash(p.Kind) + " (" + OrDash(p.Hosts) + ")");
                    }
                }
                HostsFreshnessResult freshness = s.HostsFreshness ?? new HostsFreshnessResult();
                if (freshness.State == HostsFreshnessState.Fresh)
                    sb.AppendLine("Свежесть блока: отвечает (" + freshness.Detail + ", IP " + OrDash(freshness.TestedIp) + ", " + freshness.Host + ")");
                else if (freshness.State == HostsFreshnessState.Stale)
                    sb.AppendLine("Свежесть блока: БЛОК УСТАРЕЛ — IP " + OrDash(freshness.TestedIp) + " не отвечает для " + freshness.Host + " (" + freshness.Detail + "); предложено «Обновить hosts Flowseal»");
                else
                    sb.AppendLine("Свежесть блока: не проверялась (нет сети/блока или проверка ещё не выполнялась)");
                if (hosts.HasProblems)
                    sb.AppendLine("Предупреждение hosts: " + string.Format(Strings.HostsProblemsDetailFormat, hosts.RawGithubCount, hosts.YtimgPinCount));
            }

            // ----- VPN и сеть -----
            sb.AppendLine();
            sb.AppendLine("== VPN и сеть ==");
            NetworkStatus net = s.Network ?? new NetworkStatus();
            sb.AppendLine("VPN/TUN: " + net.Kind + (string.IsNullOrEmpty(net.AdapterNames) ? "" : " (" + net.AdapterNames + ")"));
            sb.AppendLine("Маршрут по умолчанию (сеть доступна): " + Bool(net.HasNetwork));
            if (!string.IsNullOrEmpty(net.Error)) sb.AppendLine("Ошибка WMI: " + net.Error);

            // ----- Настройки без секретов -----
            sb.AppendLine();
            sb.AppendLine("== Настройки (без секретов) ==");
            if (!string.IsNullOrEmpty(ctx.LocalAppData))
                sb.AppendLine("Файл: " + Path.Combine(Path.Combine(ctx.LocalAppData, "ZapretTray"), "settings.json"));
            sb.AppendLine("schema: " + settings.Schema);
            sb.AppendLine("zapretDir: " + OrDash(settings.ZapretDir));
            sb.AppendLine("selectedConfig: " + OrDash(settings.SelectedConfig));
            sb.AppendLine("pinnedConfig: " + OrDash(settings.PinnedConfig));
            sb.AppendLine("autostartWithWindows: " + settings.AutostartWithWindows.ToString().ToLowerInvariant());
            sb.AppendLine("autoConnectOnStart: " + settings.AutoConnectOnStart.ToString().ToLowerInvariant());
            sb.AppendLine("discordWatchdogEnabled: " + settings.DiscordWatchdogEnabled.ToString().ToLowerInvariant());
            sb.AppendLine("hostsReminderDisabled: " + settings.HostsReminderDisabled.ToString().ToLowerInvariant());
            sb.AppendLine("Секреты/токены/пароли: в settings.json не хранятся и в отчёт не включаются (только перечисленные поля).");

            // ----- Последние пробы -----
            sb.AppendLine();
            sb.AppendLine("== Последние пробы ==");
            ProbeResults probe = s.Probe;
            if (probe == null || !probe.Completed || probe.CheckedAtUtc == default(DateTime))
            {
                sb.AppendLine("Проверка Discord/YouTube: не выполнялась");
            }
            else
            {
                sb.AppendLine("Проверка: " + probe.CheckedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) +
                    ", устарела: " + Bool(s.ProbeStale || probe.Stale) + ", длительность: " + probe.DurationMs + " мс");
                DiscordProbeStatus discord = probe.Discord;
                if (discord == null)
                {
                    sb.AppendLine("Discord-медиа: нет данных");
                }
                else
                {
                    sb.AppendLine("Discord-медиа: " + OrDash(discord.State) + ", причина " + OrDash(ProbeText.DescribeReason(discord.Reason)) +
                        ", HTTP " + OrDash(discord.HttpSummary) + ", " + discord.ElapsedMs + " мс");
                    if (discord.Hosts != null)
                    {
                        foreach (HostProbeResult h in discord.Hosts)
                        {
                            if (h == null) continue;
                            sb.AppendLine("  - " + OrDash(h.Host) + ": " + (h.Served ? "OK" : "не отвечает") + ", HTTP " + OrDash(h.HttpCode) +
                                ", код " + h.ExitCode + ", причина " + OrDash(h.Reason));
                        }
                    }
                }
                YoutubeProbeStatus youtube = probe.Youtube;
                if (youtube == null)
                {
                    sb.AppendLine("YouTube: нет данных");
                }
                else
                {
                    sb.AppendLine("YouTube: " + OrDash(youtube.State) + ", причина " + OrDash(ProbeText.DescribeReason(youtube.Reason)) +
                        ", HTTP " + OrDash(youtube.HttpCode) + ", DoH: " + Bool(youtube.ViaDoh) +
                        (string.IsNullOrEmpty(youtube.DohServer) ? "" : " (" + youtube.DohServer + ")") + ", " + youtube.ElapsedMs + " мс");
                    if (youtube.SubProbes != null && youtube.SubProbes.Count > 0)
                    {
                        foreach (YoutubeSubProbeStatus sub in youtube.SubProbes)
                        {
                            if (sub == null) continue;
                            sb.AppendLine("  - " + OrDash(sub.Label) + " (" + OrDash(sub.Host) + "): " + OrDash(sub.State) +
                                ", HTTP " + OrDash(sub.HttpCode) + ", причина " + OrDash(ProbeText.DescribeReason(sub.Reason)));
                        }
                    }
                }
                DiscordVoiceStatus voice = probe.Voice;
                if (voice == null)
                {
                    sb.AppendLine("Голос Discord: нет данных (UDP не проверяется)");
                }
                else
                {
                    sb.AppendLine("Голос Discord: " + OrDash(voice.State) + ", " + voice.DnsSummary + ", " + voice.TcpSummary +
                        ", UDP не проверяется, " + voice.ElapsedMs + " мс");
                    if (!string.IsNullOrEmpty(voice.FailedPortsText)) sb.AppendLine("  неоткрытые порты: " + voice.FailedPortsText);
                }
            }

            // ----- Оговорки -----
            sb.AppendLine();
            sb.AppendLine("== Что проверка НЕ доказывает («тест зелёный, а не работает») ==");
            sb.AppendLine("- " + Strings.DiagnosticsDisclaimerYoutube);
            sb.AppendLine("- " + Strings.DiagnosticsDisclaimerVoice);
            sb.AppendLine("- " + Strings.DiagnosticsDisclaimerHosts);
            sb.AppendLine("- " + Strings.DiagnosticsDisclaimerNetwork);

            // ----- Хвост app.log -----
            sb.AppendLine();
            sb.AppendLine("== Хвост app.log (последние " + AppLogTailLines + " строк) ==");
            AppLogResult log = ctx.AppLogTail ?? new AppLogResult(AppLogStatus.NoDirectory);
            sb.AppendLine(LogCaption(log));
            if (log.Status == AppLogStatus.Read) sb.AppendLine(log.Text);

            DiagnosticsReport report = new DiagnosticsReport();
            report.Text = sb.ToString();
            report.SuggestedFileName = SuggestedFileName(now);
            report.DefaultDirectory = ctx.DefaultDirectory;
            return report;
        }
    }
}
