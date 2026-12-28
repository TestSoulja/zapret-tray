using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace ZapretTray.Core
{
    public enum TrayIconKind
    {
        Busy,
        NotConfigured,
        Conflict,
        Off,
        VpnDefault,
        ServiceManaged,
        ServiceInstalledWarning,
        UnknownConfig,
        KnownWarning,
        Running,
        // Шаг 2: новые виды вердикта (добавлены в конец, индексы прежних не меняются).
        DiscordFailed,
        EngineError,
        NotChecked,
        YoutubeWarning
    }

    public enum OperationKind
    {
        None,
        LaunchAlt,
        Stop,
        RestartDiscord,
        RemovePins,
        // Зарезервировано под шаги 2–3: длительные операции встраиваются в тот же
        // механизм блокировки действий и выхода (Busy) без переделки AppController.
        CheckDiscordYoutube,
        AutoSelect,
        FlowsealUpdate,
        SelfUpdate,
        Chain,
        CheckUpdates,
        // Шаг 3: изменение автозапуска (schtasks в фоне).
        Autostart,
        // 0.5.0: автозапуск проверки/автоподбора при старте трея.
        StartupAutoFlow,
        // 1.1.0: hosts — починка проблемных строк, откат из копии, штатное обновление движком.
        FixHosts,
        RestoreHosts,
        UpdateHostsFlowseal
    }

    public sealed class LastEngineInfo
    {
        public OperationKind Kind { get; set; }
        public string DisplayName { get; set; }
        public DateTime AtLocal { get; set; }
        public bool Started { get; set; }
        public int? ExitCode { get; set; }
        public string LogPath { get; set; }
        public string LaunchError { get; set; }
    }

    public sealed class AppState
    {
        public bool Configured { get; set; }
        public string ZapretDir { get; set; }
        public List<string> Configs { get; set; }
        public string SelectedConfig { get; set; }
        // 0.5.0: ручная фиксация ALT и пояснение автозапуска/отказа («закреплённый ALT не работает», «автоподбор отменён»).
        public string PinnedConfig { get; set; }
        public bool IsPinned { get; set; }
        public string PinnedLine { get; set; }
        public string FlowNotice { get; set; }

        public List<BypassProcessInfo> Processes { get; set; }
        public BypassKind BypassKind { get; set; }
        public bool AnyServiceOwned { get; set; }
        public string RunningServiceName { get; set; }
        public bool InstalledZapretService { get; set; }
        public string ZapretServiceState { get; set; }
        public int ZapretServiceProcessId { get; set; }

        public string ClaimedConfig { get; set; }
        public string ClaimedSource { get; set; }
        public bool ConfigKnown { get; set; }
        // 0.6.4: живой процесс совпадает с active.json (запущен этим треем) — статус не пишет
        // «запуск движка в этой сессии не подтверждён», даже если движок в этой сессии не запускался.
        public bool AdoptedLive { get; set; }

        public NetworkStatus Network { get; set; }
        public HostsBlockStatus Hosts { get; set; }

        public bool IsBusy { get; set; }
        public OperationKind BusyKind { get; set; }
        public string BusyTitle { get; set; }
        public TimeSpan BusyElapsed { get; set; }
        public DateTime BusyStartedUtc { get; set; }
        public string LastEngineLine { get; set; }
        public LastEngineInfo LastEngine { get; set; }
        public LastEngineInfo LastLaunch { get; set; }

        public TrayIconKind IconKind { get; set; }
        public string Tooltip { get; set; }
        public string StatusTitle { get; set; }
        public string StatusDescription { get; set; }

        // Шаг 2: единый вердикт, карточка «Что проверено», проверки и обновления.
        public StatusVerdict Verdict { get; set; }
        public ProbeResults Probe { get; set; }
        public bool ProbeStale { get; set; }
        public UpdateCheckResult Updates { get; set; }
        public DateTime EvaluatedAtLocal { get; set; }

        public bool CanStart { get; set; }
        public string StartBlockedReason { get; set; }
        public bool CanStop { get; set; }
        public string StopBlockedReason { get; set; }
        public bool CanSelectConfig { get; set; }
        public string SelectConfigBlockedReason { get; set; }
        public bool CanRemovePins { get; set; }
        public string RemovePinsBlockedReason { get; set; }
        public bool CanRestartDiscord { get; set; }
        public string RestartDiscordBlockedReason { get; set; }
        public bool CanExit { get; set; }
        public string ExitBlockedReason { get; set; }
        public bool CanOpenZapretFolder { get; set; }
        public bool CanChooseFolder { get; set; }
        public string ChooseFolderBlockedReason { get; set; }
        public bool CanAutoSelect { get; set; }
        public string AutoSelectBlockedReason { get; set; }
        // Шаг 4: ход и отмена комбинированного автоподбора.
        public bool AutoSelectRunning { get; set; }
        public string AutoSelectProgressText { get; set; }
        public bool AutoSelectCancelPending { get; set; }
        public bool CanCancelAutoSelect { get; set; }
        public string CancelAutoSelectBlockedReason { get; set; }
        public bool CanProbe { get; set; }
        public string ProbeBlockedReason { get; set; }
        public bool CanCheckUpdates { get; set; }
        public string CheckUpdatesBlockedReason { get; set; }

        // Шаг 3: автозапуск, отдельные обновления и цепочка.
        public AutostartStatus Autostart { get; set; }
        public bool AutostartEnabled { get; set; }
        public bool AutostartOtherPath { get; set; }
        public bool AutostartUnknown { get; set; }
        public string AutostartStatusText { get; set; }
        public bool CanToggleAutostart { get; set; }
        public string AutostartBlockedReason { get; set; }
        // 0.6.0: настройки запуска, уведомление о миграции/автосоздании задачи и ошибка schtasks.
        public bool AutostartWithWindows { get; set; }
        public bool AutoConnectOnStart { get; set; }
        // 1.1.0: opt-in watchdog обрывов Discord (по умолчанию выключен).
        public bool DiscordWatchdogEnabled { get; set; }
        public bool CanToggleDiscordWatchdog { get; set; }
        public string DiscordWatchdogBlockedReason { get; set; }
        // 1.1.0: настройка «не напоминать о hosts» и действия с hosts.
        public bool HostsReminderDisabled { get; set; }
        public bool AutoSelectIncludeYoutube { get; set; }
        public string AutoSelectYoutubeError { get; set; }
        public bool CanToggleHostsReminder { get; set; }
        public string HostsReminderBlockedReason { get; set; }
        // 1.2.1: ошибка сохранения настройки напоминаний (видна в UI и сбрасывается при успехе).
        public string HostsReminderErrorText { get; set; }
        public bool CanFixHosts { get; set; }
        public string FixHostsBlockedReason { get; set; }
        public bool CanRestoreHosts { get; set; }
        public string RestoreHostsBlockedReason { get; set; }
        public string HostsBackupName { get; set; }
        public bool CanUpdateHostsFlowseal { get; set; }
        public string UpdateHostsFlowsealBlockedReason { get; set; }
        public string HostsProblemsText { get; set; }
        // 1.2.0: S03 — свежесть IP из блока discord-media-pin (read-only проверка, без сети — Unknown).
        public HostsFreshnessResult HostsFreshness { get; set; }
        // 1.2.0: S10 — диагностика запуска (read-only, без действий).
        public bool Winws2Exists { get; set; }
        public bool Winws2BlockedZone { get; set; }
        public bool IsAdministrator { get; set; }
        public bool HasUnresponsiveProcess { get; set; }
        public string DriverConflictWarning { get; set; }
        public string StartupReason { get; set; }
        public string StartupHint { get; set; }
        public string LaunchNotice { get; set; }
        public string AutostartErrorText { get; set; }
        public bool CanCheckFlowseal { get; set; }
        public string CheckFlowsealBlockedReason { get; set; }
        public bool CanCheckTrayUpdate { get; set; }
        public string CheckTrayUpdateBlockedReason { get; set; }
        public bool CanRunChain { get; set; }
        public string RunChainBlockedReason { get; set; }
        public bool ChainRunning { get; set; }
        public int ChainStep { get; set; }
        public string ChainProgressText { get; set; }
        public bool ChainCancelPending { get; set; }
        public bool CanCancelChain { get; set; }
        public string CancelChainBlockedReason { get; set; }
        public string ChainSummary { get; set; }

        public AppState()
        {
            AutoSelectIncludeYoutube = true;
            ZapretDir = "";
            Configs = new List<string>();
            SelectedConfig = "";
            PinnedConfig = "";
            PinnedLine = "";
            FlowNotice = "";
            Processes = new List<BypassProcessInfo>();
            RunningServiceName = "";
            ZapretServiceState = "";
            ClaimedConfig = "";
            ClaimedSource = "";
            BusyTitle = "";
            LastEngineLine = "";
            Network = new NetworkStatus();
            Hosts = new HostsBlockStatus();
            Tooltip = "";
            StatusTitle = "";
            StatusDescription = "";
            Verdict = new StatusVerdict();
            ProbeStale = false;
            StartBlockedReason = "";
            StopBlockedReason = "";
            SelectConfigBlockedReason = "";
            RemovePinsBlockedReason = "";
            RestartDiscordBlockedReason = "";
            ExitBlockedReason = "";
            ChooseFolderBlockedReason = "";
            AutoSelectBlockedReason = "";
            HostsReminderBlockedReason = "";
            HostsReminderErrorText = "";
            FixHostsBlockedReason = "";
            RestoreHostsBlockedReason = "";
            HostsBackupName = "";
            UpdateHostsFlowsealBlockedReason = "";
            HostsProblemsText = "";
            HostsFreshness = new HostsFreshnessResult();
            Winws2Exists = true;
            Winws2BlockedZone = false;
            IsAdministrator = true;
            HasUnresponsiveProcess = false;
            DriverConflictWarning = "";
            StartupReason = "";
            StartupHint = "";
            AutoSelectProgressText = "";
            CancelAutoSelectBlockedReason = "";
            ProbeBlockedReason = "";
            CheckUpdatesBlockedReason = "";
            Autostart = new AutostartStatus();
            AutostartStatusText = "";
            AutostartBlockedReason = "";
            AutostartWithWindows = true;
            AutoConnectOnStart = true;
            DiscordWatchdogEnabled = false;
            CanToggleDiscordWatchdog = false;
            DiscordWatchdogBlockedReason = "";
            LaunchNotice = "";
            AutostartErrorText = "";
            CheckFlowsealBlockedReason = "";
            CheckTrayUpdateBlockedReason = "";
            RunChainBlockedReason = "";
            ChainProgressText = "";
            CancelChainBlockedReason = "";
            ChainSummary = "";
        }
    }

    public sealed class OperationOutcome
    {
        public OperationKind Kind { get; set; }
        public bool IsError { get; set; }
        public bool IsWarning { get; set; }
        public string Title { get; set; }
        public string Message { get; set; }
        public string LogPath { get; set; }
        public bool IsHandoff { get; set; }

        public bool IsSuccess { get { return !IsError && !IsWarning; } }
    }

    public sealed class OperationOutcomeEventArgs : EventArgs
    {
        public OperationOutcome Outcome { get; private set; }
        public OperationOutcomeEventArgs(OperationOutcome outcome) { Outcome = outcome; }
    }

    /// <summary>Совместимая обёртка: вердикт считает StatusEvaluator (единый источник в Core).</summary>
    public static class TrayStatusEvaluator
    {
        public const int TooltipMaxLength = StatusEvaluator.TooltipMaxLength;

        public static string ShortConfigName(string configName) { return StatusEvaluator.ShortConfigName(configName); }
        public static string ClampTooltip(string text) { return StatusEvaluator.ClampTooltip(text); }
        public static string FormatElapsed(TimeSpan elapsed) { return StatusEvaluator.FormatElapsed(elapsed); }
        public static void Evaluate(AppState s) { StatusEvaluator.Evaluate(s); }
    }

    public static class OutcomeBuilder
    {
        private static string WithLog(string message, string logPath)
        {
            if (string.IsNullOrEmpty(logPath)) return message;
            return message + "\n\n" + "Лог: " + logPath;
        }

        private static string WithStartupNote(string message, string reason, string hint)
        {
            if (string.IsNullOrEmpty(hint)) return message;
            if (string.IsNullOrEmpty(reason)) return message + "\n\n" + hint;
            return message + string.Format(Strings.LaunchPossibleCauseFormat, reason, hint);
        }

        public static OperationOutcome BuildLaunch(EngineRunResult result, string config, bool pidChanged,
            bool configClaimed, int liveProcessCount, bool conflictOrService, string activeSaveError,
            string startupHint = null, string startupReason = null)
        {
            OperationOutcome o = new OperationOutcome();
            o.Kind = OperationKind.LaunchAlt;
            string log = result == null ? "" : (result.LogPath ?? "");

            if (result == null || !result.Started)
            {
                o.IsError = true;
                o.Title = Strings.LaunchStartFailedTitle;
                string err = result == null ? "неизвестная ошибка" : (result.LaunchError ?? "");
                o.Message = WithStartupNote(string.Format(Strings.LaunchStartFailedMessageFormat, err, log), startupReason, startupHint);
                o.LogPath = log;
                return o;
            }

            if (result.ExitCode == 3)
            {
                o.IsError = true;
                o.Title = Strings.LaunchCode3Title;
                o.Message = string.Format(Strings.Code3VpnMessage, log);
                o.LogPath = log;
                return o;
            }

            if (result.ExitCode == 0)
            {
                if (configClaimed && pidChanged && liveProcessCount > 0)
                {
                    o.Title = Strings.LaunchSuccessTitle;
                    o.Message = string.Format(Strings.LaunchSuccessMessageFormat, config);
                    o.LogPath = log;
                    return o;
                }
                if (liveProcessCount == 0)
                {
                    o.IsError = true;
                    o.Title = Strings.LaunchNoProcessTitle;
                    o.Message = WithStartupNote(string.Format(Strings.LaunchNoProcessMessage, log), startupReason, startupHint);
                    o.LogPath = log;
                    return o;
                }
                o.IsWarning = true;
                o.Title = Strings.LaunchNotConfirmedTitle;
                if (!string.IsNullOrEmpty(activeSaveError))
                    o.Message = string.Format(Strings.LaunchActiveSaveFailedMessage, activeSaveError, log);
                else if (conflictOrService)
                    o.Message = string.Format(Strings.LaunchNotConfirmedConflictMessage, log);
                else
                    o.Message = string.Format(Strings.LaunchNotConfirmedNoChangeMessage, log);
                o.LogPath = log;
                return o;
            }

            if (result.ExitCode == 2)
            {
                if (configClaimed)
                {
                    o.IsWarning = true;
                    o.Title = Strings.LaunchCode2Title;
                    o.Message = string.Format(Strings.LaunchCode2ClaimedMessage, log);
                }
                else if (liveProcessCount > 0)
                {
                    o.IsWarning = true;
                    o.Title = Strings.LaunchCode2Title;
                    o.Message = string.Format(Strings.LaunchCode2LiveMessage, log);
                }
                else
                {
                    o.IsError = true;
                    o.Title = Strings.LaunchCode2Title;
                    o.Message = WithStartupNote(string.Format(Strings.LaunchCode2NoProcessMessage, log), startupReason, startupHint);
                }
                o.LogPath = log;
                return o;
            }

            if (result.ExitCode == 1)
            {
                o.IsError = true;
                o.Title = Strings.LaunchCode1Title;
                o.Message = WithStartupNote(string.Format(Strings.LaunchCode1Message, log), startupReason, startupHint);
                o.LogPath = log;
                return o;
            }

            o.IsError = true;
            o.Title = string.Format(Strings.LaunchOtherCodeTitleFormat, result.ExitCode);
            o.Message = WithStartupNote(string.Format(Strings.LaunchOtherCodeMessageFormat, result.ExitCode,
                liveProcessCount > 0 ? Strings.LaunchOtherCodeLiveNote : "", log), startupReason, startupHint);
            o.LogPath = log;
            return o;
        }

        public static OperationOutcome BuildRemove(EngineRunResult result, bool hostsStillPinned)
        {
            OperationOutcome o = new OperationOutcome();
            o.Kind = OperationKind.RemovePins;
            string log = result == null ? "" : (result.LogPath ?? "");
            o.LogPath = log;

            if (result == null || !result.Started)
            {
                o.IsError = true;
                o.Title = Strings.LaunchStartFailedTitle;
                string err = result == null ? "неизвестная ошибка" : (result.LaunchError ?? "");
                o.Message = string.Format(Strings.LaunchStartFailedMessageFormat, err, log);
                return o;
            }
            if (result.ExitCode == 3)
            {
                o.IsError = true;
                o.Title = Strings.LaunchCode3Title;
                o.Message = string.Format(Strings.Code3VpnMessage, log);
                return o;
            }
            if (result.ExitCode == 0)
            {
                if (!hostsStillPinned)
                {
                    o.Title = Strings.RemoveSuccessTitle;
                    o.Message = Strings.RemoveSuccessMessage;
                }
                else
                {
                    o.IsError = true;
                    o.Title = Strings.RemoveStillPinnedTitle;
                    o.Message = string.Format(Strings.RemoveStillPinnedMessage, log);
                }
                return o;
            }
            if (result.ExitCode == 1)
            {
                o.IsError = true;
                o.Title = Strings.LaunchCode1Title;
                o.Message = string.Format(Strings.LaunchCode1Message, log);
                return o;
            }
            if (result.ExitCode == 2)
            {
                o.IsError = true;
                o.Title = Strings.LaunchCode2Title;
                o.Message = string.Format(Strings.RemoveCode2MessageFormat, log);
                return o;
            }
            o.IsError = true;
            o.Title = string.Format(Strings.LaunchOtherCodeTitleFormat, result.ExitCode);
            o.Message = string.Format(Strings.LaunchOtherCodeMessageFormat, result.ExitCode, "", log);
            return o;
        }

        /// <summary>1.1.0: штатное обновление hosts движком Flowseal (-NoLaunch, без перезапуска Discord).</summary>
        public static OperationOutcome BuildHostsUpdate(EngineRunResult result, string vpnAdapter = null)
        {
            OperationOutcome o = new OperationOutcome();
            o.Kind = OperationKind.UpdateHostsFlowseal;
            string log = result == null ? "" : (result.LogPath ?? "");
            o.LogPath = log;
            string vpn = string.IsNullOrEmpty(vpnAdapter) ? "VPN/TUN" : vpnAdapter;
            if (result == null || !result.Started)
            {
                o.IsError = true;
                o.Title = Strings.LaunchStartFailedTitle;
                string err = result == null ? "неизвестная ошибка" : (result.LaunchError ?? "");
                o.Message = string.Format(Strings.LaunchStartFailedMessageFormat, err, log) +
                    string.Format(Strings.HostsUpdateFailedScriptFormat, err);
                return o;
            }
            if (result.ExitCode == 3)
            {
                o.IsError = true;
                o.Title = Strings.LaunchCode3Title;
                o.Message = string.Format(Strings.Code3VpnMessage, log) + string.Format(Strings.HostsUpdateFailedVpnFormat, vpn);
                return o;
            }
            if (result.ExitCode == 0)
            {
                o.Title = Strings.HostsUpdateSuccessTitle;
                o.Message = Strings.HostsUpdateSuccessMessage;
                return o;
            }
            if (result.ExitCode == 1)
            {
                o.IsError = true;
                o.Title = Strings.LaunchCode1Title;
                string rights = string.Format(Strings.LaunchCode1Message, log) + Strings.HostsUpdateFailedRightsFormat;
                if (!string.IsNullOrEmpty(vpnAdapter)) rights += string.Format(Strings.HostsUpdateFailedVpnRightsSuffixFormat, vpnAdapter);
                o.Message = rights;
                return o;
            }
            if (result.ExitCode == 2)
            {
                o.IsError = true;
                o.Title = Strings.LaunchCode2Title;
                o.Message = string.Format(Strings.RemoveCode2MessageFormat, log) + string.Format(Strings.HostsUpdateFailedCodeFormat, 2);
                return o;
            }
            o.IsError = true;
            o.Title = string.Format(Strings.LaunchOtherCodeTitleFormat, result.ExitCode);
            o.Message = string.Format(Strings.LaunchOtherCodeMessageFormat, result.ExitCode, "", log) +
                string.Format(Strings.HostsUpdateFailedCodeFormat, result.ExitCode);
            return o;
        }

        /// <summary>1.2.0 (S03): причина неудачи обновления hosts для app.log (пусто при успехе).</summary>
        public static string DescribeHostsUpdateFailureForLog(EngineRunResult result, string vpnAdapter = null)
        {
            if (result == null || !result.Started)
            {
                string err = result == null ? "неизвестная ошибка" : (result.LaunchError ?? "");
                return string.Format(Strings.HostsUpdateFailedReasonScriptLogFormat, err);
            }
            if (result.ExitCode == 0) return "";
            if (result.ExitCode == 3)
                return string.Format(Strings.HostsUpdateFailedReasonVpnLogFormat,
                    string.IsNullOrEmpty(vpnAdapter) ? "VPN/TUN" : vpnAdapter);
            if (result.ExitCode == 1) return Strings.HostsUpdateFailedReasonRightsLogFormat;
            return string.Format(Strings.HostsUpdateFailedReasonCodeLogFormat, result.ExitCode);
        }

        public static OperationOutcome BuildStop(StopResult result)
        {
            OperationOutcome o = new OperationOutcome();
            o.Kind = OperationKind.Stop;
            if (result == null) result = new StopResult { Kind = StopResultKind.Error, Error = "нет результата" };
            switch (result.Kind)
            {
                case StopResultKind.Stopped:
                    o.Title = Strings.StopSuccessTitle;
                    o.Message = Strings.StopSuccessMessage;
                    break;
                case StopResultKind.NotRunning:
                    o.IsWarning = true;
                    o.Title = Strings.StopNotRunningTitle;
                    o.Message = Strings.StopNotRunningMessage;
                    break;
                case StopResultKind.RefusedService:
                    o.IsError = true;
                    o.Title = Strings.StopRefusedServiceTitle;
                    o.Message = string.Format(Strings.StopRefusedServiceMessageFormat,
                        string.IsNullOrEmpty(result.ServiceName) ? "zapret" : result.ServiceName);
                    break;
                case StopResultKind.StillRunning:
                    o.IsError = true;
                    o.Title = Strings.StopStillRunningTitle;
                    o.Message = Strings.StopStillRunningMessage;
                    break;
                default:
                    o.IsError = true;
                    o.Title = Strings.StopErrorTitle;
                    o.Message = string.Format(Strings.StopErrorMessageFormat, result.Error ?? "");
                    break;
            }
            return o;
        }

        public static OperationOutcome BuildAutoSelect(EngineRunResult result, string winner, bool pidChanged,
            bool configClaimed, int liveProcessCount, bool conflictOrService, string activeSaveError, string lastChoiceRaw)
        {
            OperationOutcome o = new OperationOutcome();
            o.Kind = OperationKind.AutoSelect;
            string log = result == null ? "" : (result.LogPath ?? "");
            o.LogPath = log;

            if (result == null || !result.Started)
            {
                o.IsError = true;
                o.Title = Strings.LaunchStartFailedTitle;
                string err = result == null ? "неизвестная ошибка" : (result.LaunchError ?? "");
                o.Message = string.Format(Strings.LaunchStartFailedMessageFormat, err, log);
                return o;
            }

            if (result.ExitCode == 3)
            {
                o.IsError = true;
                o.Title = Strings.LaunchCode3Title;
                o.Message = string.Format(Strings.Code3VpnMessage, log);
                return o;
            }

            if (result.ExitCode == 0)
            {
                if (configClaimed && pidChanged && liveProcessCount > 0 && !string.IsNullOrEmpty(winner))
                {
                    o.Title = Strings.AutoSelectSuccessTitle;
                    o.Message = string.Format(Strings.AutoSelectSuccessMessageFormat, winner);
                    return o;
                }
                if (liveProcessCount == 0)
                {
                    o.IsError = true;
                    o.Title = Strings.AutoSelectNoProcessTitle;
                    o.Message = string.Format(Strings.AutoSelectNoProcessMessage, log);
                    return o;
                }
                if (conflictOrService)
                {
                    o.IsWarning = true;
                    o.Title = Strings.AutoSelectNotConfirmedTitle;
                    o.Message = string.Format(Strings.AutoSelectConflictMessage, log);
                    return o;
                }
                if (!pidChanged)
                {
                    o.IsWarning = true;
                    o.Title = Strings.AutoSelectNotConfirmedTitle;
                    o.Message = string.Format(Strings.AutoSelectNoChangeMessage, log);
                    return o;
                }
                if (!string.IsNullOrEmpty(activeSaveError))
                {
                    o.IsWarning = true;
                    o.Title = Strings.AutoSelectNotConfirmedTitle;
                    o.Message = string.Format(Strings.LaunchActiveSaveFailedMessage, activeSaveError, log);
                    return o;
                }
                o.IsWarning = true;
                o.Title = Strings.AutoSelectNoWinnerTitle;
                string raw = string.IsNullOrEmpty(lastChoiceRaw) ? Strings.AutoSelectLastChoiceEmpty : lastChoiceRaw;
                o.Message = string.Format(Strings.AutoSelectNoWinnerMessageFormat, raw, log);
                return o;
            }

            if (result.ExitCode == 2)
            {
                if (liveProcessCount > 0)
                {
                    o.IsWarning = true;
                    o.Title = Strings.LaunchCode2Title;
                    o.Message = string.Format(Strings.AutoSelectCode2LiveMessage, log);
                }
                else
                {
                    o.IsError = true;
                    o.Title = Strings.LaunchCode2Title;
                    o.Message = string.Format(Strings.LaunchCode2NoProcessMessage, log);
                }
                return o;
            }

            if (result.ExitCode == 1)
            {
                o.IsError = true;
                o.Title = Strings.LaunchCode1Title;
                o.Message = string.Format(Strings.LaunchCode1Message, log);
                return o;
            }

            o.IsError = true;
            o.Title = string.Format(Strings.LaunchOtherCodeTitleFormat, result.ExitCode);
            o.Message = string.Format(Strings.LaunchOtherCodeMessageFormat, result.ExitCode,
                liveProcessCount > 0 ? Strings.LaunchOtherCodeLiveNote : "", log);
            return o;
        }

        public static OperationOutcome BuildUpdates(UpdateCheckResult result)
        {
            OperationOutcome o = new OperationOutcome();
            o.Kind = OperationKind.CheckUpdates;
            if (result == null)
            {
                o.IsError = true;
                o.Title = Strings.UpdateErrorTitle;
                o.Message = Strings.UpdateBadJson;
                return o;
            }
            o.Title = result.HadError ? Strings.UpdateErrorTitle : Strings.UpdateDoneTitle;
            o.Message = result.Summary ?? "";
            if (result.AllFailed) o.IsError = true;
            else if (result.HadError) o.IsWarning = true;
            return o;
        }

        public static OperationOutcome BuildDiscord(DiscordRestartResult result)
        {
            OperationOutcome o = new OperationOutcome();
            o.Kind = OperationKind.RestartDiscord;
            if (result == null) result = new DiscordRestartResult();
            string sep = Strings.DiscordChannelsListSeparator;
            string fatalError;
            if (result.StartErrors.TryGetValue("*", out fatalError))
            {
                o.IsError = true;
                o.Title = Strings.DiscordRestartAllFailedTitle;
                o.Message = string.Format(Strings.DiscordStartErrorFormat, "Discord", fatalError ?? "неизвестная ошибка");
                return o;
            }
            if (result.RunningChannels.Count == 0)
            {
                o.IsWarning = true;
                o.Title = Strings.DiscordNotRunningTitle;
                o.Message = Strings.DiscordNotRunningMessage;
                return o;
            }

            bool allRestarted = result.RestartedChannels.Count == result.RunningChannels.Count
                && result.MissingUpdaterChannels.Count == 0 && result.StartErrors.Count == 0;
            if (allRestarted)
            {
                o.Title = Strings.DiscordRestartSuccessTitle;
                o.Message = string.Format(Strings.DiscordRestartSuccessMessageFormat, string.Join(sep, result.RestartedChannels.ToArray()));
                return o;
            }

            List<string> failed = new List<string>();
            List<string> details = new List<string>();
            foreach (string channel in result.RunningChannels)
            {
                if (result.RestartedChannels.Contains(channel)) continue;
                failed.Add(channel);
                if (result.MissingUpdaterChannels.Contains(channel))
                    details.Add(string.Format(Strings.DiscordMissingUpdaterFormat, channel));
                else
                {
                    string err;
                    if (result.StartErrors.TryGetValue(channel, out err))
                        details.Add(string.Format(Strings.DiscordStartErrorFormat, channel, err));
                    else
                        details.Add(string.Format(Strings.DiscordStartErrorFormat, channel, "неизвестная ошибка"));
                }
            }

            o.IsError = true;
            if (result.RestartedChannels.Count == 0)
            {
                o.Title = Strings.DiscordRestartAllFailedTitle;
                o.Message = Strings.DiscordNothingRestartedMessage + "\n\n" + string.Join("\n", details.ToArray());
            }
            else
            {
                o.Title = Strings.DiscordRestartPartialTitle;
                o.Message = string.Format(Strings.DiscordRestartPartialMessageFormat,
                    string.Join(sep, result.RestartedChannels.ToArray()),
                    string.Join(sep, failed.ToArray()),
                    string.Join("\n", details.ToArray()));
            }
            return o;
        }
    }

    public sealed class AppController
    {
        private readonly SettingsStore _settingsStore;
        private readonly ActiveRunStore _activeStore;
        private readonly IEngineHost _engineHost;
        private readonly BypassMonitor _monitor;
        private readonly BypassStopper _stopper;
        private readonly HostsInspector _hostsInspector;
        private readonly IDiscordController _discord;
        private readonly IProbeService _probe;
        private readonly IUpdateCheckService _updateCheck;
        private readonly IFlowsealUpdateService _flowsealUpdate;
        private readonly ISelfUpdateService _selfUpdate;
        private readonly IAutostartManager _autostart;
        private readonly ChainCoordinator _chain;
        private readonly ChainStateStore _chainStore;
        // 0.6.2: скрытие консольного окна только своего ручного обхода (winws/winws2).
        private readonly IConsoleWindowHider _consoleHider;
        // 1.1.0: opt-in watchdog обрывов Discord. Проверка идёт в фоне и не занимает _busyKind.
        private readonly IDiscordWatchdogProbe _watchdogProbe;
        private readonly DiscordWatchdog _watchdog;
        private volatile bool _watchdogChecking;
        // 1.2.0: read-only пробы окружения запуска (S10) и свежести блока hosts (S03).
        private readonly IStartupEnvironmentProbe _startupProbe;
        private readonly IHostsFreshnessProbe _hostsFreshnessProbe;
        private HostsFreshnessResult _hostsFreshness;
        private string _hostsFreshnessIp;
        private DateTime _lastHostsFreshnessUtc;
        private volatile bool _hostsFreshnessChecking;
        private static readonly TimeSpan HostsFreshnessInterval = TimeSpan.FromMinutes(5);
        private AutostartStatus _autostartStatus;
        private volatile bool _chainCancelRequested;
        private volatile int _chainStep;
        private volatile string _chainStepText;
        private volatile string _chainSummary;
        private volatile bool _autoSelectCancelRequested;
        private volatile string _autoSelectProgress;
        private readonly string _localAppData;
        private readonly Func<DateTime> _utcNow;
        private readonly SynchronizationContext _uiContext;
        private static readonly TimeSpan HostsRefreshInterval = TimeSpan.FromSeconds(30);
        // 0.6.0: при скрытом окне и без операции hosts читается не чаще раза в 2 минуты.
        private static readonly TimeSpan BackgroundHostsRefreshInterval = TimeSpan.FromMinutes(2);

        private AppSettings _settings;
        private bool _configured;
        private List<string> _configs;
        private string _selectedConfig;
        private BypassSnapshot _snapshot;
        private NetworkStatus _network;
        private HostsBlockStatus _hosts;
        // 1.1.0: последняя резервная копия hosts.bak-* рядом с hosts и флаг «напоминание уже показано/отвечено».
        private string _hostsBackupPath;
        private bool _hostsPromptDismissed;
        private ActiveRun _active;
        private BypassProcessInfo _ownedBypass;
        private DateTime _lastHostsReadUtc;
        private LastEngineInfo _lastEngine;
        private LastEngineInfo _lastLaunch;
        private OperationKind _busyKind;
        private string _busyTitle;
        private DateTime _busyStartedUtc;
        private volatile string _lastEngineLine;
        private AppState _state;
        private bool _settingsWereCorrupt;
        private SettingsLoadStatus _settingsLoadStatus;
        private string _settingsLoadNotice;
        private string _hostsReminderError;
        private string _autoSelectYoutubeError = "";
        private ProbeResults _probeResults;
        private bool _probeStale;
        private bool _probeHadBypass;
        private UpdateCheckResult _updateResults;
        // 0.5.0: StartupAutoFlow — один раз за запуск; пояснение для статуса.
        private bool _startupFlowRan;
        private string _flowNotice;
        // 0.6.0: ошибка последнего изменения автозапуска и уведомление о настройках запуска.
        private string _autostartError;
        private string _launchNotice;

        public event EventHandler StateChanged;
        public event EventHandler<OperationOutcomeEventArgs> OperationCompleted;
        /// <summary>1.1.0: watchdog обнаружил проблему Discord-медиа/голоса при живом обходе (только уведомление).</summary>
        public event EventHandler<DiscordWatchdogAlertEventArgs> DiscordWatchdogAlert;

        /// <summary>Self-update передал управление новому процессу: текущий трей должен завершиться.</summary>
        public event EventHandler HandoffRequested;

        // Подтверждения (вызываются в UI-потоке): без обработчика считается «Нет».
        public Func<FlowsealUpdatePlan, bool> FlowsealUpdateConfirmation { get; set; }
        public Func<TrayUpdatePlan, bool> TrayUpdateConfirmation { get; set; }
        public Func<string, bool> ChainDiscordRestartConfirmation { get; set; }
        // 0.5.0: автозапуск при старте — подтверждение перезапуска открытого Discord (аргумент — ALT или пусто для автоподбора).
        public Func<string, bool> StartupDiscordRestartConfirmation { get; set; }
        // 0.5.0: ручная фиксация ALT — смена закреплённого (аргумент — новый ALT) и снятие ради автоподбора (аргумент — закреплённый ALT).
        public Func<string, bool> PinnedChangeConfirmation { get; set; }
        public Func<string, bool> PinnedAutoSelectConfirmation { get; set; }

        /// <summary>
        /// Запрос автоматической проверки Discord/YouTube (после запуска ALT или автоподбора).
        /// UI-оболочка запускает TryProbe() в UI-потоке; контроллер сам проверку не стартует.
        /// </summary>
        public event EventHandler AutoProbeRequested;

        public string LogDirectory { get { return _engineHost.LogDirectory; } }
        public bool SettingsWereCorrupt { get { return _settingsWereCorrupt; } }
        public SettingsLoadStatus SettingsLoadStatus { get { return _settingsLoadStatus; } }
        public string SettingsLoadNotice { get { return _settingsLoadNotice ?? ""; } }
        public AppState State { get { return _state; } }
        public DiscordWatchdog Watchdog { get { return _watchdog; } }
        public bool IsDiscordWatchdogChecking { get { return _watchdogChecking; } }

        public AppController(SettingsStore settingsStore, ActiveRunStore activeStore, IEngineHost engineHost,
            BypassMonitor monitor, BypassStopper stopper, HostsInspector hostsInspector, IDiscordController discord,
            string localAppData, Func<DateTime> utcNow = null, SynchronizationContext uiContext = null,
            IProbeService probeService = null, IUpdateCheckService updateCheckService = null,
            IFlowsealUpdateService flowsealUpdateService = null, ISelfUpdateService selfUpdateService = null,
            IAutostartManager autostartManager = null, ChainCoordinator chainCoordinator = null,
            IConsoleWindowHider consoleWindowHider = null, IDiscordWatchdogProbe watchdogProbe = null,
            IStartupEnvironmentProbe startupProbe = null, IHostsFreshnessProbe hostsFreshnessProbe = null)
        {
            if (settingsStore == null) throw new ArgumentNullException("settingsStore");
            if (activeStore == null) throw new ArgumentNullException("activeStore");
            if (engineHost == null) throw new ArgumentNullException("engineHost");
            if (monitor == null) throw new ArgumentNullException("monitor");
            if (stopper == null) throw new ArgumentNullException("stopper");
            if (hostsInspector == null) throw new ArgumentNullException("hostsInspector");
            if (discord == null) throw new ArgumentNullException("discord");
            if (string.IsNullOrEmpty(localAppData)) throw new ArgumentException("localAppData");

            _settingsStore = settingsStore;
            _activeStore = activeStore;
            _engineHost = engineHost;
            _monitor = monitor;
            _stopper = stopper;
            _hostsInspector = hostsInspector;
            _discord = discord;
            _localAppData = localAppData;
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            _uiContext = uiContext ?? SynchronizationContext.Current;
            _probe = probeService ?? new ProbeService(engineHost.LogDirectory);
            _updateCheck = updateCheckService ?? new UpdateCheckService(engineHost.LogDirectory, AppInfo.Version, null, UpdateCheckService.DefaultTimeoutMs, _utcNow);
            _flowsealUpdate = flowsealUpdateService;
            _selfUpdate = selfUpdateService;
            _autostart = autostartManager ?? new AutostartManager(new UnavailableScheduledTaskManager());
            _autostartStatus = new AutostartStatus();
            _chainStore = new ChainStateStore(localAppData);
            _chain = chainCoordinator ?? (flowsealUpdateService != null && selfUpdateService != null
                ? new ChainCoordinator(_chainStore, flowsealUpdateService, selfUpdateService, _probe, engineHost, monitor,
                    localAppData, engineHost.LogDirectory, _utcNow)
                : null);
            _consoleHider = consoleWindowHider ?? new ConsoleWindowHider();
            _watchdog = new DiscordWatchdog();
            _watchdogProbe = watchdogProbe ?? new SystemDiscordWatchdogProbe(engineHost.LogDirectory, null, null, null, _utcNow);
            _watchdogChecking = false;
            _startupProbe = startupProbe ?? new StartupEnvironmentProbe();
            _hostsFreshnessProbe = hostsFreshnessProbe ?? new HostsFreshnessProbe(new CurlProcessRunner());
            _hostsFreshness = new HostsFreshnessResult();
            _hostsFreshnessIp = "";
            _lastHostsFreshnessUtc = DateTime.MinValue;
            _hostsFreshnessChecking = false;
            _chainCancelRequested = false;
            _chainStep = 0;
            _chainStepText = "";
            _chainSummary = "";
            _autoSelectCancelRequested = false;
            _autoSelectProgress = "";
            _configs = new List<string>();
            _selectedConfig = "";
            _busyKind = OperationKind.None;
            _busyTitle = "";
            _lastEngineLine = "";
            _state = new AppState();
            _hosts = new HostsBlockStatus();
            _hostsBackupPath = null;
            _hostsPromptDismissed = true;
            _network = new NetworkStatus();
            _snapshot = new BypassSnapshot();
            _lastHostsReadUtc = DateTime.MinValue;
            _previousActiveFileExists = false;
            _startupFlowRan = false;
            _flowNotice = "";
            _autostartError = "";
            _launchNotice = "";
            _settingsLoadStatus = SettingsLoadStatus.NotLoaded;
            _settingsLoadNotice = "";
            _hostsReminderError = "";
        }

        private bool _previousActiveFileExists;

        public void Initialize()
        {
            bool corrupt;
            _settings = _settingsStore.Load(out corrupt);
            _settingsWereCorrupt = corrupt;
            _settingsLoadStatus = _settingsStore.LastLoadStatus;
            _settingsLoadNotice = "";
            if (_settings == null) _settings = new AppSettings();
            if (corrupt)
            {
                // 1.2.1: сообщение отражает фактический результат переноса повреждённого файла.
                if (_settingsStore.LastLoadStatus == SettingsLoadStatus.CorruptArchived)
                {
                    string archived = Path.GetFileName(_settingsStore.ArchivedPath ?? _settingsStore.BadFilePath);
                    _settingsLoadNotice = string.Format(Strings.FirstRunCorruptArchivedFormat, archived);
                    LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.SettingsCorruptArchivedLogFormat, archived));
                }
                else
                {
                    _settingsLoadNotice = Strings.FirstRunCorruptNotArchived;
                    LogFiles.AppendAppLog(LogDirectory,
                        string.Format(Strings.SettingsCorruptNotArchivedLogFormat, _settingsStore.LoadError ?? ""));
                }
                _launchNotice = _settingsLoadNotice;
            }
            else if (_settingsStore.LastLoadStatus == SettingsLoadStatus.UnsupportedSchema)
            {
                _settingsLoadNotice = Strings.SettingsUnsupportedSchemaLog;
                LogFiles.AppendAppLog(LogDirectory, _settingsLoadNotice);
                _launchNotice = _settingsLoadNotice;
            }
            else if (_settingsStore.LastLoadStatus == SettingsLoadStatus.Unavailable)
            {
                _settingsLoadNotice = string.Format(Strings.SettingsReadErrorLogFormat, _settingsStore.LoadError ?? "");
                LogFiles.AppendAppLog(LogDirectory, _settingsLoadNotice);
                _launchNotice = _settingsLoadNotice;
            }

            // 0.6.0: старые settings.json без полей запуска получают значения по умолчанию (true) и сохраняются.
            bool migrated = _settings.HadMissingLaunchSettings;
            if (migrated)
            {
                migrated = SaveChange(x => x.HadMissingLaunchSettings = false);
                if (migrated) LogFiles.AppendAppLog(LogDirectory, Strings.LaunchMigrationLog);
            }

            string validation = FlowsealConfigs.ValidateFolder(_settings.ZapretDir);
            if (validation == null)
            {
                _configured = true;
                _configs = FlowsealConfigs.List(_settings.ZapretDir);
                string selected = FlowsealConfigs.ResolveSelected(_configs, _settings.SelectedConfig,
                    FlowsealConfigs.ReadLastChoice(_localAppData));
                _selectedConfig = selected;
                if (!string.Equals(selected, _settings.SelectedConfig, StringComparison.Ordinal))
                {
                    SaveChange(x => x.SelectedConfig = selected);
                }
            }
            else
            {
                _configured = false;
                _configs = new List<string>();
                _selectedConfig = "";
            }

            _active = _activeStore.Load();
            _previousActiveFileExists = File.Exists(_activeStore.FilePath);
            RefreshAutostartCore();
            bool autoCreated = false;
            if (_configured && _settings.AutostartWithWindows && !_settings.HadMissingLaunchSettings)
            {
                autoCreated = EnsureAutostartTaskForLaunch();
                if (migrated) _launchNotice = BuildLaunchNotice(Strings.LaunchMigrationNotice, autoCreated);
                else if (autoCreated) _launchNotice = Strings.LaunchDefaultsNotice;
            }
            else if (migrated)
            {
                _launchNotice = Strings.LaunchMigrationNotice;
            }
            RefreshRaw(true, true, true);
            RefreshActiveMatching();
            // 1.1.0: при старте напоминание о проблемных записях hosts показывается один раз (если не отключено).
            _hostsPromptDismissed = false;
            _watchdog.Configure(_settings != null && _settings.DiscordWatchdogEnabled, _utcNow(), DiscordNetworkSignature());
            RebuildState();
        }

        private void RefreshAutostartCore()
        {
            _autostartStatus = QueryAutostartStatus();
        }

        private AutostartStatus QueryAutostartStatus()
        {
            bool autoConnect = _settings == null ? true : _settings.AutoConnectOnStart;
            try
            {
                return _autostart.GetStatus(autoConnect) ?? new AutostartStatus();
            }
            catch (Exception ex)
            {
                AutostartStatus status = new AutostartStatus();
                status.State = AutostartState.Unknown;
                status.Message = string.Format(Strings.AutostartUnknownFormat, ex.Message ?? "");
                return status;
            }
        }

        private static string AutostartStateName(AutostartStatus status)
        {
            return status == null ? "?" : status.State.ToString();
        }

        private static string JoinNotice(string left, string right)
        {
            if (string.IsNullOrEmpty(left)) return right ?? "";
            if (string.IsNullOrEmpty(right)) return left;
            return left + " " + right;
        }

        private string BuildLaunchNotice(string baseNotice, bool autoCreated)
        {
            string notice = baseNotice ?? "";
            if (autoCreated) return JoinNotice(notice, Strings.LaunchTaskCreatedSuffix);
            if (!string.IsNullOrEmpty(_autostartError)) return JoinNotice(notice, _autostartError);
            AutostartStatus status = _autostartStatus ?? new AutostartStatus();
            if (status.State == AutostartState.Enabled) return JoinNotice(notice, Strings.LaunchTaskPresentSuffix);
            if (status.State == AutostartState.Unknown) return JoinNotice(notice, Strings.LaunchTaskUnknownSuffix);
            return notice;
        }

        /// <summary>
        /// 0.6.0: при включённом автозапуске сама создаёт/пересоздаёт задачу планировщика
        /// (чистая установка, миграция, отсутствующая/устаревшая задача). Unknown не трогаем.
        /// </summary>
        private bool EnsureAutostartTaskForLaunch()
        {
            if (_settings == null || !_settings.AutostartWithWindows) return false;
            AutostartStatus current = _autostartStatus ?? new AutostartStatus();
            if (current.State == AutostartState.Unknown || current.State == AutostartState.Enabled) return false;
            bool autoConnect = _settings.AutoConnectOnStart;
            string error;
            try { error = _autostart.Enable(autoConnect); }
            catch (Exception ex) { error = string.Format(Strings.AutostartErrorFormat, ex.Message ?? ""); }
            RefreshAutostartCore();
            if (!string.IsNullOrEmpty(error))
            {
                _autostartError = error;
                LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.AutostartLogFormat,
                    "ошибка автоматического создания: " + error));
                return false;
            }
            _autostartError = "";
            LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.AutostartLogFormat,
                "создан автоматически; state=" + AutostartStateName(_autostartStatus) +
                "; аргументы=" + (autoConnect ? "--chain" : "нет")));
            return true;
        }

        public AutostartStatus GetAutostartStatus()
        {
            return _autostartStatus;
        }

        public string SettingsWriteError { get; private set; }

        private bool SaveChange(Action<AppSettings> edit)
        {
            AppSettings next = _settings.Copy();
            edit(next);
            try { _settingsStore.Save(next); }
            catch (Exception ex)
            {
                SettingsWriteError = string.Format(Strings.SettingsSaveErrorFormat, ex.Message);
                LogFiles.AppendAppLog(LogDirectory, SettingsWriteError);
                return false;
            }
            _settings = next;
            SettingsWriteError = "";
            return true;
        }

        private bool ApplyChange(Action<AppSettings> edit)
        {
            if (SaveChange(edit)) return true;
            RebuildState();
            return false;
        }

        public string SetZapretDirectory(string path)
        {
            return SetFolder(path, null, null);
        }

        public string ConfigureFirstRun(string path, bool autostart, bool connect)
        {
            return SetFolder(path, autostart, connect);
        }

        private string SetFolder(string path, bool? autostart, bool? connect)
        {
            if (_busyKind != OperationKind.None) return Strings.ReasonBusy;
            bool hadFolder = _configured;
            string error = FlowsealConfigs.ValidateFolder(path);
            if (error != null) return error;
            string full = Path.GetFullPath(path.Trim().Trim('"'));

            List<string> configs = FlowsealConfigs.List(full);
            string lastChoice = FlowsealConfigs.ReadLastChoice(_localAppData);
            string saved = "";
            if (_settings != null && !string.IsNullOrEmpty(_settings.ZapretDir))
            {
                try
                {
                    if (string.Equals(Path.GetFullPath(_settings.ZapretDir), full, StringComparison.OrdinalIgnoreCase))
                        saved = _settings.SelectedConfig;
                }
                catch (Exception) { }
            }
            string selected = FlowsealConfigs.ResolveSelected(configs, saved, lastChoice);

            AppSettings next = new AppSettings();
            next.ZapretDir = full;
            next.SelectedConfig = selected;
            // 0.5.0: неизвестные поля сохраняются; закрепление сохраняется, только если такой ALT есть в новой папке.
            if (_settings != null)
            {
                next.PinnedConfig = FlowsealConfigs.FindIgnoreCase(configs, _settings.PinnedConfig) ?? "";
                // 0.6.0: настройки запуска переносятся при смене папки.
                next.AutostartWithWindows = _settings.AutostartWithWindows;
                next.AutoConnectOnStart = _settings.AutoConnectOnStart;
                next.DiscordWatchdogEnabled = _settings.DiscordWatchdogEnabled;
                next.HostsReminderDisabled = _settings.HostsReminderDisabled;
                next.AutoSelectIncludeYoutube = _settings.AutoSelectIncludeYoutube;
                if (_settings.ExtraFields != null) next.ExtraFields = new Dictionary<string, object>(_settings.ExtraFields);
            }
            if (autostart.HasValue) next.AutostartWithWindows = autostart.Value;
            if (connect.HasValue) next.AutoConnectOnStart = connect.Value;
            try { _settingsStore.Save(next); }
            catch (Exception ex) { return string.Format(Strings.SettingsSaveErrorFormat, ex.Message); }
            SettingsWriteError = "";

            _settings = next;
            _configured = true;
            _configs = configs;
            _selectedConfig = selected;
            _flowNotice = "";
            _activeStore.Clear();
            _active = null;
            _previousActiveFileExists = false;
            if (_probeResults != null) _probeStale = true;
            RefreshAutostartCore();
            bool autoCreated = EnsureAutostartTaskForLaunch();
            if (autostart.HasValue)
            {
                string choices = string.Format(Strings.FirstRunSummary,
                    next.AutostartWithWindows ? "да" : "нет", next.AutoConnectOnStart ? "да" : "нет");
                _launchNotice = next.AutostartWithWindows ? BuildLaunchNotice(choices, autoCreated) : choices;
                if (!next.AutostartWithWindows && _autostartStatus.State != AutostartState.Disabled)
                    _launchNotice = JoinNotice(choices, Strings.FirstRunExistingTask);
            }
            else if (!hadFolder)
            {
                string baseNotice = string.IsNullOrEmpty(_launchNotice) ? Strings.LaunchDefaultsNotice : _launchNotice;
                _launchNotice = BuildLaunchNotice(baseNotice, autoCreated);
            }
            else if (autoCreated)
            {
                _launchNotice = Strings.LaunchDefaultsNotice;
            }
            RefreshRaw(true, true, true);
            RefreshActiveMatching();
            LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.FolderChangedLogFormat, full));
            RebuildState();
            return null;
        }

        private void ReloadConfigsCore()
        {
            if (!_configured || _settings == null)
            {
                _configs = new List<string>();
                _selectedConfig = "";
                return;
            }
            if (FlowsealConfigs.ValidateFolder(_settings.ZapretDir) != null)
            {
                _configured = false;
                _configs = new List<string>();
                _selectedConfig = "";
                return;
            }
            _configs = FlowsealConfigs.List(_settings.ZapretDir);
            string selected = FlowsealConfigs.ResolveSelected(_configs, _settings.SelectedConfig,
                FlowsealConfigs.ReadLastChoice(_localAppData));
            _selectedConfig = selected;
            if (!string.Equals(selected, _settings.SelectedConfig, StringComparison.Ordinal))
            {
                SaveChange(x => x.SelectedConfig = selected);
            }
        }

        private void RefreshRaw(bool forceService, bool forceHosts, bool forceNetwork)
        {
            RefreshRaw(forceService, forceHosts, forceNetwork, false);
        }

        private void RefreshRaw(bool forceService, bool forceHosts, bool forceNetwork, bool background)
        {
            _snapshot = _monitor.GetBypassSnapshot(forceService, background);
            _network = _monitor.GetNetworkStatus(forceNetwork, background);
            DateTime now = _utcNow();
            TimeSpan hostsTtl = background ? BackgroundHostsRefreshInterval : HostsRefreshInterval;
            if (forceHosts || _hosts == null || (now - _lastHostsReadUtc) >= hostsTtl)
            {
                _hosts = _hostsInspector.Inspect();
                _lastHostsReadUtc = now;
                // 1.1.0: копии hosts.bak-* читаются тем же TTL, что и hosts (не каждые 2 с).
                _hostsBackupPath = HostsRepair.LatestBackupPath(_hostsInspector.HostsPath);
            }
            MaybeStartHostsFreshnessCheck();
        }

        /// <summary>
        /// 0.6.0: компактная подпись фоновых данных; если фоновый тик ничего реально не изменил,
        /// состояние не пересобирается и StateChanged не поднимается.
        /// </summary>
        private string BackgroundDataSignature()
        {
            StringBuilder sb = new StringBuilder();
            BypassSnapshot snap = _snapshot;
            if (snap == null) sb.Append("snap:null");
            else
            {
                sb.Append("s:").Append((int)snap.Kind).Append('|').Append(snap.AnyServiceOwned ? '1' : '0').Append('|')
                    .Append(snap.RunningServiceName ?? "").Append('|').Append(snap.InstalledZapretService ? '1' : '0').Append('|')
                    .Append(snap.ZapretServiceState ?? "").Append('|').Append(snap.ZapretServiceProcessId);
                if (snap.Processes != null)
                {
                    for (int i = 0; i < snap.Processes.Count; i++)
                    {
                        BypassProcessInfo p = snap.Processes[i];
                        sb.Append(';').Append(p == null ? "" : (p.Name ?? "") + ":" + p.Pid + ":" + (p.Responding ? "1" : "0"));
                    }
                }
                sb.Append("|ur:").Append(snap.HasUnresponsiveProcess ? '1' : '0');
            }
            NetworkStatus net = _network;
            if (net == null) sb.Append("|net:null");
            else sb.Append("|n:").Append((int)net.Kind).Append('|').Append(net.AdapterNames ?? "").Append('|').Append(net.Error ?? "");
            HostsBlockStatus hosts = _hosts;
            if (hosts == null) sb.Append("|hosts:null");
            else
            {
                sb.Append("|h:").Append(hosts.Available ? '1' : '0').Append('|').Append(hosts.Error ?? "").Append('|')
                    .Append(hosts.HasBlock ? '1' : '0').Append('|').Append(hosts.BlockCount).Append('|').Append(hosts.HostLineCount);
                if (hosts.Addresses != null) sb.Append('|').Append(string.Join(",", hosts.Addresses.ToArray()));
                if (hosts.HostNames != null) sb.Append('|').Append(string.Join(",", hosts.HostNames.ToArray()));
                // 1.1.0: проблемы hosts и наличие резервной копии влияют на состояние.
                sb.Append("|hp:").Append(hosts.RawGithubCount).Append(':').Append(hosts.YtimgPinCount);
                if (hosts.Problems != null)
                {
                    for (int i = 0; i < hosts.Problems.Count; i++)
                    {
                        HostsProblemLine p = hosts.Problems[i];
                        sb.Append(';').Append(p == null ? "" : p.LineNumber + ":" + (p.Kind ?? ""));
                    }
                }
                sb.Append("|hb:").Append(_hostsBackupPath ?? "");
                sb.Append("|hr:").Append(_hostsPromptDismissed ? '1' : '0');
            }
            HostsFreshnessResult fresh = _hostsFreshness;
            if (fresh == null) sb.Append("|hf:null");
            else sb.Append("|hf:").Append((int)fresh.State).Append(':').Append(fresh.TestedIp ?? "").Append(':').Append(fresh.Detail ?? "");
            ActiveRun active = _active;
            sb.Append("|a:").Append(active == null ? "" : (active.Config ?? "") + ":" + (active.Source ?? ""));
            return sb.ToString();
        }

        private static string DescribeSnapshotProcesses(BypassSnapshot snapshot)
        {
            if (snapshot == null || snapshot.Processes == null || snapshot.Processes.Count == 0) return "процессов нет";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < snapshot.Processes.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                BypassProcessInfo p = snapshot.Processes[i];
                if (p != null)
                    sb.Append(p.Name ?? "").Append(" PID ").Append(p.Pid).Append(" @ ")
                      .Append(p.StartTimeUtc.ToUniversalTime().ToString("o", System.Globalization.CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        /// <summary>0.6.3: причина, по которой active.json сбрасывается (пишется в app.log).</summary>
        private string DescribeActiveDropReason()
        {
            if (_snapshot == null) return "нет снимка процессов";
            if (_active == null) return "файл active.json есть, но не прочитан";
            if (_snapshot.Kind != BypassKind.RunningManual)
            {
                if (_snapshot.Kind == BypassKind.NotRunning) return "процесс winws/winws2 не найден";
                if (_snapshot.Kind == BypassKind.Conflict) return "несколько процессов winws/winws2";
                if (_snapshot.Kind == BypassKind.ServiceManaged) return "процессом управляет служба";
                return "состояние bypass: " + _snapshot.Kind;
            }
            if (_snapshot.Processes == null || _snapshot.Processes.Count != 1)
                return "процессов winws/winws2: " + (_snapshot.Processes == null ? 0 : _snapshot.Processes.Count);
            if (!ActiveRunStore.Matches(_active, _snapshot.Processes))
                return "не совпадает с живым процессом (в active.json: " + DescribeActiveProcesses(_active) +
                    "; сейчас: " + DescribeSnapshotProcesses(_snapshot) + ")";
            if (FlowsealConfigs.FindIgnoreCase(_configs, _active.Config) == null)
                return "конфиг «" + (_active.Config ?? "") + "» не найден в папке Flowseal";
            return "не подходит";
        }

        private void RefreshActiveMatching()
        {
            bool eligible = _snapshot != null && _snapshot.Kind == BypassKind.RunningManual
                && _snapshot.Processes.Count == 1
                && _active != null
                && ActiveRunStore.Matches(_active, _snapshot.Processes)
                && FlowsealConfigs.FindIgnoreCase(_configs, _active.Config) != null;
            if (eligible) return;

            if (_active != null || _previousActiveFileExists || File.Exists(_activeStore.FilePath))
            {
                // 0.6.3: раньше active.json удалялся молча — теперь причина остаётся в app.log.
                string reason = DescribeActiveDropReason();
                _activeStore.Clear();
                LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.ActiveClearedLogFormat, reason));
            }
            _active = null;
            _previousActiveFileExists = false;
        }

        private static bool IsManualSingleBypass(BypassSnapshot snapshot)
        {
            if (snapshot == null || snapshot.Kind != BypassKind.RunningManual) return false;
            if (snapshot.Processes == null || snapshot.Processes.Count != 1) return false;
            BypassProcessInfo process = snapshot.Processes[0];
            return process != null && ConsoleWindowHider.IsBypassProcessName(process.Name);
        }

        private static bool SameProcess(BypassProcessInfo a, BypassProcessInfo b)
        {
            if (a == null || b == null) return false;
            return a.Pid == b.Pid && a.StartTimeUtc == b.StartTimeUtc;
        }

        private static BypassProcessInfo CloneProcess(BypassProcessInfo source)
        {
            BypassProcessInfo copy = new BypassProcessInfo();
            copy.Name = source.Name;
            copy.Pid = source.Pid;
            copy.StartTimeUtc = source.StartTimeUtc;
            copy.Responding = source.Responding;
            return copy;
        }

        /// <summary>
        /// 0.6.2: скрывать консоль только ручного обхода, который запущен треем/цепочкой:
        /// PID+время старта совпадают с только что запущенным процессом или с active.json.
        /// </summary>
        private bool IsOwnedBypassProcess(BypassProcessInfo process)
        {
            if (process == null || !ConsoleWindowHider.IsBypassProcessName(process.Name)) return false;
            if (SameProcess(_ownedBypass, process)) return true;
            ActiveRun active = _active;
            if (active != null && active.Processes != null && active.Processes.Count == 1)
            {
                ActiveProcessInfo info = active.Processes[0];
                if (info != null && info.Pid == process.Pid && info.StartTimeUtc == process.StartTimeUtc
                    && ConsoleWindowHider.IsBypassProcessName(info.Name))
                    return true;
            }
            return false;
        }

        private void HideProcessConsole(int processId)
        {
            if (_consoleHider == null || processId <= 0) return;
            try { _consoleHider.HideForProcess(processId); }
            catch (Exception) { }
        }

        /// <summary>
        /// 0.6.2: повторная проверка в RefreshLight/RefreshBeforeMenu — окно могло появиться
        /// с задержкой после запуска winws/winws2; службу и чужие процессы не трогаем.
        /// </summary>
        private void EnsureBypassConsoleHidden()
        {
            if (_ownedBypass != null)
            {
                bool stillRunning = _snapshot != null && _snapshot.Processes != null
                    && _snapshot.Processes.Any(p => SameProcess(_ownedBypass, p));
                if (!stillRunning) _ownedBypass = null;
            }
            if (!IsManualSingleBypass(_snapshot)) return;
            BypassProcessInfo process = _snapshot.Processes[0];
            if (!IsOwnedBypassProcess(process)) return;
            HideProcessConsole(process.Pid);
        }

        private void RecordLaunchedBypassAndHide(bool launched)
        {
            if (!launched || !IsManualSingleBypass(_snapshot)) return;
            BypassProcessInfo process = _snapshot.Processes[0];
            _ownedBypass = CloneProcess(process);
            HideProcessConsole(process.Pid);
        }

        private void RebuildState()
        {
            AppState s = new AppState();
            s.Configured = _configured;
            s.ZapretDir = _settings == null ? "" : (_settings.ZapretDir ?? "");
            s.Configs = new List<string>(_configs ?? new List<string>());
            s.SelectedConfig = _selectedConfig ?? "";
            string pinnedRaw = _settings == null ? "" : (_settings.PinnedConfig ?? "").Trim();
            string pinnedName = pinnedRaw.Length == 0 ? "" : (FlowsealConfigs.FindIgnoreCase(_configs, pinnedRaw) ?? pinnedRaw);
            s.PinnedConfig = pinnedName;
            s.IsPinned = pinnedName.Length > 0;
            s.PinnedLine = s.IsPinned ? StatusEvaluator.PinnedLine(pinnedName) : "";
            s.FlowNotice = _flowNotice ?? "";
            s.Processes = _snapshot == null ? new List<BypassProcessInfo>() : new List<BypassProcessInfo>(_snapshot.Processes);
            s.BypassKind = _snapshot == null ? BypassKind.NotRunning : _snapshot.Kind;
            s.AnyServiceOwned = _snapshot != null && _snapshot.AnyServiceOwned;
            s.RunningServiceName = _snapshot == null ? "" : (_snapshot.RunningServiceName ?? "");
            s.InstalledZapretService = _snapshot != null && _snapshot.InstalledZapretService;
            s.ZapretServiceState = _snapshot == null ? "" : (_snapshot.ZapretServiceState ?? "");
            s.ZapretServiceProcessId = _snapshot == null ? 0 : _snapshot.ZapretServiceProcessId;

            bool known = _snapshot != null && _snapshot.Kind == BypassKind.RunningManual && _active != null
                && ActiveRunStore.Matches(_active, _snapshot.Processes)
                && FlowsealConfigs.FindIgnoreCase(_configs, _active.Config) != null;
            s.ConfigKnown = known;
            s.ClaimedConfig = known ? _active.Config : "";
            s.ClaimedSource = known ? (_active.Source ?? "manual") : "";
            s.AdoptedLive = known;

            s.Network = _network ?? new NetworkStatus();
            s.Hosts = _hosts ?? new HostsBlockStatus();
            s.HostsFreshness = _hostsFreshness ?? new HostsFreshnessResult();
            s.HasUnresponsiveProcess = _snapshot != null && _snapshot.HasUnresponsiveProcess;

            // 1.2.0: S10 — read-only диагностика запуска (права, bin\winws2.exe, Zone.Identifier, драйверы).
            StartupEnvironmentInfo env;
            try { env = _startupProbe.Probe(s.ZapretDir); }
            catch (Exception) { env = null; }
            if (env != null)
            {
                s.Winws2Exists = env.Winws2Exists;
                s.Winws2BlockedZone = env.Winws2BlockedZone;
                s.IsAdministrator = env.IsAdministrator;
            }
            StartupDiagnosticText startupDiag = StartupDiagnostics.Describe(s.Configured, s.InstalledZapretService,
                string.Equals(s.ZapretServiceState, "Running", StringComparison.OrdinalIgnoreCase),
                s.Processes.Count, s.HasUnresponsiveProcess, env);
            s.StartupReason = startupDiag.Reason ?? "";
            s.StartupHint = startupDiag.Hint ?? "";
            s.DriverConflictWarning = startupDiag.DriverWarning ?? "";

            s.IsBusy = _busyKind != OperationKind.None;
            s.BusyKind = _busyKind;
            s.BusyTitle = _busyTitle ?? "";
            s.BusyStartedUtc = _busyStartedUtc;
            s.BusyElapsed = s.IsBusy ? MaxZero(_utcNow() - _busyStartedUtc) : TimeSpan.Zero;
            s.LastEngineLine = _lastEngineLine ?? "";
            s.LastEngine = _lastEngine;
            s.LastLaunch = _lastLaunch;

            s.Probe = _probeResults;
            s.ProbeStale = _probeResults != null && (_probeStale || (_probeHadBypass && s.Processes.Count == 0));
            s.Updates = _updateResults;
            s.EvaluatedAtLocal = _utcNow().ToLocalTime();

            bool busy = s.IsBusy;
            bool selectedValid = _configured && _configs.Count > 0 && FlowsealConfigs.FindIgnoreCase(_configs, _selectedConfig) != null;
            bool serviceManaged = s.BypassKind == BypassKind.ServiceManaged;
            bool serviceOwnedConflict = s.BypassKind == BypassKind.Conflict && s.AnyServiceOwned;
            bool conflict = s.BypassKind == BypassKind.Conflict;

            // Запуск ALT
            if (busy) { s.CanStart = false; s.StartBlockedReason = Strings.ReasonBusy; }
            else if (!s.Configured) { s.CanStart = false; s.StartBlockedReason = Strings.ReasonNotConfigured; }
            else if (s.Configs.Count == 0) { s.CanStart = false; s.StartBlockedReason = Strings.ReasonNoConfigs; }
            else if (!selectedValid) { s.CanStart = false; s.StartBlockedReason = Strings.ReasonNoSelected; }
            else if (serviceManaged || serviceOwnedConflict)
            {
                s.CanStart = false;
                s.StartBlockedReason = string.Format(Strings.ReasonServiceManagedFormat,
                    string.IsNullOrEmpty(s.RunningServiceName) ? "zapret" : s.RunningServiceName);
            }
            else if (conflict) { s.CanStart = false; s.StartBlockedReason = Strings.ReasonConflict; }
            else { s.CanStart = true; s.StartBlockedReason = ""; }

            // Остановка
            if (busy) { s.CanStop = false; s.StopBlockedReason = Strings.ReasonBusy; }
            else if (s.Processes.Count == 0) { s.CanStop = false; s.StopBlockedReason = Strings.ReasonStopNoProcess; }
            else if (s.AnyServiceOwned)
            {
                s.CanStop = false;
                s.StopBlockedReason = string.Format(Strings.ReasonStopServiceFormat,
                    string.IsNullOrEmpty(s.RunningServiceName) ? "zapret" : s.RunningServiceName);
            }
            else { s.CanStop = true; s.StopBlockedReason = ""; }

            // Выбор ALT
            if (busy) { s.CanSelectConfig = false; s.SelectConfigBlockedReason = Strings.ReasonBusy; }
            else if (!s.Configured) { s.CanSelectConfig = false; s.SelectConfigBlockedReason = Strings.ReasonNotConfigured; }
            else if (s.Configs.Count == 0) { s.CanSelectConfig = false; s.SelectConfigBlockedReason = Strings.ReasonNoConfigs; }
            else if (serviceManaged || serviceOwnedConflict)
            {
                s.CanSelectConfig = false;
                s.SelectConfigBlockedReason = string.Format(Strings.ReasonServiceManagedFormat,
                    string.IsNullOrEmpty(s.RunningServiceName) ? "zapret" : s.RunningServiceName);
            }
            else if (conflict) { s.CanSelectConfig = false; s.SelectConfigBlockedReason = Strings.ReasonConflict; }
            else { s.CanSelectConfig = true; s.SelectConfigBlockedReason = ""; }

            // Удаление пинов
            if (busy) { s.CanRemovePins = false; s.RemovePinsBlockedReason = Strings.ReasonBusy; }
            else if (s.Hosts == null || !s.Hosts.Available) { s.CanRemovePins = false; s.RemovePinsBlockedReason = Strings.ReasonHostsUnavailable; }
            else if (!s.Hosts.HasBlock) { s.CanRemovePins = false; s.RemovePinsBlockedReason = Strings.ReasonNoPins; }
            else { s.CanRemovePins = true; s.RemovePinsBlockedReason = ""; }

            // Перезапуск Discord
            s.CanRestartDiscord = !busy;
            s.RestartDiscordBlockedReason = busy ? Strings.ReasonRestartDiscordBusy : "";

            // Выход
            s.CanExit = !busy;
            s.ExitBlockedReason = busy ? Strings.ReasonBusy : "";

            s.CanChooseFolder = !busy;
            s.ChooseFolderBlockedReason = busy ? Strings.ReasonBusy : "";

            s.CanOpenZapretFolder = s.Configured && !string.IsNullOrEmpty(s.ZapretDir) && SafeDirectoryExists(s.ZapretDir);

            // Автоподбор: те же ограничения, что у запуска ALT (без проверки выбранного ALT).
            if (busy) { s.CanAutoSelect = false; s.AutoSelectBlockedReason = Strings.ReasonBusy; }
            else if (!s.Configured) { s.CanAutoSelect = false; s.AutoSelectBlockedReason = Strings.ReasonNotConfigured; }
            else if (s.Configs.Count == 0) { s.CanAutoSelect = false; s.AutoSelectBlockedReason = Strings.ReasonNoConfigs; }
            else if (serviceManaged || serviceOwnedConflict)
            {
                s.CanAutoSelect = false;
                s.AutoSelectBlockedReason = string.Format(Strings.ReasonServiceManagedFormat,
                    string.IsNullOrEmpty(s.RunningServiceName) ? "zapret" : s.RunningServiceName);
            }
            else if (conflict) { s.CanAutoSelect = false; s.AutoSelectBlockedReason = Strings.ReasonConflict; }
            else { s.CanAutoSelect = true; s.AutoSelectBlockedReason = ""; }

            // Проверка Discord/YouTube
            if (busy) { s.CanProbe = false; s.ProbeBlockedReason = Strings.ReasonProbeBusy; }
            else if (!s.Configured) { s.CanProbe = false; s.ProbeBlockedReason = Strings.ReasonNotConfigured; }
            else { s.CanProbe = true; s.ProbeBlockedReason = ""; }

            // Проверка обновлений (только по кнопке)
            if (busy) { s.CanCheckUpdates = false; s.CheckUpdatesBlockedReason = Strings.ReasonCheckUpdatesBusy; }
            else if (!s.Configured) { s.CanCheckUpdates = false; s.CheckUpdatesBlockedReason = Strings.ReasonNotConfigured; }
            else { s.CanCheckUpdates = true; s.CheckUpdatesBlockedReason = ""; }

            // ----- Шаг 3: автозапуск -----
            AutostartStatus autostart = _autostartStatus ?? new AutostartStatus();
            s.Autostart = autostart;
            s.AutostartEnabled = autostart.State == AutostartState.Enabled;
            s.AutostartOtherPath = autostart.State == AutostartState.OtherPath;
            s.AutostartUnknown = autostart.State == AutostartState.Unknown;
            s.AutostartStatusText = autostart.Message ?? "";
            if (busy) { s.CanToggleAutostart = false; s.AutostartBlockedReason = Strings.ReasonAutostartBusy; }
            else { s.CanToggleAutostart = true; s.AutostartBlockedReason = ""; }
            s.AutostartWithWindows = _settings == null ? true : _settings.AutostartWithWindows;
            s.AutoConnectOnStart = _settings == null ? true : _settings.AutoConnectOnStart;
            s.DiscordWatchdogEnabled = _settings != null && _settings.DiscordWatchdogEnabled;
            if (busy) { s.CanToggleDiscordWatchdog = false; s.DiscordWatchdogBlockedReason = Strings.ReasonDiscordWatchdogBusy; }
            else { s.CanToggleDiscordWatchdog = true; s.DiscordWatchdogBlockedReason = ""; }
            // 1.1.0: настройка «не напоминать о hosts» и доступность действий с hosts.
            s.HostsReminderDisabled = _settings != null && _settings.HostsReminderDisabled;
            s.AutoSelectIncludeYoutube = _settings == null || _settings.AutoSelectIncludeYoutube;
            s.AutoSelectYoutubeError = _autoSelectYoutubeError;
            s.HostsReminderErrorText = _hostsReminderError ?? "";
            if (busy) { s.CanToggleHostsReminder = false; s.HostsReminderBlockedReason = Strings.ReasonBusy; }
            else { s.CanToggleHostsReminder = true; s.HostsReminderBlockedReason = ""; }
            HostsBlockStatus hostsState = s.Hosts ?? new HostsBlockStatus();
            s.HostsProblemsText = hostsState.HasProblems
                ? string.Format(Strings.HostsProblemsDetailFormat, hostsState.RawGithubCount, hostsState.YtimgPinCount) : "";
            if (busy) { s.CanFixHosts = false; s.FixHostsBlockedReason = Strings.ReasonBusy; }
            else if (!hostsState.Available) { s.CanFixHosts = false; s.FixHostsBlockedReason = Strings.ReasonHostsUnavailable; }
            else if (!hostsState.HasProblems) { s.CanFixHosts = false; s.FixHostsBlockedReason = Strings.ReasonHostsNoProblems; }
            else { s.CanFixHosts = true; s.FixHostsBlockedReason = ""; }
            s.HostsBackupName = string.IsNullOrEmpty(_hostsBackupPath) ? "" : Path.GetFileName(_hostsBackupPath);
            if (busy) { s.CanRestoreHosts = false; s.RestoreHostsBlockedReason = Strings.ReasonBusy; }
            else if (string.IsNullOrEmpty(_hostsBackupPath)) { s.CanRestoreHosts = false; s.RestoreHostsBlockedReason = Strings.ReasonHostsNoBackup; }
            else { s.CanRestoreHosts = true; s.RestoreHostsBlockedReason = ""; }
            if (busy) { s.CanUpdateHostsFlowseal = false; s.UpdateHostsFlowsealBlockedReason = Strings.ReasonBusy; }
            else if (!hostsState.Available) { s.CanUpdateHostsFlowseal = false; s.UpdateHostsFlowsealBlockedReason = Strings.ReasonHostsUnavailable; }
            else { s.CanUpdateHostsFlowseal = true; s.UpdateHostsFlowsealBlockedReason = ""; }
            s.LaunchNotice = JoinNotice(SettingsWriteError, _launchNotice) ?? "";
            s.AutostartErrorText = _autostartError ?? "";

            // ----- Шаг 3: отдельные проверки обновлений -----
            if (busy) { s.CanCheckFlowseal = false; s.CheckFlowsealBlockedReason = Strings.ReasonCheckFlowsealBusy; }
            else if (!s.Configured || _flowsealUpdate == null)
            {
                s.CanCheckFlowseal = false;
                s.CheckFlowsealBlockedReason = Strings.ReasonNotConfigured;
            }
            else { s.CanCheckFlowseal = true; s.CheckFlowsealBlockedReason = ""; }

            if (busy) { s.CanCheckTrayUpdate = false; s.CheckTrayUpdateBlockedReason = Strings.ReasonCheckTrayBusy; }
            else if (_selfUpdate == null)
            {
                s.CanCheckTrayUpdate = false;
                s.CheckTrayUpdateBlockedReason = Strings.UpdateTrayPlanMissing;
            }
            else { s.CanCheckTrayUpdate = true; s.CheckTrayUpdateBlockedReason = ""; }

            // ----- Шаг 3: цепочка -----
            if (busy) { s.CanRunChain = false; s.RunChainBlockedReason = Strings.ChainDisabledReasonBusy; }
            else if (!s.Configured || _chain == null)
            {
                s.CanRunChain = false;
                s.RunChainBlockedReason = Strings.ChainDisabledReasonNotConfigured;
            }
            else { s.CanRunChain = true; s.RunChainBlockedReason = ""; }

            bool chainRunning = _busyKind == OperationKind.Chain;
            s.ChainRunning = chainRunning;
            s.ChainStep = _chainStep;
            s.ChainCancelPending = _chainCancelRequested;
            s.ChainSummary = _chainSummary ?? "";
            if (chainRunning)
            {
                s.ChainProgressText = _chainCancelRequested ? Strings.ChainCancelPending : (_chainStepText ?? "");
                if (_chainCancelRequested)
                {
                    s.CanCancelChain = false;
                    s.CancelChainBlockedReason = Strings.ChainCancelPending;
                }
                else
                {
                    s.CanCancelChain = true;
                    s.CancelChainBlockedReason = "";
                }
            }
            else
            {
                s.ChainProgressText = "";
                s.CanCancelChain = false;
                s.CancelChainBlockedReason = Strings.ChainCancelNotAvailable;
            }

            // ----- Шаг 4: ход и отмена комбинированного автоподбора -----
            bool autoSelectRunning = _busyKind == OperationKind.AutoSelect ||
                (_busyKind == OperationKind.StartupAutoFlow && !string.IsNullOrEmpty(_autoSelectProgress));
            s.AutoSelectRunning = autoSelectRunning;
            s.AutoSelectCancelPending = _autoSelectCancelRequested;
            if (autoSelectRunning)
            {
                string progress = _autoSelectProgress ?? "";
                s.AutoSelectProgressText = progress.Length == 0 ? ""
                    : (progress + " · " + StatusEvaluator.FormatElapsed(s.BusyElapsed));
                if (_autoSelectCancelRequested)
                {
                    s.CanCancelAutoSelect = false;
                    s.CancelAutoSelectBlockedReason = Strings.AutoSelectCancelPending;
                }
                else
                {
                    s.CanCancelAutoSelect = true;
                    s.CancelAutoSelectBlockedReason = "";
                }
            }
            else
            {
                s.AutoSelectProgressText = "";
                s.CanCancelAutoSelect = false;
                s.CancelAutoSelectBlockedReason = Strings.AutoSelectCancelNotAvailable;
            }

            StatusEvaluator.Evaluate(s);
            _state = s;
            EventHandler handler = StateChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        private static bool SafeDirectoryExists(string path)
        {
            try { return Directory.Exists(path); }
            catch (Exception) { return false; }
        }

        private static TimeSpan MaxZero(TimeSpan value)
        {
            return value < TimeSpan.Zero ? TimeSpan.Zero : value;
        }

        public void RefreshConfigs()
        {
            if (_busyKind != OperationKind.None) return;
            ReloadConfigsCore();
            RefreshActiveMatching();
            RebuildState();
        }

        public void RefreshLight()
        {
            RefreshLight(false);
        }

        /// <summary>
        /// background=true — тик скрытого окна без операции: кэши WMI/service/hosts длиннее,
        /// состояние пересобирается только при реальном изменении данных.
        /// </summary>
        public void RefreshLight(bool background)
        {
            if (_busyKind != OperationKind.None) return;
            if (!background)
            {
                RefreshRaw(false, false, false, false);
                RefreshActiveMatching();
                EnsureBypassConsoleHidden();
                RebuildState();
                return;
            }
            string before = BackgroundDataSignature();
            RefreshRaw(false, false, false, true);
            RefreshActiveMatching();
            EnsureBypassConsoleHidden();
            if (string.Equals(before, BackgroundDataSignature(), StringComparison.Ordinal)) return;
            RebuildState();
        }

        public void RefreshNow()
        {
            if (_busyKind != OperationKind.None) return;
            ReloadConfigsCore();
            RefreshAutostartCore();
            RefreshRaw(true, true, true);
            RefreshActiveMatching();
            // 1.1.0: ручное «Обновить» — это проверка; напоминание о hosts снова уместно.
            _hostsPromptDismissed = false;
            RebuildState();
        }

        /// <summary>Перед открытием меню: свежие ALT, процессы, служба, сеть и hosts (как при открытии окна).</summary>
        public void RefreshBeforeMenu()
        {
            if (_busyKind != OperationKind.None) return;
            ReloadConfigsCore();
            RefreshRaw(true, true, true);
            RefreshActiveMatching();
            EnsureBypassConsoleHidden();
            RebuildState();
        }

        public void TickBusy()
        {
            if (_busyKind == OperationKind.None) return;
            RebuildState();
        }

        public bool SelectConfig(string name)
        {
            if (_busyKind != OperationKind.None) return false;
            ReloadConfigsCore();
            RefreshActiveMatching();
            RebuildState();
            if (!_state.CanSelectConfig) return false;
            string found = FlowsealConfigs.FindIgnoreCase(_configs, name);
            if (found == null) return false;
            if (string.Equals(found, _selectedConfig, StringComparison.Ordinal)) return true;
            // 0.5.0: ручной выбор другого ALT при закреплённом — спросить «Сменить закреплённый ALT?».
            string pinned = FlowsealConfigs.FindIgnoreCase(_configs, _settings == null ? "" : _settings.PinnedConfig);
            if (pinned != null && !string.Equals(pinned, found, StringComparison.OrdinalIgnoreCase))
            {
                bool confirmed = false;
                try
                {
                    Func<string, bool> handler = PinnedChangeConfirmation;
                    confirmed = handler != null && handler(found);
                }
                catch (Exception) { confirmed = false; }
                if (!confirmed) return false;
            }
            if (!ApplyChange(x =>
            {
                if (pinned != null) x.PinnedConfig = found;
                x.SelectedConfig = found;
            })) return false;
            if (pinned != null) LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.PinnedLogSetFormat, found));
            _selectedConfig = found;
            _flowNotice = "";
            LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.ConfigSelectedLogFormat, found));
            RebuildState();
            return true;
        }

        // ======================= 0.5.0: ручная фиксация ALT (pin) =======================

        private string ResolvePinned()
        {
            if (_settings == null) return "";
            string raw = (_settings.PinnedConfig ?? "").Trim();
            if (raw.Length == 0) return "";
            return FlowsealConfigs.FindIgnoreCase(_configs, raw) ?? raw;
        }

        private string FindPinnedValid()
        {
            if (_settings == null) return "";
            return FlowsealConfigs.FindIgnoreCase(_configs, _settings.PinnedConfig) ?? "";
        }

        public bool SetPinnedConfig(string name)
        {
            if (_busyKind != OperationKind.None) return false;
            ReloadConfigsCore();
            RefreshActiveMatching();
            string found = _configured ? FlowsealConfigs.FindIgnoreCase(_configs, name) : null;
            if (found == null)
            {
                RebuildState();
                return false;
            }
            if (!ApplyChange(x => x.PinnedConfig = found)) return false;
            _flowNotice = "";
            LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.PinnedLogSetFormat, found));
            RebuildState();
            return true;
        }

        public bool ClearPinnedConfig()
        {
            if (_busyKind != OperationKind.None) return false;
            ReloadConfigsCore();
            if (_settings != null && !string.IsNullOrEmpty(_settings.PinnedConfig))
            {
                if (!ApplyChange(x => x.PinnedConfig = "")) return false;
                _flowNotice = "";
                LogFiles.AppendAppLog(LogDirectory, Strings.PinnedLogCleared);
            }
            RebuildState();
            return true;
        }

        public IList<string> GetRunningDiscordChannels()
        {
            return _discord.GetRunningChannels();
        }

        public string GetLatestEngineLogPath()
        {
            return _engineHost.GetLatestEngineLogPath();
        }

        private void BeginBusy(OperationKind kind, string title)
        {
            _busyKind = kind;
            _busyTitle = title ?? "";
            _busyStartedUtc = _utcNow();
            _lastEngineLine = "";
            RebuildState();
        }

        private void EndBusy()
        {
            _busyKind = OperationKind.None;
            _busyTitle = "";
            _lastEngineLine = "";
        }

        private void PostToUi(Action action)
        {
            if (_uiContext != null)
            {
                _uiContext.Post(delegate { action(); }, null);
            }
            else
            {
                action();
            }
        }

        private void RaiseCompleted(OperationOutcome outcome)
        {
            EventHandler<OperationOutcomeEventArgs> handler = OperationCompleted;
            if (handler != null) handler(this, new OperationOutcomeEventArgs(outcome));
        }

        public bool TryStartLaunchAlt()
        {
            if (_busyKind != OperationKind.None) return false;
            ReloadConfigsCore();
            RefreshRaw(true, false, false);
            RefreshActiveMatching();
            RebuildState();
            if (!_state.CanStart) return false;

            string dir = _settings.ZapretDir;
            string config = _selectedConfig;
            // 0.5.0: «Запустить» при закреплённом ALT и выбранном другом — спросить и перезакрепить.
            string pinnedValid = FindPinnedValid();
            if (pinnedValid.Length > 0 && !string.Equals(pinnedValid, config, StringComparison.OrdinalIgnoreCase))
            {
                bool confirmed = false;
                try
                {
                    Func<string, bool> handler = PinnedChangeConfirmation;
                    confirmed = handler != null && handler(config);
                }
                catch (Exception) { confirmed = false; }
                if (!confirmed) return false;
                if (!ApplyChange(x => x.PinnedConfig = config)) return false;
                LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.PinnedLogSetFormat, config));
            }
            _flowNotice = "";
            List<int> beforePids = _snapshot.Processes.Select(p => p.Pid).OrderBy(p => p).ToList();

            BeginBusy(OperationKind.LaunchAlt, string.Format(Strings.OpLaunchFormat, config));
            ThreadPool.QueueUserWorkItem(delegate
            {
                EngineRunResult result;
                try
                {
                    result = _engineHost.Run(EngineCommands.LaunchAlt(dir, config),
                        delegate (string line) { _lastEngineLine = line ?? ""; });
                }
                catch (Exception ex)
                {
                    result = new EngineRunResult();
                    result.Started = false;
                    result.ExitCode = -1;
                    result.LaunchError = ex.Message;
                    result.LogPath = "";
                    result.FinishedAtUtc = _utcNow();
                }
                PostToUi(delegate { CompleteLaunch(config, beforePids, result); });
            });
            return true;
        }

        private void CompleteLaunch(string config, List<int> beforePids, EngineRunResult result)
        {
            if (result == null)
            {
                result = new EngineRunResult();
                result.Started = false;
                result.ExitCode = -1;
                result.LaunchError = "нет результата";
            }

            LastEngineInfo info = new LastEngineInfo();
            info.Kind = OperationKind.LaunchAlt;
            info.DisplayName = string.Format(Strings.OperationLaunchDisplayFormat, config);
            info.AtLocal = _utcNow().ToLocalTime();
            info.Started = result.Started;
            info.ExitCode = result.Started ? (int?)result.ExitCode : null;
            info.LogPath = result.LogPath ?? "";
            info.LaunchError = result.LaunchError ?? "";
            _lastEngine = info;
            _lastLaunch = info;

            RefreshRaw(true, true, true);

            List<int> afterPids = _snapshot.Processes.Select(p => p.Pid).OrderBy(p => p).ToList();
            bool pidChanged = !SetEquals(beforePids, afterPids);
            bool claimed = false;
            string activeSaveError = "";
            if (pidChanged && _snapshot.Kind == BypassKind.RunningManual && _snapshot.Processes.Count == 1)
            {
                ActiveRun run = new ActiveRun();
                run.Config = config;
                run.Source = "manual";
                run.StartedAtUtc = _utcNow();
                foreach (BypassProcessInfo process in _snapshot.Processes)
                {
                    ActiveProcessInfo item = new ActiveProcessInfo();
                    item.Name = process.Name;
                    item.Pid = process.Pid;
                    item.StartTimeUtc = process.StartTimeUtc;
                    run.Processes.Add(item);
                }
                try
                {
                    _activeStore.Save(run);
                    _active = run;
                    _previousActiveFileExists = true;
                    claimed = true;
                }
                catch (Exception ex)
                {
                    activeSaveError = ex.Message;
                    _active = null;
                    _previousActiveFileExists = File.Exists(_activeStore.FilePath);
                }
            }
            if (!claimed) RefreshActiveMatching();
            RecordLaunchedBypassAndHide(result.Started && pidChanged);
            // Прежние результаты проверок относились к другому запуску — до новой проверки они устарели.
            if (_probeResults != null) _probeStale = true;

            EndBusy();
            RebuildState();

            bool conflictOrService = _snapshot.Kind == BypassKind.Conflict || _snapshot.Kind == BypassKind.ServiceManaged;
            string startupHint = _state == null ? "" : (_state.StartupHint ?? "");
            string startupReason = _state == null ? "" : (_state.StartupReason ?? "");
            OperationOutcome outcome = OutcomeBuilder.BuildLaunch(result, config, pidChanged, claimed,
                _snapshot.Processes.Count, conflictOrService, activeSaveError, startupHint, startupReason);
            LogFiles.AppendAppLog(LogDirectory, FormatEngineResultLog("запуск ALT", result, _snapshot.Processes.Count));
            if ((!result.Started || (result.ExitCode != 0 && result.ExitCode != 2)) && !string.IsNullOrEmpty(startupHint))
                LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.LaunchStartupDiagLogFormat, startupReason, startupHint));
            if (result.Started && (result.ExitCode == 0 || result.ExitCode == 2) && ShouldAutoProbeAfterLaunch()) RequestAutoProbe();
            RaiseCompleted(outcome);
        }

        /// <summary>Автопроверка после запуска/автоподбора: только живой одиночный ручной bypass.</summary>
        private bool ShouldAutoProbeAfterLaunch()
        {
            return _snapshot != null && _snapshot.Kind == BypassKind.RunningManual
                && _snapshot.Processes.Count > 0 && _configured;
        }

        private static bool SetEquals(List<int> a, List<int> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) return false;
            return true;
        }

        public bool TryStopBypass()
        {
            if (_busyKind != OperationKind.None) return false;
            RefreshRaw(true, false, false);
            RefreshActiveMatching();
            RebuildState();
            if (!_state.CanStop) return false;

            BeginBusy(OperationKind.Stop, Strings.OpStop);
            ThreadPool.QueueUserWorkItem(delegate
            {
                StopResult result;
                try { result = _stopper.StopManual(); }
                catch (Exception ex)
                {
                    result = new StopResult();
                    result.Kind = StopResultKind.Error;
                    result.Error = ex.Message;
                }
                PostToUi(delegate { CompleteStop(result); });
            });
            return true;
        }

        private void CompleteStop(StopResult result)
        {
            if (result == null)
            {
                result = new StopResult();
                result.Kind = StopResultKind.Error;
                result.Error = "нет результата";
            }
            if (result.Kind == StopResultKind.Stopped)
            {
                _activeStore.Clear();
                _active = null;
                _ownedBypass = null;
                _previousActiveFileExists = false;
                // После остановки автопроверка не запускается; прежние результаты помечаются устаревшими.
                if (_probeResults != null) _probeStale = true;
            }
            RefreshRaw(true, false, false);
            RefreshActiveMatching();
            EndBusy();
            RebuildState();

            OperationOutcome outcome = OutcomeBuilder.BuildStop(result);
            LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.StopResultLogFormat, result.Kind,
                result.KilledPids.Count, result.RemainingPids.Count, result.ServiceName ?? "", result.Error ?? ""));
            RaiseCompleted(outcome);
        }

        public bool TryRestartDiscord()
        {
            if (_busyKind != OperationKind.None) return false;
            BeginBusy(OperationKind.RestartDiscord, Strings.OpRestartDiscord);
            ThreadPool.QueueUserWorkItem(delegate
            {
                DiscordRestartResult result;
                try { result = _discord.RestartRunning(); }
                catch (Exception ex)
                {
                    result = new DiscordRestartResult();
                    result.StartErrors["*"] = ex.Message;
                }
                PostToUi(delegate { CompleteRestartDiscord(result); });
            });
            return true;
        }

        private void CompleteRestartDiscord(DiscordRestartResult result)
        {
            EndBusy();
            RebuildState();
            OperationOutcome outcome = OutcomeBuilder.BuildDiscord(result);
            LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.DiscordResultLogFormat,
                string.Join(",", result.RunningChannels.ToArray()),
                string.Join(",", result.RestartedChannels.ToArray()),
                string.Join(",", result.MissingUpdaterChannels.ToArray()),
                result.StartErrors.Count.ToString()));
            RaiseCompleted(outcome);
        }

        public bool TryRemovePins()
        {
            if (_busyKind != OperationKind.None) return false;
            ReloadConfigsCore();
            RefreshRaw(true, true, false);
            RefreshActiveMatching();
            RebuildState();
            if (!_state.CanRemovePins) return false;

            BeginBusy(OperationKind.RemovePins, Strings.OpRemovePins);
            ThreadPool.QueueUserWorkItem(delegate
            {
                EngineRunResult result;
                try
                {
                    result = _engineHost.Run(EngineCommands.RemovePins(),
                        delegate (string line) { _lastEngineLine = line ?? ""; });
                }
                catch (Exception ex)
                {
                    result = new EngineRunResult();
                    result.Started = false;
                    result.ExitCode = -1;
                    result.LaunchError = ex.Message;
                    result.LogPath = "";
                    result.FinishedAtUtc = _utcNow();
                }
                PostToUi(delegate { CompleteRemovePins(result); });
            });
            return true;
        }

        private void CompleteRemovePins(EngineRunResult result)
        {
            if (result == null)
            {
                result = new EngineRunResult();
                result.Started = false;
                result.ExitCode = -1;
                result.LaunchError = "нет результата";
            }

            LastEngineInfo info = new LastEngineInfo();
            info.Kind = OperationKind.RemovePins;
            info.DisplayName = Strings.OperationRemoveDisplay;
            info.AtLocal = _utcNow().ToLocalTime();
            info.Started = result.Started;
            info.ExitCode = result.Started ? (int?)result.ExitCode : null;
            info.LogPath = result.LogPath ?? "";
            info.LaunchError = result.LaunchError ?? "";
            _lastEngine = info;

            RefreshRaw(true, true, true);
            RefreshActiveMatching();
            EndBusy();
            RebuildState();

            OperationOutcome outcome = OutcomeBuilder.BuildRemove(result, _hosts != null && _hosts.HasBlock);
            LogFiles.AppendAppLog(LogDirectory, FormatEngineResultLog("удаление пинов", result, _snapshot.Processes.Count));
            RaiseCompleted(outcome);
        }

        // ======================= 1.1.0: диагностика и починка hosts =======================

        /// <summary>Пора ли UI показать диалог «Найдены записи в hosts… Исправить?» (один раз до следующей проверки).</summary>
        public bool IsHostsPromptPending
        {
            get
            {
                if (_settings == null || _settings.HostsReminderDisabled || _hostsPromptDismissed) return false;
                if (_busyKind != OperationKind.None) return false;
                return _hosts != null && _hosts.Available && _hosts.HasProblems;
            }
        }

        /// <summary>Ответ пользователя на напоминание о hosts: «Да»/«Нет» и галочка «больше не напоминать».</summary>
        public void AnswerHostsPrompt(bool fix, bool disableReminders)
        {
            _hostsPromptDismissed = true;
            bool muted = _settings != null && _settings.HostsReminderDisabled;
            // 1.2.1: сначала сохраняем копию настроек, публикуем состояние только после успешной записи.
            if (disableReminders && _settings != null && !_settings.HostsReminderDisabled)
            {
                AppSettings next = _settings.Copy();
                next.HostsReminderDisabled = true;
                try
                {
                    _settingsStore.Save(next);
                    _settings = next;
                    _hostsReminderError = "";
                    muted = true;
                    LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.HostsReminderToggleLogFormat, "отключены"));
                }
                catch (Exception ex)
                {
                    string error = string.Format(Strings.HostsReminderSaveErrorFormat, ex.Message);
                    _hostsReminderError = error;
                    LogFiles.AppendAppLog(LogDirectory, error);
                }
            }
            HostsBlockStatus h = _hosts ?? new HostsBlockStatus();
            LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.HostsPromptAnswerLogFormat,
                fix ? Strings.HostsPromptFixYes : Strings.HostsPromptFixNo,
                muted ? Strings.HostsPromptMutedSuffix : "",
                string.Format(Strings.HostsProblemsDetailFormat, h.RawGithubCount, h.YtimgPinCount)));
            RebuildState();
        }

        public bool TrySetAutoSelectIncludeYoutube(bool enabled)
        {
            if (_busyKind != OperationKind.None || _settings == null) return false;
            AppSettings next = _settings.Copy();
            next.AutoSelectIncludeYoutube = enabled;
            try { _settingsStore.Save(next); }
            catch (Exception ex)
            {
                _autoSelectYoutubeError = string.Format(Strings.AutoSelectYoutubeSaveError, ex.Message);
                LogFiles.AppendAppLog(LogDirectory, _autoSelectYoutubeError);
                RebuildState();
                return false;
            }
            _settings = next;
            _autoSelectYoutubeError = "";
            RebuildState();
            return true;
        }

        /// <summary>1.1.0: настройка «Больше не напоминать о hosts» (settings.json, schema 1).</summary>
        public bool TrySetHostsReminderDisabled(bool disabled)
        {
            if (_busyKind != OperationKind.None) return false;
            if (_settings == null) return false;
            if (_settings.HostsReminderDisabled == disabled)
            {
                _hostsPromptDismissed = true;
                _hostsReminderError = "";
                RebuildState();
                return true;
            }
            // 1.2.1: сохраняем копию до публикации; при сбое состояние не меняется, ошибка возвращается в UI,
            // а повторный вызов с тем же значением снова пробует записать на диск.
            AppSettings next = _settings.Copy();
            next.HostsReminderDisabled = disabled;
            try
            {
                _settingsStore.Save(next);
            }
            catch (Exception ex)
            {
                string error = string.Format(Strings.HostsReminderSaveErrorFormat, ex.Message);
                _hostsReminderError = error;
                LogFiles.AppendAppLog(LogDirectory, error);
                RebuildState();
                return false;
            }
            _settings = next;
            _hostsReminderError = "";
            LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.HostsReminderToggleLogFormat,
                disabled ? "отключены" : "включены"));
            // Переключение в настройках не вызывает немедленный диалог; напомним при следующем запуске/проверке.
            _hostsPromptDismissed = true;
            RebuildState();
            return true;
        }

        /// <summary>
        /// 1.1.0: починка hosts только после «Да»: удаляет найденные проблемные строки вне блока движка
        /// и строго до изменения сохраняет резервную копию hosts.bak-YYYYMMDD-HHMMSS рядом с hosts.
        /// </summary>
        public bool TryFixHosts()
        {
            if (_busyKind != OperationKind.None) return false;
            RefreshRaw(true, true, false);
            RebuildState();
            if (!_state.CanFixHosts) return false;

            HostsBlockStatus before = _hosts ?? new HostsBlockStatus();
            int rawCount = before.RawGithubCount;
            int pinCount = before.YtimgPinCount;
            BeginBusy(OperationKind.FixHosts, Strings.OpFixHosts);
            HostsFixResult result;
            try { result = HostsRepair.Fix(_hostsInspector.HostsPath, _utcNow().ToLocalTime()); }
            catch (Exception ex)
            {
                result = new HostsFixResult();
                result.Error = ex.Message ?? "";
            }

            OperationOutcome outcome = new OperationOutcome();
            outcome.Kind = OperationKind.FixHosts;
            if (result.Ok)
            {
                LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.HostsFixLogFormat,
                    result.RemovedCount, rawCount, pinCount, result.BackupPath ?? "",
                    string.Join(" | ", result.RemovedLines.ToArray())));
                outcome.Title = Strings.HostsFixSuccessTitle;
                outcome.Message = string.Format(Strings.HostsFixSuccessFormat, result.RemovedCount, result.BackupPath ?? "");
            }
            else
            {
                LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.HostsFixErrorLogFormat, result.Error ?? ""));
                outcome.IsError = true;
                outcome.Title = Strings.HostsFixErrorTitle;
                outcome.Message = string.Format(Strings.HostsFixErrorMessageFormat, result.Error ?? "");
            }

            RefreshRaw(true, true, false);
            EndBusy();
            RebuildState();
            RaiseCompleted(outcome);
            return true;
        }

        /// <summary>1.1.0: ручной откат — вернуть hosts из последней резервной копии hosts.bak-*.</summary>
        public bool TryRestoreHostsBackup()
        {
            if (_busyKind != OperationKind.None) return false;
            RefreshRaw(true, true, false);
            RebuildState();
            if (!_state.CanRestoreHosts) return false;

            BeginBusy(OperationKind.RestoreHosts, Strings.OpRestoreHosts);
            HostsFixResult result;
            try { result = HostsRepair.RestoreLatest(_hostsInspector.HostsPath); }
            catch (Exception ex)
            {
                result = new HostsFixResult();
                result.Error = ex.Message ?? "";
            }

            OperationOutcome outcome = new OperationOutcome();
            outcome.Kind = OperationKind.RestoreHosts;
            if (result.Ok)
            {
                LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.HostsRestoreLogFormat, result.RestoredFrom ?? ""));
                outcome.Title = Strings.HostsRestoreSuccessTitle;
                outcome.Message = string.Format(Strings.HostsRestoreSuccessFormat, result.RestoredFrom ?? "");
            }
            else
            {
                LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.HostsRestoreErrorLogFormat, result.Error ?? ""));
                outcome.IsError = true;
                outcome.Title = Strings.HostsRestoreErrorTitle;
                outcome.Message = string.Format(Strings.HostsFixErrorMessageFormat, result.Error ?? "");
            }

            RefreshRaw(true, true, false);
            EndBusy();
            RebuildState();
            RaiseCompleted(outcome);
            return true;
        }

        /// <summary>
        /// 1.1.0: «Обновить hosts Flowseal» — штатный движок в режиме «только hosts»
        /// (-NoLaunch -NoRestartDiscord -NoPrompt): без запуска обхода и без перезапуска Discord.
        /// </summary>
        public bool TryRefreshFlowsealHosts()
        {
            if (_busyKind != OperationKind.None) return false;
            RefreshRaw(true, true, false);
            RebuildState();
            if (!_state.CanUpdateHostsFlowseal) return false;

            BeginBusy(OperationKind.UpdateHostsFlowseal, Strings.OpUpdateHostsFlowseal);
            ThreadPool.QueueUserWorkItem(delegate
            {
                EngineRunResult result;
                try
                {
                    result = _engineHost.Run(EngineCommands.UpdateHosts(),
                        delegate (string line) { _lastEngineLine = line ?? ""; });
                }
                catch (Exception ex)
                {
                    result = new EngineRunResult();
                    result.Started = false;
                    result.ExitCode = -1;
                    result.LaunchError = ex.Message;
                    result.LogPath = "";
                    result.FinishedAtUtc = _utcNow();
                }
                PostToUi(delegate { CompleteRefreshFlowsealHosts(result); });
            });
            return true;
        }

        private void CompleteRefreshFlowsealHosts(EngineRunResult result)
        {
            if (result == null)
            {
                result = new EngineRunResult();
                result.Started = false;
                result.ExitCode = -1;
                result.LaunchError = "нет результата";
            }

            LastEngineInfo info = new LastEngineInfo();
            info.Kind = OperationKind.UpdateHostsFlowseal;
            info.DisplayName = Strings.OperationUpdateHostsDisplay;
            info.AtLocal = _utcNow().ToLocalTime();
            info.Started = result.Started;
            info.ExitCode = result.Started ? (int?)result.ExitCode : null;
            info.LogPath = result.LogPath ?? "";
            info.LaunchError = result.LaunchError ?? "";
            _lastEngine = info;

            // 1.2.0 (S03): после штатного обновления hosts перепроверяем свежесть IP заново.
            _hostsFreshness = new HostsFreshnessResult();
            _hostsFreshnessIp = "";
            _lastHostsFreshnessUtc = DateTime.MinValue;
            RefreshRaw(true, true, false);
            RefreshActiveMatching();
            EndBusy();
            RebuildState();

            string vpnAdapter = "";
            if (_network != null && _network.Kind == NetworkStatusKind.VpnDefault)
                vpnAdapter = string.IsNullOrEmpty(_network.AdapterNames) ? "VPN/TUN" : _network.AdapterNames;
            OperationOutcome outcome = OutcomeBuilder.BuildHostsUpdate(result, vpnAdapter);
            LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.HostsUpdateLogFormat,
                FormatEngineResultLog("обновление hosts", result, _snapshot.Processes.Count)));
            string failureReason = OutcomeBuilder.DescribeHostsUpdateFailureForLog(result, vpnAdapter);
            if (failureReason.Length > 0) LogFiles.AppendAppLog(LogDirectory, failureReason);
            RaiseCompleted(outcome);
        }

        // ======================= Шаг 2: проверки, автоподбор, проверка обновлений =======================

        /// <summary>Проверка Discord-медиа и YouTube по кнопке. Во время другой операции недоступна.</summary>
        public bool TryProbe()
        {
            if (_busyKind != OperationKind.None) return false;
            RefreshRaw(true, true, false);
            RefreshActiveMatching();
            _hostsPromptDismissed = false;
            RebuildState();
            if (!_state.CanProbe) return false;
            StartProbe();
            return true;
        }

        /// <summary>Автоматическая проверка после старта трея (вызывается UI-таймером через 2 с).</summary>
        public bool TryAutoProbeOnStartup()
        {
            if (_busyKind != OperationKind.None) return false;
            if (!_configured) return false;
            RefreshRaw(true, true, false);
            RefreshActiveMatching();
            _hostsPromptDismissed = false;
            RebuildState();
            if (!_state.CanProbe) return false;
            StartProbe();
            return true;
        }

        private void RequestAutoProbe()
        {
            EventHandler handler = AutoProbeRequested;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        private void StartProbe()
        {
            BeginBusy(OperationKind.CheckDiscordYoutube, Strings.OpProbe);
            ThreadPool.QueueUserWorkItem(delegate
            {
                ProbeResults results;
                try { results = _probe.Run(); }
                catch (Exception ex) { results = ProbeResults.InternalError(ex.Message); }
                if (results == null) results = ProbeResults.InternalError("нет результата");
                PostToUi(delegate { CompleteProbe(results); });
            });
        }

        private void CompleteProbe(ProbeResults results)
        {
            if (results == null) results = ProbeResults.InternalError("нет результата");
            if (results.SkippedBusy)
            {
                EndBusy();
                RebuildState();
                return;
            }
            _probeResults = results;
            _probeStale = false;
            _probeHadBypass = _snapshot != null && _snapshot.Processes.Count > 0;
            // 0.6.4: «Проверить» с OK для живого ALT, совпадающего с active.json (запущен этим треем):
            // подтверждаем запуск сессии без движка (без «не подтверждён»).
            if (IsAdoptedProbeOk(results) && !IsLaunchKindInfo(_lastLaunch))
            {
                string liveConfig = ActiveLiveConfig();
                if (liveConfig != null) MarkAdoptedLiveLaunch(liveConfig, ActiveSourceIsAuto());
            }
            EndBusy();
            RebuildState();
        }

        /// <summary>
        /// Комбинированный автоподбор (шаг 4): кандидат движка (без -Config), проверка Discord+YouTube;
        /// при Discord OK и YouTube не OK — перебор остальных ALT в естественном порядке.
        /// </summary>
        public bool TryAutoSelect()
        {
            if (_busyKind != OperationKind.None) return false;
            ReloadConfigsCore();
            RefreshRaw(true, false, false);
            RefreshActiveMatching();
            RebuildState();
            if (!_state.CanAutoSelect) return false;

            // 0.5.0: явный автоподбор при закреплённом ALT — спросить «Снять закрепление и подобрать?».
            string pinnedValid = FindPinnedValid();
            if (pinnedValid.Length > 0)
            {
                bool confirmed = false;
                try
                {
                    Func<string, bool> handler = PinnedAutoSelectConfirmation;
                    confirmed = handler != null && handler(pinnedValid);
                }
                catch (Exception) { confirmed = false; }
                if (!confirmed) return false;
                if (!ApplyChange(x => x.PinnedConfig = "")) return false;
                LogFiles.AppendAppLog(LogDirectory, Strings.PinnedLogCleared);
                RebuildState();
            }
            _flowNotice = "";

            string dir = _settings.ZapretDir;
            List<int> beforePids = _snapshot.Processes.Select(p => p.Pid).OrderBy(p => p).ToList();
            _autoSelectCancelRequested = false;
            bool includeYoutube = _settings.AutoSelectIncludeYoutube;
            _autoSelectProgress = includeYoutube ? Strings.AutoSelectProgressCandidate : Strings.DiscordCandidate;

            BeginBusy(OperationKind.AutoSelect, Strings.OpAutoSelect);
            ThreadPool.QueueUserWorkItem(delegate
            {
                AutoSelectFlowResult flowResult;
                try
                {
                    AutoSelectFlow flow = new AutoSelectFlow(_engineHost, _probe,
                        delegate { return _monitor.GetBypassSnapshot(true); },
                        _localAppData, LogDirectory, dir,
                        delegate (string line) { _lastEngineLine = line ?? ""; },
                        delegate (int idx, int total, string name)
                        {
                            _autoSelectProgress = string.Format(includeYoutube ? Strings.AutoSelectProgressFormat : Strings.DiscordProgress, idx, total, name);
                            PostToUi(delegate { if (_busyKind == OperationKind.AutoSelect) RebuildState(); });
                        },
                        delegate { return _autoSelectCancelRequested; },
                        _utcNow, includeYoutube);
                    flowResult = flow.Run(beforePids);
                }
                catch (Exception ex)
                {
                    flowResult = new AutoSelectFlowResult();
                    EngineRunResult none = new EngineRunResult();
                    none.Started = false;
                    none.ExitCode = -1;
                    none.LaunchError = ex.Message ?? "";
                    none.LogPath = "";
                    none.FinishedAtUtc = _utcNow();
                    flowResult.Outcome = AutoSelectFlowOutcome.EarlyEngineFailure;
                    flowResult.FirstResult = none;
                    flowResult.EngineResult = none;
                }
                PostToUi(delegate { CompleteAutoSelect(beforePids, flowResult); });
            });
            return true;
        }

        /// <summary>Рабочий поток прерывает попытку и при необходимости восстанавливает первый ALT.</summary>
        public bool TryCancelAutoSelect()
        {
            if (!_state.AutoSelectRunning || _autoSelectCancelRequested) return false;
            _autoSelectCancelRequested = true;
            LogFiles.AppendAppLog(LogDirectory, Strings.AutoSelectLogCancel);
            RebuildState();
            return true;
        }

        private string ClaimAutoConfig(string config)
        {
            string found = FlowsealConfigs.FindIgnoreCase(_configs, config);
            if (found == null) return "конфиг не найден";
            if (_settings == null || SaveChange(x => x.SelectedConfig = found))
                _selectedConfig = found;
            ActiveRun run = new ActiveRun();
            run.Config = found;
            run.Source = "auto";
            run.StartedAtUtc = _utcNow();
            foreach (BypassProcessInfo process in _snapshot.Processes)
            {
                ActiveProcessInfo item = new ActiveProcessInfo();
                item.Name = process.Name;
                item.Pid = process.Pid;
                item.StartTimeUtc = process.StartTimeUtc;
                run.Processes.Add(item);
            }
            try
            {
                _activeStore.Save(run);
                _active = run;
                _previousActiveFileExists = true;
                return "";
            }
            catch (Exception ex)
            {
                _active = null;
                _previousActiveFileExists = File.Exists(_activeStore.FilePath);
                return ex.Message ?? "ошибка";
            }
        }

        private void CompleteAutoSelect(List<int> beforePids, AutoSelectFlowResult flow)
        {
            if (flow == null)
            {
                flow = new AutoSelectFlowResult();
                EngineRunResult none = new EngineRunResult();
                none.Started = false;
                none.ExitCode = -1;
                none.LaunchError = "нет результата";
                none.LogPath = "";
                none.FinishedAtUtc = _utcNow();
                flow.Outcome = AutoSelectFlowOutcome.EarlyEngineFailure;
                flow.FirstResult = none;
                flow.EngineResult = none;
            }
            EngineRunResult first = flow.FirstResult ?? flow.EngineResult;
            EngineRunResult result = flow.Outcome == AutoSelectFlowOutcome.EarlyEngineFailure
                ? (flow.FirstResult ?? flow.EngineResult)
                : (flow.EngineResult ?? flow.FirstResult);
            if (result == null)
            {
                result = new EngineRunResult();
                result.Started = false;
                result.ExitCode = -1;
                result.LaunchError = "нет результата";
                result.LogPath = "";
                result.FinishedAtUtc = _utcNow();
            }
            if (first == null) first = result;

            RefreshRaw(true, true, true);
            List<int> afterPids = _snapshot.Processes.Select(p => p.Pid).OrderBy(p => p).ToList();
            bool pidChanged = !SetEquals(beforePids ?? new List<int>(), afterPids);
            string lastChoiceRaw = FlowsealConfigs.ReadLastChoice(_localAppData);
            bool conflictOrService = _snapshot.Kind == BypassKind.Conflict || _snapshot.Kind == BypassKind.ServiceManaged;

            string winner = "";
            bool configClaimed = false;
            string activeSaveError = "";
            OperationOutcome outcome;
            bool requestAutoProbe = false;
            bool hasFinalProbe = false;
            ProbeResults finalProbe = flow.RestoredFirst ? flow.Probe : flow.Probe ?? flow.FirstProbe;

            if (flow.Outcome == AutoSelectFlowOutcome.EarlyEngineFailure)
            {
                outcome = OutcomeBuilder.BuildAutoSelect(first, "", pidChanged, false, _snapshot.Processes.Count,
                    conflictOrService, "", lastChoiceRaw);
                if (first.LaunchError == Strings.AttemptTimeout) outcome.Message = Strings.AttemptTimeout + "\n" + first.LogPath;
                requestAutoProbe = first.Started && (first.ExitCode == 0 || first.ExitCode == 2) && ShouldAutoProbeAfterLaunch();
            }
            else
            {
                winner = flow.Winner ?? "";
                if (!string.IsNullOrEmpty(winner) && (!flow.RestoredFirst || flow.RestoreVerifiedDiscord))
                {
                    string found = FlowsealConfigs.FindIgnoreCase(_configs, winner);
                    if (found != null)
                    {
                        winner = found;
                        activeSaveError = ClaimAutoConfig(found);
                        configClaimed = activeSaveError.Length == 0;
                    }
                    else
                    {
                        winner = "";
                    }
                }
                hasFinalProbe = finalProbe != null;
                string log = result.LogPath ?? "";
                string logSuffix = log.Length > 0 ? "\n\nЛог: " + log : "";
                string notConfirmedMessage = activeSaveError.Length > 0
                    ? string.Format(Strings.LaunchActiveSaveFailedMessage, activeSaveError, log)
                    : string.Format(Strings.AutoSelectNoWinnerMessageFormat,
                        string.IsNullOrEmpty(lastChoiceRaw) ? Strings.AutoSelectLastChoiceEmpty : lastChoiceRaw, log);

                outcome = new OperationOutcome();
                outcome.Kind = OperationKind.AutoSelect;
                outcome.LogPath = log;
                if (flow.Outcome == AutoSelectFlowOutcome.CandidateDiscordNotOk)
                {
                    if (configClaimed)
                    {
                        outcome.Title = Strings.AutoSelectSuccessTitle;
                        outcome.Message = string.Format(Strings.AutoSelectSuccessDiscordNotOkMessageFormat, winner);
                    }
                    else
                    {
                        outcome.IsWarning = true;
                        outcome.Title = Strings.AutoSelectNotConfirmedTitle;
                        outcome.Message = notConfirmedMessage;
                    }
                }
                else if (flow.Outcome == AutoSelectFlowOutcome.Success)
                {
                    if (configClaimed)
                    {
                        outcome.Title = Strings.AutoSelectSuccessTitle;
                        outcome.Message = string.Format(_settings.AutoSelectIncludeYoutube ? Strings.AutoSelectSuccessMessageFormat
                            : Strings.DiscordSelection, winner, flow.CheckedCount, flow.TotalConfigs);
                    }
                    else
                    {
                        outcome.IsWarning = true;
                        outcome.Title = Strings.AutoSelectNotConfirmedTitle;
                        outcome.Message = notConfirmedMessage;
                    }
                }
                else if (flow.Outcome == AutoSelectFlowOutcome.DiscordOnly)
                {
                    outcome.IsWarning = true;
                    outcome.Title = Strings.AutoSelectYoutubeFailedTitle;
                    string message = flow.RestoreVerifiedDiscord
                        ? string.Format(Strings.AutoSelectYoutubeFailedMessageFormat,
                            flow.TotalConfigs, flow.CheckedNames, winner)
                        : string.Format(Strings.AutoSelectYoutubeFailedRestoreFailedMessageFormat,
                            flow.TotalConfigs, flow.CheckedNames, winner);
                    outcome.Message = message + logSuffix;
                }
                else
                {
                    outcome.IsWarning = true;
                    outcome.Title = Strings.AutoSelectCancelledTitle;
                    string names = flow.CheckedNames;
                    bool hasNames = !string.IsNullOrEmpty(names);
                    string message;
                    if (string.IsNullOrEmpty(winner))
                    {
                        message = hasNames
                            ? string.Format(Strings.AutoSelectCancelledNoWinnerFormat,
                                flow.CheckedCount, flow.TotalConfigs, names)
                            : string.Format(Strings.AutoSelectCancelledNoWinnerEmptyCheckedFormat,
                                flow.CheckedCount, flow.TotalConfigs);
                    }
                    else if (flow.RestoreVerifiedDiscord)
                    {
                        message = hasNames
                            ? string.Format(Strings.AutoSelectCancelledMessageFormat,
                                flow.CheckedCount, flow.TotalConfigs, names, winner)
                            : string.Format(Strings.AutoSelectCancelledEmptyCheckedMessageFormat,
                                flow.CheckedCount, flow.TotalConfigs, winner);
                    }
                    else
                    {
                        message = hasNames
                            ? string.Format(Strings.AutoSelectCancelledRestoreFailedMessageFormat,
                                flow.CheckedCount, flow.TotalConfigs, names, winner)
                            : string.Format(Strings.AutoSelectCancelledRestoreFailedEmptyCheckedMessageFormat,
                                flow.CheckedCount, flow.TotalConfigs, winner);
                    }
                    outcome.Message = message + logSuffix;
                }
            }

            LastEngineInfo info = new LastEngineInfo();
            info.Kind = OperationKind.AutoSelect;
            info.DisplayName = Strings.OperationAutoSelectDisplay;
            info.AtLocal = _utcNow().ToLocalTime();
            info.Started = result.Started;
            info.ExitCode = result.Started ? (int?)result.ExitCode : null;
            info.LogPath = result.LogPath ?? "";
            info.LaunchError = result.LaunchError ?? "";
            _lastEngine = info;
            _lastLaunch = info;

            if (!configClaimed) RefreshActiveMatching();
            RecordLaunchedBypassAndHide(pidChanged && result.Started);

            if (flow.Outcome == AutoSelectFlowOutcome.EarlyEngineFailure ||
                ((flow.RestoredFirst || flow.Outcome == AutoSelectFlowOutcome.Cancelled) && !flow.RestoreVerifiedDiscord))
            {
                if (_probeResults != null) _probeStale = true;
            }
            else if (hasFinalProbe)
            {
                _probeResults = finalProbe;
                _probeStale = false;
                _probeHadBypass = _snapshot != null && _snapshot.Processes.Count > 0;
            }

            _autoSelectCancelRequested = false;
            _autoSelectProgress = "";
            EndBusy();
            RebuildState();

            LogFiles.AppendAppLog(LogDirectory, FormatEngineResultLog("автоподбор", result, _snapshot.Processes.Count));
            if (configClaimed && !string.IsNullOrEmpty(winner))
                LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.ConfigSelectedLogFormat, winner));
            if (requestAutoProbe) RequestAutoProbe();
            RaiseCompleted(outcome);
        }

        // ======================= 0.5.0: автозапуск автоподбора при старте =======================

        public bool HasStartupAutoFlowRun { get { return _startupFlowRan; } }

        /// <summary>
        /// Автозапуск при старте трея (и шаг 3 цепочки): один раз за запуск, синхронно в фоне,
        /// без повторов и фоновых таймеров сети. Ветки: закреплённый → сохранённый → автоподбор.
        /// </summary>
        public bool TryStartupAutoFlow()
        {
            if (_busyKind != OperationKind.None) return false;
            if (_startupFlowRan) return false;
            // 0.6.0: при выключенном автоподключении при старте — только пассивный статус, без запуска/автоподбора.
            if (_settings == null || !_settings.AutoConnectOnStart) return false;
            if (!_configured) return false;
            ReloadConfigsCore();
            RefreshRaw(true, false, false);
            RefreshActiveMatching();
            RebuildState();
            if (!_state.CanProbe) return false;

            _startupFlowRan = true;
            _flowNotice = "";
            string dir = _settings.ZapretDir;
            string selected = _selectedConfig;
            string pinned = ResolvePinned();
            bool discordRunning = false;
            try
            {
                IList<string> channels = _discord.GetRunningChannels();
                discordRunning = channels != null && channels.Count > 0;
            }
            catch (Exception) { discordRunning = false; }

            StartupFlowRequest request = new StartupFlowRequest();
            request.PinnedConfig = pinned;
            request.SelectedConfig = selected;
            request.DiscordRunning = discordRunning;

            BeginBusy(OperationKind.StartupAutoFlow, Strings.OpStartupAutoSelect);
            ThreadPool.QueueUserWorkItem(delegate
            {
                StartupFlowResult flowResult;
                try
                {
                    StartupAutoFlow flow = new StartupAutoFlow(_engineHost, _probe,
                        delegate { return _monitor.GetBypassSnapshot(true); },
                        delegate { return _monitor.GetNetworkStatus(true); },
                        _localAppData, LogDirectory, dir,
                        delegate (string line) { _lastEngineLine = line ?? ""; },
                        delegate (int idx, int total, string name)
                        {
                            _autoSelectProgress = string.Format(_settings.AutoSelectIncludeYoutube ?
                                Strings.AutoSelectProgressFormat : Strings.DiscordProgress, idx, total, name);
                            PostToUi(delegate { if (_busyKind == OperationKind.StartupAutoFlow) RebuildState(); });
                        },
                        delegate { return _autoSelectCancelRequested; },
                        _utcNow, _settings.AutoSelectIncludeYoutube);
                    flow.AutoSelectStarting = delegate
                    {
                        _autoSelectProgress = _settings.AutoSelectIncludeYoutube ?
                            Strings.AutoSelectProgressCandidate : Strings.DiscordCandidate;
                        PostToUi(delegate { if (_busyKind == OperationKind.StartupAutoFlow) RebuildState(); });
                    };
                    flowResult = flow.Run(request,
                        delegate (string purpose)
                        {
                            return InvokeOnUi(delegate
                            {
                                Func<string, bool> handler = StartupDiscordRestartConfirmation;
                                return handler != null && handler(purpose);
                            });
                        },
                        delegate (BypassSnapshot snapshot) { return KnownManualConfigFor(snapshot, dir); },
                        delegate (BypassSnapshot snapshot) { return ResolveKnownLiveConfig(snapshot, dir, selected); });
                }
                catch (Exception ex)
                {
                    flowResult = new StartupFlowResult();
                    flowResult.Outcome = StartupFlowOutcome.AutoSelectFailed;
                    flowResult.Reason = string.Format(Strings.StartupAutoSelectFailedFormat, ex.Message ?? "");
                }
                PostToUi(delegate { CompleteStartupAutoFlow(dir, selected, flowResult); });
            });
            return true;
        }

        private static string DescribeActiveProcesses(ActiveRun run)
        {
            if (run == null || run.Processes == null || run.Processes.Count == 0) return "нет процессов";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < run.Processes.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                ActiveProcessInfo p = run.Processes[i];
                if (p != null)
                    sb.Append(p.Name ?? "").Append(" PID ").Append(p.Pid).Append(" @ ")
                      .Append(p.StartTimeUtc.ToUniversalTime().ToString("o", System.Globalization.CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        /// <summary>
        /// 0.6.3: определить конфиг живого одиночного ручного bypass: active.json (PID+время старта),
        /// иначе last-config.txt, иначе выбранный ALT. Detail объясняет, почему active.json не совпал.
        /// </summary>
        private KnownLiveConfig ResolveKnownLiveConfig(BypassSnapshot snapshot, string dir, string selectedConfig)
        {
            KnownLiveConfig info = new KnownLiveConfig();
            if (snapshot == null || snapshot.Kind != BypassKind.RunningManual
                || snapshot.Processes == null || snapshot.Processes.Count != 1)
            {
                info.Detail = "живой одиночный ручной bypass не найден";
                return info;
            }
            BypassProcessInfo proc = snapshot.Processes[0];
            List<string> configs = FlowsealConfigs.List(dir ?? "");
            if (configs.Count == 0 && _configs != null && _configs.Count > 0) configs = new List<string>(_configs);
            ActiveRun active = _active;
            string why;
            if (active == null)
            {
                why = "active.json отсутствует";
            }
            else if (ActiveRunStore.Matches(active, snapshot.Processes))
            {
                string activeConfig = FlowsealConfigs.FindIgnoreCase(configs, active.Config);
                if (activeConfig != null)
                {
                    info.Config = activeConfig;
                    info.Source = "active.json";
                    info.Detail = "active.json совпадает с живым процессом";
                    return info;
                }
                why = "в active.json конфиг «" + (active.Config ?? "") + "» не найден в папке Flowseal";
            }
            else
            {
                why = "active.json не совпадает с живым процессом (в active.json: " + DescribeActiveProcesses(active) +
                    "; сейчас: " + (proc.Name ?? "") + " PID " + proc.Pid + " @ " +
                    proc.StartTimeUtc.ToUniversalTime().ToString("o", System.Globalization.CultureInfo.InvariantCulture) + ")";
            }
            string last = FlowsealConfigs.FindIgnoreCase(configs, FlowsealConfigs.ReadLastChoice(_localAppData));
            if (last != null)
            {
                info.Config = last;
                info.Source = "last-config";
                info.Detail = why + "; конфиг определён по last-config.txt";
                return info;
            }
            string selected = FlowsealConfigs.FindIgnoreCase(configs, (selectedConfig ?? "").Trim());
            if (selected == null) selected = FlowsealConfigs.FindIgnoreCase(configs, (_selectedConfig ?? "").Trim());
            if (selected != null)
            {
                info.Config = selected;
                info.Source = "settings";
                info.Detail = why + "; конфиг определён по выбранному ALT";
                return info;
            }
            info.Detail = why + "; конфиг не определён";
            return info;
        }

        private string KnownManualConfigFor(BypassSnapshot snapshot, string dir)
        {
            return ResolveKnownLiveConfig(snapshot, dir, _selectedConfig).Config;
        }

        /// <summary>0.6.3: совпадает ли active.json с текущим живым процессом и конфигом.</summary>
        private bool ActiveMatchesLive(string config)
        {
            if (_snapshot == null || _snapshot.Kind != BypassKind.RunningManual || _snapshot.Processes == null
                || _snapshot.Processes.Count != 1) return false;
            ActiveRun active = _active;
            if (active == null || !ActiveRunStore.Matches(active, _snapshot.Processes)) return false;
            return !string.IsNullOrEmpty(config)
                && string.Equals(active.Config ?? "", config, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>0.6.4: свежая успешная проба подхваченного живого ALT: Discord OK, YouTube OK/limited.</summary>
        private static bool IsAdoptedProbeOk(ProbeResults probe)
        {
            if (probe == null || !probe.Completed || probe.SkippedBusy || probe.CheckedAtUtc == default(DateTime)) return false;
            if (probe.Discord == null || !string.Equals(probe.Discord.State, ProbeConstants.StateOk, StringComparison.Ordinal)) return false;
            if (probe.YoutubeSkipped) return true;
            if (probe.Youtube == null) return false;
            string yt = probe.Youtube.State ?? "";
            return string.Equals(yt, ProbeConstants.StateOk, StringComparison.Ordinal)
                || string.Equals(yt, ProbeConstants.StateLimited, StringComparison.Ordinal);
        }

        private static bool IsLaunchKindInfo(LastEngineInfo info)
        {
            return info != null && (info.Kind == OperationKind.LaunchAlt || info.Kind == OperationKind.AutoSelect);
        }

        private string LatestEngineLogPathSafe()
        {
            try { return GetLatestEngineLogPath() ?? ""; }
            catch (Exception) { return ""; }
        }

        /// <summary>
        /// 0.6.4: подхваченный живой ALT с успешной свежей пробой считается подтверждённым
        /// запуском этой сессии (Kind по источнику: auto → AutoSelect, иначе LaunchAlt).
        /// LastEngine не меняется: движок в этой сессии не запускался.
        /// </summary>
        private void MarkAdoptedLiveLaunch(string config, bool fromAuto)
        {
            string found = FlowsealConfigs.FindIgnoreCase(_configs ?? new List<string>(), config) ?? (config ?? "");
            LastEngineInfo info = new LastEngineInfo();
            info.Kind = fromAuto ? OperationKind.AutoSelect : OperationKind.LaunchAlt;
            info.DisplayName = fromAuto ? Strings.OperationAutoSelectDisplay
                : string.Format(Strings.OperationLaunchDisplayFormat, found);
            info.AtLocal = _utcNow().ToLocalTime();
            info.Started = true;
            info.ExitCode = 0;
            info.LogPath = LatestEngineLogPathSafe();
            info.LaunchError = "";
            _lastLaunch = info;
        }

        /// <summary>0.6.4: конфиг живого одиночного ручного bypass, совпадающий с active.json.</summary>
        private string ActiveLiveConfig()
        {
            if (_snapshot == null || _snapshot.Kind != BypassKind.RunningManual
                || _snapshot.Processes == null || _snapshot.Processes.Count != 1) return null;
            if (_active == null || !ActiveRunStore.Matches(_active, _snapshot.Processes)) return null;
            List<string> configs = _configs != null && _configs.Count > 0
                ? _configs
                : FlowsealConfigs.List(_settings == null ? "" : (_settings.ZapretDir ?? ""));
            return FlowsealConfigs.FindIgnoreCase(configs, _active.Config);
        }

        private bool ActiveSourceIsAuto()
        {
            return _active != null && string.Equals(_active.Source ?? "", "auto", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>0.6.3: строка app.log о запуске движка; при старт=False добавляет причину (LaunchError).</summary>
        private static string FormatEngineResultLog(string purpose, EngineRunResult result, int processCount)
        {
            bool started = result != null && result.Started;
            string logPath = result != null ? (result.LogPath ?? "") : "";
            string line = string.Format(Strings.EngineResultLogFormat, purpose, started,
                started ? result.ExitCode.ToString() : "нет", processCount, logPath);
            if (!started)
            {
                string error = result == null ? "" : (result.LaunchError ?? "").Trim();
                if (error.Length == 0) error = Strings.EngineLaunchErrorUnknown;
                error = error.Replace("\r", " ").Replace("\n", " ");
                line += string.Format(Strings.EngineResultErrorLogSuffixFormat, error);
            }
            return line;
        }

        private bool SaveActiveRun(string found, string source)
        {
            ActiveRun run = new ActiveRun();
            run.Config = found;
            run.Source = source ?? "manual";
            run.StartedAtUtc = _utcNow();
            foreach (BypassProcessInfo process in _snapshot.Processes)
            {
                ActiveProcessInfo item = new ActiveProcessInfo();
                item.Name = process.Name;
                item.Pid = process.Pid;
                item.StartTimeUtc = process.StartTimeUtc;
                run.Processes.Add(item);
            }
            try
            {
                _activeStore.Save(run);
                _active = run;
                _previousActiveFileExists = true;
                return true;
            }
            catch (Exception ex)
            {
                _active = null;
                _previousActiveFileExists = File.Exists(_activeStore.FilePath);
                LogFiles.AppendAppLog(LogDirectory, "Не удалось сохранить active.json: " + (ex.Message ?? ""));
                return false;
            }
        }

        private void CompleteStartupAutoFlow(string dir, string previousSelected, StartupFlowResult flow)
        {
            if (flow == null)
            {
                flow = new StartupFlowResult();
                flow.Outcome = StartupFlowOutcome.AutoSelectFailed;
                flow.Reason = string.Format(Strings.StartupAutoSelectFailedFormat, "нет результата");
            }

            // 0.5.0: при закреплённом ALT выбранным становится он (победитель автоподбора — тоже SelectedConfig).
            string wantedSelected = flow.SaveSelected ? (flow.SelectedConfig ?? "")
                : (flow.Pinned ? (flow.Config ?? "") : "");
            if (wantedSelected.Length > 0 && _settings != null)
            {
                string found = FlowsealConfigs.FindIgnoreCase(_configs, wantedSelected);
                if (found == null)
                {
                    _configs = FlowsealConfigs.List(dir);
                    found = FlowsealConfigs.FindIgnoreCase(_configs, wantedSelected);
                }
                if (found != null
                    && (!string.Equals(found, _selectedConfig, StringComparison.Ordinal)
                        || !string.Equals(found, _settings.SelectedConfig, StringComparison.Ordinal)))
                {
                    if (SaveChange(x => x.SelectedConfig = found))
                    {
                        _selectedConfig = found;
                        LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.ConfigSelectedLogFormat, found));
                    }
                }
            }

            RefreshRaw(true, true, true);
            bool claimed = false;
            string claimConfig = flow.SaveSelected && !string.IsNullOrEmpty(flow.SelectedConfig) ? flow.SelectedConfig : (flow.Config ?? "");
            if (flow.LeftLive && !string.IsNullOrEmpty(claimConfig)
                && _snapshot != null && _snapshot.Kind == BypassKind.RunningManual && _snapshot.Processes.Count == 1)
            {
                string found = FlowsealConfigs.FindIgnoreCase(_configs, claimConfig);
                if (found != null)
                {
                    if (!flow.Launched && ActiveMatchesLive(found))
                    {
                        // 0.6.3: процесс уже работал, совпадающий active.json уже есть — не перезаписываем.
                        claimed = true;
                        LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.ActiveAlreadyMatchesLogFormat, found));
                    }
                    else
                    {
                        claimed = SaveActiveRun(found, flow.AutoSelectRan ? "auto" : "manual");
                        if (claimed && !flow.Launched)
                            LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.ActiveRestoredFromLiveLogFormat, found));
                    }
                }
            }
            if (!claimed) RefreshActiveMatching();
            RecordLaunchedBypassAndHide(flow.Launched && flow.LeftLive);

            // 0.6.4: живой ALT подхвачен без запуска движка и проверка OK — подтверждённый запуск сессии.
            if (flow.LeftLive && !flow.Launched && !string.IsNullOrEmpty(claimConfig) && IsAdoptedProbeOk(flow.Probe))
                MarkAdoptedLiveLaunch(claimConfig, flow.AutoSelectRan || ActiveSourceIsAuto());

            if (flow.Launched && flow.EngineResult != null)
            {
                OperationKind kind = flow.AutoSelectRan ? OperationKind.AutoSelect : OperationKind.LaunchAlt;
                string display = flow.AutoSelectRan ? Strings.OperationAutoSelectDisplay
                    : string.Format(Strings.OperationLaunchDisplayFormat, flow.Config ?? previousSelected ?? "");
                EnsureLastEngineInfo(kind, display, flow.EngineResult);
                // И LaunchAlt, и автоподбор при старте — это свежий запуск движка (без «нет данных о запуске»).
                _lastLaunch = _lastEngine;
                LogFiles.AppendAppLog(LogDirectory, FormatEngineResultLog(
                    flow.AutoSelectRan ? "автоподбор" : "запуск ALT", flow.EngineResult, _snapshot.Processes.Count));
            }
            else if (flow.EngineResult != null)
            {
                // 0.6.3: движок вызывался, но запуск не подтверждён — причина (LaunchError) в app.log.
                LogFiles.AppendAppLog(LogDirectory, FormatEngineResultLog(
                    flow.AutoSelectRan ? "автоподбор" : "запуск ALT", flow.EngineResult, _snapshot.Processes.Count));
            }
            if (flow.Probe != null)
            {
                _probeResults = flow.Probe;
                _probeStale = false;
                _probeHadBypass = _snapshot != null && _snapshot.Processes.Count > 0;
            }
            else if (flow.Launched && _probeResults != null)
            {
                _probeStale = true;
            }

            switch (flow.Outcome)
            {
                case StartupFlowOutcome.Blocked:
                    _flowNotice = "";
                    break;
                case StartupFlowOutcome.Declined:
                case StartupFlowOutcome.AutoSelectCancelled:
                    _flowNotice = string.IsNullOrEmpty(flow.Reason) ? Strings.StartupFlowDeclinedReason : flow.Reason;
                    break;
                case StartupFlowOutcome.PinnedFailed:
                    _flowNotice = flow.Reason ?? "";
                    break;
                case StartupFlowOutcome.AutoSelectFailed:
                    _flowNotice = flow.Launched ? "" : (flow.Reason ?? "");
                    break;
                default:
                    _flowNotice = "";
                    break;
            }

            _autoSelectProgress = "";
            _autoSelectCancelRequested = false;
            EndBusy();
            RebuildState();
        }

        /// <summary>Проверка обновлений Flowseal и Zapret Tray по GitHub Releases (только проверка).</summary>
        public bool TryCheckUpdates()
        {
            if (_busyKind != OperationKind.None) return false;
            ReloadConfigsCore();
            RefreshRaw(false, false, false);
            RebuildState();
            if (!_state.CanCheckUpdates) return false;

            string dir = _settings.ZapretDir;
            BeginBusy(OperationKind.CheckUpdates, Strings.OpCheckUpdates);
            ThreadPool.QueueUserWorkItem(delegate
            {
                UpdateCheckResult result;
                try { result = _updateCheck.Check(dir); }
                catch (Exception ex) { result = UpdateCheckService.ErrorResult(ex.Message, _utcNow()); }
                if (result == null) result = UpdateCheckService.ErrorResult("нет результата", _utcNow());
                PostToUi(delegate { CompleteUpdateCheck(result); });
            });
            return true;
        }

        private void CompleteUpdateCheck(UpdateCheckResult result)
        {
            if (result == null) result = UpdateCheckService.ErrorResult("нет результата", _utcNow());
            _updateResults = result;
            EndBusy();
            RebuildState();
            OperationOutcome outcome = OutcomeBuilder.BuildUpdates(result);
            LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.UpdateLogFormat,
                result.Flowseal == null ? "" : result.Flowseal.Message,
                result.ZapretTray == null ? "" : result.ZapretTray.Message));
            RaiseCompleted(outcome);
        }

        // ======================= Шаг 3: автозапуск, обновления, цепочка =======================

        private T InvokeOnUi<T>(Func<T> func)
        {
            if (func == null) return default(T);
            if (_uiContext != null && !ReferenceEquals(SynchronizationContext.Current, _uiContext))
            {
                T result = default(T);
                try
                {
                    _uiContext.Send(delegate
                    {
                        try { result = func(); }
                        catch (Exception) { result = default(T); }
                    }, null);
                }
                catch (Exception) { result = default(T); }
                return result;
            }
            try { return func(); }
            catch (Exception) { return default(T); }
        }

        private void SetBusyTitle(string title)
        {
            if (_busyKind == OperationKind.None) return;
            _busyTitle = title ?? "";
            RebuildState();
        }

        private void RaiseHandoffRequested()
        {
            EventHandler handler = HandoffRequested;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        private UpdateCheckResult EnsureUpdateResults()
        {
            if (_updateResults == null)
            {
                _updateResults = new UpdateCheckResult();
                _updateResults.Flowseal = new UpdateCheckItem { Name = Strings.UpdatesFlowsealName, Message = Strings.UpdateFlowsealNotChecked };
                _updateResults.ZapretTray = new UpdateCheckItem { Name = Strings.UpdatesTrayName, Message = Strings.UpdateTrayNotChecked };
            }
            if (_updateResults.Flowseal == null) _updateResults.Flowseal = new UpdateCheckItem { Name = Strings.UpdatesFlowsealName };
            if (_updateResults.ZapretTray == null) _updateResults.ZapretTray = new UpdateCheckItem { Name = Strings.UpdatesTrayName };
            _updateResults.Flowseal.Name = Strings.UpdatesFlowsealName;
            _updateResults.ZapretTray.Name = Strings.UpdatesTrayName;
            return _updateResults;
        }

        private void RecomputeUpdateFlags()
        {
            if (_updateResults == null) return;
            bool flowsealUpdate = _updateResults.Flowseal != null && _updateResults.Flowseal.State == UpdateState.UpdateAvailable;
            bool trayUpdate = _updateResults.ZapretTray != null && _updateResults.ZapretTray.State == UpdateState.UpdateAvailable;
            _updateResults.AnyUpdate = flowsealUpdate || trayUpdate;
            bool flowErr = _updateResults.Flowseal != null && _updateResults.Flowseal.State == UpdateState.Error;
            bool trayErr = _updateResults.ZapretTray != null && _updateResults.ZapretTray.State == UpdateState.Error;
            _updateResults.HadError = flowErr || trayErr;
            _updateResults.Summary = (_updateResults.Flowseal == null ? "" : _updateResults.Flowseal.Message) + "\n" +
                (_updateResults.ZapretTray == null ? "" : _updateResults.ZapretTray.Message);
        }

        /// <summary>Проверка обновления Flowseal и (после подтверждения) установка. Только по кнопке/в цепочке.</summary>
        public bool TryCheckFlowseal()
        {
            if (_busyKind != OperationKind.None) return false;
            ReloadConfigsCore();
            RefreshRaw(false, false, false);
            RebuildState();
            if (!_state.CanCheckFlowseal || _flowsealUpdate == null) return false;

            string dir = _settings.ZapretDir;
            string preferred = _selectedConfig;
            BeginBusy(OperationKind.FlowsealUpdate, Strings.OpCheckFlowseal);
            ThreadPool.QueueUserWorkItem(delegate
            {
                FlowsealUpdatePlan plan;
                try { plan = _flowsealUpdate.Check(dir, null); }
                catch (Exception ex) { plan = FlowsealUpdatePlan.FromError(ex.Message); }
                if (plan == null) plan = FlowsealUpdatePlan.FromError("нет результата");
                FlowsealInstallResult install = null;
                bool declined = false;
                if (plan.Kind == FlowsealPlanKind.UpdateAvailable && plan.CanInstall)
                {
                    bool confirmed = InvokeOnUi(delegate
                    {
                        Func<FlowsealUpdatePlan, bool> handler = FlowsealUpdateConfirmation;
                        return handler != null && handler(plan);
                    });
                    if (confirmed)
                    {
                        PostToUi(delegate
                        {
                            SetBusyTitle(string.Format(Strings.OpFlowsealInstallFormat, plan.InstalledVersion, plan.LatestVersion));
                        });
                        try { install = _flowsealUpdate.Install(dir, plan, true, preferred, null); }
                        catch (Exception ex) { install = FlowsealInstallResult.FromError(ex.Message); }
                        if (install == null) install = FlowsealInstallResult.FromError("нет результата");
                    }
                    else
                    {
                        declined = true;
                    }
                }
                PostToUi(delegate { CompleteFlowsealUpdate(plan, install, declined); });
            });
            return true;
        }

        private void CompleteFlowsealUpdate(FlowsealUpdatePlan plan, FlowsealInstallResult install, bool declined)
        {
            bool installed = install != null && (install.Kind == FlowsealInstallKind.Installed
                || install.Kind == FlowsealInstallKind.InstalledWithWarning);
            if (installed)
            {
                ReloadConfigsCore();
                RefreshRaw(true, true, false);
                if (_probeResults != null) _probeStale = true;
            }
            else
            {
                RefreshRaw(false, false, false);
            }
            RefreshActiveMatching();

            UpdateCheckResult updates = EnsureUpdateResults();
            updates.CheckedAtUtc = _utcNow();
            UpdateCheckItem row = updates.Flowseal;
            if (installed)
            {
                row.State = UpdateState.UpToDate;
                row.Installed = install.NewVersion ?? "";
                row.Latest = install.NewVersion ?? "";
                row.Message = string.Format(Strings.UpdateFlowsealRowUpdatedFormat, install.OldVersion ?? "", install.NewVersion ?? "");
                row.Error = "";
                row.InstallInNextStep = false;
            }
            else
            {
                row.Installed = plan.InstalledVersion ?? "";
                row.Latest = plan.LatestVersion ?? "";
                row.Message = plan.Message ?? "";
                row.Error = plan.Error ?? "";
                row.InstallInNextStep = plan.Kind == FlowsealPlanKind.UpdateAvailable;
                switch (plan.Kind)
                {
                    case FlowsealPlanKind.UpToDate: row.State = UpdateState.UpToDate; break;
                    case FlowsealPlanKind.NoReleases: row.State = UpdateState.NoReleases; break;
                    case FlowsealPlanKind.InstalledUnknown: row.State = UpdateState.InstalledUnknown; break;
                    case FlowsealPlanKind.UpdateAvailable: row.State = UpdateState.UpdateAvailable; break;
                    default: row.State = UpdateState.Error; break;
                }
                if (install != null && !installed)
                {
                    row.Error = install.Error ?? "";
                    if (install.Kind == FlowsealInstallKind.Error || install.Kind == FlowsealInstallKind.RolledBack
                        || install.Kind == FlowsealInstallKind.RollbackFailed || install.Kind == FlowsealInstallKind.ServiceManagedBlocked)
                        row.State = UpdateState.Error;
                }
            }
            RecomputeUpdateFlags();

            EndBusy();
            RebuildState();

            OperationOutcome outcome = new OperationOutcome();
            outcome.Kind = OperationKind.FlowsealUpdate;
            outcome.LogPath = install != null ? (install.LogPath ?? "") : "";
            if (declined)
            {
                outcome.Title = Strings.UpdateFlowsealNoChangeTitle;
                outcome.Message = Strings.UpdateFlowsealDeclinedMessage;
            }
            else if (install == null)
            {
                if (plan.Kind == FlowsealPlanKind.Error)
                {
                    outcome.IsError = true;
                    outcome.Title = Strings.UpdateFlowsealErrorTitle;
                    outcome.Message = plan.Message ?? plan.Error ?? "";
                }
                else
                {
                    outcome.Title = Strings.UpdateFlowsealNoChangeTitle;
                    outcome.Message = plan.Message ?? "";
                }
            }
            else
            {
                switch (install.Kind)
                {
                    case FlowsealInstallKind.Installed:
                    case FlowsealInstallKind.InstalledWithWarning:
                        outcome.Title = install.Kind == FlowsealInstallKind.InstalledWithWarning
                            ? Strings.UpdateFlowsealWarnTitle : Strings.UpdateFlowsealUpdatedTitle;
                        outcome.Message = install.Message ?? "";
                        if (!string.IsNullOrEmpty(install.Warning))
                        {
                            outcome.IsWarning = true;
                            outcome.Title = Strings.UpdateFlowsealWarnTitle;
                            outcome.Message += "\n" + install.Warning;
                        }
                        if (install.RestartAttempted)
                        {
                            if (install.RestartOk)
                            {
                                outcome.Message += "\n" + Strings.UpdateFlowsealRestartOk;
                            }
                            else
                            {
                                outcome.IsWarning = true;
                                outcome.Title = Strings.UpdateFlowsealWarnTitle;
                                outcome.Message += "\n" + string.Format(Strings.UpdateFlowsealRestartFailedFormat,
                                    string.IsNullOrEmpty(install.RestartError) ? "неизвестная ошибка" : install.RestartError);
                            }
                        }
                        break;
                    case FlowsealInstallKind.Cancelled:
                        outcome.Title = Strings.UpdateFlowsealCancelledTitle;
                        outcome.Message = Strings.UpdateFlowsealCancelledMessage;
                        break;
                    case FlowsealInstallKind.RolledBack:
                    case FlowsealInstallKind.RollbackFailed:
                        outcome.IsError = true;
                        outcome.Title = Strings.UpdateFlowsealErrorTitle;
                        outcome.Message = string.IsNullOrEmpty(install.Message) ? (install.Error ?? "") : install.Message;
                        break;
                    case FlowsealInstallKind.ServiceManagedBlocked:
                        outcome.IsError = true;
                        outcome.Title = Strings.UpdateFlowsealErrorTitle;
                        outcome.Message = install.Error ?? "";
                        break;
                    default:
                        outcome.IsError = true;
                        outcome.Title = Strings.UpdateFlowsealErrorTitle;
                        outcome.Message = install.Error ?? "неизвестная ошибка";
                        break;
                }
            }
            if (outcome.Message == null) outcome.Message = "";
            LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.UpdateLogFormat,
                updates.Flowseal == null ? "" : updates.Flowseal.Message,
                updates.ZapretTray == null ? "" : updates.ZapretTray.Message));
            RaiseCompleted(outcome);
        }

        /// <summary>Проверка обновления Zapret Tray и (после подтверждения) self-update с передачей управления.</summary>
        public bool TryCheckTrayUpdate()
        {
            if (_busyKind != OperationKind.None) return false;
            RefreshRaw(false, false, false);
            RebuildState();
            if (!_state.CanCheckTrayUpdate || _selfUpdate == null) return false;

            BeginBusy(OperationKind.SelfUpdate, Strings.OpCheckTrayUpdate);
            ThreadPool.QueueUserWorkItem(delegate
            {
                TrayUpdatePlan plan;
                try { plan = _selfUpdate.Check(null); }
                catch (Exception ex)
                {
                    plan = new TrayUpdatePlan();
                    plan.Kind = TrayPlanKind.Error;
                    plan.Error = ex.Message ?? "";
                    plan.Message = string.Format(Strings.UpdateCheckErrorFormat, Strings.UpdatesTrayName, plan.Error);
                }
                if (plan == null)
                {
                    plan = new TrayUpdatePlan();
                    plan.Kind = TrayPlanKind.Error;
                    plan.Error = "нет результата";
                    plan.Message = string.Format(Strings.UpdateCheckErrorFormat, Strings.UpdatesTrayName, plan.Error);
                }
                TrayInstallResult install = null;
                bool declined = false;
                if (plan.Kind == TrayPlanKind.UpdateAvailable && plan.CanInstall)
                {
                    bool confirmed = InvokeOnUi(delegate
                    {
                        Func<TrayUpdatePlan, bool> handler = TrayUpdateConfirmation;
                        return handler != null && handler(plan);
                    });
                    if (confirmed)
                    {
                        PostToUi(delegate { SetBusyTitle(string.Format(Strings.OpSelfUpdateFormat, plan.LatestVersion)); });
                        try { install = _selfUpdate.Install(plan, false, null, null); }
                        catch (Exception ex)
                        {
                            install = new TrayInstallResult();
                            install.Kind = TrayInstallKind.Error;
                            install.Error = ex.Message ?? "";
                        }
                        if (install == null)
                        {
                            install = new TrayInstallResult();
                            install.Kind = TrayInstallKind.Error;
                            install.Error = "нет результата";
                        }
                    }
                    else
                    {
                        declined = true;
                    }
                }
                PostToUi(delegate { CompleteTrayUpdate(plan, install, declined); });
            });
            return true;
        }

        private void CompleteTrayUpdate(TrayUpdatePlan plan, TrayInstallResult install, bool declined)
        {
            UpdateCheckResult updates = EnsureUpdateResults();
            updates.CheckedAtUtc = _utcNow();
            UpdateCheckItem row = updates.ZapretTray;
            bool handedOff = install != null && install.Kind == TrayInstallKind.HandedOff;
            if (handedOff)
            {
                row.State = UpdateState.UpToDate;
                row.Installed = install.NewVersion ?? "";
                row.Latest = install.NewVersion ?? "";
                row.Message = string.Format(Strings.UpdateTrayRowUpdatedFormat, install.OldVersion ?? "", install.NewVersion ?? "");
                row.Error = "";
                row.InstallInNextStep = false;
            }
            else
            {
                row.Installed = plan.InstalledVersion ?? "";
                row.Latest = plan.LatestVersion ?? "";
                row.Message = plan.Message ?? "";
                row.Error = plan.Error ?? "";
                row.InstallInNextStep = plan.Kind == TrayPlanKind.UpdateAvailable;
                switch (plan.Kind)
                {
                    case TrayPlanKind.UpToDate: row.State = UpdateState.UpToDate; break;
                    case TrayPlanKind.NoReleases: row.State = UpdateState.NoReleases; break;
                    case TrayPlanKind.UpdateAvailable: row.State = UpdateState.UpdateAvailable; break;
                    default: row.State = UpdateState.Error; break;
                }
                if (install != null && !handedOff)
                {
                    row.Error = install.Error ?? "";
                    if (install.Kind == TrayInstallKind.Error || install.Kind == TrayInstallKind.RolledBack
                        || install.Kind == TrayInstallKind.RollbackFailed)
                        row.State = UpdateState.Error;
                }
            }
            RecomputeUpdateFlags();

            EndBusy();
            RebuildState();

            OperationOutcome outcome = new OperationOutcome();
            outcome.Kind = OperationKind.SelfUpdate;
            outcome.LogPath = install != null ? (install.LogPath ?? "") : "";
            if (declined)
            {
                outcome.Title = Strings.UpdateTrayNoChangeTitle;
                outcome.Message = Strings.UpdateTrayDeclinedMessage;
            }
            else if (install == null)
            {
                if (plan.Kind == TrayPlanKind.Error)
                {
                    outcome.IsError = true;
                    outcome.Title = Strings.UpdateTrayErrorTitle;
                    outcome.Message = plan.Message ?? plan.Error ?? "";
                }
                else
                {
                    outcome.Title = Strings.UpdateTrayNoChangeTitle;
                    outcome.Message = plan.Message ?? "";
                }
            }
            else
            {
                switch (install.Kind)
                {
                    case TrayInstallKind.HandedOff:
                        outcome.Title = Strings.UpdateTrayUpdatedTitle;
                        outcome.Message = string.IsNullOrEmpty(install.Message)
                            ? string.Format(Strings.UpdateTrayHandoffBalloonFormat, plan.LatestVersion) : install.Message;
                        outcome.IsHandoff = true;
                        break;
                    case TrayInstallKind.Cancelled:
                        outcome.Title = Strings.UpdateTrayCancelledTitle;
                        outcome.Message = Strings.UpdateTrayCancelledMessage;
                        break;
                    case TrayInstallKind.RolledBack:
                    case TrayInstallKind.RollbackFailed:
                        outcome.IsError = true;
                        outcome.Title = Strings.UpdateTrayErrorTitle;
                        outcome.Message = string.IsNullOrEmpty(install.Message) ? (install.Error ?? "") : install.Message;
                        break;
                    default:
                        outcome.IsError = true;
                        outcome.Title = Strings.UpdateTrayErrorTitle;
                        outcome.Message = install.Error ?? "неизвестная ошибка";
                        break;
                }
            }
            if (outcome.Message == null) outcome.Message = "";
            LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.UpdateLogFormat,
                updates.Flowseal == null ? "" : updates.Flowseal.Message,
                updates.ZapretTray == null ? "" : updates.ZapretTray.Message));
            RaiseCompleted(outcome);
            if (handedOff) RaiseHandoffRequested();
        }

        // ------------------------------------------------------------------ Цепочка

        private static string ChainStepTitle(int step)
        {
            switch (step)
            {
                case 1: return Strings.ChainStepUpdates;
                case 2: return Strings.ChainStepChecks;
                case 3: return Strings.ChainStepAutoSelect;
                case 4: return Strings.ChainStepLaunch;
                default: return Strings.OpChain;
            }
        }

        public bool TryRunChain()
        {
            return TryRunChain(false);
        }

        /// <summary>Запуск цепочки в простое. resumeFromChain=true — продолжение после self-update с проверок.</summary>
        public bool TryRunChain(bool resumeFromChain)
        {
            if (_busyKind != OperationKind.None) return false;
            ReloadConfigsCore();
            RefreshRaw(false, false, false);
            RebuildState();
            if (!_state.CanRunChain || _chain == null)
            {
                LogFiles.AppendAppLog(LogDirectory, Strings.ChainNotConfiguredMessage);
                return false;
            }

            string dir = _settings.ZapretDir;
            string selected = _selectedConfig;
            string pinned = ResolvePinned();
            _flowNotice = "";
            _chainCancelRequested = false;
            _chainStep = resumeFromChain ? 2 : 0;
            _chainStepText = resumeFromChain
                ? string.Format(Strings.ChainProgressFormat, 2, ChainCoordinator.TotalSteps, Strings.ChainStepChecks)
                : "";
            _chainSummary = "";
            string title = resumeFromChain
                ? string.Format(Strings.OpChainStepFormat, 2, ChainCoordinator.TotalSteps, Strings.ChainStepChecks)
                : Strings.OpChain;
            ChainRunOptions options = new ChainRunOptions();
            options.ZapretDir = dir;
            options.SelectedConfig = selected;
            options.ResumeFromChain = resumeFromChain;
            options.StartedAtUtc = _utcNow();
            // 0.5.0: шаг 3 цепочки — StartupAutoFlow (закреплённый → сохранённый → автоподбор).
            options.UseStartupAutoFlow = true;
            options.PinnedConfig = pinned;
            options.IncludeYoutube = _settings.AutoSelectIncludeYoutube;

            ChainCallbacks callbacks = new ChainCallbacks();
            callbacks.ConfirmFlowseal = delegate (FlowsealUpdatePlan plan)
            {
                return InvokeOnUi(delegate
                {
                    Func<FlowsealUpdatePlan, bool> handler = FlowsealUpdateConfirmation;
                    return handler != null && handler(plan);
                });
            };
            callbacks.ConfirmTray = delegate (TrayUpdatePlan plan)
            {
                return InvokeOnUi(delegate
                {
                    Func<TrayUpdatePlan, bool> handler = TrayUpdateConfirmation;
                    return handler != null && handler(plan);
                });
            };
            callbacks.ConfirmLaunchDiscord = delegate (string config)
            {
                return InvokeOnUi(delegate
                {
                    Func<string, bool> handler = ChainDiscordRestartConfirmation;
                    return handler != null && handler(config);
                });
            };
            callbacks.ConfirmStartupDiscord = delegate (string purpose)
            {
                return InvokeOnUi(delegate
                {
                    Func<string, bool> handler = StartupDiscordRestartConfirmation;
                    return handler != null && handler(purpose);
                });
            };
            callbacks.IsDiscordRunning = delegate
            {
                try
                {
                    IList<string> channels = _discord.GetRunningChannels();
                    return channels != null && channels.Count > 0;
                }
                catch (Exception) { return false; }
            };
            callbacks.StepStarted = delegate (int step)
            {
                string stepTitle = ChainStepTitle(step);
                _chainStep = step;
                _chainStepText = string.Format(Strings.ChainProgressFormat, step, ChainCoordinator.TotalSteps, stepTitle);
                _busyTitle = string.Format(Strings.OpChainStepFormat, step, ChainCoordinator.TotalSteps, stepTitle);
                PostToUi(delegate
                {
                    if (_busyKind == OperationKind.Chain) RebuildState();
                });
            };
            callbacks.EngineLine = delegate (string line) { _lastEngineLine = line ?? ""; };
            callbacks.GetKnownManualConfig = delegate (BypassSnapshot snapshot)
            {
                return ResolveKnownLiveConfig(snapshot, dir, selected).Config;
            };
            callbacks.ResolveKnownLiveConfig = delegate (BypassSnapshot snapshot)
            {
                return ResolveKnownLiveConfig(snapshot, dir, selected);
            };
            callbacks.ResolveSelectedConfig = delegate
            {
                List<string> configs = FlowsealConfigs.List(dir);
                string resolved = FlowsealConfigs.ResolveSelected(configs, selected, FlowsealConfigs.ReadLastChoice(_localAppData));
                if (string.IsNullOrEmpty(resolved)) resolved = selected ?? "";
                return resolved;
            };

            BeginBusy(OperationKind.Chain, title);
            ThreadPool.QueueUserWorkItem(delegate
            {
                ChainResult result;
                try { result = _chain.Run(options, callbacks, delegate { return _chainCancelRequested; }); }
                catch (Exception ex)
                {
                    result = new ChainResult();
                    result.Kind = ChainResultKind.Failed;
                    result.Error = ex.Message ?? "неизвестная ошибка";
                    result.FlowsealPart = Strings.ChainFlowsealNoChange;
                    result.TrayPart = Strings.ChainTrayNoChange;
                    result.AltPart = Strings.ChainAltNotNeeded;
                    result.Summary = result.Error;
                    result.Message = result.Error;
                }
                if (result == null)
                {
                    result = new ChainResult();
                    result.Kind = ChainResultKind.Failed;
                    result.Error = "нет результата";
                    result.Summary = result.Error;
                    result.Message = result.Error;
                }
                PostToUi(delegate { CompleteChain(result); });
            });
            return true;
        }

        /// <summary>Отмена цепочки: запросить остановку; текущий неделимый шаг доводится до безопасной точки.</summary>
        public bool TryCancelChain()
        {
            if (_busyKind != OperationKind.Chain || _chainCancelRequested) return false;
            _chainCancelRequested = true;
            LogFiles.AppendAppLog(LogDirectory, Strings.ChainLogCancel);
            RebuildState();
            return true;
        }

        private void CompleteChain(ChainResult result)
        {
            bool handedOff = result.HandedOff;
            ReloadConfigsCore();
            RefreshRaw(true, true, false);

            if (!handedOff && !string.IsNullOrEmpty(result.SelectedConfig) && _settings != null)
            {
                List<string> configs = FlowsealConfigs.List(_settings.ZapretDir);
                string found = FlowsealConfigs.FindIgnoreCase(configs, result.SelectedConfig);
                if (found != null)
                {
                    if (!string.Equals(found, _selectedConfig, StringComparison.Ordinal))
                    {
                        if (SaveChange(x => x.SelectedConfig = found)) _selectedConfig = found;
                    }
                    else
                    {
                        _selectedConfig = found;
                    }
                }
            }
            RefreshActiveMatching();

            if (!handedOff)
            {
                if (result.StartupOutcome != StartupFlowOutcome.None)
                {
                    // 0.5.0: шаг 3 выполнил StartupAutoFlow.
                    bool startupAuto = result.StartupOutcome == StartupFlowOutcome.AutoSelected
                        || result.StartupOutcome == StartupFlowOutcome.AutoSelectDiscordOnly
                        || result.StartupOutcome == StartupFlowOutcome.AutoSelectCancelled
                        || (result.StartupOutcome == StartupFlowOutcome.AutoSelectFailed && result.StartupLaunched);
                    if (result.StartupLeftLive && !string.IsNullOrEmpty(result.StartupConfig))
                    {
                        if (result.StartupLaunched && result.StartupEngineResult != null)
                        {
                            ClaimActiveFromChain(result.StartupConfig, startupAuto ? "auto" : "manual",
                                result.StartupEngineResult, startupAuto);
                        }
                        else
                        {
                            // 0.6.3: процесс уже работал до цепочки — движок не запускался.
                            // Не пишем ложный «старт=False», не показываем ошибку и не перезаписываем
                            // совпадающий active.json (причина инцидента 21.12.2026 16:04:55).
                            EnsureActiveFromLiveChain(result.StartupConfig, startupAuto ? "auto" : "manual");
                        }
                    }
                    // 0.6.4: шаг 3 подхватил живой ALT без запуска движка и проба OK — запуск сессии подтверждён.
                    if (result.StartupLeftLive && !result.StartupLaunched && !string.IsNullOrEmpty(result.StartupConfig)
                        && IsAdoptedProbeOk(result.Probe))
                    {
                        MarkAdoptedLiveLaunch(result.StartupConfig, startupAuto || ActiveSourceIsAuto());
                    }
                    _flowNotice = result.StartupNotice ?? "";
                }
                else
                {
                    _flowNotice = "";
                    if (result.AutoSelect != null && result.AutoSelect.Ran && result.AutoSelect.LeftLive
                        && !string.IsNullOrEmpty(result.AutoSelect.Winner))
                    {
                        ClaimActiveFromChain(result.AutoSelect.Winner, "auto", result.AutoSelect.Result, true);
                    }
                    if (result.Launch != null && result.Launch.Launched && !string.IsNullOrEmpty(result.Launch.Config))
                    {
                        ClaimActiveFromChain(result.Launch.Config, "manual", result.Launch.Result, false);
                    }
                }
                bool chainLaunched = false;
                if (result.StartupOutcome != StartupFlowOutcome.None)
                {
                    chainLaunched = result.StartupLaunched;
                }
                else
                {
                    if (result.AutoSelect != null && result.AutoSelect.Ran && result.AutoSelect.LeftLive) chainLaunched = true;
                    if (result.Launch != null && result.Launch.Launched) chainLaunched = true;
                }
                RecordLaunchedBypassAndHide(chainLaunched);
                if (result.Probe != null)
                {
                    _probeResults = result.Probe;
                    _probeStale = false;
                    _probeHadBypass = _snapshot != null && _snapshot.Processes.Count > 0;
                }
            }

            UpdateCheckResult updates = EnsureUpdateResults();
            updates.CheckedAtUtc = _utcNow();
            bool flowErr = false;
            if (result.FlowsealUpdated && result.FlowsealInstall != null)
            {
                updates.Flowseal.State = UpdateState.UpToDate;
                updates.Flowseal.Installed = result.FlowsealInstall.NewVersion ?? "";
                updates.Flowseal.Latest = result.FlowsealInstall.NewVersion ?? "";
                updates.Flowseal.Message = string.Format(Strings.UpdateFlowsealRowUpdatedFormat,
                    result.FlowsealInstall.OldVersion ?? "", result.FlowsealInstall.NewVersion ?? "");
                updates.Flowseal.Error = "";
                updates.Flowseal.InstallInNextStep = false;
            }
            else if (!string.IsNullOrEmpty(result.FlowsealPart))
            {
                flowErr = result.FlowsealPart.IndexOf("ошибка", StringComparison.OrdinalIgnoreCase) >= 0;
                updates.Flowseal.State = flowErr ? UpdateState.Error : UpdateState.UpToDate;
                updates.Flowseal.Message = flowErr ? Strings.UpdatesFlowsealName + ": " + result.FlowsealPart : Strings.UpdatesFlowsealName + ": " + result.FlowsealPart;
                updates.Flowseal.Error = flowErr ? result.FlowsealPart : "";
                updates.Flowseal.InstallInNextStep = false;
            }
            bool trayErr = false;
            if (result.TrayInstall != null && result.TrayInstall.Kind == TrayInstallKind.HandedOff)
            {
                updates.ZapretTray.State = UpdateState.UpToDate;
                updates.ZapretTray.Installed = result.TrayInstall.NewVersion ?? "";
                updates.ZapretTray.Latest = result.TrayInstall.NewVersion ?? "";
                updates.ZapretTray.Message = string.Format(Strings.UpdateTrayRowUpdatedFormat,
                    result.TrayInstall.OldVersion ?? "", result.TrayInstall.NewVersion ?? "");
                updates.ZapretTray.Error = "";
                updates.ZapretTray.InstallInNextStep = false;
            }
            else if (!string.IsNullOrEmpty(result.TrayPart))
            {
                trayErr = result.TrayPart.IndexOf("ошибка", StringComparison.OrdinalIgnoreCase) >= 0;
                updates.ZapretTray.State = trayErr ? UpdateState.Error : UpdateState.UpToDate;
                updates.ZapretTray.Message = Strings.UpdatesTrayName + ": " + result.TrayPart;
                updates.ZapretTray.Error = trayErr ? result.TrayPart : "";
                updates.ZapretTray.InstallInNextStep = false;
            }
            RecomputeUpdateFlags();
            _lastEngineLine = "";
            _chainSummary = result.Summary ?? "";
            _chainCancelRequested = false;
            _chainStep = 0;
            _chainStepText = "";

            EndBusy();
            RebuildState();

            OperationOutcome outcome = new OperationOutcome();
            outcome.Kind = OperationKind.Chain;
            if (result.HandedOff)
            {
                outcome.Title = Strings.UpdateTrayUpdatedTitle;
                outcome.Message = string.IsNullOrEmpty(result.Message) ? result.Summary : result.Message;
                outcome.IsHandoff = true;
            }
            else if (result.Kind == ChainResultKind.Cancelled)
            {
                outcome.Title = Strings.ChainCancelledTitle;
                outcome.Message = result.Message ?? result.Summary;
            }
            else if (result.Kind == ChainResultKind.Failed)
            {
                outcome.IsError = true;
                outcome.Title = Strings.ChainFailedTitle;
                string summary = result.Summary ?? "";
                string error = result.Error ?? "";
                outcome.Message = string.IsNullOrEmpty(error) ? summary
                    : (string.IsNullOrEmpty(summary) || string.Equals(error, summary, StringComparison.Ordinal) ? error : error + "\n\n" + summary);
            }
            else
            {
                string message = result.Summary ?? "";
                if (result.Warnings != null && result.Warnings.Count > 0)
                    message += "\n" + string.Join("\n", result.Warnings.ToArray());
                if (result.Kind == ChainResultKind.DoneWithWarnings)
                {
                    outcome.IsWarning = true;
                    outcome.Title = Strings.ChainDoneWarningTitle;
                    outcome.Message = message;
                }
                else
                {
                    outcome.Title = Strings.ChainDoneTitle;
                    outcome.Message = message;
                }
            }
            if (outcome.Message == null) outcome.Message = "";
            LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.ChainLastFormat,
                string.IsNullOrEmpty(result.Summary) ? (result.Error ?? "") : result.Summary));
            RaiseCompleted(outcome);
            if (handedOff) RaiseHandoffRequested();
        }

        /// <summary>
        /// 0.6.3: цепочка оставила уже работавший процесс без запуска движка — подтвердить active.json
        /// без записи о запуске движка и без перезаписи совпадающего файла.
        /// </summary>
        private void EnsureActiveFromLiveChain(string config, string source)
        {
            if (_snapshot == null || _snapshot.Kind != BypassKind.RunningManual || _snapshot.Processes.Count != 1) return;
            List<string> configs = FlowsealConfigs.List(_settings == null ? "" : _settings.ZapretDir);
            string found = FlowsealConfigs.FindIgnoreCase(configs, config);
            if (found == null) return;
            if (ActiveMatchesLive(found))
            {
                LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.ActiveAlreadyMatchesLogFormat, found));
                return;
            }
            if (SaveActiveRun(found, source))
                LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.ActiveRestoredFromLiveLogFormat, found));
        }

        private void ClaimActiveFromChain(string config, string source, EngineRunResult engineResult, bool fromAuto)
        {
            if (_snapshot == null || _snapshot.Kind != BypassKind.RunningManual || _snapshot.Processes.Count != 1) return;
            List<string> configs = FlowsealConfigs.List(_settings == null ? "" : _settings.ZapretDir);
            string found = FlowsealConfigs.FindIgnoreCase(configs, config);
            if (found == null) return;
            ActiveRun run = new ActiveRun();
            run.Config = found;
            run.Source = source ?? "manual";
            run.StartedAtUtc = _utcNow();
            foreach (BypassProcessInfo process in _snapshot.Processes)
            {
                ActiveProcessInfo item = new ActiveProcessInfo();
                item.Name = process.Name;
                item.Pid = process.Pid;
                item.StartTimeUtc = process.StartTimeUtc;
                run.Processes.Add(item);
            }
            try
            {
                _activeStore.Save(run);
                _active = run;
                _previousActiveFileExists = true;
            }
            catch (Exception ex)
            {
                LogFiles.AppendAppLog(LogDirectory, "Не удалось сохранить active.json: " + ex.Message);
            }
            LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.ConfigSelectedLogFormat, found));

            LastEngineInfo info = new LastEngineInfo();
            info.Kind = fromAuto ? OperationKind.AutoSelect : OperationKind.LaunchAlt;
            info.DisplayName = fromAuto ? Strings.OperationAutoSelectDisplay
                : string.Format(Strings.OperationLaunchDisplayFormat, found);
            info.AtLocal = _utcNow().ToLocalTime();
            info.Started = engineResult != null && engineResult.Started;
            info.ExitCode = engineResult != null && engineResult.Started ? (int?)engineResult.ExitCode : null;
            info.LogPath = engineResult != null ? (engineResult.LogPath ?? "") : "";
            info.LaunchError = engineResult != null ? (engineResult.LaunchError ?? "") : "";
            _lastEngine = info;
            if (!fromAuto) _lastLaunch = info;
            LogFiles.AppendAppLog(LogDirectory, FormatEngineResultLog(
                fromAuto ? "автоподбор" : "запуск ALT", engineResult, _snapshot.Processes.Count));
        }

        private void EnsureLastEngineInfo(OperationKind kind, string displayName, EngineRunResult result)
        {
            LastEngineInfo info = new LastEngineInfo();
            info.Kind = kind;
            info.DisplayName = displayName ?? "";
            info.AtLocal = _utcNow().ToLocalTime();
            info.Started = result != null && result.Started;
            info.ExitCode = result != null && result.Started ? (int?)result.ExitCode : null;
            info.LogPath = result != null ? (result.LogPath ?? "") : "";
            info.LaunchError = result != null ? (result.LaunchError ?? "") : "";
            _lastEngine = info;
            if (kind == OperationKind.LaunchAlt) _lastLaunch = info;
        }

        // ------------------------------------------------------------------ Автозапуск

        public bool TrySetAutostart(bool enable)
        {
            if (_busyKind != OperationKind.None) return false;
            RefreshRaw(false, false, false);
            RebuildState();
            if (!_state.CanToggleAutostart) return false;
            bool autoConnect = _settings == null ? true : _settings.AutoConnectOnStart;
            _autostartError = "";
            _launchNotice = "";
            BeginBusy(OperationKind.Autostart, Strings.AutostartBusyTitle);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string error;
                try { error = enable ? _autostart.Enable(autoConnect) : _autostart.Disable(); }
                catch (Exception ex) { error = string.Format(Strings.AutostartErrorFormat, ex.Message ?? ""); }
                AutostartStatus status;
                try { status = _autostart.GetStatus(autoConnect) ?? new AutostartStatus(); }
                catch (Exception ex)
                {
                    status = new AutostartStatus();
                    status.State = AutostartState.Unknown;
                    status.Message = string.Format(Strings.AutostartUnknownFormat, ex.Message ?? "");
                }
                PostToUi(delegate { CompleteAutostart(enable, autoConnect, error, status); });
            });
            return true;
        }

        private void CompleteAutostart(bool enable, bool autoConnect, string error, AutostartStatus status)
        {
            bool saveFailed = false;
            if (status != null) _autostartStatus = status;
            _autostartError = string.IsNullOrEmpty(error) ? "" : error;
            if (_settings != null)
            {
                // 0.6.0: настройка следует за фактическим состоянием задачи (при ошибке schtasks чекбокс не врёт).
                bool actualEnabled = _autostartStatus != null && _autostartStatus.State == AutostartState.Enabled;
                bool desired = string.IsNullOrEmpty(error) ? enable :
                    (enable ? actualEnabled : _autostartStatus != null && _autostartStatus.State != AutostartState.Disabled);
                if (!SaveChange(x => x.AutostartWithWindows = desired))
                {
                    saveFailed = true;
                    error = JoinNotice(error, SettingsWriteError + " " + _autostartStatus.Message);
                    _autostartError = error;
                }
            }
            EndBusy();
            RebuildState();

            OperationOutcome outcome = new OperationOutcome();
            outcome.Kind = OperationKind.Autostart;
            if (!string.IsNullOrEmpty(error))
            {
                outcome.IsError = true;
                outcome.Title = saveFailed ? Strings.SettingsWriteFailedTitle : Strings.AutostartFailedTitle;
                outcome.Message = error;
            }
            else if (enable)
            {
                outcome.Title = Strings.AutostartEnabledTitle;
                outcome.Message = autoConnect ? Strings.AutostartEnabledMessage : Strings.AutostartEnabledPassiveMessage;
            }
            else
            {
                outcome.Title = Strings.AutostartDisabledTitle;
                outcome.Message = Strings.AutostartDisabledMessage;
            }
            string logDetail = !string.IsNullOrEmpty(error) ? ("ошибка: " + error) : (enable ? "включён" : "выключен");
            logDetail += "; state=" + AutostartStateName(_autostartStatus);
            if (enable) logDetail += "; аргументы=" + (autoConnect ? "--chain" : "нет");
            LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.AutostartLogFormat, logDetail));
            RaiseCompleted(outcome);
        }

        /// <summary>
        /// 0.6.0: переключение автоподключения при старте. Значение сохраняется сразу;
        /// если задача автозапуска включена — она пересоздаётся с --chain или без него.
        /// </summary>
        public bool TrySetAutoConnectOnStart(bool autoConnect)
        {
            if (_busyKind != OperationKind.None) return false;
            if (_settings == null) return false;
            bool previous = _settings.AutoConnectOnStart;
            if (previous == autoConnect)
            {
                RebuildState();
                return true;
            }
            bool taskWasEnabled = _autostartStatus != null && _autostartStatus.State == AutostartState.Enabled;
            if (!ApplyChange(x =>
            {
                x.AutoConnectOnStart = autoConnect;
                x.HadMissingLaunchSettings = false;
            })) return false;
            LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.AutoConnectLogFormat, autoConnect ? "включено" : "выключено"));
            _launchNotice = "";
            _autostartError = "";
            if (_settings.AutostartWithWindows && taskWasEnabled)
            {
                BeginBusy(OperationKind.Autostart, Strings.AutostartBusyTitle);
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string error;
                    try { error = _autostart.Enable(autoConnect); }
                    catch (Exception ex) { error = string.Format(Strings.AutostartErrorFormat, ex.Message ?? ""); }
                    AutostartStatus status;
                    try { status = _autostart.GetStatus(autoConnect) ?? new AutostartStatus(); }
                    catch (Exception ex)
                    {
                        status = new AutostartStatus();
                        status.State = AutostartState.Unknown;
                        status.Message = string.Format(Strings.AutostartUnknownFormat, ex.Message ?? "");
                    }
                    PostToUi(delegate { CompleteAutoConnectSync(autoConnect, error, status); });
                });
                return true;
            }
            RefreshAutostartCore();
            RebuildState();
            return true;
        }

        private void CompleteAutoConnectSync(bool autoConnect, string error, AutostartStatus status)
        {
            if (status != null) _autostartStatus = status;
            _autostartError = string.IsNullOrEmpty(error) ? "" : error;
            EndBusy();
            RebuildState();
            OperationOutcome outcome = new OperationOutcome();
            outcome.Kind = OperationKind.Autostart;
            if (!string.IsNullOrEmpty(error))
            {
                outcome.IsError = true;
                outcome.Title = Strings.AutostartFailedTitle;
                outcome.Message = error;
            }
            else
            {
                outcome.Title = Strings.AutostartSyncTitle;
                outcome.Message = autoConnect ? Strings.AutostartSyncChainMessage : Strings.AutostartSyncPassiveMessage;
            }
            string logDetail = !string.IsNullOrEmpty(error) ? ("ошибка синхронизации: " + error)
                : ("пересоздан; state=" + AutostartStateName(_autostartStatus) + "; аргументы=" + (autoConnect ? "--chain" : "нет"));
            LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.AutostartLogFormat, logDetail));
            RaiseCompleted(outcome);
        }

        // ======================= 1.1.0: opt-in watchdog обрывов Discord =======================

        private string DiscordNetworkSignature()
        {
            NetworkStatus net = _network;
            if (net == null) return "";
            return ((int)net.Kind).ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + (net.AdapterNames ?? "");
        }

        /// <summary>
        /// 1.1.0: включение/выключение watchdog обрывов Discord. По умолчанию выключен;
        /// значение сразу сохраняется в settings.json, фоновых запросов GitHub нет.
        /// </summary>
        public bool TrySetDiscordWatchdog(bool enabled)
        {
            if (_busyKind != OperationKind.None) return false;
            if (_settings == null) return false;
            bool previous = _settings.DiscordWatchdogEnabled;
            if (previous == enabled)
            {
                RebuildState();
                return true;
            }
            if (!ApplyChange(x => x.DiscordWatchdogEnabled = enabled)) return false;
            _watchdog.Configure(enabled, _utcNow(), DiscordNetworkSignature());
            LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.DiscordWatchdogToggleLogFormat,
                enabled
                    ? "включён (проверка раз в 7 минут и при смене сети; только уведомление в трее, автоперезапуска нет)"
                    : "выключен"));
            RebuildState();
            return true;
        }

        /// <summary>
        /// 1.1.0: тик watchdog (вызывается таймером опроса трея). Пока watchdog выключен или идёт
        /// операция/цепочка/ручной автоподбор, ничего не делает. При срабатывании запускает лёгкую
        /// фоновую проверку Discord-медиа и голоса (без YouTube и GitHub) и уведомляет о проблеме.
        /// Закреплённый ALT и настройки watchdog не меняет.
        /// </summary>
        public DiscordWatchdogDue TickDiscordWatchdog()
        {
            if (_settings == null) return DiscordWatchdogDue.None;
            bool enabled = _settings.DiscordWatchdogEnabled;
            string signature = DiscordNetworkSignature();
            DateTime now = _utcNow();
            if (!enabled)
            {
                _watchdog.Configure(false, now, signature);
                return DiscordWatchdogDue.None;
            }
            // 1.1.0: без сети (WMI Unknown или нет маршрута по умолчанию) пробу не запускаем,
            // баллун не показываем и таймер не расходуем — LastCheck/LastNetworkSignature не трогаем.
            NetworkStatus watchdogNetwork = _network;
            if (watchdogNetwork == null || watchdogNetwork.Kind == NetworkStatusKind.Unknown || !watchdogNetwork.HasNetwork)
                return DiscordWatchdogDue.None;
            _watchdog.Configure(enabled, now, signature);
            if (_busyKind != OperationKind.None) return DiscordWatchdogDue.None;
            if (_watchdogChecking) return DiscordWatchdogDue.None;
            // Watchdog работает только при одном живом ручном winws/winws2; служба и конфликт пропускаются.
            bool bypassLive = _configured && _snapshot != null && _snapshot.Processes != null
                && _snapshot.Processes.Count == 1
                && _snapshot.Kind == BypassKind.RunningManual;
            DiscordWatchdogDue due = _watchdog.Decide(now, signature, bypassLive);
            if (due == DiscordWatchdogDue.None) return DiscordWatchdogDue.None;

            _watchdog.RecordCheck(now, signature);
            _watchdogChecking = true;
            string dueReason = due == DiscordWatchdogDue.NetworkChanged ? Strings.DiscordWatchdogDueNetwork : Strings.DiscordWatchdogDueTimer;
            ThreadPool.QueueUserWorkItem(delegate
            {
                DiscordWatchdogResult result;
                try
                {
                    result = _watchdogProbe.Check();
                }
                catch (Exception ex)
                {
                    result = new DiscordWatchdogResult();
                    result.IsHealthy = false;
                    result.ReasonSummary = ProbeText.DescribeReason(ProbeConstants.ReasonInternal) + ": " + (ex.Message ?? "");
                }
                if (result == null)
                {
                    result = new DiscordWatchdogResult();
                    result.IsHealthy = false;
                    result.ReasonSummary = ProbeText.DescribeReason(ProbeConstants.ReasonInternal);
                }
                PostToUi(delegate { CompleteDiscordWatchdog(result, dueReason); });
            });
            return due;
        }

        private void CompleteDiscordWatchdog(DiscordWatchdogResult result, string dueReason)
        {
            DateTime now = _utcNow();
            string reason = result.IsHealthy ? Strings.DiscordWatchdogResultOk : (result.ReasonSummary ?? "");
            string action;
            bool alert = false;
            if (result.IsHealthy)
            {
                action = Strings.DiscordWatchdogActionNone;
            }
            else if (_busyKind != OperationKind.None)
            {
                action = Strings.DiscordWatchdogActionBusy;
            }
            else if (_network == null || _network.Kind == NetworkStatusKind.Unknown || !_network.HasNetwork)
            {
                // 1.1.0: сеть пропала, пока шла проверка — баллун не показываем и cooldown не расходуем.
                action = Strings.DiscordWatchdogActionOffline;
            }
            else if (!_watchdog.ShouldNotify(now))
            {
                action = Strings.DiscordWatchdogActionCooldown;
            }
            else
            {
                _watchdog.RecordAlert(now);
                bool pinned = FindPinnedValid().Length > 0;
                action = pinned ? Strings.DiscordWatchdogActionAlertPinned : Strings.DiscordWatchdogActionAlert;
                alert = true;
            }
            LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.DiscordWatchdogLogFormat,
                now.ToLocalTime(), dueReason ?? "",
                result.IsHealthy ? Strings.DiscordWatchdogResultOk : Strings.DiscordWatchdogResultProblem,
                reason, action));
            if (alert)
            {
                DiscordWatchdogAlertEventArgs args = new DiscordWatchdogAlertEventArgs(reason, now.ToLocalTime(), action, dueReason ?? "");
                EventHandler<DiscordWatchdogAlertEventArgs> handler = DiscordWatchdogAlert;
                try
                {
                    if (handler != null) handler(this, args);
                }
                catch (Exception) { }
            }
            _watchdogChecking = false;
        }

        // ======================= 1.2.0: S03 — свежесть блока hosts (read-only, в фоне) =======================

        public bool IsHostsFreshnessChecking { get { return _hostsFreshnessChecking; } }

        private void MaybeStartHostsFreshnessCheck()
        {
            if (_hostsFreshnessProbe == null) return;
            bool eligible = _hosts != null && _hosts.Available && _hosts.HasBlock
                && _network != null && _network.HasNetwork;
            if (!eligible)
            {
                // Без сети/блока не шумим: результат сбрасывается в Unknown без записи в лог.
                if (_hostsFreshness != null && _hostsFreshness.State != HostsFreshnessState.Unknown)
                {
                    _hostsFreshness = new HostsFreshnessResult();
                    _hostsFreshnessIp = "";
                    _lastHostsFreshnessUtc = DateTime.MinValue;
                }
                return;
            }
            if (_hostsFreshnessChecking) return;
            string ip = _hosts.Addresses != null && _hosts.Addresses.Count > 0
                ? (_hosts.Addresses[0] ?? "").Trim() : "";
            if (ip.Length == 0) return;
            DateTime now = _utcNow();
            if (_hostsFreshness != null && _hostsFreshness.Checked
                && string.Equals(_hostsFreshnessIp, ip, StringComparison.OrdinalIgnoreCase)
                && now >= _lastHostsFreshnessUtc && (now - _lastHostsFreshnessUtc) < HostsFreshnessInterval)
                return;

            _hostsFreshnessChecking = true;
            HostsBlockStatus hostsSnapshot = _hosts;
            ThreadPool.QueueUserWorkItem(delegate
            {
                HostsFreshnessResult result;
                try { result = _hostsFreshnessProbe.Check(hostsSnapshot, true); }
                catch (Exception) { result = new HostsFreshnessResult(); }
                if (result == null) result = new HostsFreshnessResult();
                PostToUi(delegate { CompleteHostsFreshnessCheck(ip, result); });
            });
        }

        private void CompleteHostsFreshnessCheck(string ip, HostsFreshnessResult result)
        {
            _hostsFreshnessChecking = false;
            _lastHostsFreshnessUtc = _utcNow();
            _hostsFreshnessIp = ip ?? "";
            HostsFreshnessResult previous = _hostsFreshness ?? new HostsFreshnessResult();
            bool changed = previous.State != result.State
                || !string.Equals(previous.TestedIp ?? "", result.TestedIp ?? "", StringComparison.OrdinalIgnoreCase)
                || !string.Equals(previous.Detail ?? "", result.Detail ?? "", StringComparison.Ordinal);
            // Сначала пишем в лог, потом публикуем результат: иначе фоновый RefreshRaw
            // может пересобрать состояние со Stale раньше, чем появится строка лога.
            if (changed && result.State == HostsFreshnessState.Stale)
                LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.HostsStaleLogFormat,
                    result.TestedIp ?? "", result.Host ?? HostsFreshnessProbe.TestHost, result.Detail ?? ""));
            else if (changed && result.State == HostsFreshnessState.Fresh)
                LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.HostsFreshLogFormat,
                    result.TestedIp ?? "", result.Host ?? HostsFreshnessProbe.TestHost));
            _hostsFreshness = result;
            if (!changed) return;
            RebuildState();
        }

        // ======================= 1.2.0: S14 — экспорт диагностики (без сети) =======================

        /// <summary>
        /// Собирает один текстовый отчёт из текущего состояния и локальных файлов.
        /// Сетевых запросов не делает, настройки/hosts/active.json не меняет.
        /// </summary>
        public DiagnosticsReport BuildDiagnosticsReport()
        {
            DiagnosticsContext ctx = new DiagnosticsContext();
            ctx.Settings = _settings ?? new AppSettings();
            string dir = _settings == null ? "" : (_settings.ZapretDir ?? "");
            try { ctx.FlowsealVersion = UpdateCheckService.ReadFlowsealVersion(dir); }
            catch (Exception) { ctx.FlowsealVersion = ""; }
            ctx.HostsPath = _hostsInspector.HostsPath ?? "";
            ctx.ActiveRun = _active;
            ctx.ActiveFilePath = _activeStore.FilePath ?? "";
            ctx.LocalAppData = _localAppData ?? "";
            ctx.LogDirectory = LogDirectory ?? "";
            ctx.GeneratedAtLocal = _utcNow().ToLocalTime();
            ctx.AppLogTail = DiagnosticsExporter.ReadAppLogTail(LogDirectory);
            ctx.DefaultDirectory = DiagnosticsExporter.DefaultDirectory(_localAppData);
            return DiagnosticsExporter.Build(_state ?? new AppState(), ctx);
        }
    }
}
