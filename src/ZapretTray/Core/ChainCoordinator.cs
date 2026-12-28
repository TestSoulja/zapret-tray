using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ZapretTray.Core
{
    public sealed class ChainRunOptions
    {
        public string ZapretDir { get; set; }
        public string SelectedConfig { get; set; }
        public bool ResumeFromChain { get; set; }
        public DateTime StartedAtUtc { get; set; }
        // 0.5.0: шаг 3 выполняет StartupAutoFlow (закреплённый → сохранённый → автоподбор).
        public bool UseStartupAutoFlow { get; set; }
        public bool IncludeYoutube { get; set; }
        public string PinnedConfig { get; set; }

        public ChainRunOptions()
        {
            IncludeYoutube = true;
            ZapretDir = "";
            SelectedConfig = "";
            PinnedConfig = "";
        }
    }

    public sealed class ChainCallbacks
    {
        public Func<FlowsealUpdatePlan, bool> ConfirmFlowseal { get; set; }
        public Func<TrayUpdatePlan, bool> ConfirmTray { get; set; }
        public Func<string, bool> ConfirmLaunchDiscord { get; set; }
        // 0.5.0: подтверждение перезапуска открытого Discord в StartupAutoFlow (шаг 3).
        public Func<string, bool> ConfirmStartupDiscord { get; set; }
        public Func<bool> IsDiscordRunning { get; set; }
        public Action<int> StepStarted { get; set; }
        public Action<string> EngineLine { get; set; }
        public Func<BypassSnapshot, string> GetKnownManualConfig { get; set; }
        // 0.6.3: подробное сопоставление живого bypass (active.json → last-config → выбранный ALT).
        public Func<BypassSnapshot, KnownLiveConfig> ResolveKnownLiveConfig { get; set; }
        public Func<string> ResolveSelectedConfig { get; set; }
    }

    public sealed class ChainAutoSelectInfo
    {
        public bool Ran { get; set; }
        public bool LeftLive { get; set; }
        public bool Blocked { get; set; }
        public bool SkippedKnown { get; set; }
        public bool NotNeeded { get; set; }
        public string Winner { get; set; }
        public string Reason { get; set; }
        public List<int> BeforePids { get; set; }
        public EngineRunResult Result { get; set; }
        // Шаг 4: комбинированный критерий Discord+YouTube.
        public int TotalConfigs { get; set; }
        public int CheckedCount { get; set; }
        public List<string> CheckedConfigs { get; set; }
        public bool YoutubeOk { get; set; }
        public bool Cancelled { get; set; }
        // 0.5.0: StartupAutoFlow уже выполнил финальную проверку — шаг 4 не проверяет повторно.
        public bool SkipFinalProbe { get; set; }

        public ChainAutoSelectInfo()
        {
            Winner = "";
            Reason = "";
            BeforePids = new List<int>();
            CheckedConfigs = new List<string>();
        }
    }

    public sealed class ChainLaunchInfo
    {
        public bool Ran { get; set; }
        public bool Launched { get; set; }
        public bool Declined { get; set; }
        public string Config { get; set; }
        public string Reason { get; set; }
        public List<int> BeforePids { get; set; }
        public EngineRunResult Result { get; set; }

        public ChainLaunchInfo()
        {
            Config = "";
            Reason = "";
            BeforePids = new List<int>();
        }
    }

    public enum ChainResultKind
    {
        Done,
        DoneWithWarnings,
        Cancelled,
        Failed,
        HandedOff
    }

    public sealed class ChainResult
    {
        public ChainResultKind Kind { get; set; }
        public string Summary { get; set; }
        public string Message { get; set; }
        public string Error { get; set; }
        public bool Cancelled { get { return Kind == ChainResultKind.Cancelled; } }
        public bool HandedOff { get { return Kind == ChainResultKind.HandedOff; } }

        public string FlowsealPart { get; set; }
        public string TrayPart { get; set; }
        public string AltPart { get; set; }
        public string DiscordPart { get; set; }
        public string YoutubePart { get; set; }
        public string SelectedConfig { get; set; }

        public bool FlowsealUpdated { get; set; }
        public FlowsealInstallResult FlowsealInstall { get; set; }
        public bool TrayUpdateAttempted { get; set; }
        public TrayInstallResult TrayInstall { get; set; }
        public ProbeResults Probe { get; set; }
        public ChainAutoSelectInfo AutoSelect { get; set; }
        public ChainLaunchInfo Launch { get; set; }
        // 0.5.0: итог StartupAutoFlow в шаге 3 (для CompleteChain и статуса).
        public StartupFlowOutcome StartupOutcome { get; set; }
        public string StartupConfig { get; set; }
        public string StartupSource { get; set; }
        public bool StartupLaunched { get; set; }
        public bool StartupLeftLive { get; set; }
        public bool StartupPinned { get; set; }
        public string StartupReason { get; set; }
        public string StartupNotice { get; set; }
        public EngineRunResult StartupEngineResult { get; set; }
        public List<string> Warnings { get; set; }
        public List<string> Errors { get; set; }
        public DateTime StartedAtUtc { get; set; }

        public ChainResult()
        {
            StartupOutcome = StartupFlowOutcome.None;
            StartupConfig = "";
            StartupSource = "";
            StartupReason = "";
            StartupNotice = "";
            Summary = "";
            Message = "";
            Error = "";
            FlowsealPart = "";
            TrayPart = "";
            AltPart = "";
            DiscordPart = Strings.ChainDiscordUnknown;
            YoutubePart = Strings.ChainYoutubeUnknown;
            SelectedConfig = "";
            Warnings = new List<string>();
            Errors = new List<string>();
        }
    }

    public sealed class ChainProgressInfo
    {
        public int Step { get; set; }
        public int Total { get; set; }
        public string Title { get; set; }
    }

    /// <summary>
    /// Цепочка MVP: обновления (с раздельными подтверждениями) → проверки Discord/YouTube →
    /// автоподбор → запуск нужного конфига → сводный итог. chain.json — только для продолжения
    /// после self-update (nextStep=checks, selfUpdateDone=true).
    /// </summary>
    public sealed class ChainCoordinator
    {
        public const int TotalSteps = 4;

        private readonly ChainStateStore _store;
        private readonly IFlowsealUpdateService _flowseal;
        private readonly ISelfUpdateService _tray;
        private readonly IProbeService _probe;
        private readonly IEngineHost _engine;
        private readonly BypassMonitor _monitor;
        private readonly string _localAppData;
        private readonly string _logDirectory;
        private readonly Func<DateTime> _utcNow;

        public ChainCoordinator(ChainStateStore store, IFlowsealUpdateService flowseal, ISelfUpdateService tray,
            IProbeService probe, IEngineHost engine, BypassMonitor monitor, string localAppData,
            string logDirectory, Func<DateTime> utcNow = null)
        {
            if (store == null) throw new ArgumentNullException("store");
            if (flowseal == null) throw new ArgumentNullException("flowseal");
            if (tray == null) throw new ArgumentNullException("tray");
            if (probe == null) throw new ArgumentNullException("probe");
            if (engine == null) throw new ArgumentNullException("engine");
            if (monitor == null) throw new ArgumentNullException("monitor");
            if (string.IsNullOrEmpty(localAppData)) throw new ArgumentException("localAppData");
            _store = store;
            _flowseal = flowseal;
            _tray = tray;
            _probe = probe;
            _engine = engine;
            _monitor = monitor;
            _localAppData = localAppData;
            _logDirectory = logDirectory ?? "";
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
        }

        private static void Log(string logDir, string message)
        {
            if (string.IsNullOrEmpty(logDir)) return;
            LogFiles.AppendAppLog(logDir, message);
        }

        private static bool Cancelled(Func<bool> isCancelled)
        {
            try { return isCancelled != null && isCancelled(); }
            catch (Exception) { return false; }
        }

        public static string DiscordSummary(ProbeResults probe)
        {
            if (probe == null || probe.Discord == null) return Strings.ChainDiscordUnknown;
            string state = probe.Discord.State ?? "";
            if (string.Equals(state, ProbeConstants.StateOk, StringComparison.Ordinal)) return Strings.ChainDiscordOk;
            if (string.IsNullOrEmpty(state)) return Strings.ChainDiscordUnknown;
            return string.Format(Strings.ChainDiscordNotOkFormat, StatusEvaluator.DiscordShortState(state));
        }

        public static string YoutubeSummary(ProbeResults probe)
        {
            if (probe != null && probe.YoutubeSkipped) return Strings.YoutubeIgnored;
            if (probe == null || probe.Youtube == null) return Strings.ChainYoutubeUnknown;
            string state = probe.Youtube.State ?? "";
            if (string.Equals(state, ProbeConstants.StateOk, StringComparison.Ordinal))
                return probe.Youtube.ViaDoh ? Strings.ChainYoutubeOkDoh : Strings.ChainYoutubeOk;
            if (string.IsNullOrEmpty(state)) return Strings.ChainYoutubeUnknown;
            string detail = !string.IsNullOrEmpty(probe.Youtube.Reason)
                ? ProbeText.DescribeReason(probe.Youtube.Reason) : StatusEvaluator.YoutubeShortState(state);
            if (string.Equals(state, ProbeConstants.StateLimited, StringComparison.Ordinal))
                return string.Format(Strings.ChainYoutubeLimitedFormat, detail);
            return string.Format(Strings.ChainYoutubeNotOkFormat, detail);
        }

        private static string DiscordReason(ProbeResults probe)
        {
            if (probe == null || probe.Discord == null) return "не проверено";
            string state = probe.Discord.State ?? "";
            if (!string.IsNullOrEmpty(probe.Discord.Reason) && !string.Equals(probe.Discord.Reason, ProbeConstants.ReasonOk, StringComparison.Ordinal))
                return StatusEvaluator.DiscordShortState(state) + ": " + ProbeText.DescribeReason(probe.Discord.Reason);
            return StatusEvaluator.DiscordShortState(state);
        }

        /// <summary>
        /// Шаг 3 в режиме 0.5.0: StartupAutoFlow (закреплённый → сохранённый → автоподбор)
        /// с маппингом в ChainAutoSelectInfo/ChainResult. Возвращает true при отмене цепочки.
        /// </summary>
        private bool RunStartupStep(ChainRunOptions options, ChainCallbacks callbacks, Func<bool> isCancelled,
            ChainResult result, string dir, ChainAutoSelectInfo auto, ref string altPart, ref string cancelledText)
        {
            string selected = options.SelectedConfig ?? "";
            if (callbacks.ResolveSelectedConfig != null)
            {
                try
                {
                    string resolved = callbacks.ResolveSelectedConfig() ?? "";
                    if (resolved.Length > 0) selected = resolved;
                }
                catch (Exception) { }
            }
            bool discordRunning = false;
            if (callbacks.IsDiscordRunning != null)
            {
                try { discordRunning = callbacks.IsDiscordRunning(); }
                catch (Exception) { discordRunning = false; }
            }
            StartupFlowRequest request = new StartupFlowRequest();
            request.PinnedConfig = options.PinnedConfig ?? "";
            request.SelectedConfig = selected;
            request.DiscordRunning = discordRunning;
            StartupFlowResult sr;
            try
            {
                StartupAutoFlow flow = new StartupAutoFlow(_engine, _probe,
                    delegate { return _monitor.GetBypassSnapshot(true); },
                    delegate { return _monitor.GetNetworkStatus(true); },
                    _localAppData, _logDirectory, dir, callbacks.EngineLine, null, isCancelled, _utcNow, options.IncludeYoutube);
                sr = flow.Run(request, callbacks.ConfirmStartupDiscord, callbacks.GetKnownManualConfig, callbacks.ResolveKnownLiveConfig);
            }
            catch (Exception ex)
            {
                sr = new StartupFlowResult();
                sr.Outcome = StartupFlowOutcome.AutoSelectFailed;
                sr.Reason = string.Format(Strings.StartupAutoSelectFailedFormat, ex.Message ?? "");
            }
            if (sr == null)
            {
                sr = new StartupFlowResult();
                sr.Outcome = StartupFlowOutcome.AutoSelectFailed;
                sr.Reason = string.Format(Strings.StartupAutoSelectFailedFormat, "нет результата");
            }

            result.StartupOutcome = sr.Outcome;
            result.StartupConfig = sr.Config ?? "";
            result.StartupSource = sr.Source ?? "";
            result.StartupLaunched = sr.Launched;
            result.StartupLeftLive = sr.LeftLive;
            result.StartupPinned = sr.Pinned;
            result.StartupReason = sr.Reason ?? "";
            result.StartupNotice = "";
            result.StartupEngineResult = sr.EngineResult;
            if (sr.Probe != null) result.Probe = sr.Probe;
            auto.Result = sr.EngineResult;
            auto.TotalConfigs = sr.TotalConfigs;
            auto.CheckedCount = sr.CheckedCount;
            auto.CheckedConfigs = new List<string>(sr.CheckedConfigs ?? new List<string>());

            switch (sr.Outcome)
            {
                case StartupFlowOutcome.Blocked:
                    auto.Blocked = true;
                    auto.Reason = sr.BlockedReason ?? "";
                    altPart = auto.Reason;
                    result.Warnings.Add(auto.Reason);
                    Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepAutoSelect, auto.Reason));
                    break;
                case StartupFlowOutcome.Declined:
                    auto.Ran = true;
                    auto.LeftLive = false;
                    auto.Reason = sr.Reason ?? "";
                    result.StartupNotice = sr.Reason ?? "";
                    altPart = sr.Reason ?? "";
                    if (!string.IsNullOrEmpty(altPart)) result.Warnings.Add(altPart);
                    Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepAutoSelect, altPart));
                    break;
                case StartupFlowOutcome.PinnedFailed:
                    auto.Ran = true;
                    auto.LeftLive = sr.LeftLive;
                    auto.Winner = sr.Config ?? "";
                    auto.YoutubeOk = sr.YoutubeOk;
                    auto.Reason = sr.Reason ?? "";
                    auto.SkipFinalProbe = sr.LeftLive && sr.Probe != null;
                    result.StartupNotice = sr.Reason ?? "";
                    altPart = sr.Reason ?? "";
                    if (!string.IsNullOrEmpty(altPart) && !result.Warnings.Contains(altPart)) result.Warnings.Add(altPart);
                    if (sr.LeftLive && !string.IsNullOrEmpty(sr.Config)) result.SelectedConfig = sr.Config;
                    Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepAutoSelect, altPart));
                    break;
                case StartupFlowOutcome.PinnedOk:
                case StartupFlowOutcome.SavedOk:
                    auto.Ran = true;
                    auto.LeftLive = sr.LeftLive;
                    auto.Winner = sr.Config ?? "";
                    auto.YoutubeOk = sr.YoutubeOk;
                    auto.SkipFinalProbe = sr.Probe != null;
                    if (!string.IsNullOrEmpty(sr.Config)) result.SelectedConfig = sr.Config;
                    altPart = sr.Launched
                        ? string.Format(Strings.ChainAltFormat, sr.Config)
                        : string.Format(sr.Pinned ? Strings.ChainPinnedAlreadyRunningFormat : Strings.ChainSavedAlreadyRunningFormat, sr.Config);
                    Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepAutoSelect, altPart));
                    break;
                case StartupFlowOutcome.AutoSelected:
                    auto.Ran = true;
                    auto.LeftLive = true;
                    auto.Winner = sr.Winner ?? sr.Config ?? "";
                    auto.YoutubeOk = sr.YoutubeOk;
                    if (!string.IsNullOrEmpty(auto.Winner)) result.SelectedConfig = auto.Winner;
                    result.Probe = sr.Probe ?? result.Probe;
                    altPart = string.Format(options.IncludeYoutube ? Strings.ChainAutoSelectYoutubeOkFormat : Strings.DiscordSelection,
                        auto.Winner, sr.CheckedCount, sr.TotalConfigs);
                    Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepAutoSelect,
                        options.IncludeYoutube ? "победитель " + auto.Winner + " (Discord + YouTube OK, проверено " + sr.CheckedCount + " из " + sr.TotalConfigs + ")"
                            : "победитель " + altPart));
                    break;
                case StartupFlowOutcome.AutoSelectDiscordOnly:
                    auto.Ran = true;
                    auto.LeftLive = true;
                    auto.Winner = sr.FirstDiscordOk ?? "";
                    auto.YoutubeOk = false;
                    if (!string.IsNullOrEmpty(auto.Winner)) result.SelectedConfig = auto.Winner;
                    result.Probe = sr.Probe ?? result.Probe;
                    string note = string.Format(Strings.AutoSelectFallbackNoteFormat, sr.TotalConfigs, sr.CheckedNames);
                    altPart = string.Format(Strings.ChainAutoSelectYoutubeFailedFormat, auto.Winner, sr.TotalConfigs);
                    if (!result.Warnings.Contains(note)) result.Warnings.Add(note);
                    if (!sr.RestoreVerifiedDiscord && !string.IsNullOrEmpty(auto.Winner))
                        result.Warnings.Add(string.Format(Strings.AutoSelectRestoreFailedNoteFormat, auto.Winner));
                    Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepAutoSelect, altPart + "; " + note));
                    break;
                case StartupFlowOutcome.AutoSelectCancelled:
                    auto.Ran = true;
                    auto.Cancelled = true;
                    auto.LeftLive = sr.LeftLive;
                    auto.Winner = !string.IsNullOrEmpty(sr.Winner) ? sr.Winner : (sr.FirstDiscordOk ?? "");
                    auto.YoutubeOk = false;
                    if (auto.LeftLive && !string.IsNullOrEmpty(auto.Winner)) result.SelectedConfig = auto.Winner;
                    result.Probe = sr.Probe ?? result.Probe;
                    result.StartupNotice = sr.Reason ?? "";
                    cancelledText = string.Format(Strings.ChainAutoSelectCancelledFormat, sr.CheckedCount, sr.TotalConfigs);
                    if (!sr.RestoreVerifiedDiscord && !string.IsNullOrEmpty(auto.Winner))
                        result.Warnings.Add(string.Format(Strings.AutoSelectRestoreFailedNoteFormat, auto.Winner));
                    Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepAutoSelect, cancelledText));
                    return true;
                case StartupFlowOutcome.AutoSelectFailed:
                    auto.Ran = true;
                    result.Probe = sr.Probe ?? result.Probe;
                    if (sr.Launched && !string.IsNullOrEmpty(sr.Config))
                    {
                        auto.LeftLive = sr.LeftLive;
                        auto.Winner = sr.Config;
                        auto.YoutubeOk = false;
                        result.SelectedConfig = sr.Config;
                        altPart = string.Format(Strings.ChainAltFormat, sr.Config);
                        Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepAutoSelect,
                            "победитель " + sr.Config + " (Discord не OK — перебор YouTube не запускался)"));
                    }
                    else
                    {
                        auto.LeftLive = false;
                        string reason = sr.Reason ?? "";
                        if (reason.Length == 0) reason = Strings.StartupNotConfirmedNotice;
                        auto.Reason = reason;
                        result.StartupNotice = reason;
                        altPart = reason;
                        if (!result.Warnings.Contains(reason)) result.Warnings.Add(reason);
                        Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepAutoSelect, reason));
                    }
                    break;
                default:
                    auto.Ran = true;
                    auto.LeftLive = false;
                    altPart = sr.Reason ?? "";
                    if (altPart.Length > 0 && !result.Warnings.Contains(altPart)) result.Warnings.Add(altPart);
                    Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepAutoSelect, altPart));
                    break;
            }
            if (string.IsNullOrEmpty(altPart)) altPart = Strings.ChainAltNotNeeded;
            return false;
        }

        public ChainResult Run(ChainRunOptions options, ChainCallbacks callbacks, Func<bool> isCancelled)
        {
            if (options == null) options = new ChainRunOptions();
            if (callbacks == null) callbacks = new ChainCallbacks();
            ChainResult result = new ChainResult();
            bool checkYoutube = options.IncludeYoutube || !string.IsNullOrEmpty(options.PinnedConfig);
            result.AutoSelect = new ChainAutoSelectInfo();
            result.Launch = new ChainLaunchInfo();
            result.SelectedConfig = options.SelectedConfig ?? "";
            result.StartedAtUtc = options.StartedAtUtc == default(DateTime) ? _utcNow() : options.StartedAtUtc;
            DateTime startedAt = result.StartedAtUtc;
            string dir = options.ZapretDir ?? "";
            bool resume = options.ResumeFromChain;
            string flowsealPart = "";
            string trayPart = "";
            string altPart = "";

            if (resume)
            {
                bool corrupt;
                ChainState state = _store.Load(out corrupt);
                if (corrupt)
                {
                    _store.Delete();
                    Log(_logDirectory, Strings.ChainLogCorrupt);
                }
                else if (state != null)
                {
                    if (state.StartedAtUtc != default(DateTime)) startedAt = state.StartedAtUtc;
                    Log(_logDirectory, Strings.ChainLogResume);
                }
                result.StartedAtUtc = startedAt;
                flowsealPart = Strings.ChainFlowsealResumed;
                trayPart = string.Format(Strings.ChainTrayResumedFormat, AppInfo.Version);
            }
            else
            {
                if (_store.Exists())
                {
                    _store.Delete();
                    Log(_logDirectory, Strings.ChainLogDeleted);
                }
                result.StartedAtUtc = startedAt;
            }

            try
            {
                if (Cancelled(isCancelled))
                    return FinishCancelled(result, flowsealPart, trayPart, altPart, "отменено до начала");

                // ======================= Шаг 1: обновления =======================
                if (!resume)
                {
                    Step(callbacks, 1, Strings.ChainStepUpdates);
                    if (Cancelled(isCancelled))
                        return FinishCancelled(result, flowsealPart, trayPart, altPart, "отменено перед обновлениями");

                    // --- Flowseal ---
                    FlowsealUpdatePlan fsPlan;
                    string fsError = "";
                    try { fsPlan = _flowseal.Check(dir, isCancelled); }
                    catch (Exception ex) { fsPlan = FlowsealUpdatePlan.FromError(ex.Message); fsError = ex.Message ?? ""; }
                    if (fsPlan == null) { fsPlan = FlowsealUpdatePlan.FromError("нет результата"); fsError = "нет результата"; }

                    if (Cancelled(isCancelled) || fsPlan.Cancelled)
                        return FinishCancelled(result, flowsealPart, trayPart, altPart, "отменено во время проверки Flowseal");

                    switch (fsPlan.Kind)
                    {
                        case FlowsealPlanKind.UpToDate:
                        case FlowsealPlanKind.NoReleases:
                            flowsealPart = Strings.ChainFlowsealNoChange;
                            break;
                        case FlowsealPlanKind.InstalledUnknown:
                            flowsealPart = Strings.ChainFlowsealInstalledUnknown;
                            break;
                        case FlowsealPlanKind.Error:
                            flowsealPart = string.Format(Strings.ChainFlowsealErrorFormat, fsPlan.Error);
                            result.Warnings.Add(flowsealPart);
                            break;
                        case FlowsealPlanKind.UpdateAvailable:
                            bool confirmed = false;
                            try { confirmed = callbacks.ConfirmFlowseal != null && callbacks.ConfirmFlowseal(fsPlan); }
                            catch (Exception) { confirmed = false; }
                            if (!confirmed)
                            {
                                flowsealPart = Strings.ChainFlowsealDeclined;
                                Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepUpdates, "Flowseal: обновление отклонено пользователем"));
                                break;
                            }
                            FlowsealInstallResult fsInstall;
                            try { fsInstall = _flowseal.Install(dir, fsPlan, false, options.SelectedConfig, isCancelled); }
                            catch (Exception ex) { fsInstall = FlowsealInstallResult.FromError(ex.Message); }
                            if (fsInstall == null) fsInstall = FlowsealInstallResult.FromError("нет результата");
                            result.FlowsealInstall = fsInstall;
                            if (fsInstall.Kind == FlowsealInstallKind.Cancelled)
                                return FinishCancelled(result, flowsealPart, trayPart, altPart, "отменено во время обновления Flowseal");
                            if (fsInstall.Kind == FlowsealInstallKind.Installed || fsInstall.Kind == FlowsealInstallKind.InstalledWithWarning)
                            {
                                flowsealPart = string.Format(Strings.ChainFlowsealUpdatedFormat, fsPlan.InstalledVersion, fsPlan.LatestVersion);
                                result.FlowsealUpdated = true;
                                if (!string.IsNullOrEmpty(fsInstall.Warning))
                                {
                                    result.Warnings.Add(fsInstall.Warning);
                                    Log(_logDirectory, fsInstall.Warning);
                                }
                                Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepUpdates, "Flowseal " + flowsealPart));
                            }
                            else if (fsInstall.Kind == FlowsealInstallKind.RolledBack)
                            {
                                flowsealPart = string.Format(Strings.ChainFlowsealErrorFormat, fsInstall.Error);
                                result.Warnings.Add(flowsealPart);
                                Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepUpdates, "Flowseal откатан: " + fsInstall.Error));
                            }
                            else if (fsInstall.Kind == FlowsealInstallKind.RollbackFailed)
                            {
                                flowsealPart = string.Format(Strings.ChainFlowsealErrorFormat, fsInstall.Error);
                                result.Errors.Add(fsInstall.Message ?? fsInstall.Error);
                                result.Probe = null;
                                result.FlowsealPart = flowsealPart;
                                result.TrayPart = trayPart;
                                result.AltPart = Strings.ChainAltNotNeeded;
                                result.Summary = BuildSummary(flowsealPart, trayPart, Strings.ChainAltNotNeeded, result.Probe);
                                result.Error = fsInstall.Message ?? fsInstall.Error;
                                result.Kind = ChainResultKind.Failed;
                                result.Message = result.Error;
                                DeleteChainState();
                                Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepUpdates, "Flowseal: откат не удался"));
                                Log(_logDirectory, string.Format(Strings.ChainLogSummaryFormat, result.Summary));
                                return result;
                            }
                            else
                            {
                                flowsealPart = string.Format(Strings.ChainFlowsealErrorFormat,
                                    string.IsNullOrEmpty(fsInstall.Error) ? fsInstall.Kind.ToString() : fsInstall.Error);
                                result.Warnings.Add(flowsealPart);
                                Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepUpdates, "Flowseal: " + flowsealPart));
                            }
                            break;
                    }
                    if (Cancelled(isCancelled))
                        return FinishCancelled(result, flowsealPart, trayPart, altPart, "отменено после Flowseal");

                    // --- Zapret Tray self-update ---
                    TrayUpdatePlan trPlan;
                    try { trPlan = _tray.Check(isCancelled); }
                    catch (Exception ex)
                    {
                        trPlan = new TrayUpdatePlan();
                        trPlan.Kind = TrayPlanKind.Error;
                        trPlan.Error = ex.Message ?? "";
                        trPlan.Message = string.Format(Strings.UpdateCheckErrorFormat, Strings.UpdatesTrayName, trPlan.Error);
                    }
                    if (trPlan == null)
                    {
                        trPlan = new TrayUpdatePlan();
                        trPlan.Kind = TrayPlanKind.Error;
                        trPlan.Error = "нет результата";
                        trPlan.Message = string.Format(Strings.UpdateCheckErrorFormat, Strings.UpdatesTrayName, trPlan.Error);
                    }
                    if (Cancelled(isCancelled) || trPlan.Cancelled)
                        return FinishCancelled(result, flowsealPart, trayPart, altPart, "отменено во время проверки Zapret Tray");

                    switch (trPlan.Kind)
                    {
                        case TrayPlanKind.UpToDate:
                        case TrayPlanKind.NoReleases:
                            trayPart = Strings.ChainTrayNoChange;
                            break;
                        case TrayPlanKind.Error:
                            trayPart = string.Format(Strings.ChainTrayErrorFormat, trPlan.Error);
                            if (!string.Equals(trPlan.Error, Strings.UpdateNoChecksums, StringComparison.Ordinal))
                                result.Warnings.Add(trayPart);
                            else
                                Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepUpdates, "Zapret Tray: " + Strings.UpdateNoChecksums));
                            break;
                        case TrayPlanKind.UpdateAvailable:
                            bool confirmedTray = false;
                            try { confirmedTray = callbacks.ConfirmTray != null && callbacks.ConfirmTray(trPlan); }
                            catch (Exception) { confirmedTray = false; }
                            if (!confirmedTray)
                            {
                                trayPart = Strings.ChainTrayDeclined;
                                Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepUpdates, "Zapret Tray: обновление отклонено пользователем"));
                                break;
                            }
                            result.TrayUpdateAttempted = true;
                            ChainState chainState = new ChainState();
                            chainState.StartedAtUtc = startedAt;
                            TrayInstallResult trInstall;
                            Action beforeHandoff = delegate
                            {
                                _store.Save(chainState);
                                Log(_logDirectory, Strings.ChainLogSaved);
                            };
                            try { trInstall = _tray.Install(trPlan, true, isCancelled, beforeHandoff); }
                            catch (Exception ex) { trInstall = new TrayInstallResult { Kind = TrayInstallKind.Error, Error = ex.Message }; }
                            if (trInstall == null) trInstall = new TrayInstallResult { Kind = TrayInstallKind.Error, Error = "нет результата" };
                            result.TrayInstall = trInstall;
                            if (trInstall.Kind == TrayInstallKind.HandedOff)
                            {
                                trayPart = string.Format(Strings.ChainTrayUpdatedFormat, trPlan.LatestVersion);
                                result.Kind = ChainResultKind.HandedOff;
                                result.FlowsealPart = flowsealPart;
                                result.TrayPart = trayPart;
                                result.AltPart = Strings.ChainAltNotNeeded;
                                result.Summary = BuildSummary(flowsealPart, trayPart, Strings.ChainAltNotNeeded, null);
                                result.Message = trInstall.Message;
                                Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepUpdates,
                                    "Zapret Tray: передача управления версии " + trPlan.LatestVersion));
                                return result;
                            }
                            if (trInstall.Kind == TrayInstallKind.Cancelled)
                            {
                                DeleteChainState();
                                if (Cancelled(isCancelled))
                                    return FinishCancelled(result, flowsealPart, trayPart, altPart, "отменено во время загрузки обновления Zapret Tray");
                                trayPart = Strings.ChainTrayCancelled;
                                Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepUpdates, "Zapret Tray: загрузка отменена"));
                                break;
                            }
                            if (trInstall.Kind == TrayInstallKind.RollbackFailed)
                            {
                                DeleteChainState();
                                trayPart = string.Format(Strings.ChainTrayErrorFormat, trInstall.Error);
                                result.Errors.Add(trInstall.Message ?? trInstall.Error);
                                result.Probe = null;
                                result.FlowsealPart = flowsealPart;
                                result.TrayPart = trayPart;
                                result.AltPart = Strings.ChainAltNotNeeded;
                                result.Summary = BuildSummary(flowsealPart, trayPart, Strings.ChainAltNotNeeded, result.Probe);
                                result.Error = trInstall.Message ?? trInstall.Error;
                                result.Kind = ChainResultKind.Failed;
                                result.Message = result.Error;
                                Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepUpdates, "Zapret Tray: откат не удался"));
                                Log(_logDirectory, string.Format(Strings.ChainLogSummaryFormat, result.Summary));
                                return result;
                            }
                            // Ошибка/откат self-update не валит цепочку: продолжаем на текущей версии.
                            DeleteChainState();
                            trayPart = string.Format(Strings.ChainTrayErrorFormat, trInstall.Error);
                            result.Warnings.Add(trayPart);
                            Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepUpdates, "Zapret Tray: " + trayPart));
                            break;
                    }
                }

                // ======================= Шаг 2: проверки Discord/YouTube =======================
                Step(callbacks, 2, Strings.ChainStepChecks);
                if (Cancelled(isCancelled))
                    return FinishCancelled(result, flowsealPart, trayPart, altPart, "отменено перед проверками");

                ProbeResults probe;
                try { probe = _probe.Run(checkYoutube); }
                catch (Exception ex) { probe = ProbeResults.InternalError(ex.Message); }
                if (probe == null) probe = ProbeResults.InternalError("нет результата");
                result.Probe = probe;
                string probeError = probe.OverallError ?? "";
                bool probeFailed = !string.IsNullOrEmpty(probeError);
                bool discordOk = !probeFailed && probe.Discord != null
                    && string.Equals(probe.Discord.State, ProbeConstants.StateOk, StringComparison.Ordinal);
                Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepChecks,
                    "Discord " + DiscordSummary(probe) + ", YouTube " + YoutubeSummary(probe)));
                if (probeFailed)
                    result.Warnings.Add(string.Format(Strings.ChainReasonProbeFailedFormat, probeError));

                if (Cancelled(isCancelled))
                    return FinishCancelled(result, flowsealPart, trayPart, altPart, "отменено после проверок");

                // ======================= Шаг 3: автоподбор =======================
                Step(callbacks, 3, Strings.ChainStepAutoSelect);
                if (Cancelled(isCancelled))
                    return FinishCancelled(result, flowsealPart, trayPart, altPart, "отменено перед автоподбором");

                ChainAutoSelectInfo auto = result.AutoSelect;

                if (options.UseStartupAutoFlow)
                {
                    string cancelledText = "";
                    if (RunStartupStep(options, callbacks, isCancelled, result, dir, auto, ref altPart, ref cancelledText))
                        return FinishCancelled(result, flowsealPart, trayPart, cancelledText, cancelledText);
                }
                else
                {
                BypassSnapshot snap = _monitor.GetBypassSnapshot(true);

                // 0.6.1: VPN/TUN с маршрутом по умолчанию не блокирует автоподбор/цепочку
                // (только предупреждение в статусе); блокируют служба zapret и конфликт процессов.
                if (snap.Kind == BypassKind.ServiceManaged || snap.AnyServiceOwned)
                {
                    auto.Blocked = true;
                    string service = string.IsNullOrEmpty(snap.RunningServiceName) ? "zapret" : snap.RunningServiceName;
                    auto.Reason = string.Format(Strings.ChainAutoSelectBlockedServiceFormat, service);
                    altPart = auto.Reason;
                    result.Warnings.Add(auto.Reason);
                    Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepAutoSelect, auto.Reason));
                }
                else if (snap.Kind == BypassKind.Conflict)
                {
                    auto.Blocked = true;
                    auto.Reason = Strings.ChainAutoSelectBlockedConflict;
                    altPart = auto.Reason;
                    result.Warnings.Add(auto.Reason);
                    Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepAutoSelect, auto.Reason));
                }
                else
                {
                    string knownConfig = "";
                    if (snap.Kind == BypassKind.RunningManual && callbacks.GetKnownManualConfig != null)
                    {
                        try { knownConfig = callbacks.GetKnownManualConfig(snap) ?? ""; }
                        catch (Exception) { knownConfig = ""; }
                    }
                    if (discordOk && snap.Kind == BypassKind.RunningManual && !string.IsNullOrEmpty(knownConfig))
                    {
                        auto.SkippedKnown = true;
                        result.SelectedConfig = knownConfig;
                        altPart = Strings.ChainAltNotNeeded;
                        Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepAutoSelect,
                            "Discord OK и ручной bypass с известным конфигом " + knownConfig + " — не меняем"));
                    }
                    else if (discordOk && snap.Kind == BypassKind.NotRunning && !probeFailed)
                    {
                        // Discord уже OK, bypass не запущен: автоподбор не нужен, шаг 4 запустит выбранный ALT.
                        auto.NotNeeded = true;
                        altPart = Strings.ChainAltNotNeeded;
                        Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepAutoSelect,
                            "Discord OK и bypass не запущен — автоподбор не требуется"));
                    }
                    else
                    {
                        auto.Ran = true;
                        auto.BeforePids = snap.Processes.Select(p => p.Pid).OrderBy(p => p).ToList();
                        AutoSelectFlow flow = new AutoSelectFlow(_engine, _probe,
                            delegate { return _monitor.GetBypassSnapshot(true); },
                            _localAppData, _logDirectory, dir,
                            callbacks.EngineLine,
                            null,
                            isCancelled,
                            _utcNow, options.IncludeYoutube);
                        AutoSelectFlowResult fr;
                        try { fr = flow.Run(auto.BeforePids); }
                        catch (Exception ex)
                        {
                            fr = new AutoSelectFlowResult();
                            fr.Outcome = AutoSelectFlowOutcome.EarlyEngineFailure;
                            EngineRunResult err = new EngineRunResult();
                            err.Started = false;
                            err.ExitCode = -1;
                            err.LaunchError = ex.Message ?? "";
                            err.LogPath = "";
                            fr.FirstResult = err;
                            fr.EngineResult = err;
                        }
                        auto.Result = fr.EngineResult ?? fr.FirstResult;
                        auto.TotalConfigs = fr.TotalConfigs;
                        auto.CheckedCount = fr.CheckedCount;
                        auto.CheckedConfigs = new List<string>(fr.CheckedConfigs);

                        if (fr.Outcome == AutoSelectFlowOutcome.EarlyEngineFailure)
                        {
                            string reason = fr.FirstResult != null && fr.FirstResult.LaunchError == Strings.AttemptTimeout
                                ? Strings.AttemptTimeout : EvaluateAutoSelect(dir, fr.FirstResult, auto);
                            if (string.IsNullOrEmpty(reason))
                            {
                                auto.LeftLive = true;
                                auto.YoutubeOk = false;
                                altPart = string.Format(Strings.ChainAltFormat, auto.Winner);
                                result.SelectedConfig = auto.Winner;
                                Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepAutoSelect,
                                    "победитель " + auto.Winner));
                            }
                            else
                            {
                                auto.LeftLive = false;
                                auto.Reason = string.Format(Strings.ChainAutoSelectFailedFormat, reason);
                                altPart = auto.Reason;
                                result.Warnings.Add(auto.Reason);
                                Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepAutoSelect, auto.Reason));
                            }
                        }
                        else if (fr.Outcome == AutoSelectFlowOutcome.Cancelled)
                        {
                            auto.Cancelled = true;
                            auto.LeftLive = fr.RestoreVerifiedDiscord;
                            auto.Winner = !string.IsNullOrEmpty(fr.Winner) ? fr.Winner : (fr.FirstDiscordOk ?? "");
                            auto.YoutubeOk = false;
                            if (auto.LeftLive && !string.IsNullOrEmpty(auto.Winner)) result.SelectedConfig = auto.Winner;
                            result.Probe = fr.Probe ?? result.Probe;
                            string cancelledText = string.Format(Strings.ChainAutoSelectCancelledFormat, fr.CheckedCount, fr.TotalConfigs);
                            if (!fr.RestoreVerifiedDiscord && !string.IsNullOrEmpty(auto.Winner))
                                result.Warnings.Add(string.Format(Strings.AutoSelectRestoreFailedNoteFormat, auto.Winner));
                            Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepAutoSelect, cancelledText));
                            return FinishCancelled(result, flowsealPart, trayPart, cancelledText, cancelledText);
                        }
                        else if (fr.Outcome == AutoSelectFlowOutcome.Success)
                        {
                            auto.LeftLive = true;
                            auto.Winner = fr.Winner;
                            auto.YoutubeOk = options.IncludeYoutube;
                            result.SelectedConfig = fr.Winner;
                            result.Probe = fr.Probe;
                            altPart = string.Format(options.IncludeYoutube ? Strings.ChainAutoSelectYoutubeOkFormat : Strings.DiscordSelection,
                                fr.Winner, fr.CheckedCount, fr.TotalConfigs);
                            Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepAutoSelect,
                                options.IncludeYoutube ? "победитель " + fr.Winner + " (Discord + YouTube OK, проверено " + fr.CheckedCount + " из " + fr.TotalConfigs + ")"
                                    : "победитель " + altPart));
                        }
                        else if (fr.Outcome == AutoSelectFlowOutcome.DiscordOnly)
                        {
                            auto.LeftLive = fr.RestoreVerifiedDiscord;
                            auto.Winner = fr.FirstDiscordOk;
                            auto.YoutubeOk = false;
                            if (auto.LeftLive) result.SelectedConfig = fr.FirstDiscordOk;
                            result.Probe = fr.Probe;
                            string note = string.Format(Strings.AutoSelectFallbackNoteFormat, fr.TotalConfigs, fr.CheckedNames);
                            altPart = string.Format(Strings.ChainAutoSelectYoutubeFailedFormat, fr.FirstDiscordOk, fr.TotalConfigs);
                            if (!result.Warnings.Contains(note)) result.Warnings.Add(note);
                            if (!fr.RestoreVerifiedDiscord)
                                result.Warnings.Add(string.Format(Strings.AutoSelectRestoreFailedNoteFormat, fr.FirstDiscordOk));
                            Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepAutoSelect,
                                altPart + "; " + note));
                        }
                        else
                        {
                            // CandidateDiscordNotOk: Discord не OK уже на первом кандидате — без перебора.
                            auto.LeftLive = true;
                            auto.Winner = fr.Winner;
                            auto.YoutubeOk = false;
                            result.SelectedConfig = fr.Winner;
                            result.Probe = fr.Probe;
                            altPart = string.Format(Strings.ChainAltFormat, fr.Winner);
                            Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepAutoSelect,
                                "победитель " + fr.Winner + " (Discord не OK — перебор YouTube не запускался)"));
                        }
                    }
                }
                }

                if (Cancelled(isCancelled))
                    return FinishCancelled(result, flowsealPart, trayPart, altPart, "отменено после автоподбора");

                // ======================= Шаг 4: запуск нужного конфига =======================
                Step(callbacks, 4, Strings.ChainStepLaunch);
                ProbeResults finalProbe = null;
                bool finalProbeDone = false;

                if (auto.Ran)
                {
                    if (auto.LeftLive && auto.SkipFinalProbe)
                    {
                        // StartupAutoFlow уже проверил живой процесс — повторная проверка не нужна.
                        finalProbe = result.Probe;
                        finalProbeDone = true;
                        Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepLaunch,
                            "процесс уже запущен и проверен на шаге 3; повторная проверка не требуется"));
                    }
                    else if (auto.LeftLive)
                    {
                        // Автоподбор оставил живой процесс: не дублируем запуск, одна финальная проверка.
                        try { finalProbe = _probe.Run(checkYoutube); }
                        catch (Exception ex) { finalProbe = ProbeResults.InternalError(ex.Message); }
                        if (finalProbe == null) finalProbe = ProbeResults.InternalError("нет результата");
                        finalProbeDone = true;
                        result.Probe = finalProbe;
                        Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepLaunch,
                            "автоподбор уже запустил процесс; финальная проверка"));
                    }
                    else
                    {
                        // Автоподбор запускался и не подтверждён — без повторного перебора.
                        Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepLaunch,
                            "автоподбор не подтверждён — запуск выбранного ALT не выполняется"));
                    }
                }
                else if (auto.Blocked)
                {
                    Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepLaunch,
                        "автоподбор заблокирован — запуск не выполняется"));
                }
                else if (auto.SkippedKnown)
                {
                    Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepLaunch,
                        "ручной bypass уже работает — запуск не требуется"));
                }
                else
                {
                    // Автоподбор не потребовался (например, известного конфига нет, но Discord не ok).
                    BypassSnapshot current = _monitor.GetBypassSnapshot(true);
                    if (current.Kind == BypassKind.NotRunning && discordOk && !probeFailed)
                    {
                        string selected = "";
                        if (callbacks.ResolveSelectedConfig != null)
                        {
                            try { selected = callbacks.ResolveSelectedConfig() ?? ""; }
                            catch (Exception) { selected = ""; }
                        }
                        if (string.IsNullOrEmpty(selected)) selected = options.SelectedConfig ?? "";
                        ChainLaunchInfo launch = result.Launch;
                        launch.Ran = true;
                        launch.Config = selected;
                        launch.BeforePids = current.Processes.Select(p => p.Pid).OrderBy(p => p).ToList();
                        bool confirmedLaunch = false;
                        if (!string.IsNullOrEmpty(selected) && callbacks.ConfirmLaunchDiscord != null)
                        {
                            try { confirmedLaunch = callbacks.ConfirmLaunchDiscord(selected); }
                            catch (Exception) { confirmedLaunch = false; }
                        }
                        if (!confirmedLaunch)
                        {
                            launch.Declined = true;
                            launch.Reason = Strings.ChainLaunchDeclined;
                            altPart = Strings.ChainLaunchDeclined;
                            result.Warnings.Add(Strings.ChainLaunchDeclined);
                            Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepLaunch, Strings.ChainLaunchDeclined));
                        }
                        else
                        {
                            EngineRunResult run;
                            try
                            {
                                run = _engine.Run(EngineCommands.LaunchAlt(dir, selected),
                                    callbacks.EngineLine != null ? callbacks.EngineLine : (Action<string>)null);
                            }
                            catch (Exception ex)
                            {
                                run = new EngineRunResult();
                                run.Started = false;
                                run.ExitCode = -1;
                                run.LaunchError = ex.Message;
                            }
                            if (run == null)
                            {
                                run = new EngineRunResult();
                                run.Started = false;
                                run.ExitCode = -1;
                                run.LaunchError = "нет результата";
                            }
                            launch.Result = run;
                            string launchDetail = EvaluateLaunch(run);
                            if (string.IsNullOrEmpty(launchDetail))
                            {
                                launch.Launched = true;
                                altPart = string.Format(Strings.ChainAltFormat, selected);
                                result.SelectedConfig = selected;
                                Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepLaunch,
                                    "запущен ALT " + selected));
                                try { finalProbe = _probe.Run(checkYoutube); }
                                catch (Exception ex) { finalProbe = ProbeResults.InternalError(ex.Message); }
                                if (finalProbe == null) finalProbe = ProbeResults.InternalError("нет результата");
                                finalProbeDone = true;
                                result.Probe = finalProbe;
                            }
                            else
                            {
                                launch.Reason = string.Format(Strings.ChainLaunchFailedFormat, selected, launchDetail);
                                altPart = launch.Reason;
                                result.Warnings.Add(launch.Reason);
                                Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepLaunch, launch.Reason));
                            }
                        }
                    }
                    else
                    {
                        altPart = Strings.ChainAltNotNeeded;
                        if (!discordOk)
                        {
                            string reason = string.Format(Strings.ChainReasonDiscordNotOkFormat, DiscordReason(probe));
                            result.Warnings.Add(reason);
                            Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepLaunch,
                                "запуск не требуется: " + reason));
                        }
                        else
                        {
                            Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepLaunch,
                                "запуск не требуется"));
                        }
                    }
                }

                // Если автоподбор оставил живой процесс, а Discord не OK — остановиться без повторного перебора.
                if (auto.LeftLive && finalProbeDone)
                {
                    bool ok = result.Probe != null && result.Probe.Discord != null
                        && string.Equals(result.Probe.Discord.State, ProbeConstants.StateOk, StringComparison.Ordinal);
                    if (!ok)
                    {
                        string reason = string.Format(Strings.ChainReasonDiscordNotOkFormat, DiscordReason(result.Probe));
                        if (!result.Warnings.Contains(reason)) result.Warnings.Add(reason);
                        Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepLaunch, reason));
                    }
                }
                // Критерий шага 4: YouTube OK обязателен для зелёного итога; иначе — жёлтая оговорка без перебора.
                if (checkYoutube && result.Probe != null && result.Probe.Youtube != null
                    && !string.Equals(result.Probe.Youtube.State, ProbeConstants.StateOk, StringComparison.Ordinal))
                {
                    bool youtubeWarned = false;
                    for (int wi = 0; wi < result.Warnings.Count; wi++)
                    {
                        string w = result.Warnings[wi] ?? "";
                        if (w.IndexOf("YouTube", StringComparison.OrdinalIgnoreCase) >= 0) { youtubeWarned = true; break; }
                    }
                    if (!youtubeWarned)
                    {
                        string ytReason = string.Format(Strings.ChainReasonYoutubeNotOkFormat, YoutubeSummary(result.Probe));
                        result.Warnings.Add(ytReason);
                        Log(_logDirectory, string.Format(Strings.ChainLogFormat, Strings.ChainStepLaunch, ytReason));
                    }
                }
                if (string.IsNullOrEmpty(altPart)) altPart = Strings.ChainAltNotNeeded;

                DeleteChainState();

                result.FlowsealPart = flowsealPart;
                result.TrayPart = trayPart;
                result.AltPart = altPart;
                result.DiscordPart = DiscordSummary(result.Probe);
                result.YoutubePart = YoutubeSummary(result.Probe);
                result.Summary = BuildSummary(flowsealPart, trayPart, altPart, result.Probe);
                result.Message = result.Summary;
                if (result.Errors.Count > 0)
                    result.Kind = ChainResultKind.Failed;
                else if (result.Warnings.Count > 0)
                    result.Kind = ChainResultKind.DoneWithWarnings;
                else
                    result.Kind = ChainResultKind.Done;
                Log(_logDirectory, string.Format(Strings.ChainLogSummaryFormat, result.Summary));
                return result;
            }
            catch (Exception ex)
            {
                DeleteChainState();
                result.Kind = ChainResultKind.Failed;
                result.Error = ex.Message ?? "неизвестная ошибка";
                result.Errors.Add(result.Error);
                result.FlowsealPart = flowsealPart;
                result.TrayPart = trayPart;
                result.AltPart = string.IsNullOrEmpty(altPart) ? Strings.ChainAltNotNeeded : altPart;
                result.Summary = BuildSummary(flowsealPart, trayPart, result.AltPart, result.Probe);
                result.Message = result.Error;
                Log(_logDirectory, string.Format(Strings.ChainLogSummaryFormat, result.Summary));
                return result;
            }
        }

        private string EvaluateAutoSelect(string dir, EngineRunResult run, ChainAutoSelectInfo auto)
        {
            if (!run.Started)
                return string.Format(Strings.ChainReasonAutoSelectStartFailedFormat,
                    string.IsNullOrEmpty(run.LaunchError) ? "неизвестная ошибка" : run.LaunchError);
            if (run.ExitCode == 3) return Strings.ChainReasonAutoSelectCode3;
            if (run.ExitCode == 2) return Strings.ChainReasonAutoSelectCode2;
            if (run.ExitCode != 0) return string.Format(Strings.ChainReasonAutoSelectErrorFormat, run.ExitCode);
            BypassSnapshot after = _monitor.GetBypassSnapshot(true);
            if (after.Kind != BypassKind.RunningManual || after.Processes.Count == 0)
                return Strings.ChainReasonAutoSelectNoProcess;
            List<string> configs = FlowsealConfigs.List(dir);
            string lastChoice = FlowsealConfigs.ReadLastChoice(_localAppData);
            string winner = FlowsealConfigs.FindIgnoreCase(configs, lastChoice);
            if (winner == null) return Strings.ChainReasonAutoSelectNoWinner;
            auto.Winner = winner;
            return "";
        }

        private string EvaluateLaunch(EngineRunResult run)
        {
            if (!run.Started)
                return string.IsNullOrEmpty(run.LaunchError) ? "движок не запустился" : run.LaunchError;
            if (run.ExitCode == 3) return Strings.ChainReasonLaunchCode3;
            if (run.ExitCode != 0) return "движок завершился с кодом " + run.ExitCode;
            BypassSnapshot after = _monitor.GetBypassSnapshot(true);
            if (after.Kind != BypassKind.RunningManual || after.Processes.Count == 0)
                return Strings.ChainReasonAutoSelectNoProcess;
            return "";
        }

        private void Step(ChainCallbacks callbacks, int step, string title)
        {
            Log(_logDirectory, string.Format(Strings.OpChainStepFormat, step, TotalSteps, title));
            if (callbacks.StepStarted != null)
            {
                try { callbacks.StepStarted(step); }
                catch (Exception) { }
            }
        }

        private void DeleteChainState()
        {
            if (_store.Exists())
            {
                if (_store.Delete()) Log(_logDirectory, Strings.ChainLogDeleted);
            }
        }

        private static string BuildSummary(string flowsealPart, string trayPart, string altPart, ProbeResults probe)
        {
            return string.Format(Strings.ChainSummaryFormat, flowsealPart, trayPart, altPart,
                DiscordSummary(probe), YoutubeSummary(probe));
        }

        private ChainResult FinishCancelled(ChainResult result, string flowsealPart, string trayPart,
            string altPart, string where)
        {
            DeleteChainState();
            if (string.IsNullOrEmpty(flowsealPart)) flowsealPart = Strings.ChainFlowsealNoChange;
            if (string.IsNullOrEmpty(trayPart)) trayPart = Strings.ChainTrayNoChange;
            result.FlowsealPart = flowsealPart;
            result.TrayPart = trayPart;
            result.AltPart = string.IsNullOrEmpty(altPart) ? Strings.ChainAltNotNeeded : altPart;
            result.DiscordPart = DiscordSummary(result.Probe);
            result.YoutubePart = YoutubeSummary(result.Probe);
            result.Summary = BuildSummary(flowsealPart, trayPart, result.AltPart, result.Probe);
            result.Kind = ChainResultKind.Cancelled;
            result.Error = where ?? "";
            result.Message = string.Format(Strings.ChainCancelledMessageFormat, result.Summary);
            Log(_logDirectory, string.Format(Strings.ChainLogSummaryFormat, result.Summary));
            return result;
        }
    }
}
