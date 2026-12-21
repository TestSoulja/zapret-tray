using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        CheckUpdates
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
        public bool CanProbe { get; set; }
        public string ProbeBlockedReason { get; set; }
        public bool CanCheckUpdates { get; set; }
        public string CheckUpdatesBlockedReason { get; set; }

        public AppState()
        {
            ZapretDir = "";
            Configs = new List<string>();
            SelectedConfig = "";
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
            ProbeBlockedReason = "";
            CheckUpdatesBlockedReason = "";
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

        public static OperationOutcome BuildLaunch(EngineRunResult result, string config, bool pidChanged,
            bool configClaimed, int liveProcessCount, bool conflictOrService, string activeSaveError)
        {
            OperationOutcome o = new OperationOutcome();
            o.Kind = OperationKind.LaunchAlt;
            string log = result == null ? "" : (result.LogPath ?? "");

            if (result == null || !result.Started)
            {
                o.IsError = true;
                o.Title = Strings.LaunchStartFailedTitle;
                string err = result == null ? "неизвестная ошибка" : (result.LaunchError ?? "");
                o.Message = string.Format(Strings.LaunchStartFailedMessageFormat, err, log);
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
                    o.Message = string.Format(Strings.LaunchNoProcessMessage, log);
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
                    o.Message = string.Format(Strings.LaunchCode2NoProcessMessage, log);
                }
                o.LogPath = log;
                return o;
            }

            if (result.ExitCode == 1)
            {
                o.IsError = true;
                o.Title = Strings.LaunchCode1Title;
                o.Message = string.Format(Strings.LaunchCode1Message, log);
                o.LogPath = log;
                return o;
            }

            o.IsError = true;
            o.Title = string.Format(Strings.LaunchOtherCodeTitleFormat, result.ExitCode);
            o.Message = string.Format(Strings.LaunchOtherCodeMessageFormat, result.ExitCode,
                liveProcessCount > 0 ? Strings.LaunchOtherCodeLiveNote : "", log);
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
        private readonly string _localAppData;
        private readonly Func<DateTime> _utcNow;
        private readonly SynchronizationContext _uiContext;
        private static readonly TimeSpan HostsRefreshInterval = TimeSpan.FromSeconds(30);

        private AppSettings _settings;
        private bool _configured;
        private List<string> _configs;
        private string _selectedConfig;
        private BypassSnapshot _snapshot;
        private NetworkStatus _network;
        private HostsBlockStatus _hosts;
        private ActiveRun _active;
        private DateTime _lastHostsReadUtc;
        private LastEngineInfo _lastEngine;
        private LastEngineInfo _lastLaunch;
        private OperationKind _busyKind;
        private string _busyTitle;
        private DateTime _busyStartedUtc;
        private volatile string _lastEngineLine;
        private AppState _state;
        private bool _settingsWereCorrupt;
        private ProbeResults _probeResults;
        private bool _probeStale;
        private bool _probeHadBypass;
        private UpdateCheckResult _updateResults;

        public event EventHandler StateChanged;
        public event EventHandler<OperationOutcomeEventArgs> OperationCompleted;

        /// <summary>
        /// Запрос автоматической проверки Discord/YouTube (после запуска ALT или автоподбора).
        /// UI-оболочка запускает TryProbe() в UI-потоке; контроллер сам проверку не стартует.
        /// </summary>
        public event EventHandler AutoProbeRequested;

        public string LogDirectory { get { return _engineHost.LogDirectory; } }
        public bool SettingsWereCorrupt { get { return _settingsWereCorrupt; } }
        public AppState State { get { return _state; } }

        public AppController(SettingsStore settingsStore, ActiveRunStore activeStore, IEngineHost engineHost,
            BypassMonitor monitor, BypassStopper stopper, HostsInspector hostsInspector, IDiscordController discord,
            string localAppData, Func<DateTime> utcNow = null, SynchronizationContext uiContext = null,
            IProbeService probeService = null, IUpdateCheckService updateCheckService = null)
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
            _configs = new List<string>();
            _selectedConfig = "";
            _busyKind = OperationKind.None;
            _busyTitle = "";
            _lastEngineLine = "";
            _state = new AppState();
            _hosts = new HostsBlockStatus();
            _network = new NetworkStatus();
            _snapshot = new BypassSnapshot();
            _lastHostsReadUtc = DateTime.MinValue;
            _previousActiveFileExists = false;
        }

        private bool _previousActiveFileExists;

        public void Initialize()
        {
            bool corrupt;
            _settings = _settingsStore.Load(out corrupt);
            _settingsWereCorrupt = corrupt;
            if (_settings == null) _settings = new AppSettings();
            if (corrupt) LogFiles.AppendAppLog(LogDirectory, Strings.SettingsCorruptLog);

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
                    _settings.SelectedConfig = selected;
                    TrySaveSettings();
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
            RefreshRaw(true, true, true);
            RefreshActiveMatching();
            RebuildState();
        }

        private void TrySaveSettings()
        {
            try { _settingsStore.Save(_settings); }
            catch (Exception ex) { LogFiles.AppendAppLog(LogDirectory, "Не удалось сохранить settings.json: " + ex.Message); }
        }

        public string SetZapretDirectory(string path)
        {
            if (_busyKind != OperationKind.None) return Strings.ReasonBusy;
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
            try { _settingsStore.Save(next); }
            catch (Exception ex) { return string.Format(Strings.SettingsSaveErrorFormat, ex.Message); }

            _settings = next;
            _configured = true;
            _configs = configs;
            _selectedConfig = selected;
            _activeStore.Clear();
            _active = null;
            _previousActiveFileExists = false;
            if (_probeResults != null) _probeStale = true;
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
                _settings.SelectedConfig = selected;
                TrySaveSettings();
            }
        }

        private void RefreshRaw(bool forceService, bool forceHosts, bool forceNetwork)
        {
            _snapshot = _monitor.GetBypassSnapshot(forceService);
            _network = _monitor.GetNetworkStatus(forceNetwork);
            DateTime now = _utcNow();
            if (forceHosts || _hosts == null || (now - _lastHostsReadUtc) >= HostsRefreshInterval)
            {
                _hosts = _hostsInspector.Inspect();
                _lastHostsReadUtc = now;
            }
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
                _activeStore.Clear();
            }
            _active = null;
            _previousActiveFileExists = false;
        }

        private void RebuildState()
        {
            AppState s = new AppState();
            s.Configured = _configured;
            s.ZapretDir = _settings == null ? "" : (_settings.ZapretDir ?? "");
            s.Configs = new List<string>(_configs ?? new List<string>());
            s.SelectedConfig = _selectedConfig ?? "";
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

            s.Network = _network ?? new NetworkStatus();
            s.Hosts = _hosts ?? new HostsBlockStatus();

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
            if (_busyKind != OperationKind.None) return;
            RefreshRaw(false, false, false);
            RefreshActiveMatching();
            RebuildState();
        }

        public void RefreshNow()
        {
            if (_busyKind != OperationKind.None) return;
            ReloadConfigsCore();
            RefreshRaw(true, true, true);
            RefreshActiveMatching();
            RebuildState();
        }

        /// <summary>Перед открытием меню: свежие ALT, процессы и принадлежность службе; сеть и hosts — по кэшу.</summary>
        public void RefreshBeforeMenu()
        {
            if (_busyKind != OperationKind.None) return;
            ReloadConfigsCore();
            RefreshRaw(true, false, false);
            RefreshActiveMatching();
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
            _selectedConfig = found;
            _settings.SelectedConfig = found;
            TrySaveSettings();
            LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.ConfigSelectedLogFormat, found));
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
            // Прежние результаты проверок относились к другому запуску — до новой проверки они устарели.
            if (_probeResults != null) _probeStale = true;

            EndBusy();
            RebuildState();

            bool conflictOrService = _snapshot.Kind == BypassKind.Conflict || _snapshot.Kind == BypassKind.ServiceManaged;
            OperationOutcome outcome = OutcomeBuilder.BuildLaunch(result, config, pidChanged, claimed,
                _snapshot.Processes.Count, conflictOrService, activeSaveError);
            LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.EngineResultLogFormat,
                "запуск ALT", result.Started, result.Started ? result.ExitCode.ToString() : "нет", _snapshot.Processes.Count, result.LogPath ?? ""));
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
            LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.EngineResultLogFormat,
                "удаление пинов", result.Started, result.Started ? result.ExitCode.ToString() : "нет", _snapshot.Processes.Count,
                result.LogPath ?? ""));
            RaiseCompleted(outcome);
        }

        // ======================= Шаг 2: проверки, автоподбор, проверка обновлений =======================

        /// <summary>Проверка Discord-медиа и YouTube по кнопке. Во время другой операции недоступна.</summary>
        public bool TryProbe()
        {
            if (_busyKind != OperationKind.None) return false;
            RefreshRaw(true, false, false);
            RefreshActiveMatching();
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
            RefreshRaw(true, false, false);
            RefreshActiveMatching();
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
            EndBusy();
            RebuildState();
        }

        /// <summary>Автоподбор конфига движком: без -Config, с -RestartZapret -NoPrompt.</summary>
        public bool TryAutoSelect()
        {
            if (_busyKind != OperationKind.None) return false;
            ReloadConfigsCore();
            RefreshRaw(true, false, false);
            RefreshActiveMatching();
            RebuildState();
            if (!_state.CanAutoSelect) return false;

            string dir = _settings.ZapretDir;
            List<int> beforePids = _snapshot.Processes.Select(p => p.Pid).OrderBy(p => p).ToList();

            BeginBusy(OperationKind.AutoSelect, Strings.OpAutoSelect);
            ThreadPool.QueueUserWorkItem(delegate
            {
                EngineRunResult result;
                try
                {
                    result = _engineHost.Run(EngineCommands.AutoSelect(dir),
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
                PostToUi(delegate { CompleteAutoSelect(beforePids, result); });
            });
            return true;
        }

        private void CompleteAutoSelect(List<int> beforePids, EngineRunResult result)
        {
            if (result == null)
            {
                result = new EngineRunResult();
                result.Started = false;
                result.ExitCode = -1;
                result.LaunchError = "нет результата";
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

            RefreshRaw(true, true, true);
            List<int> afterPids = _snapshot.Processes.Select(p => p.Pid).OrderBy(p => p).ToList();
            bool pidChanged = !SetEquals(beforePids, afterPids);

            string lastChoiceRaw = FlowsealConfigs.ReadLastChoice(_localAppData);
            string winner = "";
            bool configClaimed = false;
            string activeSaveError = "";
            bool conflictOrService = _snapshot.Kind == BypassKind.Conflict || _snapshot.Kind == BypassKind.ServiceManaged;

            if (result.Started && result.ExitCode == 0 && !conflictOrService && pidChanged
                && _snapshot.Kind == BypassKind.RunningManual && _snapshot.Processes.Count == 1)
            {
                string found = FlowsealConfigs.FindIgnoreCase(_configs, lastChoiceRaw);
                if (found != null)
                {
                    winner = found;
                    _selectedConfig = found;
                    if (_settings != null)
                    {
                        _settings.SelectedConfig = found;
                        TrySaveSettings();
                    }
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
                        configClaimed = true;
                    }
                    catch (Exception ex)
                    {
                        activeSaveError = ex.Message;
                        _active = null;
                        _previousActiveFileExists = File.Exists(_activeStore.FilePath);
                    }
                }
            }
            if (!configClaimed) RefreshActiveMatching();
            if (_probeResults != null) _probeStale = true;

            EndBusy();
            RebuildState();

            OperationOutcome outcome = OutcomeBuilder.BuildAutoSelect(result, winner, pidChanged, configClaimed,
                _snapshot.Processes.Count, conflictOrService, activeSaveError, lastChoiceRaw);
            LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.EngineResultLogFormat,
                "автоподбор", result.Started, result.Started ? result.ExitCode.ToString() : "нет",
                _snapshot.Processes.Count, result.LogPath ?? ""));
            if (configClaimed && !string.IsNullOrEmpty(winner))
                LogFiles.AppendAppLog(LogDirectory, string.Format(Strings.ConfigSelectedLogFormat, winner));
            if (result.Started && (result.ExitCode == 0 || result.ExitCode == 2) && ShouldAutoProbeAfterLaunch()) RequestAutoProbe();
            RaiseCompleted(outcome);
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
    }
}
