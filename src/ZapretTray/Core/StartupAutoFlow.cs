using System;
using System.Collections.Generic;
using System.Linq;

namespace ZapretTray.Core
{
    public enum StartupFlowOutcome
    {
        /// <summary>Сценарий не запускался (значение по умолчанию для ChainResult).</summary>
        None,
        /// <summary>Предпосылки не позволяют управлять обходом (служба/конфликт/нет ALT) — ничего не запускалось.</summary>
        Blocked,
        /// <summary>Закреплённый ALT запущен/проверен, Discord OK (YouTube OK — зелёный, иначе жёлтый по обычной логике).</summary>
        PinnedOk,
        /// <summary>Закреплённый ALT не работает — автоподбор не запускается.</summary>
        PinnedFailed,
        /// <summary>Сохранённый ALT запущен/проверен, Discord OK и YouTube OK — оставлен.</summary>
        SavedOk,
        /// <summary>Автоподбор (ветка d) выбрал конфиг с Discord OK и YouTube OK.</summary>
        AutoSelected,
        /// <summary>Автоподбор: Discord OK, YouTube не OK ни на одном конфиге; оставлен первый Discord-конфиг.</summary>
        AutoSelectDiscordOnly,
        /// <summary>Автоподбор не подтверждён (движок/кандидат Discord не OK).</summary>
        AutoSelectFailed,
        /// <summary>Автоподбор прерван пользователем.</summary>
        AutoSelectCancelled,
        /// <summary>Пользователь отказался от перезапуска открытого Discord — движок не запускался.</summary>
        Declined
    }

    public sealed class StartupFlowRequest
    {
        public string PinnedConfig { get; set; }
        public string SelectedConfig { get; set; }
        public bool DiscordRunning { get; set; }

        public StartupFlowRequest()
        {
            PinnedConfig = "";
            SelectedConfig = "";
            DiscordRunning = false;
        }
    }

    public sealed class StartupFlowResult
    {
        public StartupFlowOutcome Outcome { get; set; }
        public string BlockedReason { get; set; }
        /// <summary>Закреплённый/сохранённый/подобранный конфиг (для Blocked/Declined может быть пустым).</summary>
        public string Config { get; set; }
        public string SavedCandidate { get; set; }
        public string Source { get; set; }
        public bool Pinned { get; set; }
        public bool Declined { get; set; }
        public bool AutoSelectRan { get; set; }
        public bool Launched { get; set; }
        public bool LeftLive { get; set; }
        public bool DiscordOk { get; set; }
        public bool YoutubeOk { get; set; }
        public EngineRunResult EngineResult { get; set; }
        public ProbeResults Probe { get; set; }
        /// <summary>Человеческая причина/замечание для статуса (например, «Закреплённый ALT … не работает»).</summary>
        public string Reason { get; set; }
        /// <summary>Куда сохранить выбранный ALT (если не пусто и SaveSelected).</summary>
        public string SelectedConfig { get; set; }
        public bool SaveSelected { get; set; }
        public string Winner { get; set; }
        public string FirstDiscordOk { get; set; }
        public int TotalConfigs { get; set; }
        public int CheckedCount { get; set; }
        public List<string> CheckedConfigs { get; set; }
        public bool RestoreVerifiedDiscord { get; set; }
        public bool RestoredFirst { get; set; }
        public AutoSelectFlowResult AutoSelect { get; set; }

        public StartupFlowResult()
        {
            BlockedReason = "";
            Config = "";
            SavedCandidate = "";
            Source = "";
            Reason = "";
            SelectedConfig = "";
            Winner = "";
            FirstDiscordOk = "";
            CheckedConfigs = new List<string>();
        }

        public string CheckedNames
        {
            get { return string.Join(", ", CheckedConfigs.ToArray()); }
        }
    }

    /// <summary>
    /// 0.6.3: какой конфиг работает у живого одиночного ручного bypass и откуда это известно
    /// (active.json → last-config.txt → выбранный ALT).
    /// </summary>
    public sealed class KnownLiveConfig
    {
        public string Config { get; set; }
        public string Source { get; set; }
        public string Detail { get; set; }

        public KnownLiveConfig()
        {
            Config = "";
            Source = "";
            Detail = "";
        }
    }

    /// <summary>
    /// Автозапуск автоподбора при старте трея и в шаге 3 цепочки (0.5.0). Однократный
    /// синхронный сценарий без таймеров и повторов:
    ///  a) служба/конфликт — ничего не запускаем, причина как раньше; VPN с маршрутом по
    ///     умолчанию — только предупреждение в логе, сценарий продолжается (0.6.1);
    ///  b) закреплённый ALT — только он: уже запущен и известен → проверить; иначе запустить
    ///     через движок и проверить; не OK — честный статус, без автоподбора;
    ///  c) сохранённый ALT (settings.selectedConfig → last-config.txt → general.bat):
    ///     запустить/проверить; Discord и YouTube OK — оставить, иначе перейти к (d);
    ///  d) комбинированный автоподбор AutoSelectFlow (Discord+YouTube) без нажатия кнопки.
    /// Если для запуска/автоподбора перезапускается открытый Discord — одно подтверждение
    /// на весь сценарий; отказ — движок не запускается, причина «автоподбор отменён».
    /// </summary>
    public sealed class StartupAutoFlow
    {
        private readonly IEngineHost _engine;
        private readonly IProbeService _probe;
        private readonly Func<BypassSnapshot> _getSnapshot;
        private readonly Func<NetworkStatus> _getNetwork;
        private readonly string _localAppData;
        private readonly string _logDirectory;
        private readonly string _dir;
        private readonly Action<string> _engineLine;
        private readonly Action<int, int, string> _onProgress;
        private readonly Func<bool> _isCancelled;
        private readonly bool _includeYoutube;
        public Action AutoSelectStarting { get; set; }
        private readonly Func<DateTime> _utcNow;

        public StartupAutoFlow(IEngineHost engine, IProbeService probe, Func<BypassSnapshot> getSnapshot,
            Func<NetworkStatus> getNetwork, string localAppData, string logDirectory, string zapretDir,
            Action<string> engineLine, Action<int, int, string> onProgress, Func<bool> isCancelled,
            Func<DateTime> utcNow = null, bool includeYoutube = true)
        {
            if (engine == null) throw new ArgumentNullException("engine");
            if (probe == null) throw new ArgumentNullException("probe");
            if (getSnapshot == null) throw new ArgumentNullException("getSnapshot");
            _engine = engine;
            _probe = probe;
            _getSnapshot = getSnapshot;
            _getNetwork = getNetwork;
            _localAppData = localAppData ?? "";
            _logDirectory = logDirectory ?? "";
            _dir = zapretDir ?? "";
            _engineLine = engineLine;
            _onProgress = onProgress;
            _isCancelled = isCancelled;
            _includeYoutube = includeYoutube;
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
        }

        private void Log(string message)
        {
            if (string.IsNullOrEmpty(_logDirectory) || string.IsNullOrEmpty(message)) return;
            try { LogFiles.AppendAppLog(_logDirectory, message); }
            catch (Exception) { }
        }

        private bool Cancelled()
        {
            try { return _isCancelled != null && _isCancelled(); }
            catch (Exception) { return false; }
        }

        private BypassSnapshot GetSnapshotSafe()
        {
            try { return _getSnapshot(); }
            catch (Exception) { return null; }
        }

        private NetworkStatus GetNetworkSafe()
        {
            if (_getNetwork == null) return null;
            try { return _getNetwork(); }
            catch (Exception) { return null; }
        }

        private EngineRunResult RunEngine(IList<string> args)
        {
            EngineRunResult run;
            try
            {
                using (EngineAttempt attempt = new EngineAttempt(Cancelled))
                    run = _engine.Run(args, _engineLine, attempt);
            }
            catch (Exception ex)
            {
                run = new EngineRunResult();
                run.Started = false;
                run.ExitCode = -1;
                run.LaunchError = ex.Message ?? "";
                run.LogPath = "";
                run.FinishedAtUtc = _utcNow();
            }
            if (run == null)
            {
                run = new EngineRunResult();
                run.Started = false;
                run.ExitCode = -1;
                run.LaunchError = "нет результата";
                run.LogPath = "";
                run.FinishedAtUtc = _utcNow();
            }
            return run;
        }

        private ProbeResults RunProbeSafe(bool pinned)
        {
            ProbeResults results;
            try { results = _probe.Run(pinned || _includeYoutube); }
            catch (Exception ex) { results = ProbeResults.InternalError(ex.Message); }
            if (results == null) results = ProbeResults.InternalError("нет результата");
            return results;
        }

        private static bool IsDiscordOk(ProbeResults probe)
        {
            return probe != null && probe.Discord != null
                && string.Equals(probe.Discord.State, ProbeConstants.StateOk, StringComparison.Ordinal);
        }

        private static bool IsYoutubeOk(ProbeResults probe)
        {
            return probe != null && probe.Youtube != null
                && string.Equals(probe.Youtube.State, ProbeConstants.StateOk, StringComparison.Ordinal);
        }

        private static string ShortName(string config)
        {
            return StatusEvaluator.ShortConfigName(config ?? "");
        }

        private string KnownManualConfig(BypassSnapshot snap, Func<BypassSnapshot, string> getKnownManualConfig)
        {
            if (getKnownManualConfig == null || snap == null) return "";
            try { return getKnownManualConfig(snap) ?? ""; }
            catch (Exception) { return ""; }
        }

        private bool EngineApplied(EngineRunResult run, string expectedConfig)
        {
            if (run == null || !run.Started || (run.ExitCode != 0 && run.ExitCode != 2)) return false;
            BypassSnapshot snap = GetSnapshotSafe();
            if (snap == null || snap.Kind != BypassKind.RunningManual) return false;
            if (snap.Processes == null || snap.Processes.Count == 0) return false;
            List<string> configs = FlowsealConfigs.List(_dir);
            string last = FlowsealConfigs.ReadLastChoice(_localAppData);
            string found = FlowsealConfigs.FindIgnoreCase(configs, last);
            if (found == null) return false;
            return string.Equals(found, expectedConfig, StringComparison.OrdinalIgnoreCase);
        }

        private string DescribeEngineFailure(EngineRunResult run)
        {
            if (run != null && run.LaunchError == Strings.AttemptTimeout) return Strings.AttemptTimeout;
            if (run == null || !run.Started)
                return "движок не запустился: " + (run == null || string.IsNullOrEmpty(run.LaunchError) ? "неизвестная ошибка" : run.LaunchError);
            if (run.ExitCode != 0 && run.ExitCode != 2) return "движок завершился с кодом " + run.ExitCode.ToString();
            BypassSnapshot snap = GetSnapshotSafe();
            if (snap == null || snap.Kind != BypassKind.RunningManual || snap.Processes == null || snap.Processes.Count == 0)
                return "нет живого процесса winws/winws2";
            return "конфиг не подтверждён (last-config.txt)";
        }

        private sealed class CandidateOutcome
        {
            public bool Declined;
            public bool Ok;
            public bool Launched;
            public bool LeftLive;
            public EngineRunResult EngineResult;
            public ProbeResults Probe;
            public bool DiscordOk;
            public bool YoutubeOk;
            public string FailureReason;
        }

        private sealed class LiveMatch
        {
            public bool Live;
            public string Name;
            public int Pid;
            public string Config;
            public string Source;
            public string Detail;

            public LiveMatch()
            {
                Name = "";
                Config = "";
                Source = "";
                Detail = "";
            }
        }

        private static bool IsSingleManualBypass(BypassSnapshot snap)
        {
            return snap != null && snap.Kind == BypassKind.RunningManual
                && snap.Processes != null && snap.Processes.Count == 1;
        }

        private static string DescribeSnapshotState(BypassSnapshot snap)
        {
            if (snap == null) return "нет снимка процессов";
            if (snap.Kind == BypassKind.NotRunning) return "процесса нет";
            if (snap.Kind == BypassKind.Conflict) return "несколько процессов winws/winws2";
            if (snap.Kind == BypassKind.ServiceManaged) return "процессом управляет служба";
            return snap.Kind.ToString();
        }

        /// <summary>
        /// 0.6.3: сопоставление живого одиночного ручного bypass с конфигом.
        /// Сначала active.json (через resolveKnown/getKnownManualConfig), затем fallback
        /// last-config.txt, затем выбранный ALT. Возвращает подробности для журнала решений.
        /// </summary>
        private LiveMatch ResolveLive(BypassSnapshot snap, List<string> configs, StartupFlowRequest request,
            Func<BypassSnapshot, string> getKnownManualConfig, Func<BypassSnapshot, KnownLiveConfig> resolveKnown)
        {
            LiveMatch live = new LiveMatch();
            if (!IsSingleManualBypass(snap))
            {
                live.Detail = DescribeSnapshotState(snap);
                return live;
            }
            BypassProcessInfo process = snap.Processes[0];
            live.Live = true;
            live.Name = string.IsNullOrEmpty(process.Name) ? "winws" : process.Name;
            live.Pid = process.Pid;

            KnownLiveConfig info = null;
            if (resolveKnown != null)
            {
                try { info = resolveKnown(snap); }
                catch (Exception) { info = null; }
            }
            if (info == null)
            {
                info = new KnownLiveConfig();
                string known = KnownManualConfig(snap, getKnownManualConfig);
                if (!string.IsNullOrEmpty(known))
                {
                    info.Config = known;
                    info.Source = "active.json";
                    info.Detail = "подтверждён active.json";
                }
                else
                {
                    string last = FlowsealConfigs.FindIgnoreCase(configs, FlowsealConfigs.ReadLastChoice(_localAppData));
                    if (last != null)
                    {
                        info.Config = last;
                        info.Source = "last-config";
                        info.Detail = "active.json не подтвердил конфиг; конфиг определён по last-config.txt";
                    }
                    else
                    {
                        string selected = FlowsealConfigs.FindIgnoreCase(configs, (request.SelectedConfig ?? "").Trim());
                        if (selected != null)
                        {
                            info.Config = selected;
                            info.Source = "settings";
                            info.Detail = "active.json не подтвердил конфиг; конфиг определён по выбранному ALT";
                        }
                        else
                        {
                            info.Detail = "конфиг не определён";
                        }
                    }
                }
            }
            live.Config = (info.Config ?? "").Trim();
            live.Source = (info.Source ?? "").Trim();
            live.Detail = (info.Detail ?? "").Trim();
            return live;
        }

        private void LogLiveFound(LiveMatch live)
        {
            if (live != null && live.Live)
            {
                string configText;
                if (string.IsNullOrEmpty(live.Config))
                {
                    configText = "не определён (" + (string.IsNullOrEmpty(live.Detail) ? "нет данных" : live.Detail) + ")";
                }
                else
                {
                    configText = "«" + live.Config + "»";
                    if (live.Source.Length > 0)
                        configText += " (источник: " + live.Source + (live.Detail.Length > 0 ? "; " + live.Detail : "") + ")";
                    else if (live.Detail.Length > 0)
                        configText += " (" + live.Detail + ")";
                }
                Log(Strings.StartupFlowLogPrefix + string.Format(Strings.StartupFlowLogLiveFoundFormat, live.Name, live.Pid, configText));
            }
            else
            {
                Log(Strings.StartupFlowLogPrefix + string.Format(Strings.StartupFlowLogNoLiveFormat,
                    live == null || string.IsNullOrEmpty(live.Detail) ? "процесса нет" : live.Detail));
            }
        }

        private CandidateOutcome RunCandidate(string config, LiveMatch live,
            Func<string, bool> confirmDiscord, bool discordRunning, ref bool discordConfirmed,
            bool restartOnProbeFail)
        {
            CandidateOutcome outcome = new CandidateOutcome();
            bool sameKnownRunning = live != null && live.Live && !string.IsNullOrEmpty(live.Config)
                && string.Equals(live.Config, config, StringComparison.OrdinalIgnoreCase);
            string decision = null;
            if (sameKnownRunning)
            {
                Log(Strings.StartupFlowLogPrefix + string.Format(Strings.StartupFlowLogLiveMatchedFormat,
                    live.Name, live.Pid, config,
                    string.IsNullOrEmpty(live.Source) ? "живой процесс" : live.Source +
                        (string.IsNullOrEmpty(live.Detail) ? "" : ": " + live.Detail)));
                // 0.6.3: сначала проба живого процесса; движок не трогаем, если Discord OK.
                ProbeResults first = RunProbeSafe(restartOnProbeFail);
                outcome.Probe = first;
                outcome.DiscordOk = IsDiscordOk(first);
                outcome.YoutubeOk = IsYoutubeOk(first);
                outcome.Ok = outcome.DiscordOk;
                outcome.LeftLive = true;
                if (outcome.DiscordOk)
                {
                    // Закреплённому достаточно Discord OK (YouTube — жёлтое предупреждение);
                    // сохранённому нужны оба, иначе как раньше — автоподбор перезапустит bypass.
                    if (restartOnProbeFail || !_includeYoutube || outcome.YoutubeOk) return outcome;
                    outcome.FailureReason = Strings.StartupYoutubeNotOkReason;
                    Log(Strings.StartupFlowLogPrefix + string.Format(Strings.StartupFlowLogLiveProbeFailedAutoFormat,
                        live.Name, live.Pid, config, Strings.StartupYoutubeNotOkReason));
                    return outcome;
                }
                outcome.Ok = false;
                outcome.FailureReason = Strings.StartupDiscordNotOkReason;
                if (!restartOnProbeFail)
                {
                    // Сохранённый: как раньше, не OK -> автоподбор (-RestartZapret).
                    Log(Strings.StartupFlowLogPrefix + string.Format(Strings.StartupFlowLogLiveProbeFailedAutoFormat,
                        live.Name, live.Pid, config, Strings.StartupDiscordNotOkReason));
                    return outcome;
                }
                // Проба не OK, а автоподбора в ветке закреплённого нет — перезапускаем через движок.
                Log(Strings.StartupFlowLogPrefix + string.Format(Strings.StartupFlowLogLiveProbeFailedRestartFormat,
                    live.Name, live.Pid, config, Strings.StartupDiscordNotOkReason));
            }
            else
            {
                if (live != null && live.Live)
                {
                    if (!string.IsNullOrEmpty(live.Config))
                    {
                        decision = string.Format(Strings.StartupFlowLogLiveMismatchRunningFormat,
                            live.Name, live.Pid, config, live.Config,
                            string.IsNullOrEmpty(live.Source) ? "источник неизвестен" : live.Source);
                    }
                    else
                    {
                        decision = string.Format(Strings.StartupFlowLogLiveMismatchUnknownFormat,
                            live.Name, live.Pid, config,
                            string.IsNullOrEmpty(live.Detail) ? "конфиг не определён" : live.Detail);
                    }
                }
                else
                {
                    decision = string.Format(Strings.StartupFlowLogNoLiveRestartFormat, config,
                        live == null || string.IsNullOrEmpty(live.Detail) ? "процесса нет" : live.Detail);
                }
            }
            if (discordRunning && !discordConfirmed)
            {
                bool confirmed = false;
                try { confirmed = confirmDiscord != null && confirmDiscord(config); }
                catch (Exception) { confirmed = false; }
                if (!confirmed)
                {
                    outcome.Declined = true;
                    return outcome;
                }
                discordConfirmed = true;
            }
            if (decision != null) Log(Strings.StartupFlowLogPrefix + decision);
            EngineRunResult run = RunEngine(EngineCommands.LaunchAlt(_dir, config));
            outcome.Launched = true;
            outcome.EngineResult = run;
            if (!EngineApplied(run, config))
            {
                outcome.FailureReason = DescribeEngineFailure(run);
                outcome.LeftLive = GetSnapshotSafe() != null && GetSnapshotSafe().Kind == BypassKind.RunningManual;
                return outcome;
            }
            outcome.LeftLive = true;
            ProbeResults probe = RunProbeSafe(restartOnProbeFail);
            outcome.Probe = probe;
            outcome.DiscordOk = IsDiscordOk(probe);
            outcome.YoutubeOk = IsYoutubeOk(probe);
            outcome.Ok = outcome.DiscordOk;
            if (!outcome.DiscordOk) outcome.FailureReason = Strings.StartupDiscordNotOkReason;
            outcome.LeftLive = outcome.LeftLive || (GetSnapshotSafe() != null && GetSnapshotSafe().Kind == BypassKind.RunningManual);
            return outcome;
        }

        public StartupFlowResult Run(StartupFlowRequest request, Func<string, bool> confirmDiscord,
            Func<BypassSnapshot, string> getKnownManualConfig)
        {
            return Run(request, confirmDiscord, getKnownManualConfig, null);
        }

        public StartupFlowResult Run(StartupFlowRequest request, Func<string, bool> confirmDiscord,
            Func<BypassSnapshot, string> getKnownManualConfig, Func<BypassSnapshot, KnownLiveConfig> resolveKnown)
        {
            if (request == null) request = new StartupFlowRequest();
            StartupFlowResult result = new StartupFlowResult();
            Log(Strings.StartupFlowLogStart);

            BypassSnapshot snap = GetSnapshotSafe();
            NetworkStatus network = GetNetworkSafe();

            // (a) Предпосылки: служба / конфликт — ничего не запускаем.
            if (snap != null && (snap.Kind == BypassKind.ServiceManaged || snap.AnyServiceOwned))
            {
                string service = string.IsNullOrEmpty(snap.RunningServiceName) ? "zapret" : snap.RunningServiceName;
                result.Outcome = StartupFlowOutcome.Blocked;
                result.BlockedReason = string.Format(Strings.ChainAutoSelectBlockedServiceFormat, service);
                Log(Strings.StartupFlowLogPrefix + result.BlockedReason);
                return result;
            }
            if (snap != null && snap.Kind == BypassKind.Conflict)
            {
                result.Outcome = StartupFlowOutcome.Blocked;
                result.BlockedReason = Strings.ChainAutoSelectBlockedConflict;
                Log(Strings.StartupFlowLogPrefix + result.BlockedReason);
                return result;
            }
            // 0.6.1: VPN/TUN с маршрутом по умолчанию — только предупреждение, не блокирует
            // запуск/проверку/автоподбор (решение владельца 21.12.2026).
            if (network != null && network.Kind == NetworkStatusKind.VpnDefault)
            {
                string adapter = string.IsNullOrEmpty(network.AdapterNames) ? "VPN/TUN" : network.AdapterNames;
                Log(Strings.StartupFlowLogPrefix + string.Format(Strings.VpnWarnLogFormat, adapter));
            }

            List<string> configs = FlowsealConfigs.List(_dir);
            result.TotalConfigs = configs.Count;
            if (configs.Count == 0)
            {
                result.Outcome = StartupFlowOutcome.Blocked;
                result.BlockedReason = Strings.ReasonNoConfigs;
                Log(Strings.StartupFlowLogPrefix + result.BlockedReason);
                return result;
            }

            // 0.6.3: что найдено и что решено делать — пишем в app.log до выбора ветки.
            LiveMatch live = ResolveLive(snap, configs, request, getKnownManualConfig, resolveKnown);
            LogLiveFound(live);

            bool discordRunning = request.DiscordRunning;
            bool discordConfirmed = false;
            Func<string, bool> confirm = confirmDiscord;

            // (b) Закреплённый ALT: только он, без автоподбора.
            string pinnedRaw = (request.PinnedConfig ?? "").Trim();
            if (pinnedRaw.Length > 0)
            {
                result.Pinned = true;
                result.Source = "pinned";
                string pinned = FlowsealConfigs.FindIgnoreCase(configs, pinnedRaw);
                if (pinned == null)
                {
                    result.Outcome = StartupFlowOutcome.PinnedFailed;
                    result.Config = pinnedRaw;
                    result.Reason = string.Format(Strings.StartupPinnedNotFoundFormat, pinnedRaw);
                    Log(Strings.StartupFlowLogPrefix + result.Reason);
                    return result;
                }
                result.Config = pinned;
                CandidateOutcome cand = RunCandidate(pinned, live, confirm, discordRunning, ref discordConfirmed, true);
                result.Launched = cand.Launched;
                result.EngineResult = cand.EngineResult;
                result.Probe = cand.Probe;
                result.DiscordOk = cand.DiscordOk;
                result.YoutubeOk = cand.YoutubeOk;
                result.LeftLive = cand.LeftLive;
                if (cand.Declined)
                {
                    result.Outcome = StartupFlowOutcome.Declined;
                    result.Declined = true;
                    result.Reason = Strings.StartupFlowDeclinedReason;
                    result.LeftLive = false;
                    Log(Strings.StartupFlowLogPrefix + result.Reason);
                    return result;
                }
                if (!cand.Ok)
                {
                    result.Outcome = StartupFlowOutcome.PinnedFailed;
                    result.Reason = string.Format(Strings.StartupPinnedFailedFormat, ShortName(pinned), cand.FailureReason ?? "");
                    Log(Strings.StartupFlowLogPrefix + result.Reason);
                    return result;
                }
                result.Outcome = StartupFlowOutcome.PinnedOk;
                Log(string.Format(Strings.StartupFlowLogPinnedOkFormat, pinned,
                    ChainCoordinator.YoutubeSummary(cand.Probe)));
                return result;
            }

            // (c) Ранее найденный/сохранённый конфиг: settings.selectedConfig → last-config.txt → general.bat.
            string saved = FlowsealConfigs.FindIgnoreCase(configs, (request.SelectedConfig ?? "").Trim());
            string savedSource = "settings";
            if (saved == null)
            {
                saved = FlowsealConfigs.FindIgnoreCase(configs, FlowsealConfigs.ReadLastChoice(_localAppData));
                savedSource = "last-config";
            }
            if (saved == null)
            {
                saved = FlowsealConfigs.FindIgnoreCase(configs, "general.bat");
                savedSource = "general";
            }

            string savedNote = "";
            if (saved != null)
            {
                result.SavedCandidate = saved;
                result.Source = savedSource;
                CandidateOutcome cand = RunCandidate(saved, live, confirm, discordRunning, ref discordConfirmed, false);
                if (cand.Declined)
                {
                    result.Outcome = StartupFlowOutcome.Declined;
                    result.Declined = true;
                    result.Config = saved;
                    result.Reason = Strings.StartupFlowDeclinedReason;
                    Log(Strings.StartupFlowLogPrefix + result.Reason);
                    return result;
                }
                if (cand.Ok && (!_includeYoutube || cand.YoutubeOk))
                {
                    result.Outcome = StartupFlowOutcome.SavedOk;
                    result.Config = saved;
                    result.Launched = cand.Launched;
                    result.EngineResult = cand.EngineResult;
                    result.Probe = cand.Probe;
                    result.DiscordOk = true;
                    result.YoutubeOk = _includeYoutube && cand.YoutubeOk;
                    result.LeftLive = cand.LeftLive;
                    result.SelectedConfig = saved;
                    result.SaveSelected = true;
                    Log(string.Format(_includeYoutube ? Strings.StartupFlowLogSavedOkFormat : Strings.DiscordSaved, saved));
                    return result;
                }
                savedNote = string.Format(Strings.StartupSavedFailedNoteFormat, saved, cand.FailureReason ?? "");
                Log(Strings.StartupFlowLogPrefix + savedNote);
            }

            if (Cancelled())
            {
                result.Outcome = StartupFlowOutcome.AutoSelectCancelled;
                result.Reason = Strings.StartupFlowCancelledReason;
                result.LeftLive = false;
                Log(Strings.StartupFlowLogPrefix + result.Reason);
                return result;
            }

            // (d) Комбинированный автоподбор Discord+YouTube без нажатия кнопки.
            if (discordRunning && !discordConfirmed)
            {
                bool confirmed = false;
                try { confirmed = confirm != null && confirm(""); }
                catch (Exception) { confirmed = false; }
                if (!confirmed)
                {
                    result.Outcome = StartupFlowOutcome.Declined;
                    result.Declined = true;
                    result.Reason = Strings.StartupFlowDeclinedReason;
                    result.LeftLive = false;
                    Log(Strings.StartupFlowLogPrefix + result.Reason);
                    return result;
                }
                discordConfirmed = true;
            }

            BypassSnapshot before = GetSnapshotSafe();
            List<int> beforePids = before == null || before.Processes == null
                ? new List<int>()
                : before.Processes.Select(p => p.Pid).OrderBy(p => p).ToList();
            if (AutoSelectStarting != null) AutoSelectStarting();
            AutoSelectFlow flow = new AutoSelectFlow(_engine, _probe, _getSnapshot, _localAppData, _logDirectory, _dir,
                _engineLine, _onProgress, _isCancelled, _utcNow, _includeYoutube);
            AutoSelectFlowResult fr;
            try { fr = flow.Run(beforePids); }
            catch (Exception ex)
            {
                fr = new AutoSelectFlowResult();
                fr.Outcome = AutoSelectFlowOutcome.EarlyEngineFailure;
                EngineRunResult err = new EngineRunResult();
                err.Started = false;
                err.ExitCode = -1;
                err.LaunchError = ex.Message ?? "";
                err.LogPath = "";
                err.FinishedAtUtc = _utcNow();
                fr.FirstResult = err;
                fr.EngineResult = err;
            }
            if (fr == null)
            {
                fr = new AutoSelectFlowResult();
                fr.Outcome = AutoSelectFlowOutcome.EarlyEngineFailure;
            }
            result.AutoSelectRan = true;
            result.AutoSelect = fr;
            result.TotalConfigs = fr.TotalConfigs;
            result.CheckedCount = fr.CheckedCount;
            result.CheckedConfigs = new List<string>(fr.CheckedConfigs);
            result.Winner = fr.Winner ?? "";
            result.FirstDiscordOk = fr.FirstDiscordOk ?? "";
            result.RestoredFirst = fr.RestoredFirst;
            result.RestoreVerifiedDiscord = fr.RestoreVerifiedDiscord;
            result.EngineResult = fr.EngineResult ?? fr.FirstResult;
            result.Probe = fr.RestoredFirst ? fr.Probe : fr.Probe ?? fr.FirstProbe;

            switch (fr.Outcome)
            {
                case AutoSelectFlowOutcome.Success:
                    result.Outcome = StartupFlowOutcome.AutoSelected;
                    result.Config = fr.Winner ?? "";
                    result.SelectedConfig = fr.Winner ?? "";
                    result.SaveSelected = result.SelectedConfig.Length > 0;
                    result.DiscordOk = true;
                    result.YoutubeOk = _includeYoutube && IsYoutubeOk(fr.Probe);
                    result.LeftLive = true;
                    result.Launched = true;
                    result.Source = "auto";
                    break;
                case AutoSelectFlowOutcome.DiscordOnly:
                    result.Outcome = StartupFlowOutcome.AutoSelectDiscordOnly;
                    result.Config = fr.FirstDiscordOk ?? "";
                    result.SelectedConfig = fr.FirstDiscordOk ?? "";
                    result.SaveSelected = result.SelectedConfig.Length > 0 && fr.RestoreVerifiedDiscord;
                    result.DiscordOk = fr.RestoreVerifiedDiscord;
                    result.YoutubeOk = false;
                    result.LeftLive = fr.RestoreVerifiedDiscord;
                    result.Launched = true;
                    result.Source = "auto";
                    result.Reason = string.Format(Strings.AutoSelectFallbackNoteFormat, fr.TotalConfigs, fr.CheckedNames);
                    break;
                case AutoSelectFlowOutcome.Cancelled:
                    result.Outcome = StartupFlowOutcome.AutoSelectCancelled;
                    string cancelledConfig = !string.IsNullOrEmpty(fr.Winner) ? fr.Winner : (fr.FirstDiscordOk ?? "");
                    result.Config = cancelledConfig;
                    result.SelectedConfig = cancelledConfig;
                    result.SaveSelected = result.SelectedConfig.Length > 0 && fr.RestoreVerifiedDiscord;
                    result.DiscordOk = fr.RestoreVerifiedDiscord;
                    result.YoutubeOk = false;
                    result.LeftLive = fr.RestoreVerifiedDiscord;
                    result.Launched = fr.RestoreVerifiedDiscord;
                    result.Source = "auto";
                    result.Reason = fr.RestoreVerifiedDiscord || cancelledConfig.Length == 0
                        ? Strings.StartupFlowCancelledReason
                        : Strings.StartupFlowCancelledReason + " " + string.Format(Strings.AutoSelectRestoreFailedNoteFormat, cancelledConfig);
                    break;
                case AutoSelectFlowOutcome.CandidateDiscordNotOk:
                    result.Outcome = StartupFlowOutcome.AutoSelectFailed;
                    result.Config = fr.Winner ?? "";
                    result.SelectedConfig = fr.Winner ?? "";
                    result.SaveSelected = result.SelectedConfig.Length > 0;
                    result.DiscordOk = false;
                    result.YoutubeOk = false;
                    result.LeftLive = true;
                    result.Launched = true;
                    result.Source = "auto";
                    result.Reason = string.Format(Strings.StartupAutoSelectFailedFormat,
                        Strings.StartupDiscordNotOkReason);
                    break;
                default:
                    result.Outcome = StartupFlowOutcome.AutoSelectFailed;
                    result.DiscordOk = false;
                    result.YoutubeOk = false;
                    result.LeftLive = false;
                    result.Launched = false;
                    result.Source = "auto";
                    string fail = DescribeEngineFailure(fr.FirstResult ?? fr.EngineResult);
                    string full = savedNote.Length > 0 ? savedNote + "; автоподбор: " + fail : "автоподбор: " + fail;
                    result.Reason = string.Format(Strings.StartupAutoSelectFailedFormat, full);
                    break;
            }
            Log(Strings.StartupFlowLogPrefix + result.Outcome + ": " + (result.Reason.Length > 0 ? result.Reason : result.Config));
            return result;
        }
    }
}
