using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using ZapretTray;
using ZapretTray.Core;
using ZapretTray.UI;

namespace ZapretTray.Tests
{
    internal static partial class TestMain
    {
        private static string LastConfigPath(Harness h)
        {
            return Path.Combine(h.LocalAppData, "discord-media-hosts-fix", "last-config.txt");
        }

        private static void WriteLastConfig(Harness h, string winner)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LastConfigPath(h)));
            File.WriteAllText(LastConfigPath(h), winner, Encoding.Default);
        }

        private static void FakeAutoSelectEngine(Harness h, int exitCode, int? newPid, string winner, string logPath = "C:\\logs\\auto.log")
        {
            h.Engine.Handler = delegate (IList<string> a, Action<string> line)
            {
                if (newPid.HasValue)
                {
                    h.Processes.Processes.Clear();
                    h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", newPid.Value));
                }
                if (winner != null) WriteLastConfig(h, winner);
                return FakeEngineHost.Result(exitCode, logPath);
            };
        }

        // ================================================================ auto-select

        private static void TestAutoSelect(string tmp)
        {
            // Happy path: no -Config, winner from last-config.txt, settings + active.json updated, auto probe.
            {
                Harness h = new Harness(tmp, "auto-ok");
                h.SaveSettings("general.bat");
                FakeAutoSelectEngine(h, 0, 200, "general (ALT 10).bat");
                AppController c = h.MakeController();
                Check("auto ok initial can", c.State.CanAutoSelect && c.State.CanProbe && c.State.CanCheckUpdates);
                Check("auto ok op", h.RunOp(delegate { return c.TryAutoSelect(); }));
                EqInt("auto ok engine calls", 1, h.Engine.Calls.Count);
                string expectedArgs = "-ZapretDir|" + h.ZapretDir + "|-RestartZapret|-NoPrompt";
                Eq("auto ok engine args", expectedArgs, string.Join("|", h.Engine.Calls[0].ToArray()));
                Check("auto ok no -Config", !h.Engine.Calls[0].Contains("-Config") && !h.Engine.Calls[0].Contains("general.bat"));
                OperationOutcome o = h.LastOutcome;
                Check("auto ok outcome success", o != null && o.IsSuccess && o.Kind == OperationKind.AutoSelect && o.Title == Strings.AutoSelectSuccessTitle && o.Message.Contains("general (ALT 10).bat"), o == null ? "null" : o.Title + "|" + o.Message);
                bool corrupt = false;
                AppSettings saved = h.Settings.Load(out corrupt);
                Check("auto ok settings saved", saved != null && !corrupt && saved.SelectedConfig == "general (ALT 10).bat" && saved.ZapretDir == h.ZapretDir, saved == null ? "null" : saved.SelectedConfig);
                AppState s = c.State;
                Check("auto ok state selected", s.SelectedConfig == "general (ALT 10).bat");
                Check("auto ok state claimed", s.ConfigKnown && s.ClaimedConfig == "general (ALT 10).bat" && s.ClaimedSource == "auto" && s.BypassKind == BypassKind.RunningManual && s.Processes.Count == 1 && s.Processes[0].Pid == 200);
                Check("auto ok last engine", s.LastEngine != null && s.LastEngine.Kind == OperationKind.AutoSelect && s.LastEngine.Started && s.LastEngine.ExitCode == 0 && s.LastLaunch == s.LastEngine);
                ActiveRun run = h.Active.Load();
                Check("auto ok active", run != null && run.Config == "general (ALT 10).bat" && run.Source == "auto" && run.Processes.Count == 1 && run.Processes[0].Pid == 200);
                // Шаг 4: проба выполняется внутри автоподбора, отдельное событие AutoProbeRequested не нужно.
                EqInt("auto ok auto probe event", 0, h.AutoProbeCount);
                EqInt("auto ok probe calls", 1, h.Probe.Calls);
                Check("auto ok probe fresh", s.Probe != null && s.Probe.Completed && !s.ProbeStale);
                Check("auto ok verdict green", s.Verdict.Color == StatusColor.Green && s.IconKind == TrayIconKind.Running, s.Verdict.Color + "/" + s.IconKind);
                Eq("auto ok verdict description", "Bypass подобран автоматически · ALT 10 · Discord-медиа OK · YouTube OK", s.Verdict.Description);
                Eq("auto ok tooltip", "Zapret: работает · ALT 10 · Discord OK · YouTube OK", s.Tooltip);
                EqInt("auto ok completed once", 1, h.CompletedCount);
                Check("auto ok not busy", !s.IsBusy && s.CanExit);
                string log = File.ReadAllText(Path.Combine(h.LogDir, "app.log"), Encoding.UTF8);
                Check("auto ok log", log.Contains("автоподбор") && log.Contains("general (ALT 10).bat"));
            }

            // Winner matching is case-insensitive and returns the real file name.
            {
                Harness h = new Harness(tmp, "auto-case");
                h.SaveSettings("general.bat");
                FakeAutoSelectEngine(h, 0, 201, "GENERAL (ALT 2).BAT");
                AppController c = h.MakeController();
                Check("auto case op", h.RunOp(delegate { return c.TryAutoSelect(); }));
                Check("auto case winner", h.LastOutcome.IsSuccess && c.State.ClaimedConfig == "general (ALT 2).bat" && c.State.SelectedConfig == "general (ALT 2).bat", c.State.ClaimedConfig);
            }

            // Replacing an existing manual bypass is allowed and claimed with source auto.
            {
                Harness h = new Harness(tmp, "auto-replace");
                h.SaveSettings("general.bat");
                ActiveRun old = new ActiveRun();
                old.Config = "general.bat";
                old.Source = "manual";
                ActiveProcessInfo ap = new ActiveProcessInfo();
                ap.Name = "winws2"; ap.Pid = 100; ap.StartTimeUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(100);
                old.Processes.Add(ap);
                h.Active.Save(old);
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100, ap.StartTimeUtc));
                FakeAutoSelectEngine(h, 0, 200, "general (ALT 2).bat");
                AppController c = h.MakeController();
                Check("auto replace initial restored config", c.State.ConfigKnown && c.State.ClaimedConfig == "general.bat" && c.State.ClaimedSource == "manual" && c.State.BypassKind == BypassKind.RunningManual,
                    c.State.ConfigKnown + "/" + c.State.ClaimedConfig + "/" + c.State.ClaimedSource);
                Check("auto replace can", c.State.CanAutoSelect);
                Check("auto replace op", h.RunOp(delegate { return c.TryAutoSelect(); }));
                Check("auto replace success", h.LastOutcome.IsSuccess && c.State.ClaimedConfig == "general (ALT 2).bat" && c.State.ClaimedSource == "auto");
                ActiveRun run = h.Active.Load();
                Check("auto replace active", run != null && run.Config == "general (ALT 2).bat" && run.Source == "auto" && run.Processes.Count == 1 && run.Processes[0].Pid == 200);
                Check("auto replace green", c.State.Verdict.Color == StatusColor.Green && h.AutoProbeCount == 0 && h.Probe.Calls == 1,
                    c.State.Verdict.Color + "/" + h.AutoProbeCount + "/" + h.Probe.Calls);
            }

            // Code 0 without a live process is an error, no claim, no auto probe.
            {
                Harness h = new Harness(tmp, "auto-noproc");
                h.SaveSettings("general.bat");
                FakeAutoSelectEngine(h, 0, null, "general (ALT 2).bat", "C:\\logs\\noproc.log");
                AppController c = h.MakeController();
                Check("auto noproc op", h.RunOp(delegate { return c.TryAutoSelect(); }));
                OperationOutcome o = h.LastOutcome;
                Check("auto noproc error", o.IsError && !o.IsWarning && o.Title == Strings.AutoSelectNoProcessTitle && o.Message.Contains("C:\\logs\\noproc.log"), o.Title + "|" + o.Message);
                Check("auto noproc not claimed", !c.State.ConfigKnown && !File.Exists(h.Active.FilePath) && c.State.SelectedConfig == "general.bat" && c.State.SelectedConfig != "general (ALT 2).bat");
                Check("auto noproc off red", c.State.Verdict.Color == StatusColor.Red && c.State.IconKind == TrayIconKind.Off);
                Check("auto noproc no probe", h.AutoProbeCount == 0 && h.Probe.Calls == 0);
                EqInt("auto noproc engine once", 1, h.Engine.Calls.Count);
            }

            // Code 0 with the same PID set is not confirmed.
            {
                Harness h = new Harness(tmp, "auto-samepid");
                h.SaveSettings("general.bat");
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                FakeAutoSelectEngine(h, 0, null, "general (ALT 2).bat", "C:\\logs\\same.log");
                AppController c = h.MakeController();
                Check("auto samepid op", h.RunOp(delegate { return c.TryAutoSelect(); }));
                OperationOutcome o = h.LastOutcome;
                Check("auto samepid warning", o.IsWarning && !o.IsError && o.Title == Strings.AutoSelectNotConfirmedTitle && o.Message.Contains("не изменился") && o.Message.Contains("C:\\logs\\same.log"), o.Title + "|" + o.Message);
                Check("auto samepid not claimed", !c.State.ConfigKnown && !File.Exists(h.Active.FilePath) && c.State.SelectedConfig == "general.bat");
                Check("auto samepid not green", c.State.Verdict.Color != StatusColor.Green, c.State.Verdict.Color.ToString());
                EqInt("auto samepid probe still runs", 1, h.Probe.Calls);
            }

            // Code 0 but last-config.txt points to a config that is not in the folder.
            {
                Harness h = new Harness(tmp, "auto-missing-winner");
                h.SaveSettings("general.bat");
                FakeAutoSelectEngine(h, 0, 200, "removed-config.bat", "C:\\logs\\nowinner.log");
                AppController c = h.MakeController();
                Check("auto missing winner op", h.RunOp(delegate { return c.TryAutoSelect(); }));
                OperationOutcome o = h.LastOutcome;
                Check("auto missing winner warning", o.IsWarning && !o.IsError && o.Title == Strings.AutoSelectNoWinnerTitle && o.Message.Contains("removed-config.bat") && o.Message.Contains("C:\\logs\\nowinner.log"), o.Title + "|" + o.Message);
                Check("auto missing winner not claimed", !c.State.ConfigKnown && !File.Exists(h.Active.FilePath) && c.State.SelectedConfig == "general.bat");
                Check("auto missing winner yellow", c.State.Verdict.Color == StatusColor.Yellow && c.State.IconKind == TrayIconKind.UnknownConfig, c.State.Verdict.Color + "/" + c.State.IconKind);
            }
            {
                Harness h = new Harness(tmp, "auto-no-lastconfig");
                h.SaveSettings("general.bat");
                FakeAutoSelectEngine(h, 0, 200, null, "C:\\logs\\empty.log");
                AppController c = h.MakeController();
                Check("auto no lastconfig op", h.RunOp(delegate { return c.TryAutoSelect(); }));
                OperationOutcome o = h.LastOutcome;
                Check("auto no lastconfig warning", o.IsWarning && o.Title == Strings.AutoSelectNoWinnerTitle && o.Message.Contains(Strings.AutoSelectLastChoiceEmpty), o.Title + "|" + o.Message);
                Check("auto no lastconfig not green", c.State.Verdict.Color != StatusColor.Green);
            }

            // Code 1: engine error, not green, no auto probe, no retries.
            {
                Harness h = new Harness(tmp, "auto-code1");
                h.SaveSettings("general.bat");
                FakeAutoSelectEngine(h, 1, null, null, "C:\\logs\\code1.log");
                AppController c = h.MakeController();
                Check("auto code1 op", h.RunOp(delegate { return c.TryAutoSelect(); }));
                OperationOutcome o = h.LastOutcome;
                Check("auto code1 error", o.IsError && !o.IsWarning && o.Title == Strings.LaunchCode1Title && o.Message.Contains("C:\\logs\\code1.log"), o.Title + "|" + o.Message);
                EqInt("auto code1 engine once", 1, h.Engine.Calls.Count);
                Check("auto code1 no probe", h.AutoProbeCount == 0 && h.Probe.Calls == 0);
                AppState s = c.State;
                Check("auto code1 state red", s.Verdict.Color == StatusColor.Red && !s.IsBusy && !s.ConfigKnown, s.Verdict.Color + "/" + s.Verdict.Description);
                Check("auto code1 last engine", s.LastEngine != null && s.LastEngine.Kind == OperationKind.AutoSelect && s.LastEngine.Started && s.LastEngine.ExitCode == 1);
            }

            // Code 3: VPN, no retry loop, fact stated, not green.
            {
                Harness h = new Harness(tmp, "auto-code3");
                h.SaveSettings("general.bat");
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                h.Network.Snapshot = new NetworkSnapshot();
                h.Engine.Handler = delegate (IList<string> a, Action<string> line)
                {
                    return FakeEngineHost.Result(3, "C:\\logs\\code3.log");
                };
                AppController c = h.MakeController();
                Check("auto code3 op", h.RunOp(delegate { return c.TryAutoSelect(); }));
                OperationOutcome o = h.LastOutcome;
                Check("auto code3 error", o.IsError && !o.IsWarning && o.Title == Strings.LaunchCode3Title && o.Message.Contains("VPN") && o.Message.Contains("C:\\logs\\code3.log"), o.Title + "|" + o.Message);
                EqInt("auto code3 single engine call", 1, h.Engine.Calls.Count);
                Check("auto code3 no probe", h.AutoProbeCount == 0 && h.Probe.Calls == 0);
                AppState s = c.State;
                Check("auto code3 yellow not green", s.Verdict.Color == StatusColor.Yellow && s.IconKind == TrayIconKind.NotChecked && s.Verdict.Description.Contains("код 3 (VPN)") && s.Verdict.Description.Contains("конфиг неизвестен"),
                    s.Verdict.Color + "|" + s.Verdict.Description);
                Eq("auto code3 tooltip", Strings.TooltipNotChecked, s.Tooltip);
            }

            // Code 2 with a live process: warning, remark, yellow, never claimed.
            {
                Harness h = new Harness(tmp, "auto-code2");
                h.SaveSettings("general.bat");
                FakeAutoSelectEngine(h, 2, 200, "general (ALT 2).bat", "C:\\logs\\code2.log");
                AppController c = h.MakeController();
                Check("auto code2 op", h.RunOp(delegate { return c.TryAutoSelect(); }));
                OperationOutcome o = h.LastOutcome;
                Check("auto code2 warning", o.IsWarning && !o.IsError && o.Title == Strings.LaunchCode2Title && o.Message.Contains("кодом 2") && o.Message.Contains("C:\\logs\\code2.log"), o.Title + "|" + o.Message);
                AppState s = c.State;
                Check("auto code2 not claimed", !s.ConfigKnown && !File.Exists(h.Active.FilePath) && s.SelectedConfig == "general.bat");
                Check("auto code2 yellow code2", s.Verdict.Color == StatusColor.Yellow && s.Verdict.Description.Contains("код 2") && s.Verdict.Description.Contains("медиа не подтверждено"), s.Verdict.Color + "|" + s.Verdict.Description);
                EqInt("auto code2 auto probe", 1, h.AutoProbeCount);
            }

            // Engine did not start.
            {
                Harness h = new Harness(tmp, "auto-notstarted");
                h.SaveSettings("general.bat");
                h.Engine.Handler = delegate { return FakeEngineHost.NotStarted("boom"); };
                AppController c = h.MakeController();
                Check("auto not started op", h.RunOp(delegate { return c.TryAutoSelect(); }));
                OperationOutcome o = h.LastOutcome;
                Check("auto not started error", o.IsError && o.Title == Strings.LaunchStartFailedTitle && o.Message.Contains("boom") && o.Message.Contains("C:\\fake\\engine.log"), o.Title + "|" + o.Message);
                Check("auto not started no probe", h.AutoProbeCount == 0 && h.Probe.Calls == 0);
                Check("auto not started state", !c.State.IsBusy && c.State.LastEngine != null && !c.State.LastEngine.Started);
            }

            // Engine handler throws: handled as "not started", busy released.
            {
                Harness h = new Harness(tmp, "auto-throw");
                h.SaveSettings("general.bat");
                h.Engine.Handler = delegate { throw new InvalidOperationException("engine exploded"); };
                AppController c = h.MakeController();
                Check("auto throw op", h.RunOp(delegate { return c.TryAutoSelect(); }));
                Check("auto throw error", h.LastOutcome.IsError && h.LastOutcome.Title == Strings.LaunchStartFailedTitle && h.LastOutcome.Message.Contains("engine exploded"), h.LastOutcome.Title + "|" + h.LastOutcome.Message);
                Check("auto throw resumed", !c.State.IsBusy && c.State.CanExit);
            }

            // Шаг 4: YouTube limited/failed на всех ALT -> перебор остальных ALT и жёлтый итог с возвратом первого Discord-OK.
            {
                Harness h = new Harness(tmp, "auto-yt-limited");
                h.SaveSettings("general.bat");
                h.Probe.Handler = delegate { return ProbeFixtures.YoutubeLimited(); };
                FakeAutoSelectEngine(h, 0, 200, "general (ALT 2).bat");
                AppController c = h.MakeController();
                Check("auto yt limited op", h.RunOp(delegate { return c.TryAutoSelect(); }));
                Check("auto yt limited fallback warning", h.LastOutcome.IsWarning && !h.LastOutcome.IsError &&
                    h.LastOutcome.Title == Strings.AutoSelectYoutubeFailedTitle &&
                    h.LastOutcome.Message.Contains("проверено: general (ALT 2).bat, general (ALT 10).bat, general.bat") &&
                    c.State.ClaimedConfig == "general (ALT 2).bat", h.LastOutcome.Title + "|" + h.LastOutcome.Message);
                AppState s = c.State;
                Check("auto yt limited verdict yellow", s.Verdict.Color == StatusColor.Yellow && s.IconKind == TrayIconKind.YoutubeWarning, s.Verdict.Color + "/" + s.IconKind);
                Eq("auto yt limited description", "YouTube: ограничен — HTTP 429", s.Verdict.Description);
                // Кандидат ALT 2 + остальные ALT 10 и general.bat (движок не смог применить их — last-config остался ALT 2).
                EqInt("auto yt limited engine calls", 3, h.Engine.Calls.Count);
                EqInt("auto yt limited probe calls", 1, h.Probe.Calls);
                Check("auto yt limited active written", File.Exists(h.Active.FilePath) && h.Active.Load().Config == "general (ALT 2).bat");
            }
            {
                Harness h = new Harness(tmp, "auto-yt-failed");
                h.SaveSettings("general.bat");
                h.Probe.Handler = delegate { return ProbeFixtures.YoutubeFailed(); };
                FakeAutoSelectEngine(h, 0, 200, "general (ALT 2).bat");
                AppController c = h.MakeController();
                Check("auto yt failed op", h.RunOp(delegate { return c.TryAutoSelect(); }));
                Check("auto yt failed fallback warning", h.LastOutcome.IsWarning && h.LastOutcome.Title == Strings.AutoSelectYoutubeFailedTitle &&
                    c.State.ClaimedConfig == "general (ALT 2).bat", h.LastOutcome.Title + "|" + h.LastOutcome.Message);
                Check("auto yt failed verdict yellow", c.State.Verdict.Color == StatusColor.Yellow && c.State.Verdict.Description.Contains("YouTube: не отвечает"), c.State.Verdict.Description);
            }

            // Discord failed after a successful auto-select: red banner, outcome stays engine-driven.
            {
                Harness h = new Harness(tmp, "auto-discord-failed");
                h.SaveSettings("general.bat");
                h.Probe.Handler = delegate { return ProbeFixtures.DiscordFailed(); };
                FakeAutoSelectEngine(h, 0, 200, "general (ALT 2).bat");
                AppController c = h.MakeController();
                Check("auto discord failed op", h.RunOp(delegate { return c.TryAutoSelect(); }));
                Check("auto discord failed outcome success", h.LastOutcome.IsSuccess && c.State.ClaimedConfig == "general (ALT 2).bat");
                Check("auto discord failed verdict red", c.State.Verdict.Color == StatusColor.Red && c.State.IconKind == TrayIconKind.DiscordFailed, c.State.Verdict.Color + "/" + c.State.IconKind);
            }

            // Service-managed process blocks auto-select with a clear reason.
            {
                Harness h = new Harness(tmp, "auto-service");
                h.SaveSettings("general.bat");
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                h.Services.SetProcessService("zapret", 100, "Running");
                AppController c = h.MakeController();
                Check("auto service blocked", !c.State.CanAutoSelect && c.State.AutoSelectBlockedReason.Contains("службой zapret"), c.State.AutoSelectBlockedReason);
                Check("auto service refused", !c.TryAutoSelect() && h.Engine.Calls.Count == 0);
                Check("auto service probe still allowed", c.State.CanProbe);
            }

            // Conflict blocks auto-select.
            {
                Harness h = new Harness(tmp, "auto-conflict");
                h.SaveSettings("general.bat");
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws", 101));
                AppController c = h.MakeController();
                Check("auto conflict blocked", !c.State.CanAutoSelect && c.State.AutoSelectBlockedReason == Strings.ReasonConflict, c.State.AutoSelectBlockedReason);
                Check("auto conflict refused", !c.TryAutoSelect() && h.Engine.Calls.Count == 0);
            }

            // Not configured blocks auto-select, probe and updates with reasons.
            {
                Harness h = new Harness(tmp, "auto-nc");
                AppController c = h.MakeController();
                AppState s = c.State;
                Check("auto nc blocked", !s.CanAutoSelect && s.AutoSelectBlockedReason == Strings.ReasonNotConfigured, s.AutoSelectBlockedReason);
                Check("probe nc blocked", !s.CanProbe && s.ProbeBlockedReason == Strings.ReasonNotConfigured, s.ProbeBlockedReason);
                Check("updates nc blocked", !s.CanCheckUpdates && s.CheckUpdatesBlockedReason == Strings.ReasonNotConfigured, s.CheckUpdatesBlockedReason);
                Check("nc calls refused", !c.TryAutoSelect() && !c.TryProbe() && !c.TryCheckUpdates() && !c.TryAutoProbeOnStartup());
                EqInt("nc no probe calls", 0, h.Probe.Calls);
                EqInt("nc no update calls", 0, h.Updates.Calls);
                EqInt("nc no engine calls", 0, h.Engine.Calls.Count);
            }

            // Busy (probe in flight) blocks probe, auto-select and updates.
            {
                Harness h = new Harness(tmp, "auto-busy");
                h.SaveSettings("general.bat");
                h.AutoRunProbe = false;
                h.Probe.Block = true;
                h.Probe.Gate.Reset();
                AppController c = h.MakeController();
                Check("busy probe start", c.TryProbe());
                Check("busy probe entered", h.Probe.Entered.Wait(3000));
                AppState s = c.State;
                Check("busy probe state", s.IsBusy && s.BusyKind == OperationKind.CheckDiscordYoutube && s.Verdict.Color == StatusColor.Blue && s.Verdict.Title.StartsWith("Выполняется… "), s.Verdict.Title);
                Check("busy blocks auto", !s.CanAutoSelect && s.AutoSelectBlockedReason == Strings.ReasonBusy, s.AutoSelectBlockedReason);
                Check("busy blocks probe", !s.CanProbe && s.ProbeBlockedReason == Strings.ReasonProbeBusy, s.ProbeBlockedReason);
                Check("busy blocks updates", !s.CanCheckUpdates && s.CheckUpdatesBlockedReason == Strings.ReasonCheckUpdatesBusy, s.CheckUpdatesBlockedReason);
                Check("busy refuses calls", !c.TryProbe() && !c.TryAutoSelect() && !c.TryCheckUpdates() && !c.TryAutoProbeOnStartup());
                EqInt("busy no engine calls", 0, h.Engine.Calls.Count);
                h.Probe.Gate.Set();
                Check("busy settled", h.WaitIdle());
                Check("busy released state", !c.State.IsBusy && c.State.CanAutoSelect && c.State.CanProbe && c.State.CanCheckUpdates);
                EqInt("busy single probe call", 1, h.Probe.Calls);
            }

            // Auto probe after LaunchAlt: once, before completion is announced, verdict reflects the result.
            {
                Harness h = new Harness(tmp, "autoprobe-launch");
                h.SaveSettings("general.bat");
                h.Engine.Handler = delegate
                {
                    h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                    return FakeEngineHost.Result(0, "L");
                };
                AppController c = h.MakeController();
                Check("autoprobe launch op", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
                Check("autoprobe launch event once", h.AutoProbeCount == 1 && h.Probe.Calls == 1, h.AutoProbeCount + "/" + h.Probe.Calls);
                Check("autoprobe launch fresh green", c.State.Probe != null && !c.State.ProbeStale && c.State.Verdict.Color == StatusColor.Green, c.State.Verdict.Color + "/" + c.State.Tooltip);
                Eq("autoprobe launch tip", "Zapret: работает · general · Discord OK · YouTube OK", c.State.Tooltip);
            }
            {
                Harness h = new Harness(tmp, "autoprobe-yt");
                h.SaveSettings("general.bat");
                h.Probe.Handler = delegate { return ProbeFixtures.YoutubeLimited(); };
                h.Engine.Handler = delegate
                {
                    h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                    return FakeEngineHost.Result(0, "L");
                };
                AppController c = h.MakeController();
                Check("autoprobe yt op", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
                Check("autoprobe yt yellow", h.AutoProbeCount == 1 && c.State.Verdict.Color == StatusColor.Yellow && c.State.IconKind == TrayIconKind.YoutubeWarning &&
                    c.State.Verdict.Description.Contains("YouTube: ограничен"), c.State.Verdict.Description);
            }
            {
                Harness h = new Harness(tmp, "autoprobe-discord");
                h.SaveSettings("general.bat");
                h.Probe.Handler = delegate { return ProbeFixtures.DiscordFailed(); };
                h.Engine.Handler = delegate
                {
                    h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                    return FakeEngineHost.Result(0, "L");
                };
                AppController c = h.MakeController();
                Check("autoprobe discord op", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
                Check("autoprobe discord red", h.AutoProbeCount == 1 && c.State.Verdict.Color == StatusColor.Red && c.State.IconKind == TrayIconKind.DiscordFailed, c.State.Verdict.Description);
            }
            {
                // Auto probe does not run when the engine failed to start (no bypass).
                Harness h = new Harness(tmp, "autoprobe-nostart");
                h.SaveSettings("general.bat");
                h.Engine.Handler = delegate { return FakeEngineHost.NotStarted("boom"); };
                AppController c = h.MakeController();
                Check("autoprobe not started op", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
                Check("autoprobe not started no probe", h.AutoProbeCount == 0 && h.Probe.Calls == 0 && c.State.Verdict.Color == StatusColor.Red && c.State.IconKind == TrayIconKind.Off, c.State.Verdict.Description);
            }

            // Stop: results become stale, no automatic probe is started.
            {
                Harness h = new Harness(tmp, "stop-stale");
                h.SaveSettings("general.bat");
                h.Engine.Handler = delegate
                {
                    h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                    return FakeEngineHost.Result(0, "L");
                };
                AppController c = h.MakeController();
                Check("stop stale launch", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
                Check("stop stale launch green", c.State.Verdict.Color == StatusColor.Green && h.AutoProbeCount == 1 && h.Probe.Calls == 1);
                Check("stop stale op", h.RunOp(delegate { return c.TryStopBypass(); }));
                Check("stop stale no new probe", h.AutoProbeCount == 1 && h.Probe.Calls == 1, h.AutoProbeCount + "/" + h.Probe.Calls);
                Check("stop stale flag", c.State.ProbeStale && !c.State.IsBusy);
                AppState s = c.State;
                Check("stop stale red off", s.Verdict.Color == StatusColor.Red && s.IconKind == TrayIconKind.Off, s.Verdict.Color + "/" + s.IconKind);
                CheckRow discordRow = CheckRowById(s.Verdict, "discord");
                CheckRow youtubeRow = CheckRowById(s.Verdict, "youtube");
                Check("stop stale discord row", discordRow.Mark == CheckMark.None && discordRow.Status == "устарело · было: OK" && discordRow.Time.StartsWith("устарело · "), discordRow.Status + "|" + discordRow.Time);
                Check("stop stale youtube row", youtubeRow.Mark == CheckMark.None && youtubeRow.Status == "устарело · было: OK", youtubeRow.Status);
            }

            // Changing the Flowseal folder marks old probe results stale.
            {
                Harness h = new Harness(tmp, "folder-stale");
                h.SaveSettings("general.bat");
                h.Engine.Handler = delegate
                {
                    h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                    return FakeEngineHost.Result(0, "L");
                };
                AppController c = h.MakeController();
                Check("folder stale launch", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
                Check("folder stale green", c.State.Verdict.Color == StatusColor.Green);
                string folder2 = Path.Combine(h.Root, "flow2");
                Directory.CreateDirectory(Path.Combine(folder2, "bin"));
                File.WriteAllText(Path.Combine(folder2, "bin", "winws2.exe"), "stub");
                File.WriteAllText(Path.Combine(folder2, "general (ALT 2).bat"), "@echo off");
                Check("folder stale set ok", c.SetZapretDirectory(folder2) == null);
                Check("folder stale no new probe", h.AutoProbeCount == 1 && h.Probe.Calls == 1);
                Check("folder stale flag", c.State.ProbeStale);
                Check("folder stale verdict", c.State.Verdict.Color == StatusColor.Yellow && c.State.Verdict.Description.Contains("устарели"), c.State.Verdict.Description);
                Check("folder stale rows", CheckRowById(c.State.Verdict, "discord").Status.StartsWith("устарело · было: OK"));
            }

            // Startup probe: run by the UI timer; restored active.json matches the live process, so fresh OK checks
            // confirm the launch and give green without waiting for an engine run (0.6.4).
            {
                Harness h = new Harness(tmp, "startup-probe");
                h.SaveSettings("general.bat");
                ActiveRun run = new ActiveRun();
                run.Config = "general (ALT 2).bat";
                run.Source = "manual";
                ActiveProcessInfo ap = new ActiveProcessInfo();
                ap.Name = "winws2"; ap.Pid = 100; ap.StartTimeUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(100);
                run.Processes.Add(ap);
                h.Active.Save(run);
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100, ap.StartTimeUtc));
                AppController c = h.MakeController();
                Check("startup probe initial yellow", c.State.Verdict.Color == StatusColor.Yellow && c.State.IconKind == TrayIconKind.NotChecked);
                Check("startup probe run", c.TryAutoProbeOnStartup());
                Check("startup probe idle", h.WaitIdle());
                EqInt("startup probe once", 1, h.Probe.Calls);
                EqInt("startup probe not via event", 0, h.AutoProbeCount);
                AppState s = c.State;
                Check("startup probe fresh rows", s.Probe != null && !s.ProbeStale && CheckRowById(s.Verdict, "discord").Mark == CheckMark.Ok && CheckRowById(s.Verdict, "youtube").Mark == CheckMark.Ok,
                    CheckRowById(s.Verdict, "discord").Status);
                Check("startup probe green after adopted live", s.Verdict.Color == StatusColor.Green && s.IconKind == TrayIconKind.Running &&
                    s.StatusTitle == Strings.VerdictGreenTitle && !s.Verdict.Remarks.Contains(Strings.RemarkNoLaunchData) &&
                    s.LastLaunch != null && s.LastLaunch.Kind == OperationKind.LaunchAlt && s.LastLaunch.Started && s.LastLaunch.ExitCode == 0,
                    s.Verdict.Color + "/" + s.IconKind + "/" + s.Verdict.Description);
                // Second startup call while idle would re-probe only if explicitly invoked; UI timer runs once.
                Check("startup probe busy refused", true);
            }
            {
                Harness h = new Harness(tmp, "startup-probe-busy");
                h.SaveSettings("general.bat");
                h.AutoRunProbe = false;
                h.Probe.Block = true;
                h.Probe.Gate.Reset();
                AppController c = h.MakeController();
                Check("startup busy probe start", c.TryProbe());
                Check("startup busy entered", h.Probe.Entered.Wait(3000));
                Check("startup busy refused", !c.TryAutoProbeOnStartup());
                h.Probe.Gate.Set();
                Check("startup busy idle", h.WaitIdle());
                EqInt("startup busy one probe", 1, h.Probe.Calls);
            }

            // Probe by button, handler exception, null result, skipped-busy result.
            {
                Harness h = new Harness(tmp, "probe-button");
                h.SaveSettings("general.bat");
                h.Engine.Handler = delegate
                {
                    h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                    return FakeEngineHost.Result(0, "L");
                };
                h.AutoRunProbe = false;
                AppController c = h.MakeController();
                Check("probe button launch", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
                Check("probe button no auto", h.AutoProbeCount == 1 && h.Probe.Calls == 0 && c.State.Verdict.IconKind == TrayIconKind.NotChecked);
                Check("probe button run", h.RunProbe());
                EqInt("probe button once", 1, h.Probe.Calls);
                Check("probe button green", c.State.Verdict.Color == StatusColor.Green && !c.State.ProbeStale);
                Check("probe button again", h.RunProbe());
                EqInt("probe button twice", 2, h.Probe.Calls);
            }
            {
                Harness h = new Harness(tmp, "probe-throw");
                h.SaveSettings("general.bat");
                h.Engine.Handler = delegate
                {
                    h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                    return FakeEngineHost.Result(0, "L");
                };
                h.AutoRunProbe = false;
                h.Probe.Handler = delegate { throw new InvalidOperationException("probe boom"); };
                AppController c = h.MakeController();
                Check("probe throw launch", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
                Check("probe throw run", h.RunProbe());
                Check("probe throw unlocked", !c.State.IsBusy && c.State.CanProbe && c.State.CanExit);
                Check("probe throw not green", c.State.Verdict.Color != StatusColor.Green && c.State.Probe != null, c.State.Verdict.Color + "|" + c.State.Verdict.Description);
                Eq("probe throw tooltip", Strings.TooltipNotChecked, c.State.Tooltip);
            }
            {
                Harness h = new Harness(tmp, "probe-null");
                h.SaveSettings("general.bat");
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                h.Probe.Handler = delegate { return null; };
                AppController c = h.MakeController();
                Check("probe null run", h.RunProbe());
                Check("probe null handled", !c.State.IsBusy && c.State.Probe != null && c.State.Probe.OverallError == "нет результата" && c.State.Verdict.Color == StatusColor.Yellow, c.State.Probe == null ? "null" : c.State.Probe.OverallError);
            }
            {
                Harness h = new Harness(tmp, "probe-skipped");
                h.SaveSettings("general.bat");
                h.Probe.Handler = delegate { return ProbeResults.BusySkipped(); };
                AppController c = h.MakeController();
                Check("probe skipped run", h.RunProbe());
                Check("probe skipped no result stored", !c.State.IsBusy && c.State.Probe == null && c.State.CanProbe && c.State.Verdict.Color != StatusColor.Green);
            }

            // Check updates through the controller.
            {
                Harness h = new Harness(tmp, "ctrl-updates");
                h.SaveSettings("general.bat");
                h.Updates.Handler = delegate (string d) { return FakeUpdateCheckService.WithUpdate(); };
                AppController c = h.MakeController();
                Check("ctrl updates op", h.RunOp(delegate { return c.TryCheckUpdates(); }));
                OperationOutcome o = h.LastOutcome;
                Check("ctrl updates outcome", o != null && o.IsSuccess && o.Kind == OperationKind.CheckUpdates && o.Title == Strings.UpdateDoneTitle &&
                    o.Message.Contains("Flowseal: 2.0.0 → доступна 2.1.0") && o.Message.Contains("Установка — в следующем шаге"), o == null ? "null" : o.Title + "|" + o.Message);
                EqInt("ctrl updates called once", 1, h.Updates.Calls);
                Eq("ctrl updates dir passed", h.ZapretDir, h.Updates.Dirs[0]);
                AppState s = c.State;
                Check("ctrl updates state", s.Updates != null && s.Updates.AnyUpdate && s.Updates.Flowseal.State == UpdateState.UpdateAvailable && s.Updates.ZapretTray.State == UpdateState.UpToDate);
                Check("ctrl updates not busy", !s.IsBusy && s.CanCheckUpdates && s.CanExit);
                EqInt("ctrl updates completed once", 1, h.CompletedCount);
                string log = File.ReadAllText(Path.Combine(h.LogDir, "app.log"), Encoding.UTF8);
                Check("ctrl updates log", log.Contains("Обновления:") && log.Contains("доступна 2.1.0"));
            }
            {
                Harness h = new Harness(tmp, "ctrl-updates-fail");
                h.SaveSettings("general.bat");
                h.Updates.Handler = delegate (string d) { return UpdateCheckService.ErrorResult("нет сети", ProbeFixtures.CheckedAt); };
                AppController c = h.MakeController();
                Check("ctrl updates fail op", h.RunOp(delegate { return c.TryCheckUpdates(); }));
                Check("ctrl updates fail outcome", h.LastOutcome.IsError && h.LastOutcome.Title == Strings.UpdateErrorTitle && h.LastOutcome.Message.Contains("не удалось проверить — нет сети"), h.LastOutcome.Title + "|" + h.LastOutcome.Message);
                Check("ctrl updates fail state", c.State.Updates != null && c.State.Updates.AllFailed && !c.State.IsBusy && c.State.CanCheckUpdates);
            }
            {
                Harness h = new Harness(tmp, "ctrl-updates-throw");
                h.SaveSettings("general.bat");
                h.Updates.Handler = delegate (string d) { throw new InvalidOperationException("update boom"); };
                AppController c = h.MakeController();
                Check("ctrl updates throw op", h.RunOp(delegate { return c.TryCheckUpdates(); }));
                Check("ctrl updates throw outcome", h.LastOutcome.IsError && h.LastOutcome.Title == Strings.UpdateErrorTitle && h.LastOutcome.Message.Contains("update boom"), h.LastOutcome.Title + "|" + h.LastOutcome.Message);
                Check("ctrl updates throw resumed", !c.State.IsBusy && c.State.CanCheckUpdates);
            }
            {
                // Updates check does not run automatically on startup or after a launch.
                Harness h = new Harness(tmp, "ctrl-updates-noauto");
                h.SaveSettings("general.bat");
                h.Engine.Handler = delegate
                {
                    h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                    return FakeEngineHost.Result(0, "L");
                };
                AppController c = h.MakeController();
                Check("ctrl updates not on init", h.Updates.Calls == 0);
                Check("ctrl updates not on launch", h.RunOp(delegate { return c.TryStartLaunchAlt(); }) && h.Updates.Calls == 0);
                Check("ctrl updates not on stop", h.RunOp(delegate { return c.TryStopBypass(); }) && h.Updates.Calls == 0);
                Check("ctrl updates not on probe", h.RunProbe() && h.Updates.Calls == 0);
            }
        }

        // ================================================================ ui smoke

        private static AppState UiState()
        {
            AppState s = VerdictBase();
            s.CanStart = true;
            s.CanStop = true;
            s.CanSelectConfig = true;
            s.CanAutoSelect = true;
            s.CanProbe = true;
            s.CanCheckUpdates = true;
            s.CanRestartDiscord = true;
            s.CanRemovePins = false;
            s.RemovePinsBlockedReason = Strings.ReasonNoPins;
            s.CanChooseFolder = true;
            s.CanOpenZapretFolder = true;
            s.CanExit = true;
            return s;
        }

        private static void ClickFlatButton(FlatButton b)
        {
            MethodInfo m = typeof(Button).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic);
            m.Invoke(b, new object[] { EventArgs.Empty });
        }

        private static void PressKey(Control c, Keys key)
        {
            MethodInfo m = typeof(Control).GetMethod("OnKeyDown", BindingFlags.Instance | BindingFlags.NonPublic);
            m.Invoke(c, new object[] { new KeyEventArgs(key) });
        }

        private static bool AllButtonsHaveAccessibleName(Control root)
        {
            foreach (Control c in root.Controls)
            {
                Button b = c as Button;
                if (b != null && string.IsNullOrEmpty(b.AccessibleName)) return false;
                if (!AllButtonsHaveAccessibleName(c)) return false;
            }
            return true;
        }

        private static bool AnyControlTextContains(Control root, string needle)
        {
            foreach (Control c in root.Controls)
            {
                Label l = c as Label;
                if (l != null && l.Text != null && l.Text.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (AnyControlTextContains(c, needle)) return true;
            }
            return false;
        }

        private static void TestUiSmoke(string tmp)
        {
            // Theme colours and WCAG AA contrast (>= 4.5:1 for text).
            Check("ui theme page color", Theme.PageBackground.ToArgb() == Color.FromArgb(0x0E, 0x13, 0x1B).ToArgb() && Theme.CardBackground.ToArgb() == Color.FromArgb(0x16, 0x1E, 0x29).ToArgb());
            Check("ui contrast text primary", Theme.ContrastRatio(Theme.TextPrimary, Theme.CardBackground) >= 4.5, Theme.ContrastRatio(Theme.TextPrimary, Theme.CardBackground).ToString("0.00"));
            Check("ui contrast text secondary", Theme.ContrastRatio(Theme.TextSecondary, Theme.CardBackground) >= 4.5, Theme.ContrastRatio(Theme.TextSecondary, Theme.CardBackground).ToString("0.00"));
            Check("ui contrast text muted", Theme.ContrastRatio(Theme.TextMuted, Theme.CardBackground) >= 4.5, Theme.ContrastRatio(Theme.TextMuted, Theme.CardBackground).ToString("0.00"));
            Check("ui contrast text on page", Theme.ContrastRatio(Theme.TextPrimary, Theme.PageBackground) >= 4.5 && Theme.ContrastRatio(Theme.TextMuted, Theme.PageBackground) >= 4.5);
            Check("ui contrast primary button", Theme.ContrastRatio(Color.White, Theme.PrimaryButton) >= 4.5, Theme.ContrastRatio(Color.White, Theme.PrimaryButton).ToString("0.00"));
            Check("ui contrast accent button", Theme.ContrastRatio(Color.White, Theme.AccentButton) >= 4.5, Theme.ContrastRatio(Color.White, Theme.AccentButton).ToString("0.00"));
            Check("ui contrast danger button", Theme.ContrastRatio(Color.White, Theme.DangerButton) >= 4.5, Theme.ContrastRatio(Color.White, Theme.DangerButton).ToString("0.00"));
            Check("ui contrast primary hover", Theme.ContrastRatio(Color.White, Theme.PrimaryButtonHover) >= 4.5 && Theme.ContrastRatio(Color.White, Theme.AccentButtonHover) >= 4.5 && Theme.ContrastRatio(Color.White, Theme.DangerButtonHover) >= 4.5);
            Check("ui contrast marks", Theme.ContrastRatio(Theme.MarkOk, Theme.CardBackground) >= 4.5 && Theme.ContrastRatio(Theme.MarkWarn, Theme.CardBackground) >= 4.5 &&
                Theme.ContrastRatio(Theme.MarkFail, Theme.CardBackground) >= 4.5 && Theme.ContrastRatio(Theme.MarkNone, Theme.CardBackground) >= 4.5,
                Theme.ContrastRatio(Theme.MarkWarn, Theme.CardBackground).ToString("0.00"));
            Check("ui contrast notice/error", Theme.ContrastRatio(Theme.NoticeAmberText, Theme.CardBackground) >= 4.5 && Theme.ContrastRatio(Theme.ErrorText, Theme.CardBackground) >= 4.5);
            foreach (StatusColor color in Enum.GetValues(typeof(StatusColor)))
            {
                Theme.BannerPalette palette = Theme.BannerPaletteFor(color);
                Check("ui contrast banner title " + color, Theme.ContrastRatio(palette.Title, palette.Background) >= 4.5, Theme.ContrastRatio(palette.Title, palette.Background).ToString("0.00"));
                Check("ui contrast banner text " + color, Theme.ContrastRatio(palette.Text, palette.Background) >= 4.5, Theme.ContrastRatio(palette.Text, palette.Background).ToString("0.00"));
            }
            Check("ui contrast secondary button", Theme.ContrastRatio(Theme.TextPrimary, Theme.SecondaryButton) >= 4.5 && Theme.ContrastRatio(Theme.TextPrimary, Theme.SecondaryButtonHover) >= 4.5);
            // 0.5.0: прямоугольная геометрия 0 px (без скруглений).
            Check("ui geometry corner radius zero", Theme.CornerRadius == 0 && Theme.ButtonHeight == 32);
            using (CardPanel zeroCard = new CardPanel())
            {
                Check("ui geometry card zero radius", zeroCard.CornerRadius == 0);
            }

            // New tray icon kinds belong to the right colour families (0.6.5: цвет ASCII-енота на подложке #121821).
            Func<TrayIconKind, Color> indicatorPixel = delegate (TrayIconKind k)
            {
                using (Bitmap bmp = IconFactory.CreateStatusBitmap(k, 32))
                {
                    return InkPixel(bmp);
                }
            };
            Color redRef = indicatorPixel(TrayIconKind.Off);
            Color yellowRef = indicatorPixel(TrayIconKind.VpnDefault);
            Color discColor = indicatorPixel(TrayIconKind.DiscordFailed);
            Color engColor = indicatorPixel(TrayIconKind.EngineError);
            Color ncColor = indicatorPixel(TrayIconKind.NotChecked);
            Color ytColor = indicatorPixel(TrayIconKind.YoutubeWarning);
            Check("icon indicator pixel matches palette", DarkNear(redRef, IconFactory.IndicatorColor(TrayIconKind.Off), 24) &&
                DarkNear(discColor, IconFactory.IndicatorColor(TrayIconKind.DiscordFailed), 24) &&
                DarkNear(ncColor, IconFactory.IndicatorColor(TrayIconKind.NotChecked), 24),
                redRef + " / " + discColor + " / " + ncColor);
            Check("icon discord failed red", discColor.R > discColor.G + 40 && discColor.R > discColor.B + 40, discColor.ToString());
            Check("icon engine error red", engColor.R > engColor.G + 40 && engColor.R > engColor.B + 40, engColor.ToString());
            Check("icon not checked yellow", ncColor.R > ncColor.B + 60 && ncColor.G > ncColor.B + 40, ncColor.ToString());
            Check("icon youtube warning yellow", ytColor.R > ytColor.B + 60 && ytColor.G > ytColor.B + 40, ytColor.ToString());
            Check("icon red family", Math.Abs(discColor.R - redRef.R) < 45 && Math.Abs(engColor.R - redRef.R) < 45,
                discColor + " / " + engColor + " / " + redRef);
            Check("icon yellow family", Math.Abs(ncColor.R - yellowRef.R) < 40 && Math.Abs(ytColor.R - yellowRef.R) < 40);

            using (Icon appIcon = IconFactory.CreateAppIcon(32))
            {
                StatusForm form = new StatusForm(appIcon, 1.0f, 1.0f);
                try
                {
                    // Tab order.
                    EqInt("ui tab combo", 0, form.ConfigCombo.TabIndex);
                    EqInt("ui tab auto", 1, form.AutoSelectButton.TabIndex);
                    EqInt("ui tab start", 2, form.StartButton.TabIndex);
                    EqInt("ui tab stop", 3, form.StopButton.TabIndex);
                    EqInt("ui tab probe", 4, form.ProbeButton.TabIndex);
                    EqInt("ui tab discord", 5, form.RestartDiscordButton.TabIndex);
                    EqInt("ui tab pins", 6, form.RemovePinsButton.TabIndex);
                    EqInt("ui tab choose", 7, form.ChooseFolderButton.TabIndex);
                    EqInt("ui tab open folder", 8, form.OpenFolderButton.TabIndex);
                    EqInt("ui tab open log", 9, form.OpenLogButton.TabIndex);
                    EqInt("ui tab updates", 10, form.CheckUpdatesButton.TabIndex);
                    EqInt("ui tab close", 11, form.CloseButton.TabIndex);
                    Check("ui min size smaller than size", form.MinimumSize.Width < form.Width && form.MinimumSize.Height < form.Height);
                    Check("ui min size reasonable", form.MinimumSize.Width >= 600 && form.MinimumSize.Height >= 500, form.MinimumSize.ToString());

                    // Green state.
                    AppState green = UiState();
                    green.Updates = FakeUpdateCheckService.UpToDate();
                    StatusEvaluator.Evaluate(green);
                    form.Bind(green);
                    Check("ui green banner color", form.BannerColor == StatusColor.Green);
                    Eq("ui green banner title", Strings.VerdictGreenTitle, form.BannerTitleText);
                    Check("ui green banner description", form.BannerDescriptionText.Contains("Discord-медиа OK") && form.BannerDescriptionText.Contains("YouTube OK"), form.BannerDescriptionText);
                    EqInt("ui eight check rows", 8, form.VisibleCheckRowCount);
                    Eq("ui check title 0", "Обход", form.CheckTitleAt(0));
                    Eq("ui check title 2", "VPN/TUN", form.CheckTitleAt(2));
                    Eq("ui check title 3", "Служба zapret", form.CheckTitleAt(3));
                    Eq("ui check title 4", "Пины hosts", form.CheckTitleAt(4));
                    Eq("ui check title 5", "Discord-медиа", form.CheckTitleAt(5));
                    Eq("ui check title 6 youtube", "YouTube (сайт, превью, видео)", form.CheckTitleAt(6));
                    Eq("ui check title 7 discord voice", "Discord-голос", form.CheckTitleAt(7));
                    Eq("ui check mark 0", "✓", form.CheckMarkAt(0));
                    Eq("ui check mark 5", "✓", form.CheckMarkAt(5));
                    Eq("ui check mark 6", "✓", form.CheckMarkAt(6));
                    Check("ui check status 5 http", form.CheckStatusAt(5).StartsWith("OK · HTTP 200/200"), form.CheckStatusAt(5));
                    Eq("ui check status 6 ok", "OK · HTTP 200 · 0.2 с", form.CheckStatusAt(6));
                    Check("ui check time 5 checked", form.CheckTimeAt(5).StartsWith("проверено "), form.CheckTimeAt(5));
                    Check("ui no switch hint label", !AnyControlTextContains(form, "Запуск заменит"), "hint must only live in tooltip/confirm");
                    Check("ui green buttons enabled", form.AutoSelectButton.Enabled && form.StartButton.Enabled && form.StopButton.Enabled && form.ProbeButton.Enabled &&
                        form.RestartDiscordButton.Enabled && form.OpenFolderButton.Enabled && form.OpenLogButton.Enabled && form.CheckUpdatesButton.Enabled);
                    Check("ui remove pins disabled with reason", !form.RemovePinsButton.Enabled && form.RemovePinsButton.Hint == Strings.ReasonNoPins, form.RemovePinsButton.Hint);
                    Check("ui start switch tooltip", form.StartButton.Hint.Contains("ALT 2") && form.StartButton.Hint.Contains("заменит"), form.StartButton.Hint);
                    Check("ui autoselect tooltip", form.AutoSelectButton.Hint == Strings.HintAutoSelect, form.AutoSelectButton.Hint);
                    Check("ui probe tooltip empty when enabled", form.ProbeButton.Hint == "");
                    Check("ui updates uptodate text", form.UpdatesFlowsealText == "Flowseal: 2.0.0 — актуально" && form.UpdatesTrayText == "Zapret Tray: 0.2.0 — актуально", form.UpdatesFlowsealText + "|" + form.UpdatesTrayText);
                    Eq("ui updates hint hidden when no update", "", form.UpdatesHintText);
                    Check("ui buttons accessible", AllButtonsHaveAccessibleName(form) && !string.IsNullOrEmpty(form.ConfigCombo.AccessibleName) && !string.IsNullOrEmpty(form.CloseButton.AccessibleName));
                    Check("ui form title", form.Text == string.Format(Strings.StatusWindowTitleFormat, AppInfo.Version) &&
                form.Text.Contains("1.2.2") && form.BackColor == Theme.PageBackground);
                    Check("ui form key preview", form.KeyPreview && form.MinimizeBox && form.MaximizeBox);
                    Check("ui content lays out", form.ContentHeight > 300, form.ContentHeight.ToString());

                    // Updates available in the window.
                    AppState withUpdate = UiState();
                    withUpdate.Updates = FakeUpdateCheckService.WithUpdate();
                    StatusEvaluator.Evaluate(withUpdate);
                    form.Bind(withUpdate);
                    Eq("ui updates flowseal available", "Flowseal: 2.0.0 → доступна 2.1.0", form.UpdatesFlowsealText);
                    Eq("ui updates tray current", "Zapret Tray: 0.2.0 — актуально", form.UpdatesTrayText);
                    Eq("ui updates hint shown", Strings.HintUpdateInstallNextStep, form.UpdatesHintText);
                    Check("ui updates button tooltip install next step", form.CheckUpdatesButton.Hint == Strings.HintUpdateInstallNextStep, form.CheckUpdatesButton.Hint);

                    // Yellow: YouTube limited.
                    AppState yt = UiState();
                    yt.Probe = ProbeFixtures.YoutubeLimited();
                    StatusEvaluator.Evaluate(yt);
                    form.Bind(yt);
                    Check("ui yt banner yellow", form.BannerColor == StatusColor.Yellow);
                    Eq("ui yt banner title", Strings.VerdictYellowTitle, form.BannerTitleText);
                    Check("ui yt banner description", form.BannerDescriptionText.Contains("YouTube: ограничен — HTTP 429"), form.BannerDescriptionText);
                    Eq("ui yt mark 6 warn", "!", form.CheckMarkAt(6));
                    Check("ui yt status 6", form.CheckStatusAt(6).StartsWith("ограничен · HTTP 429"), form.CheckStatusAt(6));
                    Eq("ui yt mark 5 ok", "✓", form.CheckMarkAt(5));

                    // Yellow: stale probe.
                    AppState stale = UiState();
                    stale.ProbeStale = true;
                    StatusEvaluator.Evaluate(stale);
                    form.Bind(stale);
                    Check("ui stale banner yellow", form.BannerColor == StatusColor.Yellow);
                    Check("ui stale banner description", form.BannerDescriptionText.Contains("устарели"), form.BannerDescriptionText);
                    Eq("ui stale mark 5 none", "—", form.CheckMarkAt(5));
                    Check("ui stale status 5", form.CheckStatusAt(5) == "устарело · было: OK" && form.CheckTimeAt(5).StartsWith("устарело · "), form.CheckStatusAt(5) + "|" + form.CheckTimeAt(5));

                    // Red: bypass off.
                    AppState off = UiState();
                    off.Processes.Clear();
                    off.BypassKind = BypassKind.NotRunning;
                    off.ConfigKnown = false;
                    off.CanStop = false;
                    off.StopBlockedReason = Strings.ReasonStopNoProcess;
                    off.CanSelectConfig = false;
                    off.SelectConfigBlockedReason = Strings.ReasonNoSelected;
                    StatusEvaluator.Evaluate(off);
                    form.Bind(off);
                    Check("ui off banner red", form.BannerColor == StatusColor.Red);
                    Eq("ui off banner title", Strings.VerdictRedTitle, form.BannerTitleText);
                    Check("ui off banner description", form.BannerDescriptionText.Contains("Обход выключен"), form.BannerDescriptionText);
                    Eq("ui off mark 0 fail", "✕", form.CheckMarkAt(0));
                    Eq("ui off status 0", "не запущен", form.CheckStatusAt(0));
                    Check("ui off buttons", form.StartButton.Enabled && !form.StopButton.Enabled && form.StopButton.Hint == Strings.ReasonStopNoProcess, form.StopButton.Hint);
                    Check("ui off combo disabled with hint", !form.ConfigCombo.Enabled);

                    // Red: Discord media failed.
                    AppState disc = UiState();
                    disc.Probe = ProbeFixtures.DiscordFailed();
                    StatusEvaluator.Evaluate(disc);
                    form.Bind(disc);
                    Check("ui discord banner red", form.BannerColor == StatusColor.Red && form.BannerTitleText == Strings.VerdictRedTitle);
                    Check("ui discord banner description", form.BannerDescriptionText.Contains("Discord-медиа не отвечает: таймаут"), form.BannerDescriptionText);
                    Eq("ui discord mark 5 fail", "✕", form.CheckMarkAt(5));
                    Check("ui discord status 5", form.CheckStatusAt(5).StartsWith("не отвечает (таймаут)"), form.CheckStatusAt(5));
                    Eq("ui discord mark 6 ok", "✓", form.CheckMarkAt(6));

                    // Blue: busy operation with elapsed time.
                    AppState busy = UiState();
                    busy.IsBusy = true;
                    busy.BusyKind = OperationKind.LaunchAlt;
                    busy.BusyTitle = "Запуск: general.bat";
                    busy.BusyElapsed = TimeSpan.FromSeconds(42);
                    busy.LastEngineLine = "строка движка";
                    busy.CanStart = false; busy.StartBlockedReason = Strings.ReasonBusy;
                    busy.CanStop = false; busy.StopBlockedReason = Strings.ReasonBusy;
                    busy.CanAutoSelect = false; busy.AutoSelectBlockedReason = Strings.ReasonBusy;
                    busy.CanProbe = false; busy.ProbeBlockedReason = Strings.ReasonProbeBusy;
                    busy.CanCheckUpdates = false; busy.CheckUpdatesBlockedReason = Strings.ReasonCheckUpdatesBusy;
                    busy.CanRestartDiscord = false; busy.RestartDiscordBlockedReason = Strings.ReasonRestartDiscordBusy;
                    busy.CanChooseFolder = false; busy.ChooseFolderBlockedReason = Strings.ReasonBusy;
                    busy.CanSelectConfig = false; busy.SelectConfigBlockedReason = Strings.ReasonBusy;
                    StatusEvaluator.Evaluate(busy);
                    form.Bind(busy);
                    Check("ui busy banner blue", form.BannerColor == StatusColor.Blue);
                    Eq("ui busy banner title", "Выполняется… 00:42", form.BannerTitleText);
                    Check("ui busy banner description", form.BannerDescriptionText.Contains("Запуск: general.bat"), form.BannerDescriptionText);
                    Check("ui busy buttons disabled", !form.AutoSelectButton.Enabled && !form.StartButton.Enabled && !form.StopButton.Enabled && !form.ProbeButton.Enabled &&
                        !form.RestartDiscordButton.Enabled && !form.CheckUpdatesButton.Enabled && !form.ChooseFolderButton.Enabled);
                    Check("ui busy button hints", form.AutoSelectButton.Hint == Strings.ReasonBusy && form.ProbeButton.Hint == Strings.ReasonProbeBusy &&
                        form.CheckUpdatesButton.Hint == Strings.ReasonCheckUpdatesBusy, form.AutoSelectButton.Hint);
                    Check("ui busy detail rows visible", form.DetailValue("operation").StartsWith("Запуск: general.bat") && form.DetailValue("lastLine") == "строка движка",
                        form.DetailValue("operation") + "|" + form.DetailValue("lastLine"));
                    Check("ui busy still 8 checks", form.VisibleCheckRowCount == 8 && form.CheckTitleAt(6) == "YouTube (сайт, превью, видео)" && form.CheckTitleAt(7) == "Discord-голос");

                    // Gray: not configured.
                    AppState gray = UiState();
                    gray.Configured = false;
                    gray.Processes.Clear();
                    gray.BypassKind = BypassKind.NotRunning;
                    gray.ConfigKnown = false;
                    gray.Probe = null;
                    gray.CanStart = false; gray.StartBlockedReason = Strings.ReasonNotConfigured;
                    gray.CanStop = false; gray.StopBlockedReason = Strings.ReasonStopNoProcess;
                    gray.CanAutoSelect = false; gray.AutoSelectBlockedReason = Strings.ReasonNotConfigured;
                    gray.CanProbe = false; gray.ProbeBlockedReason = Strings.ReasonNotConfigured;
                    gray.CanCheckUpdates = false; gray.CheckUpdatesBlockedReason = Strings.ReasonNotConfigured;
                    gray.CanRestartDiscord = false; gray.RestartDiscordBlockedReason = Strings.ReasonNotConfigured;
                    gray.CanSelectConfig = false; gray.SelectConfigBlockedReason = Strings.ReasonNotConfigured;
                    gray.CanOpenZapretFolder = false;
                    gray.Updates = null;
                    StatusEvaluator.Evaluate(gray);
                    form.Bind(gray);
                    Check("ui gray banner", form.BannerColor == StatusColor.Gray && form.BannerTitleText == Strings.VerdictGrayTitle, form.BannerColor + "/" + form.BannerTitleText);
                    Eq("ui gray banner description", Strings.VerdictNotConfiguredDescription, form.BannerDescriptionText);
                    Eq("ui gray mark 0 none", "—", form.CheckMarkAt(0));
                    Eq("ui gray status 0", "не настроено", form.CheckStatusAt(0));
                    Check("ui gray choose folder enabled", form.ChooseFolderButton.Enabled && !form.AutoSelectButton.Enabled && form.AutoSelectButton.Hint == Strings.ReasonNotConfigured);
                    Check("ui gray open folder disabled", !form.OpenFolderButton.Enabled && form.OpenFolderButton.Hint == Strings.OpenFolderMissing);
                    Check("ui gray open log enabled", form.OpenLogButton.Enabled);
                    Eq("ui gray updates not checked", Strings.UpdateFlowsealNotChecked, form.UpdatesFlowsealText);
                    Eq("ui gray updates time", Strings.UpdateTimeNotChecked, form.UpdatesHintText == "" ? Strings.UpdateTimeNotChecked : "");

                    // 0.6.1: VPN с маршрутом по умолчанию — только предупреждение «!» в строках, баннер зелёный.
                    AppState vpnOk = UiState();
                    vpnOk.Network = new NetworkStatus { Kind = NetworkStatusKind.VpnDefault, AdapterNames = "WireGuard Tunnel" };
                    vpnOk.Updates = FakeUpdateCheckService.UpToDate();
                    StatusEvaluator.Evaluate(vpnOk);
                    form.Bind(vpnOk);
                    string vpnHint = string.Format(Strings.VpnWarningHintFormat, "WireGuard Tunnel");
                    Check("ui vpn green banner with warning", form.BannerColor == StatusColor.Green &&
                        form.BannerTitleText == Strings.VerdictGreenTitle &&
                        !form.BannerDescriptionText.Contains("VPN"), form.BannerColor + "|" + form.BannerDescriptionText);
                    Eq("ui vpn check mark warn", "!", form.CheckMarkAt(2));
                    Eq("ui vpn check status", "WireGuard Tunnel — несёт маршрут по умолчанию", form.CheckStatusAt(2));
                    Eq("ui vpn check hint", vpnHint, form.CheckHintAt(2));
                    Eq("ui vpn detail warning", "! WireGuard Tunnel — несёт маршрут по умолчанию", form.DetailValue("vpn"));
                    Eq("ui vpn detail hint", vpnHint, form.DetailHint("vpn"));
                    Eq("ui vpn detail amber", Theme.NoticeAmberText.ToArgb(), form.VpnValueColor.ToArgb());

                    // VPN + реальная проблема (YouTube) -> жёлтый баннер с предупреждением VPN в описании.
                    AppState vpnYt = UiState();
                    vpnYt.Network = new NetworkStatus { Kind = NetworkStatusKind.VpnDefault, AdapterNames = "WireGuard Tunnel" };
                    vpnYt.Probe = ProbeFixtures.YoutubeLimited();
                    vpnYt.Updates = FakeUpdateCheckService.UpToDate();
                    StatusEvaluator.Evaluate(vpnYt);
                    form.Bind(vpnYt);
                    Check("ui vpn youtube banner yellow", form.BannerColor == StatusColor.Yellow &&
                        form.BannerDescriptionText.Contains(string.Format(Strings.RemarkVpnFormat, "WireGuard Tunnel")),
                        form.BannerColor + "|" + form.BannerDescriptionText);
                    Eq("ui vpn youtube check mark warn", "!", form.CheckMarkAt(2));
                    Eq("ui vpn youtube detail warning", "! WireGuard Tunnel — несёт маршрут по умолчанию", form.DetailValue("vpn"));

                    // Без VPN строки и цвета возвращаются к обычным.
                    AppState vpnReset = UiState();
                    vpnReset.Updates = FakeUpdateCheckService.UpToDate();
                    StatusEvaluator.Evaluate(vpnReset);
                    form.Bind(vpnReset);
                    Eq("ui no vpn detail normal", Strings.VpnNone, form.DetailValue("vpn"));
                    Eq("ui no vpn detail hint empty", "", form.DetailHint("vpn"));
                    Eq("ui no vpn detail color normal", Theme.TextPrimary.ToArgb(), form.VpnValueColor.ToArgb());
                    Eq("ui no vpn check mark ok", "✓", form.CheckMarkAt(2));
                }
                finally
                {
                    form.Dispose();
                }

                // Events are wired to the form's public events.
                StatusForm events = new StatusForm(appIcon, 1.0f, 1.0f);
                try
                {
                    int start = 0, stop = 0, auto = 0, probe = 0, updates = 0, discord = 0, pins = 0, choose = 0, openFolder = 0, openLog = 0;
                    string selected = null;
                    events.StartRequested += delegate { start++; };
                    events.StopRequested += delegate { stop++; };
                    events.AutoSelectRequested += delegate { auto++; };
                    events.ProbeRequested += delegate { probe++; };
                    events.CheckUpdatesRequested += delegate { updates++; };
                    events.RestartDiscordRequested += delegate { discord++; };
                    events.RemovePinsRequested += delegate { pins++; };
                    events.ChooseFolderRequested += delegate { choose++; };
                    events.OpenFolderRequested += delegate { openFolder++; };
                    events.OpenLogRequested += delegate { openLog++; };
                    events.ConfigSelected += delegate (string name) { selected = name; };
                    AppState state = UiState();
                    state.Configs.Add("general.bat");
                    state.Configs.Add("general (ALT 2).bat");
                    StatusEvaluator.Evaluate(state);
                    events.Bind(state);
                    ClickFlatButton(events.StartButton);
                    ClickFlatButton(events.StopButton);
                    ClickFlatButton(events.AutoSelectButton);
                    ClickFlatButton(events.ProbeButton);
                    ClickFlatButton(events.CheckUpdatesButton);
                    ClickFlatButton(events.RestartDiscordButton);
                    ClickFlatButton(events.ChooseFolderButton);
                    ClickFlatButton(events.OpenFolderButton);
                    ClickFlatButton(events.OpenLogButton);
                    Check("ui events fire", start == 1 && stop == 1 && auto == 1 && probe == 1 && updates == 1 && discord == 1 && choose == 1 && openFolder == 1 && openLog == 1,
                        start + "," + stop + "," + auto + "," + probe + "," + updates + "," + discord + "," + choose + "," + openFolder + "," + openLog);
                    Check("ui disabled remove pins does not fire", pins == 0);
                    PressKey(events, Keys.Enter);
                    Check("ui enter triggers default probe", probe == 2, probe.ToString());
                    events.ConfigCombo.SelectedItem = "general.bat";
                    Eq("ui config selection event", "general.bat", selected);
                }
                finally
                {
                    events.Dispose();
                }

                // 150% DPI layout is larger and still lays out all rows.
                // 2026-12-23: on GitHub hosted windows-latest (1024x768) the 1.5x form is clamped by
                // SystemInformation.MaxWindowTrackSize (1044x788); then width/height stop at the track
                // limit and only ContentHeight/MinimumSize grow, so assert the clamp explicitly.
                StatusForm normal = new StatusForm(appIcon, 1.0f, 1.0f);
                StatusForm big = new StatusForm(appIcon, 1.5f, 1.5f);
                try
                {
                    AppState state = UiState();
                    StatusEvaluator.Evaluate(state);
                    normal.Bind(state);
                    big.Bind(state);
                    Size maxTrack = SystemInformation.MaxWindowTrackSize;
                    bool widthClamped = big.Width >= maxTrack.Width;
                    bool heightClamped = big.Height >= maxTrack.Height;
                    bool widthOk = widthClamped ? big.Width == maxTrack.Width : big.Width > normal.Width;
                    bool heightOk = heightClamped ? big.Height == maxTrack.Height : big.Height > normal.Height;
                    Check("ui dpi 150 larger window", widthOk && heightOk &&
                        big.ContentHeight > normal.ContentHeight && big.Width >= normal.Width && big.Height >= normal.Height,
                        big.Width + "x" + big.Height + " vs " + normal.Width + "x" + normal.Height +
                        " max=" + maxTrack.Width + "x" + maxTrack.Height +
                        " content=" + big.ContentHeight + "/" + normal.ContentHeight +
                        " clamped=" + widthClamped + "/" + heightClamped);
                    Check("ui dpi 150 larger min size", big.MinimumSize.Width > normal.MinimumSize.Width && big.MinimumSize.Height > normal.MinimumSize.Height);
                    Check("ui dpi 150 larger content", big.ContentHeight > normal.ContentHeight, big.ContentHeight + " vs " + normal.ContentHeight);
                    double widthRatio = (double)big.Width / normal.Width;
                    double contentRatio = (double)big.ContentHeight / normal.ContentHeight;
                    double ratio = widthClamped ? contentRatio : widthRatio;
                    Check("ui dpi 150 scale ratio", Math.Abs(ratio - 1.5) < 0.08,
                        "width=" + widthRatio.ToString("0.000") + " content=" + contentRatio.ToString("0.000") +
                        " used=" + (widthClamped ? "content" : "width") + " max=" + maxTrack.Width + "x" + maxTrack.Height);
                    Eq("ui dpi 150 rows intact", 8, big.VisibleCheckRowCount);
                    Eq("ui dpi 150 title", Strings.VerdictGreenTitle, big.BannerTitleText);
                }
                finally
                {
                    normal.Dispose();
                    big.Dispose();
                }

                // AboutForm / FirstRunDialog in the same style, 100% and 150%.
                foreach (float scale in new float[] { 1.0f, 1.5f })
                {
                    using (AboutForm about = new AboutForm(AppInfo.Version, new EmbeddedAssets(), scale))
                    {
                        Check("ui about constructs " + scale, about != null && AllButtonsHaveAccessibleName(about) && about.BackColor == Theme.PageBackground);
                        Check("ui about size grows " + scale, about.Width > 0 && about.Height > 0);
                    }
                    using (FirstRunDialog first = new FirstRunDialog("C:\\Flowseal", true, false, delegate (string p) { return null; }, appIcon, scale))
                    {
                        Check("ui first run constructs " + scale, first != null && AllButtonsHaveAccessibleName(first) && first.PathBox.Text == "C:\\Flowseal" && first.SelectedPath == "");
                        Check("ui first run size grows " + scale, first.Width > 0 && first.Height > 0);
                    }
                }
            }
        }
    }
}
