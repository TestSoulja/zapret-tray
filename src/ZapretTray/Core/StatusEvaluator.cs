using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ZapretTray.Core
{
    public enum StatusColor
    {
        Blue,
        Gray,
        Red,
        Yellow,
        Green
    }

    public enum CheckMark
    {
        None,
        Ok,
        /// <summary>0.5.1: нейтральная информационная марка (синяя «i»), не предупреждение.</summary>
        Info,
        Warn,
        Fail
    }

    /// <summary>Строка карточки «Что проверено».</summary>
    public sealed class CheckRow
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public CheckMark Mark { get; set; }
        public string Status { get; set; }
        public string Time { get; set; }
        /// <summary>0.6.1: текст-подсказка строки (например, нейтральное предупреждение про VPN).</summary>
        public string Hint { get; set; }

        public CheckRow()
        {
            Id = "";
            Title = "";
            Mark = CheckMark.None;
            Status = "";
            Time = "";
            Hint = "";
        }

        public string MarkText
        {
            get
            {
                switch (Mark)
                {
                    case CheckMark.Ok: return Strings.MarkOk;
                    case CheckMark.Info: return Strings.MarkInfo;
                    case CheckMark.Warn: return Strings.MarkWarn;
                    case CheckMark.Fail: return Strings.MarkFail;
                    default: return Strings.MarkNone;
                }
            }
        }
    }

    /// <summary>Единый вердикт состояния: его формирует только Core, UI лишь отображает.</summary>
    public sealed class StatusVerdict
    {
        public StatusColor Color { get; set; }
        public TrayIconKind IconKind { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public List<string> Remarks { get; set; }
        public string Tooltip { get; set; }
        public List<CheckRow> Checks { get; set; }

        public StatusVerdict()
        {
            Color = StatusColor.Gray;
            IconKind = TrayIconKind.NotConfigured;
            Title = "";
            Description = "";
            Remarks = new List<string>();
            Tooltip = "";
            Checks = new List<CheckRow>();
        }
    }

    /// <summary>
    /// Единственный источник вердикта (шаг 2, §4.2 плана): цвет баннера, иконка, tooltip,
    /// заголовок, пояснение, конкретные замечания и строки «Что проверено».
    /// Приоритеты: выполняется → не настроено → конфликт → выключен → служба →
    /// Discord не отвечает → ошибка движка → нет актуальной проверки → YouTube/частичный
    /// Discord → конфиг неизвестен → оговорки движка/службы → всё работает.
    /// 0.6.1: VPN с маршрутом по умолчанию — только предупреждение (строка «!» в «Что проверено»
    /// и жёлтая пометка в «Состоянии»), баннер из-за одного VPN не желтеет.
    /// </summary>
    public static class StatusEvaluator
    {
        public const int TooltipMaxLength = 63;

        public static string ShortConfigName(string configName)
        {
            if (string.IsNullOrEmpty(configName)) return "";
            string name = configName.Trim();
            try { name = Path.GetFileName(name); }
            catch (Exception) { }
            if (name.EndsWith(".bat", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4);
            if (string.Equals(name, "general", StringComparison.OrdinalIgnoreCase)) return "general";
            if (name.StartsWith("general (", StringComparison.OrdinalIgnoreCase) && name.EndsWith(")", StringComparison.Ordinal))
            {
                string inner = name.Substring("general (".Length, name.Length - "general (".Length - 1).Trim();
                if (inner.Length > 0) return inner;
            }
            return name.Trim();
        }

        /// <summary>0.5.0: строка закреплённого ALT для окна и tooltip.</summary>
        public static string PinnedLine(string pinnedConfig)
        {
            if (string.IsNullOrEmpty(pinnedConfig) || pinnedConfig.Trim().Length == 0) return "";
            return string.Format(Strings.PinnedLineFormat, ShortConfigName(pinnedConfig));
        }

        /// <summary>Короткая подпись статуса для tooltip рядом с закреплённым ALT.</summary>
        public static string ShortStatusLabel(TrayIconKind kind)
        {
            switch (kind)
            {
                case TrayIconKind.Busy: return Strings.TooltipShortBusy;
                case TrayIconKind.NotConfigured: return Strings.TooltipShortNotConfigured;
                case TrayIconKind.Conflict: return Strings.TooltipShortConflict;
                case TrayIconKind.Off: return Strings.TooltipShortOff;
                case TrayIconKind.Running: return Strings.TooltipShortRunning;
                case TrayIconKind.DiscordFailed:
                case TrayIconKind.EngineError: return Strings.TooltipShortError;
                default: return Strings.TooltipShortAttention;
            }
        }

        public static string ClampTooltip(string text)
        {
            if (string.IsNullOrEmpty(text)) return Strings.AppTitle;
            if (text.Length <= TooltipMaxLength) return text;
            return text.Substring(0, TooltipMaxLength - 1) + "…";
        }

        public static string FormatElapsed(TimeSpan elapsed)
        {
            if (elapsed < TimeSpan.Zero) elapsed = TimeSpan.Zero;
            int totalMinutes = (int)Math.Floor(elapsed.TotalMinutes);
            return totalMinutes.ToString("00", CultureInfo.InvariantCulture) + ":" + elapsed.Seconds.ToString("00", CultureInfo.InvariantCulture);
        }

        public static string SecondsText(long elapsedMs)
        {
            if (elapsedMs < 0) elapsedMs = 0;
            return (elapsedMs / 1000.0).ToString("0.0", CultureInfo.InvariantCulture);
        }

        public static bool IsProbeFresh(ProbeResults probe, bool stale)
        {
            if (probe == null) return false;
            if (!probe.Completed || probe.SkippedBusy) return false;
            if (probe.CheckedAtUtc == default(DateTime)) return false;
            if (stale || probe.Stale) return false;
            return true;
        }

        public static void Evaluate(AppState s)
        {
            if (s == null) return;

            StatusVerdict v = new StatusVerdict();
            List<string> remarks = v.Remarks;
            DateTime localNow = s.EvaluatedAtLocal == default(DateTime) ? DateTime.Now : s.EvaluatedAtLocal;
            // 0.5.0: пояснение автозапуска/отказа («закреплённый ALT не работает», «автоподбор отменён»).
            string flowNotice = (s.FlowNotice ?? "").Trim();
            if (flowNotice.Length > 0) remarks.Add(flowNotice);
            // 1.2.0: S10 — конфликт драйверов (WinDivert + VPN) только текстом, без действий.
            string driverWarning = (s.DriverConflictWarning ?? "").Trim();
            if (driverWarning.Length > 0) remarks.Add(driverWarning);
            // 1.2.0: S03 — устаревший блок hosts: предупреждение и предложение штатного обновления.
            HostsFreshnessResult freshness = s.HostsFreshness ?? new HostsFreshnessResult();
            bool hostsStale = freshness.IsStale && s.Hosts != null && s.Hosts.Available && s.Hosts.HasBlock;
            if (hostsStale)
                remarks.Add(string.Format(Strings.RemarkHostsStaleFormat,
                    string.IsNullOrEmpty(freshness.TestedIp) ? "?" : freshness.TestedIp,
                    string.IsNullOrEmpty(freshness.Host) ? HostsFreshnessProbe.TestHost : freshness.Host));

            int procCount = s.Processes == null ? 0 : s.Processes.Count;
            bool running = procCount > 0;
            bool conflict = s.BypassKind == BypassKind.Conflict;
            bool serviceManaged = s.BypassKind == BypassKind.ServiceManaged;
            bool serviceConflict = conflict && s.AnyServiceOwned;
            bool badMulti = !conflict && procCount > 1;
            string serviceName = string.IsNullOrEmpty(s.RunningServiceName) ? "zapret" : s.RunningServiceName;

            ProbeResults probe = s.Probe;
            bool probeHasResult = probe != null && probe.Completed && !probe.SkippedBusy && probe.CheckedAtUtc != default(DateTime);
            bool probeStale = probeHasResult && (s.ProbeStale || probe.Stale);
            bool probeFresh = probeHasResult && !probeStale;

            DiscordProbeStatus discord = probeFresh ? (probe.Discord ?? new DiscordProbeStatus()) : null;
            YoutubeProbeStatus youtube = probeFresh ? (probe.Youtube ?? new YoutubeProbeStatus()) : null;
            string discordState = discord == null ? "" : (discord.State ?? "");
            string youtubeState = youtube == null ? "" : (youtube.State ?? "");
            bool discordOk = discordState == ProbeConstants.StateOk;
            bool discordPartial = discordState == ProbeConstants.StatePartial;
            bool discordFailed = discordState == ProbeConstants.StateFailed;
            bool discordError = discordState == ProbeConstants.StateError;
            bool discordRecognized = discordOk || discordPartial || discordFailed || discordError;
            bool youtubeOk = youtubeState == ProbeConstants.StateOk;
            bool youtubePartial = youtubeState == ProbeConstants.StatePartial;
            bool youtubeLimited = youtubeState == ProbeConstants.StateLimited;
            bool youtubeFailed = youtubeState == ProbeConstants.StateFailed;
            bool youtubeError = youtubeState == ProbeConstants.StateError;
            bool youtubeSkipped = probeFresh && probe.YoutubeSkipped;
            bool youtubeRecognized = youtubeSkipped || youtubeOk || youtubePartial || youtubeLimited || youtubeFailed || youtubeError;

            LastEngineInfo launch = s.LastLaunch;
            bool launchKind = launch != null && (launch.Kind == OperationKind.LaunchAlt || launch.Kind == OperationKind.AutoSelect);
            // 0.6.4: подхваченный живой ALT, совпадающий с active.json (запущен этим треем),
            // считается подтверждённым запуском — без «запуск движка в этой сессии не подтверждён».
            bool launchKnown = launchKind || s.AdoptedLive;
            int launchCode = launch != null && launch.Started ? (launch.ExitCode ?? -1) : -1;
            bool engineNotStarted = launchKind && !launch.Started;
            bool engineBadCode = launchKind && launch.Started && launchCode != 0 && launchCode != 2 && launchCode != 3;
            bool engineError = engineNotStarted || engineBadCode;

            string shortName = ShortConfigName(s.ClaimedConfig);
            if (shortName.Length == 0) shortName = "ALT";
            string sourceLabel = string.Equals(s.ClaimedSource, "auto", StringComparison.OrdinalIgnoreCase)
                ? Strings.VerdictSourceAuto : Strings.VerdictSourceManual;

            // --- Карточка «Что проверено» ---
            v.Checks.Add(BuildBypassCheck(s, localNow, procCount, conflict || badMulti, serviceManaged, serviceConflict, serviceName));
            v.Checks.Add(BuildConfigCheck(s, localNow, running, shortName, sourceLabel));
            v.Checks.Add(BuildVpnCheck(s, localNow));
            v.Checks.Add(BuildServiceCheck(s, localNow, serviceManaged, serviceName));
            v.Checks.Add(BuildHostsCheck(s, localNow));
            v.Checks.Add(BuildDiscordCheck(probe, probeHasResult, probeStale, discord, localNow));
            v.Checks.Add(BuildYoutubeCheck(probe, probeHasResult, probeStale, youtube, localNow));
            // 1.1.0: голос Discord — только диагностическая строка, на вердикт не влияет.
            v.Checks.Add(BuildDiscordVoiceCheck(probe, probeHasResult, probeStale));

            // --- 1. Выполняется операция ---
            if (s.IsBusy)
            {
                string elapsed = FormatElapsed(s.BusyElapsed);
                v.Color = StatusColor.Blue;
                v.IconKind = TrayIconKind.Busy;
                v.Title = string.Format(Strings.VerdictBlueTitleFormat, elapsed);
                string busyTitle = (s.BusyTitle ?? "").Trim();
                v.Description = busyTitle.Length > 0
                    ? string.Format(Strings.VerdictBusyDescriptionFormat, busyTitle)
                    : Strings.VerdictBusyNoTitle;
                v.Tooltip = ClampTooltip(string.Format(Strings.TooltipBusyFormat, elapsed));
                Apply(s, v);
                return;
            }

            // --- 2. Не настроено ---
            if (!s.Configured)
            {
                v.Color = StatusColor.Gray;
                v.IconKind = TrayIconKind.NotConfigured;
                v.Title = Strings.VerdictGrayTitle;
                v.Description = Strings.VerdictNotConfiguredDescription;
                v.Tooltip = Strings.TooltipNotConfigured;
                Apply(s, v);
                return;
            }

            // --- 3. Конфликт процессов ---
            if (conflict || badMulti)
            {
                v.Color = StatusColor.Red;
                v.IconKind = TrayIconKind.Conflict;
                v.Title = Strings.VerdictRedTitle;
                v.Description = serviceConflict
                    ? string.Format(Strings.VerdictConflictServiceDescriptionFormat, serviceName)
                    : string.Format(Strings.VerdictConflictDescriptionFormat, procCount);
                v.Tooltip = Strings.TooltipConflict;
                remarks.Add(Strings.RemarkConflictProcesses);
                Apply(s, v);
                return;
            }

            // --- 4. Обход выключен ---
            if (!running)
            {
                v.Color = StatusColor.Red;
                v.IconKind = TrayIconKind.Off;
                v.Title = Strings.VerdictRedTitle;
                v.Description = flowNotice.Length > 0 ? flowNotice : Strings.VerdictOffDescription;
                v.Tooltip = flowNotice.Length > 0 ? ClampTooltip(flowNotice) : Strings.TooltipOff;
                remarks.Add(Strings.RemarkOffRunning);
                Apply(s, v);
                return;
            }

            // --- Ниже bypass запущен: собираем конкретные замечания ---
            bool vpnDefault = s.Network != null && s.Network.Kind == NetworkStatusKind.VpnDefault;
            string vpnAdapter = s.Network == null || string.IsNullOrEmpty(s.Network.AdapterNames) ? "VPN/TUN" : s.Network.AdapterNames;
            if (vpnDefault) remarks.Add(string.Format(Strings.RemarkVpnFormat, vpnAdapter));
            if (serviceManaged) remarks.Add(string.Format(Strings.RemarkServiceManagedFormat, serviceName));

            string discordFailReason = probeFresh && discordFailed ? ProbeText.DescribeReason(discord.Reason) : "";
            if (probeFresh && discordFailed)
                remarks.Add(string.Format(Strings.RemarkDiscordFailedFormat, discordFailReason));

            string partialHost = "";
            string partialWhy = "";
            if (probeFresh && discordPartial)
            {
                HostProbeResult broken = discord.Media != null && !discord.Media.Served ? discord.Media : discord.Cdn;
                if (broken == null) broken = discord.Cdn != null && !discord.Cdn.Served ? discord.Cdn : discord.Media;
                partialHost = broken == null || string.IsNullOrEmpty(broken.Host) ? "хост" : broken.Host;
                partialWhy = broken == null ? "" : ProbeText.DescribeReason(broken.Reason);
                remarks.Add(string.Format(Strings.RemarkDiscordPartialFormat, partialHost, partialWhy));
            }

            bool youtubeAttention = probeFresh && !youtubeSkipped && !youtubeOk &&
                (youtubePartial || youtubeLimited || youtubeFailed || youtubeError || !youtubeRecognized);
            if (youtubeAttention)
            {
                string why = "";
                if (youtube != null)
                {
                    bool hasSubs = youtube.SubProbes != null && youtube.SubProbes.Count > 0;
                    why = hasSubs ? youtube.DetailText : ProbeText.DescribeReason(youtube.Reason);
                }
                if (youtubePartial) remarks.Add(string.Format(Strings.RemarkYoutubePartialFormat, why));
                else if (youtubeLimited) remarks.Add(string.Format(Strings.RemarkYoutubeLimitedFormat, why));
                else if (youtubeFailed) remarks.Add(string.Format(Strings.RemarkYoutubeFailedFormat, why));
                else remarks.Add(string.Format(Strings.RemarkYoutubeErrorFormat, why));
            }

            if (!s.ConfigKnown) remarks.Add(Strings.RemarkUnknownConfig);
            if (launchKind && launch.Started && launchCode == 2) remarks.Add(Strings.RemarkEngineCode2);
            else if (launchKind && launch.Started && launchCode == 3) remarks.Add(Strings.RemarkEngineCode3);
            if (!launchKnown) remarks.Add(Strings.RemarkNoLaunchData);

            if (!probeFresh)
            {
                if (probeStale) remarks.Add(Strings.RemarkProbeStale);
                else if (probeHasResult && discordError) remarks.Add(string.Format(Strings.RemarkDiscordProbeErrorFormat, ProbeText.DescribeReason(discord.Reason)));
                else remarks.Add(Strings.RemarkNotChecked);
            }
            else if (discordError)
            {
                remarks.Add(string.Format(Strings.RemarkDiscordProbeErrorFormat, ProbeText.DescribeReason(discord.Reason)));
            }
            if (s.InstalledZapretService && !serviceManaged) remarks.Add(string.Format(Strings.RemarkServiceInstalledFormat, "zapret"));

            // --- 5. VPN несёт маршрут по умолчанию — не отдельный вердикт: только
            // предупреждение в строке «VPN/TUN» и в «Состоянии» (0.6.1). Если проверки
            // Discord/YouTube OK, баннер остаётся зелёным; жёлтый — только при реальных
            // проблемах (нет проверок, YouTube не OK, частичный Discord и т.п.).

            // --- 6. Процесс управляется службой ---
            if (serviceManaged)
            {
                v.Color = StatusColor.Yellow;
                v.IconKind = TrayIconKind.ServiceManaged;
                v.Tooltip = ClampTooltip(string.Format(Strings.TooltipServiceFormat, serviceName));
                FinishYellow(v);
                Apply(s, v);
                return;
            }

            // --- 7. Discord-медиа не отвечает ---
            if (probeFresh && discordFailed)
            {
                v.Color = StatusColor.Red;
                v.IconKind = TrayIconKind.DiscordFailed;
                v.Title = Strings.VerdictRedTitle;
                v.Description = flowNotice.Length > 0
                    ? flowNotice
                    : string.Format(Strings.VerdictDiscordFailedDescriptionFormat, discordFailReason);
                v.Tooltip = flowNotice.Length > 0 ? ClampTooltip(flowNotice) : Strings.TooltipDiscordFailed;
                Apply(s, v);
                return;
            }

            // --- 7b. Ошибка движка (не стартовал / код не 0, 2, 3) ---
            if (engineError)
            {
                v.Color = StatusColor.Red;
                v.IconKind = TrayIconKind.EngineError;
                v.Title = Strings.VerdictRedTitle;
                if (engineNotStarted)
                {
                    v.Description = Strings.VerdictEngineNotStartedDescription;
                    v.Tooltip = Strings.TooltipEngineNotStarted;
                }
                else
                {
                    v.Description = string.Format(Strings.VerdictEngineErrorCodeDescriptionFormat, launchCode);
                    v.Tooltip = ClampTooltip(string.Format(Strings.TooltipEngineErrorFormat, launchCode));
                }
                Apply(s, v);
                return;
            }

            // --- 8. Нет актуальной проверки / проверка не удалась ---
            if (!probeFresh || discordError || (probeFresh && !discordRecognized) || (probeFresh && !youtubeRecognized))
            {
                v.Color = StatusColor.Yellow;
                v.IconKind = TrayIconKind.NotChecked;
                v.Tooltip = Strings.TooltipNotChecked;
                FinishYellow(v);
                Apply(s, v);
                return;
            }

            // --- 9. YouTube требует внимания / Discord отвечает частично ---
            if (youtubeAttention || discordPartial)
            {
                v.Color = StatusColor.Yellow;
                if (youtubeAttention)
                {
                    v.IconKind = TrayIconKind.YoutubeWarning;
                    v.Tooltip = Strings.TooltipYoutubeAttention;
                }
                else
                {
                    v.IconKind = TrayIconKind.KnownWarning;
                    v.Tooltip = Strings.TooltipDiscordPartial;
                }
                FinishYellow(v);
                Apply(s, v);
                return;
            }

            // --- 10. Конфиг неизвестен (внешний запуск) ---
            if (!s.ConfigKnown)
            {
                v.Color = StatusColor.Yellow;
                v.IconKind = TrayIconKind.UnknownConfig;
                v.Tooltip = Strings.TooltipUnknownConfig;
                FinishYellow(v);
                Apply(s, v);
                return;
            }

            // --- 10b. Оговорки движка / запуска / установленной службы ---
            if (launchKind && launch.Started && launchCode == 2)
            {
                v.Color = StatusColor.Yellow;
                v.IconKind = TrayIconKind.KnownWarning;
                v.Tooltip = ClampTooltip(string.Format(Strings.TooltipMediaUnconfirmedFormat, shortName));
                FinishYellow(v);
                Apply(s, v);
                return;
            }
            if (launchKind && launch.Started && launchCode == 3)
            {
                v.Color = StatusColor.Yellow;
                v.IconKind = TrayIconKind.KnownWarning;
                v.Tooltip = ClampTooltip(string.Format(Strings.TooltipEngineCodeFormat, shortName, 3));
                FinishYellow(v);
                Apply(s, v);
                return;
            }
            if (!launchKnown)
            {
                v.Color = StatusColor.Yellow;
                v.IconKind = TrayIconKind.KnownWarning;
                v.Tooltip = ClampTooltip(string.Format(Strings.TooltipRestartCheckFormat, shortName));
                FinishYellow(v);
                Apply(s, v);
                return;
            }
            if (s.InstalledZapretService)
            {
                v.Color = StatusColor.Yellow;
                v.IconKind = TrayIconKind.ServiceInstalledWarning;
                v.Tooltip = ClampTooltip(string.Format(Strings.TooltipServiceInstalledFormat, "zapret"));
                FinishYellow(v);
                Apply(s, v);
                return;
            }

            // --- 10c. 1.2.0 (S03): блок hosts устарел — жёлтое предупреждение и предложение обновления ---
            if (hostsStale)
            {
                v.Color = StatusColor.Yellow;
                v.IconKind = TrayIconKind.KnownWarning;
                v.Tooltip = ClampTooltip(string.Format(Strings.HostsStaleShortFormat,
                    string.IsNullOrEmpty(freshness.TestedIp) ? "?" : freshness.TestedIp));
                FinishYellow(v);
                Apply(s, v);
                return;
            }

            // --- 11. Всё чисто ---
            v.Color = StatusColor.Green;
            v.IconKind = TrayIconKind.Running;
            v.Title = youtubeSkipped ? Strings.DiscordWorking : Strings.VerdictGreenTitle;
            bool viaDoh = youtube != null && youtube.ViaDoh;
            string greenDescription = string.Format(youtubeSkipped ? Strings.DiscordDescription :
                viaDoh ? Strings.VerdictGreenDescriptionDohFormat : Strings.VerdictGreenDescriptionFormat,
                sourceLabel, shortName);
            v.Description = flowNotice.Length > 0 ? flowNotice + " · " + greenDescription : greenDescription;
            v.Tooltip = ClampTooltip(youtubeSkipped ? shortName + " · " + Strings.DiscordWorking :
                string.Format(Strings.TooltipRunningFullFormat, shortName));
            Apply(s, v);
        }

        private static void FinishYellow(StatusVerdict v)
        {
            v.Title = Strings.VerdictYellowTitle;
            if (v.Remarks == null || v.Remarks.Count == 0)
            {
                v.Remarks = new List<string>();
                v.Remarks.Add(Strings.RemarkNotChecked);
            }
            v.Description = string.Join(" · ", v.Remarks.ToArray());
        }

        private static void Apply(AppState s, StatusVerdict v)
        {
            // 0.5.0: при закреплённом ALT tooltip содержит статус и строку закрепления.
            if (s.IsPinned && !string.IsNullOrEmpty(s.PinnedConfig))
            {
                string pinnedLine = PinnedLine(s.PinnedConfig);
                if (pinnedLine.Length > 0)
                    v.Tooltip = ClampTooltip(ShortStatusLabel(v.IconKind) + " · " + pinnedLine);
            }
            s.Verdict = v;
            s.IconKind = v.IconKind;
            s.Tooltip = ClampTooltip(v.Tooltip);
            s.StatusTitle = v.Title;
            s.StatusDescription = v.Description;
        }

        // ------------------------------------------------------------------ строки «Что проверено»

        private static CheckRow MakeRow(string id, string title, CheckMark mark, string status, string time)
        {
            CheckRow r = new CheckRow();
            r.Id = id;
            r.Title = title;
            r.Mark = mark;
            r.Status = status ?? "";
            r.Time = time ?? "";
            return r;
        }

        private static CheckRow BuildBypassCheck(AppState s, DateTime localNow, int procCount, bool conflict,
            bool serviceManaged, bool serviceConflict, string serviceName)
        {
            string time = localNow.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            if (!s.Configured) return MakeRow("bypass", Strings.CheckBypass, CheckMark.None, Strings.CheckBypassNotConfigured, time);
            if (conflict)
            {
                string status = serviceConflict
                    ? string.Format(Strings.CheckBypassConflictServiceFormat, procCount, serviceName)
                    : string.Format(Strings.CheckBypassConflictFormat, procCount);
                return MakeRow("bypass", Strings.CheckBypass, CheckMark.Fail, status, time);
            }
            if (procCount == 0)
            {
                // 1.2.0 (S10): различаем причины, почему процесс winws2 не запущен.
                if (!s.Winws2Exists)
                {
                    CheckRow noExe = MakeRow("bypass", Strings.CheckBypass, CheckMark.Fail, Strings.CheckBypassNotRunningNoWinws2, time);
                    noExe.Hint = string.IsNullOrEmpty(s.StartupHint) ? Strings.StartupHintNoWinws2 : s.StartupHint;
                    return noExe;
                }
                if (!s.IsAdministrator)
                {
                    CheckRow noAdmin = MakeRow("bypass", Strings.CheckBypass, CheckMark.Fail, Strings.CheckBypassNotRunningNoAdmin, time);
                    noAdmin.Hint = string.IsNullOrEmpty(s.StartupHint) ? Strings.StartupHintNotAdmin : s.StartupHint;
                    return noAdmin;
                }
                if (s.Winws2BlockedZone)
                {
                    CheckRow zone = MakeRow("bypass", Strings.CheckBypass, CheckMark.Fail, Strings.CheckBypassNotRunningZoneBlocked, time);
                    zone.Hint = string.IsNullOrEmpty(s.StartupHint) ? Strings.StartupHintZoneBlocked : s.StartupHint;
                    return zone;
                }
                if (s.InstalledZapretService)
                {
                    CheckRow svc = MakeRow("bypass", Strings.CheckBypass, CheckMark.Fail, Strings.CheckBypassNotRunningServiceStopped, time);
                    svc.Hint = string.Equals(s.ZapretServiceState, "Running", StringComparison.OrdinalIgnoreCase)
                        ? Strings.StartupHintServiceInstalledNoProcess : Strings.StartupHintServiceInstalledStoppedNoProcess;
                    return svc;
                }
                CheckRow off = MakeRow("bypass", Strings.CheckBypass, CheckMark.Fail, Strings.CheckBypassNotRunning, time);
                if (!string.IsNullOrEmpty(s.StartupHint)) off.Hint = s.StartupHint;
                return off;
            }
            BypassProcessInfo p = s.Processes[0];
            if (serviceManaged)
            {
                return MakeRow("bypass", Strings.CheckBypass, CheckMark.Warn,
                    string.Format(Strings.CheckBypassServiceFormat, p.Name, p.Pid, serviceName), time);
            }
            if (p != null && (!p.Responding || s.HasUnresponsiveProcess))
            {
                CheckRow hung = MakeRow("bypass", Strings.CheckBypass, CheckMark.Warn,
                    string.Format(Strings.CheckBypassUnresponsiveFormat, p.Name, p.Pid), time);
                hung.Hint = string.IsNullOrEmpty(s.StartupHint) ? Strings.StartupHintUnresponsive : s.StartupHint;
                return hung;
            }
            return MakeRow("bypass", Strings.CheckBypass, CheckMark.Ok, string.Format(Strings.CheckBypassSingleFormat, p.Name, p.Pid), time);
        }

        private static CheckRow BuildConfigCheck(AppState s, DateTime localNow, bool running, string shortName, string sourceLabel)
        {
            string time = localNow.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            if (!s.Configured) return MakeRow("config", Strings.CheckConfig, CheckMark.None, Strings.ValueNone, time);
            if (running)
            {
                if (s.ConfigKnown)
                    return MakeRow("config", Strings.CheckConfig, CheckMark.Ok, string.Format(Strings.CheckConfigSourceFormat, shortName, sourceLabel), time);
                return MakeRow("config", Strings.CheckConfig, CheckMark.Warn, Strings.CheckConfigUnknown, time);
            }
            string selected = ShortConfigName(s.SelectedConfig);
            string status = selected.Length > 0 ? string.Format(Strings.CheckConfigSelectedFormat, selected) : Strings.CheckConfigNoSelection;
            return MakeRow("config", Strings.CheckConfig, CheckMark.None, status, time);
        }

        private static CheckRow BuildVpnCheck(AppState s, DateTime localNow)
        {
            string time = localNow.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            NetworkStatus net = s.Network ?? new NetworkStatus();
            string names = string.IsNullOrEmpty(net.AdapterNames) ? "VPN/TUN" : net.AdapterNames;
            switch (net.Kind)
            {
                case NetworkStatusKind.Normal:
                    return MakeRow("vpn", Strings.CheckVpn, CheckMark.Ok, Strings.CheckVpnNone, time);
                case NetworkStatusKind.VpnIdle:
                    return MakeRow("vpn", Strings.CheckVpn, CheckMark.Ok, string.Format(Strings.CheckVpnIdleFormat, names), time);
                case NetworkStatusKind.VpnDefault:
                    {
                        CheckRow warn = MakeRow("vpn", Strings.CheckVpn, CheckMark.Warn, string.Format(Strings.CheckVpnDefaultFormat, names), time);
                        warn.Hint = string.Format(Strings.VpnWarningHintFormat, names);
                        return warn;
                    }
                default:
                    return MakeRow("vpn", Strings.CheckVpn, CheckMark.None, Strings.CheckVpnUnknown, time);
            }
        }

        private static CheckRow BuildServiceCheck(AppState s, DateTime localNow, bool serviceManaged, string serviceName)
        {
            string time = localNow.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            if (!s.InstalledZapretService)
            {
                CheckRow notInstalled = MakeRow("service", Strings.CheckService, CheckMark.Ok, Strings.CheckServiceNotInstalled, time);
                notInstalled.Hint = Strings.CheckServiceNotInstalledHint;
                return notInstalled;
            }
            bool running = string.Equals(s.ZapretServiceState, "Running", StringComparison.OrdinalIgnoreCase);
            string status;
            if (serviceManaged) status = string.Format(Strings.CheckServiceRunningBypassFormat, s.ZapretServiceProcessId > 0 ? s.ZapretServiceProcessId : s.ZapretServiceProcessId);
            else if (running) status = string.Format(Strings.CheckServiceInstalledRunningFormat, s.ZapretServiceProcessId);
            else status = Strings.CheckServiceInstalledStopped;
            CheckRow row = MakeRow("service", Strings.CheckService, CheckMark.Warn, status, time);
            // 1.2.0 (S10): служба установлена, но процесса winws2 нет — подсказка без действий.
            if (s.Processes == null || s.Processes.Count == 0)
                row.Hint = running ? Strings.StartupHintServiceInstalledNoProcess : Strings.StartupHintServiceInstalledStoppedNoProcess;
            return row;
        }

        private static CheckRow BuildHostsCheck(AppState s, DateTime localNow)
        {
            string time = localNow.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            HostsBlockStatus h = s.Hosts ?? new HostsBlockStatus();
            if (!h.Available)
                return MakeRow("hosts", Strings.CheckHosts, CheckMark.Fail, string.Format(Strings.CheckHostsUnavailableFormat, h.Error ?? ""), time);
            // 1.2.0 (S03): блок есть, но IP из него не отвечает — предупреждение «блок hosts устарел».
            HostsFreshnessResult freshness = s.HostsFreshness ?? new HostsFreshnessResult();
            bool staleBlock = freshness.IsStale && h.HasBlock;
            string staleShort = staleBlock ? string.Format(Strings.HostsStaleShortFormat,
                string.IsNullOrEmpty(freshness.TestedIp) ? "?" : freshness.TestedIp) : "";
            // 1.1.0: проблемные записи вне блока движка (raw.githubusercontent.com, чужие пины ytimg/ggpht) — предупреждение.
            if (h.HasProblems)
            {
                string problems = string.Format(Strings.HostsProblemsShortFormat, h.RawGithubCount, h.YtimgPinCount);
                string text;
                if (!h.HasBlock)
                {
                    text = problems;
                }
                else
                {
                    int addressesWithProblems = h.Addresses == null ? 0 : h.Addresses.Count;
                    string block = h.BlockCount > 1
                        ? string.Format(Strings.CheckHostsFoundMultipleFormat, h.BlockCount, h.HostLineCount, addressesWithProblems)
                        : string.Format(Strings.CheckHostsFoundFormat, h.HostLineCount, addressesWithProblems);
                    text = string.Format(Strings.HostsBlockAndProblemsFormat, block, problems);
                }
                if (staleBlock) text = text + "; " + staleShort;
                CheckRow problemRow = MakeRow("hosts", Strings.CheckHosts, CheckMark.Warn, text, time);
                problemRow.Hint = staleBlock ? (Strings.HostsProblemsHint + " " + Strings.HostsStaleHint) : Strings.HostsProblemsHint;
                return problemRow;
            }
            if (!h.HasBlock)
                return MakeRow("hosts", Strings.CheckHosts, CheckMark.Ok, Strings.CheckHostsNotFound, time);
            if (staleBlock)
            {
                CheckRow staleRow = MakeRow("hosts", Strings.CheckHosts, CheckMark.Warn, staleShort, time);
                staleRow.Hint = Strings.HostsStaleHint;
                return staleRow;
            }
            int addresses = h.Addresses == null ? 0 : h.Addresses.Count;
            string status = h.BlockCount > 1
                ? string.Format(Strings.CheckHostsFoundMultipleFormat, h.BlockCount, h.HostLineCount, addresses)
                : string.Format(Strings.CheckHostsFoundFormat, h.HostLineCount, addresses);
            // 0.5.1: найденный блок пинов — не проблема, а инфо-состояние; в вердикте не учитывается.
            return MakeRow("hosts", Strings.CheckHosts, CheckMark.Info, status, time);
        }

        private static CheckRow BuildDiscordCheck(ProbeResults probe, bool hasResult, bool stale, DiscordProbeStatus discord, DateTime localNow)
        {
            if (!hasResult) return MakeRow("discord", Strings.CheckDiscord, CheckMark.None, Strings.CheckNotRun, Strings.CheckTimeNever);
            if (stale)
            {
                DiscordProbeStatus old = probe.Discord ?? new DiscordProbeStatus();
                return MakeRow("discord", Strings.CheckDiscord, CheckMark.None,
                    string.Format(Strings.CheckStaleFormat, DiscordShortState(old.State)),
                    string.Format(Strings.CheckTimeStaleFormat, probe.CheckedAtUtc.ToLocalTime()));
            }
            DiscordProbeStatus d = discord ?? new DiscordProbeStatus();
            string time = string.Format(Strings.CheckTimeCheckedFormat, probe.CheckedAtUtc.ToLocalTime());
            string state = d.State ?? "";
            string reason = ProbeText.DescribeReason(d.Reason);
            string secs = SecondsText(d.ElapsedMs);
            string http = d.HttpSummary;
            switch (state)
            {
                case ProbeConstants.StateOk:
                    return MakeRow("discord", Strings.CheckDiscord, CheckMark.Ok, string.Format(Strings.CheckDiscordOkFormat, http, secs), time);
                case ProbeConstants.StatePartial:
                    return MakeRow("discord", Strings.CheckDiscord, CheckMark.Warn, string.Format(Strings.CheckDiscordPartialFormat, http, secs), time);
                case ProbeConstants.StateFailed:
                    return MakeRow("discord", Strings.CheckDiscord, CheckMark.Fail, string.Format(Strings.CheckDiscordFailedFormat, reason, http, secs), time);
                default:
                    return MakeRow("discord", Strings.CheckDiscord, CheckMark.Fail, string.Format(Strings.CheckProbeErrorFormat, reason), time);
            }
        }

        private static CheckRow BuildYoutubeCheck(ProbeResults probe, bool hasResult, bool stale, YoutubeProbeStatus youtube, DateTime localNow)
        {
            if (!hasResult) return MakeRow("youtube", Strings.CheckYoutube, CheckMark.None, Strings.CheckNotRun, Strings.CheckTimeNever);
            if (probe.YoutubeSkipped) return MakeRow("youtube", Strings.CheckYoutube, CheckMark.None, Strings.CheckNotRun, Strings.CheckTimeNever);
            if (stale)
            {
                YoutubeProbeStatus old = probe.Youtube ?? new YoutubeProbeStatus();
                return MakeRow("youtube", Strings.CheckYoutube, CheckMark.None,
                    string.Format(Strings.CheckStaleFormat, YoutubeShortState(old.State)),
                    string.Format(Strings.CheckTimeStaleFormat, probe.CheckedAtUtc.ToLocalTime()));
            }
            YoutubeProbeStatus y = youtube ?? new YoutubeProbeStatus();
            string time = string.Format(Strings.CheckTimeCheckedFormat, probe.CheckedAtUtc.ToLocalTime());
            string state = y.State ?? "";
            string reason = ProbeText.DescribeReason(y.Reason);
            string secs = SecondsText(y.ElapsedMs);
            string code = string.IsNullOrEmpty(y.HttpCode) ? Strings.MarkNone : y.HttpCode;
            bool hasSubs = y.SubProbes != null && y.SubProbes.Count > 0;
            string detail = hasSubs ? y.DetailText : "";
            string why = hasSubs ? detail : reason;
            switch (state)
            {
                case ProbeConstants.StateOk:
                    if (hasSubs)
                        return MakeRow("youtube", Strings.CheckYoutube, CheckMark.Ok,
                            string.Format(y.ViaDoh ? Strings.CheckYoutubeDetailOkDohFormat : Strings.CheckYoutubeDetailOkFormat, detail, secs), time);
                    return MakeRow("youtube", Strings.CheckYoutube, CheckMark.Ok, string.Format(y.ViaDoh ? Strings.CheckYoutubeOkDohFormat : Strings.CheckYoutubeOkFormat, code, secs), time);
                case ProbeConstants.StatePartial:
                    return MakeRow("youtube", Strings.CheckYoutube, CheckMark.Warn,
                        string.Format(y.ViaDoh ? Strings.CheckYoutubePartialDohFormat : Strings.CheckYoutubePartialFormat, why, secs), time);
                case ProbeConstants.StateLimited:
                    if (hasSubs)
                        return MakeRow("youtube", Strings.CheckYoutube, CheckMark.Warn,
                            string.Format(y.ViaDoh ? Strings.CheckYoutubeDetailLimitedDohFormat : Strings.CheckYoutubeDetailLimitedFormat, detail, secs), time);
                    return MakeRow("youtube", Strings.CheckYoutube, CheckMark.Warn, string.Format(y.ViaDoh ? Strings.CheckYoutubeLimitedDohFormat : Strings.CheckYoutubeLimitedFormat, code, secs), time);
                case ProbeConstants.StateFailed:
                    return MakeRow("youtube", Strings.CheckYoutube, CheckMark.Fail, string.Format(Strings.CheckYoutubeFailedFormat, why, secs), time);
                default:
                    return MakeRow("youtube", Strings.CheckYoutube, CheckMark.Fail, string.Format(Strings.CheckProbeErrorFormat, why), time);
            }
        }

        private static CheckRow BuildDiscordVoiceCheck(ProbeResults probe, bool hasResult, bool stale)
        {
            string hint = Strings.CheckDiscordVoiceHint;
            if (!hasResult)
            {
                CheckRow row = MakeRow("discordVoice", Strings.CheckDiscordVoice, CheckMark.None, Strings.CheckNotRun, Strings.CheckTimeNever);
                row.Hint = hint;
                return row;
            }
            if (stale)
            {
                DiscordVoiceStatus old = probe.Voice ?? new DiscordVoiceStatus();
                CheckRow row = MakeRow("discordVoice", Strings.CheckDiscordVoice, CheckMark.None,
                    string.Format(Strings.CheckStaleFormat, VoiceShortState(old.State)),
                    string.Format(Strings.CheckTimeStaleFormat, probe.CheckedAtUtc.ToLocalTime()));
                row.Hint = hint;
                return row;
            }
            DiscordVoiceStatus voice = probe.Voice ?? new DiscordVoiceStatus();
            string time = string.Format(Strings.CheckTimeCheckedFormat, probe.CheckedAtUtc.ToLocalTime());
            string state = voice.State ?? "";
            string secs = SecondsText(voice.ElapsedMs);
            CheckRow result;
            switch (state)
            {
                case ProbeConstants.StateOk:
                    result = MakeRow("discordVoice", Strings.CheckDiscordVoice, CheckMark.Ok,
                        string.Format(Strings.CheckDiscordVoiceOkFormat, voice.DnsSummary, voice.TcpSummary, secs), time);
                    break;
                case ProbeConstants.StatePartial:
                    result = MakeRow("discordVoice", Strings.CheckDiscordVoice, CheckMark.Warn,
                        string.Format(Strings.CheckDiscordVoicePartialFormat, voice.TcpSummary, voice.FailedPortsText, secs), time);
                    break;
                case ProbeConstants.StateFailed:
                    if (!voice.DnsResolved)
                        result = MakeRow("discordVoice", Strings.CheckDiscordVoice, CheckMark.Fail,
                            string.Format(Strings.CheckDiscordVoiceFailedDnsFormat, voice.Host, ProbeText.DescribeReason(string.IsNullOrEmpty(voice.Reason) ? voice.DnsError : voice.Reason), secs), time);
                    else
                        result = MakeRow("discordVoice", Strings.CheckDiscordVoice, CheckMark.Fail,
                            string.Format(Strings.CheckDiscordVoiceFailedTcpFormat, voice.TcpSummary, voice.FailedPortsText, secs), time);
                    break;
                default:
                    result = MakeRow("discordVoice", Strings.CheckDiscordVoice, CheckMark.Fail,
                        string.Format(Strings.CheckDiscordVoiceErrorFormat, ProbeText.DescribeReason(voice.Reason)), time);
                    break;
            }
            result.Hint = hint;
            return result;
        }

        public static string DiscordShortState(string state)
        {
            switch (state)
            {
                case ProbeConstants.StateOk: return Strings.CheckProbeShortOk;
                case ProbeConstants.StatePartial: return Strings.CheckProbeShortPartial;
                case ProbeConstants.StateFailed: return Strings.CheckProbeShortFailed;
                default: return Strings.CheckProbeShortError;
            }
        }

        public static string VoiceShortState(string state)
        {
            switch (state)
            {
                case ProbeConstants.StateOk: return Strings.CheckProbeShortOk;
                case ProbeConstants.StatePartial: return Strings.CheckProbeShortPartial;
                case ProbeConstants.StateFailed: return Strings.CheckProbeShortFailed;
                default: return Strings.CheckProbeShortError;
            }
        }

        public static string YoutubeShortState(string state)
        {
            switch (state)
            {
                case ProbeConstants.StateOk: return Strings.CheckProbeShortOk;
                case ProbeConstants.StatePartial: return Strings.CheckProbeShortPartial;
                case ProbeConstants.StateLimited: return Strings.CheckProbeShortLimited;
                case ProbeConstants.StateFailed: return Strings.CheckProbeShortFailed;
                default: return Strings.CheckProbeShortError;
            }
        }
    }
}
