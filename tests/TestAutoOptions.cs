using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using ZapretTray.Core;

namespace ZapretTray.Tests
{
    internal static partial class TestMain
    {
        private static AutoSelectFlow AutoFlow(Harness h, bool includeYoutube, Func<long> elapsed)
        {
            BypassMonitor monitor = new BypassMonitor(h.Processes, h.Services, h.Network);
            return new AutoSelectFlow(h.Engine, h.Probe, () => monitor.GetBypassSnapshot(true),
                h.LocalAppData, h.LogDir, h.ZapretDir, null, null, null, null, includeYoutube, elapsed);
        }

        private static void TestAutoOptions(string tmp)
        {
            Harness h = new Harness(tmp, "youtube-option");
            h.SaveSettings("general.bat");
            Check("youtube enabled by default", new AppSettings().AutoSelectIncludeYoutube);
            string json = File.ReadAllText(h.Settings.FilePath).Replace("\"autoSelectIncludeYoutube\":true", "\"future\":42");
            File.WriteAllText(h.Settings.FilePath, json);
            AppController c = h.MakeController();
            Check("old settings enable youtube", json.Contains("\"future\"") && c.State.AutoSelectIncludeYoutube);
            using (File.Open(h.Settings.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                Check("youtube save failure rolls back", !c.TrySetAutoSelectIncludeYoutube(false) &&
                    c.State.AutoSelectIncludeYoutube && c.State.AutoSelectYoutubeError.Contains("settings.json") &&
                    File.ReadAllText(h.Settings.FilePath) == json);
            bool corrupt;
            Check("youtube retry persisted", c.TrySetAutoSelectIncludeYoutube(false) &&
                !c.State.AutoSelectIncludeYoutube && c.State.AutoSelectYoutubeError == "" &&
                !h.Settings.Load(out corrupt).AutoSelectIncludeYoutube && !corrupt &&
                File.ReadAllText(h.Settings.FilePath).Contains("\"future\":42"));
            ScriptedAuto auto = new ScriptedAuto(h) { AutoWinner = "general.bat" };
            h.Engine.Handler = auto.Handle;
            h.Probe.Handler = () => ProbeFixtures.YoutubeFailed();
            Check("immediate discord only", h.RunOp(c.TryAutoSelect) && h.LastOutcome.IsSuccess &&
                h.Engine.Calls.Count == 1 && !h.Probe.LastIncludeYoutube && !h.LastOutcome.Message.Contains("YouTube") &&
                !AppLogText(h.LogDir).Contains("YouTube не OK") && c.State.Verdict.Color == StatusColor.Green);
            Check("manual check still includes youtube", h.RunProbe() && h.Probe.LastIncludeYoutube &&
                c.State.IconKind == TrayIconKind.YoutubeWarning);
            AutoSelectFlowResult r = AutoFlow(h, false, null).Run(null);
            Check("discord first result success", r.Outcome == AutoSelectFlowOutcome.Success &&
                r.CheckedCount == 1 && r.Winner == "general.bat" && auto.ConfigOrder.Count == 0);

            StartupCase pin = NewStartupCase(tmp, "pin-youtube");
            pin.Engine.Handler = delegate
            {
                StartupProcess(pin, 902);
                StartupLast(pin, "general.bat");
                return FakeEngineHost.Result(0);
            };
            pin.Probe.Handler = () => ProbeFixtures.YoutubeFailed();
            StartupFlowResult pinned = RunStartupFlow(pin, new StartupFlowRequest { PinnedConfig = "general.bat" }, false);
            Check("pin retains full probe", pinned.Outcome == StartupFlowOutcome.PinnedOk && pin.Probe.LastIncludeYoutube &&
                !pinned.YoutubeOk && !pinned.AutoSelectRan);

            ChainCase chain = NewChainCase(tmp, "chain-discord-only");
            chain.Probe.Handler = () => chain.Probe.Calls == 1 ? ProbeFixtures.DiscordFailed() : ProbeFixtures.YoutubeFailed();
            chain.Engine.Handler = delegate
            {
                chain.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 920));
                WriteLastChoice(chain, "general.bat");
                return FakeEngineHost.Result(0);
            };
            ChainResult cr = chain.Coord.Run(new ChainRunOptions { ZapretDir = chain.ZapretDir,
                IncludeYoutube = false, SelectedConfig = "general.bat" }, MakeChainCallbacks(chain), () => false);
            Check("chain ignores youtube", cr.Kind == ChainResultKind.Done && cr.AutoSelect.CheckedCount == 1 &&
                !cr.AutoSelect.YoutubeOk && cr.Warnings.Count == 0 && cr.Summary.Contains(Strings.YoutubeIgnored) &&
                !AppLogText(chain.LogDir).Contains("YouTube не OK"), cr.Summary);

            long elapsed = 0;
            h.Engine.Handler = delegate
            {
                elapsed = 120000;
                return FakeEngineHost.Result(0);
            };
            int probes = h.Probe.Calls;
            r = AutoFlow(h, true, () => elapsed).Run(null);
            Check("first timeout stops before probe", r.Outcome == AutoSelectFlowOutcome.EarlyEngineFailure &&
                h.Engine.Attempt.TimedOut && h.Probe.Calls == probes && r.EngineResult.ExitCode != 0);
            elapsed = 0;
            h.Engine.Handler = auto.Handle;
            h.Probe.Handler = delegate { elapsed = 120001; return ProbeFixtures.Ok(); };
            r = AutoFlow(h, true, () => elapsed).Run(null);
            Check("late probe cannot win", r.Outcome == AutoSelectFlowOutcome.EarlyEngineFailure &&
                r.Winner == "" && h.Engine.Attempt.TimedOut);
            h.Engine.Handler = (args, line) =>
            {
                EngineRunResult run = auto.Handle(args, line);
                if (args.Contains("general (ALT 2).bat")) elapsed += EngineAttempt.DefaultLimitMs;
                return run;
            };
            h.Probe.Handler = () => FlowsealConfigs.ReadLastChoice(h.LocalAppData) == "general.bat"
                ? ProbeFixtures.YoutubeFailed() : ProbeFixtures.Ok();
            r = AutoFlow(h, true, () => elapsed).Run(null);
            Check("timed out ALT skipped with fresh budget for next", r.Outcome == AutoSelectFlowOutcome.Success &&
                r.Winner == "general (ALT 10).bat" && r.CheckedCount == 3 &&
                AppLogText(h.LogDir).Contains(Strings.AttemptTimeout + ": general (ALT 2).bat"));

            // Restore after cancel: LaunchAlt through the engine takes >8 s (9.5 s fake time) and must still succeed.
            {
                Harness slow = new Harness(tmp, "restore-slow");
                slow.SaveSettings("general.bat");
                long fake = 0;
                bool cancel = false;
                ScriptedAuto autoSlow = new ScriptedAuto(slow) { AutoWinner = "general.bat" };
                slow.Engine.Handler = delegate (IList<string> args, Action<string> line)
                {
                    string config = null;
                    for (int i = 0; i < args.Count - 1; i++) if (args[i] == "-Config") config = args[i + 1];
                    EngineRunResult run = autoSlow.Handle(args, line);
                    if (config == "general.bat") fake += 9500;
                    return run;
                };
                slow.Probe.Handler = delegate
                {
                    string cfg = FlowsealConfigs.ReadLastChoice(slow.LocalAppData);
                    if (cfg == "general (ALT 2).bat" && !cancel) cancel = true;
                    if (cfg == "general.bat" && cancel) return ProbeFixtures.Ok();
                    return ProbeFixtures.YoutubeFailed();
                };
                BypassMonitor slowMonitor = new BypassMonitor(slow.Processes, slow.Services, slow.Network);
                AutoSelectFlow slowFlow = new AutoSelectFlow(slow.Engine, slow.Probe,
                    () => slowMonitor.GetBypassSnapshot(true), slow.LocalAppData, slow.LogDir, slow.ZapretDir,
                    null, null, () => cancel, null, true, () => fake);
                AutoSelectFlowResult sr = slowFlow.Run(null);
                string slowLog = AppLogText(slow.LogDir);
                Check("restore slow engine >8s verified", AutoSelectFlow.RestoreLimitMs >= 30000 &&
                    sr.Outcome == AutoSelectFlowOutcome.Cancelled && sr.Winner == "general.bat" &&
                    sr.RestoredFirst && sr.RestoreVerifiedDiscord && !slow.Engine.Attempt.TimedOut &&
                    slow.Engine.Attempt.Cancelled == false && autoSlow.ConfigOrder[autoSlow.ConfigOrder.Count - 1] == "general.bat" &&
                    fake == 9500, sr.Outcome + "|" + sr.Winner + "|" + sr.RestoreVerifiedDiscord + "|" + fake);
                Check("restore slow log says left", slowLog.Contains("оставлен ALT «general.bat»") &&
                    !slowLog.Contains("возврат на ALT"), slowLog);
            }

            // Cancel before first Discord-OK: restore live PreviousConfig (manual ALT 2) through FinishRestore.
            {
                Harness prev = new Harness(tmp, "cancel-phase1-prev");
                prev.SaveSettings("general.bat");
                prev.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 50));
                WriteLastConfig(prev, "general (ALT 2).bat");
                bool cancel = false;
                ScriptedAuto autoPrev = new ScriptedAuto(prev) { AutoWinner = "general.bat" };
                prev.Engine.Handler = autoPrev.Handle;
                prev.Probe.Handler = delegate { cancel = true; return ProbeFixtures.Ok(); };
                BypassMonitor prevMonitor = new BypassMonitor(prev.Processes, prev.Services, prev.Network);
                AutoSelectFlow prevFlow = new AutoSelectFlow(prev.Engine, prev.Probe,
                    () => prevMonitor.GetBypassSnapshot(true), prev.LocalAppData, prev.LogDir, prev.ZapretDir,
                    null, null, () => cancel, null, true, null);
                AutoSelectFlowResult pr = prevFlow.Run(null);
                Check("phase1 cancel restores previous config", pr.Outcome == AutoSelectFlowOutcome.Cancelled &&
                    pr.PreviousConfig == "general (ALT 2).bat" && pr.Winner == "general (ALT 2).bat" &&
                    pr.FirstDiscordOk == "" && pr.RestoredFirst && pr.RestoreVerifiedDiscord &&
                    prev.Processes.Processes.Count == 1 &&
                    FlowsealConfigs.ReadLastChoice(prev.LocalAppData) == "general (ALT 2).bat" &&
                    autoPrev.ConfigOrder.Contains("general (ALT 2).bat"),
                    pr.Outcome + "|" + pr.PreviousConfig + "|" + pr.Winner + "|" + pr.RestoreVerifiedDiscord);
                string prevLog = AppLogText(prev.LogDir);
                Check("phase1 cancel previous log", prevLog.Contains("оставлен ALT «general (ALT 2).bat»") &&
                    !prevLog.Contains("возврат на ALT"), prevLog);
            }

            // Cancel before first Discord-OK without a live bypass: keep old behavior, no restore launch.
            {
                Harness empty = new Harness(tmp, "cancel-phase1-empty");
                empty.SaveSettings("general.bat");
                bool cancel = false;
                ScriptedAuto autoEmpty = new ScriptedAuto(empty) { AutoWinner = "general.bat", AutoLive = false };
                empty.Engine.Handler = delegate
                {
                    cancel = true;
                    return FakeEngineHost.Result(-1);
                };
                empty.Probe.Handler = delegate { cancel = true; return ProbeFixtures.Ok(); };
                BypassMonitor emptyMonitor = new BypassMonitor(empty.Processes, empty.Services, empty.Network);
                AutoSelectFlow emptyFlow = new AutoSelectFlow(empty.Engine, empty.Probe,
                    () => emptyMonitor.GetBypassSnapshot(true), empty.LocalAppData, empty.LogDir, empty.ZapretDir,
                    null, null, () => cancel, null, true, null);
                AutoSelectFlowResult er = emptyFlow.Run(null);
                Check("phase1 cancel without previous leaves bypass off", er.Outcome == AutoSelectFlowOutcome.Cancelled &&
                    er.PreviousConfig == "" && er.Winner == "" && !er.RestoredFirst && !er.RestoreVerifiedDiscord &&
                    autoEmpty.ConfigOrder.Count == 0 && empty.Engine.Calls.Count == 1 &&
                    empty.Processes.Processes.Count == 0,
                    er.Outcome + "|" + er.Winner + "|" + autoEmpty.ConfigOrder.Count + "|" + empty.Engine.Calls.Count);
            }

            // Controller messages: phase-1 cancel with restored previous ALT and empty checked list has no "()".
            {
                Harness prev = new Harness(tmp, "cancel-phase1-prev-msg");
                prev.SaveSettings("general.bat");
                prev.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 50));
                WriteLastConfig(prev, "general (ALT 2).bat");
                ScriptedAuto autoPrev = new ScriptedAuto(prev) { AutoWinner = "general.bat" };
                prev.Engine.Handler = autoPrev.Handle;
                AppController ctrl = null;
                bool cancelRequested = false;
                prev.Probe.Handler = delegate
                {
                    if (!cancelRequested) cancelRequested = ctrl.TryCancelAutoSelect();
                    return ProbeFixtures.Ok();
                };
                ctrl = prev.MakeController();
                Check("phase1 prev controller op", prev.RunOp(ctrl.TryAutoSelect));
                OperationOutcome o = prev.LastOutcome;
                Check("phase1 prev message verified no empty parens", o.IsWarning && o.Title == Strings.AutoSelectCancelledTitle &&
                    o.Message.Contains("проверено 0 из 3 конфигов.") && !o.Message.Contains("()") &&
                    o.Message.Contains("Оставлен рабочий Discord-конфиг ALT «general (ALT 2).bat».") &&
                    !o.Message.Contains("не подтверждён"), o.Title + "|" + o.Message);
                ActiveRun run = prev.Active.Load();
                Check("phase1 prev claimed active", ctrl.State.ClaimedConfig == "general (ALT 2).bat" &&
                    ctrl.State.SelectedConfig == "general (ALT 2).bat" && run != null &&
                    run.Config == "general (ALT 2).bat" && FlowsealConfigs.ReadLastChoice(prev.LocalAppData) == "general (ALT 2).bat",
                    ctrl.State.ClaimedConfig + "|" + (run == null ? "null" : run.Config));
            }

            // Controller messages: failed restore on cancel does not say "Оставлен".
            {
                Harness fail = new Harness(tmp, "cancel-restore-fail-msg");
                fail.SaveSettings("general.bat");
                ScriptedAuto autoFail = new ScriptedAuto(fail) { AutoWinner = "general.bat" };
                autoFail.ConfigExit["general.bat"] = 7;
                fail.Engine.Handler = autoFail.Handle;
                AppController ctrl = null;
                bool cancelRequested = false;
                fail.Probe.Handler = delegate
                {
                    string cfg = FlowsealConfigs.ReadLastChoice(fail.LocalAppData);
                    if (cfg == "general (ALT 2).bat" && !cancelRequested) cancelRequested = ctrl.TryCancelAutoSelect();
                    return ProbeFixtures.YoutubeFailed();
                };
                ctrl = fail.MakeController();
                Check("cancel restore fail op", fail.RunOp(ctrl.TryAutoSelect));
                OperationOutcome o = fail.LastOutcome;
                Check("cancel restore fail message has no left wording", o.IsWarning &&
                    o.Title == Strings.AutoSelectCancelledTitle &&
                    o.Message.Contains("проверено 2 из 3 конфигов (general.bat, general (ALT 2).bat)") &&
                    o.Message.Contains("Возврат на ALT «general.bat» не подтверждён.") &&
                    !o.Message.Contains("Оставлен") && !o.Message.Contains("()"), o.Title + "|" + o.Message);
                string flog = AppLogText(fail.LogDir);
                Check("cancel restore fail log separate line", flog.Contains("отменён, проверено 2 из 3; возврат на ALT «general.bat» не подтверждён") &&
                    !flog.Contains("оставлен ALT"), flog);
            }

            // Controller messages: DiscordOnly failed restore does not say "Оставлен".
            {
                Harness fail = new Harness(tmp, "discordonly-restore-fail-msg");
                fail.SaveSettings("general.bat");
                ScriptedAuto autoFail = new ScriptedAuto(fail) { AutoWinner = "general.bat" };
                autoFail.ConfigExit["general.bat"] = 7;
                fail.Engine.Handler = autoFail.Handle;
                fail.Probe.Handler = delegate { return ProbeFixtures.YoutubeFailed(); };
                AppController ctrl = fail.MakeController();
                Check("discordonly restore fail op", fail.RunOp(ctrl.TryAutoSelect));
                OperationOutcome o = fail.LastOutcome;
                Check("discordonly restore fail message has no left wording", o.IsWarning &&
                    o.Title == Strings.AutoSelectYoutubeFailedTitle &&
                    o.Message.Contains("проверено: general.bat, general (ALT 2).bat, general (ALT 10).bat") &&
                    o.Message.Contains("Возврат на ALT «general.bat» не подтверждён.") &&
                    !o.Message.Contains("Оставлен") && !o.Message.Contains("()"), o.Title + "|" + o.Message);
                string flog = AppLogText(fail.LogDir);
                Check("discordonly restore fail log separate line", flog.Contains("возврат на ALT «general.bat» не подтверждён") &&
                    !flog.Contains("восстановлен ALT"), flog);
            }

            TestEngineTree(tmp);
        }

        private static void TestEngineTree(string tmp)
        {
            // Real, isolated PowerShell wrapper and a sleeping copy of the test program.
            FakeAssets assets = new FakeAssets();
            assets.Map[EngineInfo.ScriptResourceName] = Encoding.UTF8.GetBytes("# no engine");
            assets.Map[EngineInfo.WrapperResourceName] = Encoding.UTF8.GetBytes(
                "$p = Start-Process -FilePath $args[0] -ArgumentList '--sleep 20000' -PassThru -WindowStyle Hidden\r\n" +
                "Write-Output \"$PID $($p.Id)\"\r\nStart-Sleep -Seconds 20\r\n");
            EngineHost host = new EngineHost(Path.Combine(tmp, "tree"), assets);
            using (ManualResetEventSlim ready = new ManualResetEventSlim())
            using (EngineAttempt attempt = new EngineAttempt(() => ready.IsSet, 10000))
            {
                Process parent = null, child = null;
                try
                {
                    EngineRunResult run = host.Run(new[] { Process.GetCurrentProcess().MainModule.FileName }, line =>
                    {
                        string[] ids = line.Split(' ');
                        if (ids.Length != 2 || ready.IsSet) return;
                        parent = Process.GetProcessById(int.Parse(ids[0]));
                        child = Process.GetProcessById(int.Parse(ids[1]));
                        ready.Set();
                    }, attempt);
                    Check("cancel real wrapper and child", attempt.Cancelled && run.Started && run.ExitCode != 0 &&
                        parent.WaitForExit(2000) && child.WaitForExit(2000) &&
                        File.ReadAllText(run.LogPath).Contains(Strings.AutoSelectCancelledTitle),
                        run.LaunchError + " " + run.ErrorOutput);
                }
                finally { KillQuiet(parent); KillQuiet(child); }
            }
        }
    }
}
