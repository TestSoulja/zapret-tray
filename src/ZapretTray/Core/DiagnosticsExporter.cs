using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace ZapretTray.Core
{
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
        public string AppLogTail { get; set; }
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
            AppLogTail = "";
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

        public static string ReadAppLogTail(string logDirectory, int maxLines)
        {
            if (string.IsNullOrEmpty(logDirectory)) return "";
            try
            {
                string path = Path.Combine(logDirectory, "app.log");
                if (!File.Exists(path)) return "";
                string text;
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8, true))
                {
                    text = reader.ReadToEnd();
                }
                return TailLines(text, maxLines);
            }
            catch (Exception)
            {
                return "";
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
            if (string.IsNullOrEmpty(ctx.AppLogTail))
                sb.AppendLine("(app.log не найден или пуст)");
            else
                sb.AppendLine(ctx.AppLogTail);

            DiagnosticsReport report = new DiagnosticsReport();
            report.Text = sb.ToString();
            report.SuggestedFileName = SuggestedFileName(now);
            report.DefaultDirectory = ctx.DefaultDirectory;
            return report;
        }
    }
}
