using System;
using System.Collections.Generic;
using System.Linq;

namespace ZapretTray.Core
{
    public enum AutoSelectFlowOutcome
    {
        EarlyEngineFailure,
        CandidateDiscordNotOk,
        Success,
        DiscordOnly,
        Cancelled
    }

    public sealed class AutoSelectFlowResult
    {
        public AutoSelectFlowOutcome Outcome { get; set; }
        public EngineRunResult FirstResult { get; set; }
        public EngineRunResult EngineResult { get; set; }
        public string Winner { get; set; }
        public string FirstDiscordOk { get; set; }
        public bool PidChanged { get; set; }
        public bool ConflictOrService { get; set; }
        public string LastChoiceRaw { get; set; }
        public int TotalConfigs { get; set; }
        public int CheckedCount { get; set; }
        public List<string> CheckedConfigs { get; set; }
        public ProbeResults Probe { get; set; }
        public ProbeResults FirstProbe { get; set; }
        public bool RestoredFirst { get; set; }
        public bool RestoreVerifiedDiscord { get; set; }

        public AutoSelectFlowResult()
        {
            Winner = "";
            FirstDiscordOk = "";
            LastChoiceRaw = "";
            CheckedConfigs = new List<string>();
        }

        public string CheckedNames
        {
            get { return string.Join(", ", CheckedConfigs.ToArray()); }
        }
    }

    /// <summary>
    /// Комбинированный автоподбор (шаг 4): кандидат движка (без -Config), проверка Discord+YouTube,
    /// затем перебор остальных ALT в естественном порядке (-Config ...). Критерий успеха —
    /// Discord-медиа OK и YouTube (сайт) OK. Если YouTube не OK нигде — восстанавливается первый
    /// Discord-OK конфиг; при отмене — тоже. Движок и проверка вызываются только через интерфейсы.
    /// </summary>
    public sealed class AutoSelectFlow
    {
        private readonly IEngineHost _engine;
        private readonly IProbeService _probe;
        private readonly Func<BypassSnapshot> _getSnapshot;
        private readonly string _localAppData;
        private readonly string _logDirectory;
        private readonly string _dir;
        private readonly Action<string> _engineLine;
        private readonly Action<int, int, string> _onProgress;
        private readonly Func<bool> _isCancelled;
        private readonly Func<DateTime> _utcNow;

        public AutoSelectFlow(IEngineHost engine, IProbeService probe, Func<BypassSnapshot> getSnapshot,
            string localAppData, string logDirectory, string zapretDir, Action<string> engineLine,
            Action<int, int, string> onProgress, Func<bool> isCancelled, Func<DateTime> utcNow = null)
        {
            if (engine == null) throw new ArgumentNullException("engine");
            if (probe == null) throw new ArgumentNullException("probe");
            if (getSnapshot == null) throw new ArgumentNullException("getSnapshot");
            _engine = engine;
            _probe = probe;
            _getSnapshot = getSnapshot;
            _localAppData = localAppData ?? "";
            _logDirectory = logDirectory ?? "";
            _dir = zapretDir ?? "";
            _engineLine = engineLine;
            _onProgress = onProgress;
            _isCancelled = isCancelled;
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

        private void Progress(IList<string> configs, string name)
        {
            int index = 0;
            for (int i = 0; i < configs.Count; i++)
            {
                if (string.Equals(configs[i], name, StringComparison.OrdinalIgnoreCase)) { index = i + 1; break; }
            }
            Log(string.Format(Strings.AutoSelectProgressFormat, index, configs.Count, name));
            if (_onProgress == null) return;
            try { _onProgress(index, configs.Count, name); }
            catch (Exception) { }
        }

        private BypassSnapshot GetSnapshotSafe()
        {
            try { return _getSnapshot(); }
            catch (Exception) { return null; }
        }

        private EngineRunResult RunEngine(IList<string> args)
        {
            EngineRunResult run;
            try { run = _engine.Run(args, _engineLine); }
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

        private ProbeResults RunProbeSafe()
        {
            ProbeResults results;
            try { results = _probe.Run(); }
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

        private bool EngineApplied(EngineRunResult run, IList<string> configs, string expectedConfig, out BypassSnapshot snapshot)
        {
            snapshot = null;
            if (run == null || !run.Started || run.ExitCode != 0) return false;
            BypassSnapshot snap = GetSnapshotSafe();
            if (snap == null) return false;
            if (snap.Kind != BypassKind.RunningManual || snap.Processes == null || snap.Processes.Count == 0) return false;
            string last = FlowsealConfigs.ReadLastChoice(_localAppData);
            string found = FlowsealConfigs.FindIgnoreCase(configs, last);
            if (found == null) return false;
            if (!string.IsNullOrEmpty(expectedConfig)
                && !string.Equals(found, expectedConfig, StringComparison.OrdinalIgnoreCase)) return false;
            snapshot = snap;
            return true;
        }

        private string DescribeEngineFailure(EngineRunResult run, IList<string> configs, string expected)
        {
            if (run == null || !run.Started)
            {
                string err = run == null || string.IsNullOrEmpty(run.LaunchError) ? "неизвестная ошибка" : run.LaunchError;
                return "не запустился: " + err;
            }
            if (run.ExitCode != 0) return "код " + run.ExitCode.ToString();
            BypassSnapshot snap = GetSnapshotSafe();
            if (snap == null || snap.Kind != BypassKind.RunningManual || snap.Processes == null || snap.Processes.Count == 0)
                return "нет живого процесса winws/winws2";
            string last = FlowsealConfigs.ReadLastChoice(_localAppData);
            string found = FlowsealConfigs.FindIgnoreCase(configs, last);
            if (found == null) return "last-config.txt не указывает на ALT из папки";
            if (!string.Equals(found, expected, StringComparison.OrdinalIgnoreCase))
                return "last-config.txt указывает на другой конфиг";
            return "конфиг не подтверждён";
        }

        private static bool SetEquals(List<int> a, List<int> b)
        {
            if (a == null) a = new List<int>();
            if (b == null) b = new List<int>();
            List<int> x = a.Distinct().OrderBy(v => v).ToList();
            List<int> y = b.Distinct().OrderBy(v => v).ToList();
            if (x.Count != y.Count) return false;
            for (int i = 0; i < x.Count; i++)
            {
                if (x[i] != y[i]) return false;
            }
            return true;
        }

        public AutoSelectFlowResult Run(IList<int> beforePids)
        {
            AutoSelectFlowResult result = new AutoSelectFlowResult();
            List<string> configs = FlowsealConfigs.List(_dir);
            result.TotalConfigs = configs.Count;
            Log(string.Format(Strings.AutoSelectLogStartFormat, configs.Count));

            // (1) Движковый автоподбор как раньше: без -Config.
            EngineRunResult first = RunEngine(EngineCommands.AutoSelect(_dir));
            result.FirstResult = first;
            result.EngineResult = first;

            BypassSnapshot snap = GetSnapshotSafe();
            result.ConflictOrService = snap != null
                && (snap.Kind == BypassKind.Conflict || snap.Kind == BypassKind.ServiceManaged);
            result.LastChoiceRaw = FlowsealConfigs.ReadLastChoice(_localAppData);
            List<int> afterPids = snap == null || snap.Processes == null
                ? new List<int>()
                : snap.Processes.Select(p => p.Pid).OrderBy(p => p).ToList();
            result.PidChanged = first.Started && first.ExitCode == 0 && !SetEquals(new List<int>(beforePids ?? new List<int>()), afterPids);

            string candidate = "";
            if (first.Started && first.ExitCode == 0 && !result.ConflictOrService && result.PidChanged
                && snap != null && snap.Kind == BypassKind.RunningManual && snap.Processes.Count == 1)
            {
                string found = FlowsealConfigs.FindIgnoreCase(configs, result.LastChoiceRaw);
                if (found != null) candidate = found;
            }
            if (candidate.Length == 0)
            {
                // Ошибка/код 2/3/нет процесса/нет победителя — как раньше, без перебора.
                result.Outcome = AutoSelectFlowOutcome.EarlyEngineFailure;
                return result;
            }

            // (2) Проба кандидата: Discord ok + YouTube ok -> успех.
            Progress(configs, candidate);
            ProbeResults probe = RunProbeSafe();
            result.FirstProbe = probe;
            result.Probe = probe;
            result.CheckedCount = 1;
            result.CheckedConfigs.Add(candidate);
            Log(string.Format(Strings.AutoSelectLogCandidateFormat, candidate,
                ChainCoordinator.DiscordSummary(probe), ChainCoordinator.YoutubeSummary(probe)));

            bool discordOk = IsDiscordOk(probe);
            bool youtubeOk = IsYoutubeOk(probe);
            if (!discordOk)
            {
                // Discord не ok уже на первом кандидате — без перебора YouTube-цикла.
                result.Outcome = AutoSelectFlowOutcome.CandidateDiscordNotOk;
                result.Winner = candidate;
                return result;
            }
            result.FirstDiscordOk = candidate;
            if (youtubeOk)
            {
                result.Outcome = AutoSelectFlowOutcome.Success;
                result.Winner = candidate;
                Log(string.Format(Strings.AutoSelectLogSuccessFormat, candidate, result.CheckedCount, result.TotalConfigs));
                return result;
            }

            // (3) Discord ok, YouTube не ok -> перебор остальных general*.bat в естественном порядке.
            for (int i = 0; i < configs.Count; i++)
            {
                string name = configs[i];
                if (string.Equals(name, candidate, StringComparison.OrdinalIgnoreCase)) continue;
                if (Cancelled())
                {
                    result.Outcome = AutoSelectFlowOutcome.Cancelled;
                    FinishRestore(result, configs, candidate);
                    return result;
                }
                Progress(configs, name);
                EngineRunResult run = RunEngine(EngineCommands.LaunchAlt(_dir, name));
                BypassSnapshot applied;
                if (!EngineApplied(run, configs, name, out applied))
                {
                    result.CheckedCount++;
                    result.CheckedConfigs.Add(name);
                    Log(string.Format(Strings.AutoSelectLogEngineFailFormat, name, DescribeEngineFailure(run, configs, name)));
                    continue;
                }
                ProbeResults p = RunProbeSafe();
                result.CheckedCount++;
                result.CheckedConfigs.Add(name);
                bool dOk = IsDiscordOk(p);
                bool yOk = IsYoutubeOk(p);
                Log(string.Format(Strings.AutoSelectLogYoutubeFailFormat, name,
                    ChainCoordinator.DiscordSummary(p), ChainCoordinator.YoutubeSummary(p)));
                if (dOk && yOk)
                {
                    result.Outcome = AutoSelectFlowOutcome.Success;
                    result.Winner = name;
                    result.Probe = p;
                    result.EngineResult = run;
                    Log(string.Format(Strings.AutoSelectLogSuccessFormat, name, result.CheckedCount, result.TotalConfigs));
                    return result;
                }
            }

            if (Cancelled())
            {
                result.Outcome = AutoSelectFlowOutcome.Cancelled;
                FinishRestore(result, configs, candidate);
                return result;
            }

            // (4) Ни один ALT не дал YouTube ok: вернуть первый Discord-OK и честно сообщить.
            result.Outcome = AutoSelectFlowOutcome.DiscordOnly;
            FinishRestore(result, configs, candidate);
            return result;
        }

        private void FinishRestore(AutoSelectFlowResult result, IList<string> configs, string first)
        {
            result.Winner = first;
            BypassSnapshot snap = GetSnapshotSafe();
            string last = FlowsealConfigs.ReadLastChoice(_localAppData);
            string lastFound = FlowsealConfigs.FindIgnoreCase(configs, last);
            bool live = snap != null && snap.Kind == BypassKind.RunningManual
                && snap.Processes != null && snap.Processes.Count > 0
                && lastFound != null && string.Equals(lastFound, first, StringComparison.OrdinalIgnoreCase);
            if (!live)
            {
                result.RestoredFirst = true;
                EngineRunResult run = RunEngine(EngineCommands.LaunchAlt(_dir, first));
                result.EngineResult = run;
                BypassSnapshot after;
                if (EngineApplied(run, configs, first, out after))
                {
                    ProbeResults p = RunProbeSafe();
                    result.Probe = p;
                    result.RestoreVerifiedDiscord = IsDiscordOk(p);
                }
                else
                {
                    result.Probe = result.FirstProbe;
                    result.RestoreVerifiedDiscord = false;
                }
            }
            else
            {
                result.Probe = result.FirstProbe;
                result.RestoreVerifiedDiscord = IsDiscordOk(result.FirstProbe);
            }

            if (result.Outcome == AutoSelectFlowOutcome.Cancelled)
                Log(string.Format(Strings.AutoSelectLogCancelledFormat, result.CheckedCount, result.TotalConfigs, first));
            else
                Log(string.Format(Strings.AutoSelectLogFallbackFormat, result.TotalConfigs, result.CheckedNames, first));
        }
    }
}
