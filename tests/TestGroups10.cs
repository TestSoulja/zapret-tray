using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ZapretTray.Core;
using ZapretTray.UI;

namespace ZapretTray.Tests
{
    internal static partial class TestMain
    {
        // ================================================================ 0.6.3: инцидент 21.12.2026 16:04

        private static ActiveRun MakeActive063(string config, string source, DateTime startedAtUtc,
            BypassProcessInfo proc)
        {
            ActiveRun run = new ActiveRun();
            run.Config = config;
            run.Source = source ?? "manual";
            run.StartedAtUtc = startedAtUtc;
            ActiveProcessInfo item = new ActiveProcessInfo();
            item.Name = proc.Name;
            item.Pid = proc.Pid;
            item.StartTimeUtc = proc.StartTimeUtc;
            run.Processes.Add(item);
            return run;
        }

        private static StartupFlowResult RunStartupFlowResolved(StartupCase fc, StartupFlowRequest request,
            KnownLiveConfig known)
        {
            BypassMonitor monitor = new BypassMonitor(fc.Processes, fc.Services, new FakeNetworkProvider());
            StartupAutoFlow flow = new StartupAutoFlow(fc.Engine, fc.Probe,
                delegate { return monitor.GetBypassSnapshot(true); },
                delegate { return fc.Network != null ? fc.Network : new NetworkStatus { Kind = NetworkStatusKind.Normal }; },
                fc.LocalAppData, fc.LogDir, fc.Dir, null, null,
                delegate { return fc.CancelFlag; }, null);
            return flow.Run(request, delegate (string purpose)
            {
                fc.ConfirmCalls.Add(purpose ?? "");
                return fc.ConfirmHandler != null && fc.ConfirmHandler(purpose);
            }, delegate (BypassSnapshot snap) { return fc.KnownManual; },
            delegate (BypassSnapshot snap) { return known; });
        }

        private static void TestBugfix063(string tmp)
        {
            // ---------- Прямые тесты StartupAutoFlow: живые процессы и причины решений в app.log.

            // Живой сохранённый ALT, конфиг определён по last-config (active.json отсутствует) -> только проба.
            StartupCase fl = NewStartupCase(tmp, "063-flow-live-lastconfig");
            StartupProcess(fl, 4101);
            fl.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            fl.Engine.Handler = delegate { return FakeEngineHost.Result(9); };
            KnownLiveConfig knownLast = new KnownLiveConfig();
            knownLast.Config = "general (ALT 2).bat";
            knownLast.Source = "last-config";
            knownLast.Detail = "active.json отсутствует; конфиг определён по last-config.txt";
            StartupFlowRequest reqLast = new StartupFlowRequest();
            reqLast.SelectedConfig = "general (ALT 2).bat";
            reqLast.DiscordRunning = true;
            StartupFlowResult rLast = RunStartupFlowResolved(fl, reqLast, knownLast);
            Check("063 flow live lastconfig outcome", rLast.Outcome == StartupFlowOutcome.SavedOk && !rLast.Launched &&
                rLast.LeftLive && rLast.Config == "general (ALT 2).bat" && rLast.Source == "settings" &&
                fl.Engine.Calls.Count == 0 && fl.Probe.Calls == 1 && fl.ConfirmCalls.Count == 0,
                rLast.Outcome + "|eng=" + fl.Engine.Calls.Count + "|probe=" + fl.Probe.Calls +
                "|confirm=" + fl.ConfirmCalls.Count + "|" + rLast.Reason);
            string logLast = AppLogText(fl.LogDir);
            Check("063 flow live lastconfig log", logLast.Contains(
                    "найден живой bypass winws2.exe (PID 4101); конфиг: «general (ALT 2).bat» (источник: last-config; active.json отсутствует; конфиг определён по last-config.txt)") &&
                logLast.Contains("живой процесс winws2.exe (PID 4101) совпал с ALT general (ALT 2).bat (источник: last-config: active.json отсутствует; конфиг определён по last-config.txt)") &&
                logLast.Contains(string.Format(Strings.StartupFlowLogSavedOkFormat, "general (ALT 2).bat")) &&
                !logLast.Contains("перезапуск через движок"), logLast);

            // Живой процесс — другой ALT -> не совпал, перезапуск через движок с причиной в логе.
            StartupCase fm = NewStartupCase(tmp, "063-flow-mismatch");
            StartupProcess(fm, 4102);
            fm.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            fm.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (StartupArgs(args, EngineCommands.LaunchAlt(fm.Dir, "general (ALT 2).bat")))
                {
                    StartupProcess(fm, 4103);
                    StartupLast(fm, "general (ALT 2).bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            KnownLiveConfig knownActive = new KnownLiveConfig();
            knownActive.Config = "general.bat";
            knownActive.Source = "active.json";
            knownActive.Detail = "active.json совпадает с живым процессом";
            StartupFlowRequest reqMismatch = new StartupFlowRequest();
            reqMismatch.SelectedConfig = "general (ALT 2).bat";
            StartupFlowResult rMismatch = RunStartupFlowResolved(fm, reqMismatch, knownActive);
            Check("063 flow live mismatch restart", rMismatch.Outcome == StartupFlowOutcome.SavedOk &&
                rMismatch.Launched && rMismatch.LeftLive && rMismatch.Config == "general (ALT 2).bat" &&
                fm.Engine.Calls.Count == 1 &&
                StartupArgs(fm.Engine.Calls[0], EngineCommands.LaunchAlt(fm.Dir, "general (ALT 2).bat")) &&
                fm.Probe.Calls == 1,
                rMismatch.Outcome + "|eng=" + fm.Engine.Calls.Count + "|probe=" + fm.Probe.Calls);
            string logMismatch = AppLogText(fm.LogDir);
            Check("063 flow live mismatch log", logMismatch.Contains(
                    "найден живой bypass winws2.exe (PID 4102); конфиг: «general.bat» (источник: active.json; active.json совпадает с живым процессом)") &&
                logMismatch.Contains("живой процесс winws2.exe (PID 4102) не совпал с ALT general (ALT 2).bat: работает ALT general.bat (источник: active.json) — перезапуск через движок"),
                logMismatch);

            // Живого процесса нет -> в логе явно «не найден», затем запуск через движок.
            StartupCase fn = NewStartupCase(tmp, "063-flow-nolive");
            fn.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            fn.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (StartupArgs(args, EngineCommands.LaunchAlt(fn.Dir, "general.bat")))
                {
                    StartupProcess(fn, 4104);
                    StartupLast(fn, "general.bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            StartupFlowRequest reqNoLive = new StartupFlowRequest();
            reqNoLive.SelectedConfig = "general.bat";
            StartupFlowResult rNoLive = RunStartupFlow(fn, reqNoLive);
            string logNoLive = AppLogText(fn.LogDir);
            Check("063 flow no live log", rNoLive.Outcome == StartupFlowOutcome.SavedOk && rNoLive.Launched &&
                fn.Engine.Calls.Count == 1 &&
                logNoLive.Contains("живой bypass winws/winws2 не найден (процесса нет)") &&
                logNoLive.Contains("живой процесс не найден (процесса нет) — запуск ALT general.bat через движок"),
                logNoLive);

            // Закреплённый ALT жив, но проба Discord не OK -> перезапуск через движок (без автоподбора).
            StartupCase fp = NewStartupCase(tmp, "063-flow-pinned-live-fail");
            StartupProcess(fp, 4105);
            fp.Probe.Handler = delegate
            {
                return fp.Probe.Calls == 1 ? ProbeFixtures.DiscordFailed() : ProbeFixtures.Ok();
            };
            fp.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (StartupArgs(args, EngineCommands.LaunchAlt(fp.Dir, "general (ALT 2).bat")))
                {
                    StartupProcess(fp, 4106);
                    StartupLast(fp, "general (ALT 2).bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            KnownLiveConfig knownPinned = new KnownLiveConfig();
            knownPinned.Config = "general (ALT 2).bat";
            knownPinned.Source = "active.json";
            knownPinned.Detail = "active.json совпадает с живым процессом";
            StartupFlowRequest reqPinnedLive = new StartupFlowRequest();
            reqPinnedLive.PinnedConfig = "general (ALT 2).bat";
            StartupFlowResult rPinnedLive = RunStartupFlowResolved(fp, reqPinnedLive, knownPinned);
            string logPinnedLive = AppLogText(fp.LogDir);
            Check("063 flow pinned live probe fail restarts", rPinnedLive.Outcome == StartupFlowOutcome.PinnedOk &&
                rPinnedLive.Pinned && rPinnedLive.Launched && rPinnedLive.LeftLive &&
                fp.Engine.Calls.Count == 1 &&
                StartupArgs(fp.Engine.Calls[0], EngineCommands.LaunchAlt(fp.Dir, "general (ALT 2).bat")) &&
                fp.Probe.Calls == 2 && fp.ConfirmCalls.Count == 0,
                rPinnedLive.Outcome + "|eng=" + fp.Engine.Calls.Count + "|probe=" + fp.Probe.Calls);
            Check("063 flow pinned live probe fail log", logPinnedLive.Contains(
                    "живой процесс winws2.exe (PID 4105) совпал с ALT general (ALT 2).bat") &&
                logPinnedLive.Contains("проверка не OK (" + Strings.StartupDiscordNotOkReason + ") — перезапуск через движок"),
                logPinnedLive);

            // Закреплённый ALT жив, перезапуск не помог -> PinnedFailed, движок один раз.
            StartupCase fpf = NewStartupCase(tmp, "063-flow-pinned-live-still-fail");
            StartupProcess(fpf, 4107);
            fpf.Probe.Handler = delegate { return ProbeFixtures.DiscordFailed(); };
            fpf.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                StartupProcess(fpf, 4108);
                StartupLast(fpf, "general (ALT 2).bat");
                return FakeEngineHost.Result(0);
            };
            StartupFlowRequest reqPinnedStill = new StartupFlowRequest();
            reqPinnedStill.PinnedConfig = "general (ALT 2).bat";
            StartupFlowResult rPinnedStill = RunStartupFlowResolved(fpf, reqPinnedStill, knownPinned);
            Check("063 flow pinned live still fail", rPinnedStill.Outcome == StartupFlowOutcome.PinnedFailed &&
                rPinnedStill.Launched && rPinnedStill.LeftLive && !rPinnedStill.AutoSelectRan &&
                fpf.Engine.Calls.Count == 1 && fpf.Probe.Calls == 2 &&
                rPinnedStill.Reason.Contains(Strings.StartupDiscordNotOkReason),
                rPinnedStill.Outcome + "|" + rPinnedStill.Reason + "|eng=" + fpf.Engine.Calls.Count);

            // Сохранённый ALT жив, Discord OK, YouTube не OK -> как раньше автоподбор перезапускает bypass.
            StartupCase fy = NewStartupCase(tmp, "063-flow-live-youtube-fail");
            StartupProcess(fy, 4109);
            fy.Probe.Handler = delegate
            {
                return fy.Probe.Calls == 1 ? ProbeFixtures.YoutubeFailed() : ProbeFixtures.Ok();
            };
            fy.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (StartupArgs(args, EngineCommands.AutoSelect(fy.Dir)))
                {
                    StartupProcess(fy, 4110);
                    StartupLast(fy, "general (ALT 2).bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            StartupFlowRequest reqYt = new StartupFlowRequest();
            reqYt.SelectedConfig = "general (ALT 2).bat";
            StartupFlowResult rYt = RunStartupFlowResolved(fy, reqYt, knownPinned);
            string logYt = AppLogText(fy.LogDir);
            Check("063 flow live youtube fail autoselect", rYt.Outcome == StartupFlowOutcome.AutoSelected &&
                rYt.AutoSelectRan && rYt.Launched && rYt.Config == "general (ALT 2).bat" &&
                fy.Engine.Calls.Count == 1 && StartupArgs(fy.Engine.Calls[0], EngineCommands.AutoSelect(fy.Dir)) &&
                fy.Probe.Calls == 2,
                rYt.Outcome + "|" + rYt.Reason + "|eng=" + fy.Engine.Calls.Count + "|probe=" + fy.Probe.Calls);
            Check("063 flow live youtube fail log", logYt.Contains(
                    "проверка не OK (" + Strings.StartupYoutubeNotOkReason + ") — автоподбор перезапустит bypass через движок") &&
                logYt.Contains(string.Format(Strings.StartupSavedFailedNoteFormat, "general (ALT 2).bat",
                    Strings.StartupYoutubeNotOkReason)),
                logYt);

            // ---------- Через AppController: живой сохранённый ALT + новый старт.

            // 1. active.json совпадает с живым ALT -> движок не вызывается, только проба, active.json не перезаписан.
            {
                Harness h = new Harness(tmp, "063-live-active");
                h.SaveSettings("general (ALT 2).bat");
                BypassProcessInfo proc = FakeProcessApi.Proc("winws2", 6301);
                h.Processes.Processes.Add(proc);
                DateTime started = new DateTime(2026, 12, 21, 13, 4, 14, DateTimeKind.Utc);
                h.Active.Save(MakeActive063("general (ALT 2).bat", "manual", started, proc));
                WriteLastChoiceFile(h, "general (ALT 2).bat");
                AppController c = h.MakeController();
                h.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
                h.Engine.Handler = delegate { return FakeEngineHost.Result(9); };
                Check("063 live active runs", c.TryStartupAutoFlow() && h.WaitIdle());
                ActiveRun saved = h.Active.Load();
                string log = AppLogText(h.LogDir);
                Check("063 live active no engine", h.Engine.Calls.Count == 0 && h.Probe.Calls == 1 &&
                    c.State.IconKind == TrayIconKind.Running && c.State.Verdict.Color == StatusColor.Green &&
                    c.State.StatusTitle == Strings.VerdictGreenTitle &&
                    !c.State.Verdict.Remarks.Contains(Strings.RemarkNoLaunchData) &&
                    !c.State.Tooltip.Contains("нет данных о запуске") &&
                    c.State.ClaimedConfig == "general (ALT 2).bat" &&
                    c.State.ClaimedSource == "manual" && c.State.FlowNotice == "",
                    "eng=" + h.Engine.Calls.Count + " probe=" + h.Probe.Calls + " claim=" + c.State.ClaimedConfig +
                    "/" + c.State.ClaimedSource + " note=" + c.State.FlowNotice + " icon=" + c.State.IconKind +
                    " color=" + c.State.Verdict.Color + " title=" + c.State.StatusTitle + " tip=" + c.State.Tooltip);
                Check("063 live active kept", saved != null && saved.Config == "general (ALT 2).bat" &&
                    saved.Source == "manual" && saved.StartedAtUtc.ToUniversalTime().Ticks == started.Ticks &&
                    saved.Processes.Count == 1 && saved.Processes[0].Pid == 6301,
                    saved == null ? "no active" : saved.StartedAtUtc.ToString("o") + "|" + saved.Processes[0].Pid);
                Check("063 live active logs", log.Contains(
                        "найден живой bypass winws2 (PID 6301); конфиг: «general (ALT 2).bat» (источник: active.json; active.json совпадает с живым процессом)") &&
                    log.Contains("живой процесс winws2 (PID 6301) совпал с ALT general (ALT 2).bat (источник: active.json: active.json совпадает с живым процессом)") &&
                    log.Contains(string.Format(Strings.ActiveAlreadyMatchesLogFormat, "general (ALT 2).bat")) &&
                    log.Contains(string.Format(Strings.StartupFlowLogSavedOkFormat, "general (ALT 2).bat")) &&
                    !log.Contains("Движок:"), log);
            }

            // 2. active.json отсутствует, last-config.txt указывает на живой ALT -> распознан, active восстановлен без движка.
            {
                Harness h = new Harness(tmp, "063-live-lastconfig");
                h.SaveSettings("general (ALT 2).bat");
                BypassProcessInfo proc = FakeProcessApi.Proc("winws2", 6302);
                h.Processes.Processes.Add(proc);
                WriteLastChoiceFile(h, "general (ALT 2).bat");
                AppController c = h.MakeController();
                h.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
                h.Engine.Handler = delegate { return FakeEngineHost.Result(9); };
                Check("063 live lastconfig runs", c.TryStartupAutoFlow() && h.WaitIdle());
                ActiveRun saved = h.Active.Load();
                string log = AppLogText(h.LogDir);
                Check("063 live lastconfig no engine", h.Engine.Calls.Count == 0 && h.Probe.Calls == 1 &&
                    c.State.ClaimedConfig == "general (ALT 2).bat" && c.State.ClaimedSource == "manual" &&
                    c.State.IconKind == TrayIconKind.Running && c.State.Verdict.Color == StatusColor.Green &&
                    c.State.StatusTitle == Strings.VerdictGreenTitle &&
                    !c.State.Verdict.Remarks.Contains(Strings.RemarkNoLaunchData) &&
                    saved != null && saved.Config == "general (ALT 2).bat" && saved.Source == "manual" &&
                    saved.Processes.Count == 1 && saved.Processes[0].Pid == 6302,
                    "eng=" + h.Engine.Calls.Count + " probe=" + h.Probe.Calls + " saved=" +
                    (saved == null ? "null" : saved.Config + "/" + saved.Processes[0].Pid + "/" + saved.Source) +
                    " claim=" + c.State.ClaimedConfig + "/" + c.State.ClaimedSource + " icon=" + c.State.IconKind +
                    " kind=" + c.State.BypassKind + " known=" + c.State.ConfigKnown + " busy=" + c.State.IsBusy);
                Check("063 live lastconfig log", log.Contains(
                        "источник: last-config; active.json отсутствует; конфиг определён по last-config.txt") &&
                    log.Contains(string.Format(Strings.ActiveRestoredFromLiveLogFormat, "general (ALT 2).bat")) &&
                    !log.Contains("Движок:"), log);
            }

            // 3. active.json отсутствует и last-config нет, но выбранный ALT совпадает с живым -> источник settings.
            {
                Harness h = new Harness(tmp, "063-live-settings");
                h.SaveSettings("general (ALT 2).bat");
                BypassProcessInfo proc = FakeProcessApi.Proc("winws2", 6303);
                h.Processes.Processes.Add(proc);
                AppController c = h.MakeController();
                h.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
                h.Engine.Handler = delegate { return FakeEngineHost.Result(9); };
                Check("063 live settings runs", c.TryStartupAutoFlow() && h.WaitIdle());
                ActiveRun saved = h.Active.Load();
                string log = AppLogText(h.LogDir);
                Check("063 live settings no engine", h.Engine.Calls.Count == 0 && h.Probe.Calls == 1 &&
                    saved != null && saved.Config == "general (ALT 2).bat" && saved.Processes[0].Pid == 6303,
                    "eng=" + h.Engine.Calls.Count + " probe=" + h.Probe.Calls);
                Check("063 live settings log", log.Contains(
                        "источник: settings; active.json отсутствует; конфиг определён по выбранному ALT") &&
                    log.Contains(string.Format(Strings.ActiveRestoredFromLiveLogFormat, "general (ALT 2).bat")) &&
                    !log.Contains("Движок:"), log);
            }

            // 4. Устаревший active.json: причина сброса пишется в app.log, живой ALT распознан по last-config.
            {
                Harness h = new Harness(tmp, "063-stale-active");
                h.SaveSettings("general (ALT 2).bat");
                BypassProcessInfo proc = FakeProcessApi.Proc("winws2", 6304);
                h.Processes.Processes.Add(proc);
                BypassProcessInfo old = FakeProcessApi.Proc("winws2", 6000);
                h.Active.Save(MakeActive063("general.bat", "manual",
                    new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc), old));
                WriteLastChoiceFile(h, "general (ALT 2).bat");
                AppController c = h.MakeController();
                string initLog = AppLogText(h.LogDir);
                Check("063 stale active cleared with reason", !File.Exists(h.Active.FilePath) &&
                    initLog.Contains("active.json сброшен: не совпадает с живым процессом (в active.json: winws2 PID 6000 @ ") &&
                    initLog.Contains("; сейчас: winws2 PID 6304 @ "), initLog);
                h.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
                h.Engine.Handler = delegate { return FakeEngineHost.Result(9); };
                Check("063 stale active live recognized", c.TryStartupAutoFlow() && h.WaitIdle() &&
                    h.Engine.Calls.Count == 0 && h.Probe.Calls == 1 &&
                    c.State.ClaimedConfig == "general (ALT 2).bat" && File.Exists(h.Active.FilePath),
                    "eng=" + h.Engine.Calls.Count + " claim=" + c.State.ClaimedConfig);
            }

            // 5. Живой процесс — другой ALT -> перезапуск как сейчас, причина в app.log.
            {
                Harness h = new Harness(tmp, "063-mismatch");
                h.SaveSettings("general.bat");
                BypassProcessInfo live = FakeProcessApi.Proc("winws2", 6305);
                h.Processes.Processes.Add(live);
                h.Active.Save(MakeActive063("general (ALT 2).bat", "manual",
                    new DateTime(2026, 12, 21, 13, 0, 0, DateTimeKind.Utc), live));
                WriteLastChoiceFile(h, "general (ALT 2).bat");
                AppController c = h.MakeController();
                h.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
                h.Engine.Handler = delegate (IList<string> args, Action<string> line)
                {
                    if (JoinArgs(args) == JoinArgs(EngineCommands.LaunchAlt(h.ZapretDir, "general.bat")))
                    {
                        h.Processes.Processes.Clear();
                        h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 6306));
                        WriteLastChoiceFile(h, "general.bat");
                        return FakeEngineHost.Result(0);
                    }
                    return FakeEngineHost.Result(9);
                };
                Check("063 mismatch runs", c.TryStartupAutoFlow() && h.WaitIdle());
                ActiveRun saved = h.Active.Load();
                string log = AppLogText(h.LogDir);
                Check("063 mismatch restarts", h.Engine.Calls.Count == 1 &&
                    JoinArgs(h.Engine.Calls[0]) == JoinArgs(EngineCommands.LaunchAlt(h.ZapretDir, "general.bat")) &&
                    h.Probe.Calls == 1 && c.State.ClaimedConfig == "general.bat" &&
                    c.State.FlowNotice == "" && saved != null && saved.Config == "general.bat" &&
                    saved.Processes[0].Pid == 6306,
                    "eng=" + h.Engine.Calls.Count + " claim=" + c.State.ClaimedConfig + " note=" + c.State.FlowNotice);
                Check("063 mismatch log", log.Contains(
                        "найден живой bypass winws2 (PID 6305); конфиг: «general (ALT 2).bat» (источник: active.json; active.json совпадает с живым процессом)") &&
                    log.Contains("живой процесс winws2 (PID 6305) не совпал с ALT general.bat: работает ALT general (ALT 2).bat (источник: active.json) — перезапуск через движок") &&
                    log.Contains("Движок: запуск ALT; старт=True; код=0; процессов winws=1; лог=C:\\fake\\engine.log"),
                    log);
            }

            // ---------- старт=False -> причина (LaunchError) пишется в app.log.

            // Запуск ALT.
            {
                Harness h = new Harness(tmp, "063-log-launch-error");
                h.SaveSettings("general.bat");
                AppController c = h.MakeController();
                h.Engine.Handler = delegate { return FakeEngineHost.NotStarted("powershell missing"); };
                Check("063 log launch error op", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
                string log = AppLogText(h.LogDir);
                Check("063 log launch error reason", h.LastOutcome.IsError &&
                    log.Contains("Движок: запуск ALT; старт=False; код=нет; процессов winws=0; лог=C:\\fake\\engine.log; ошибка=powershell missing"),
                    log);
            }
            // Пустой LaunchError -> понятная причина-заглушка.
            {
                Harness h = new Harness(tmp, "063-log-launch-error-empty");
                h.SaveSettings("general.bat");
                AppController c = h.MakeController();
                h.Engine.Handler = delegate { return FakeEngineHost.NotStarted(""); };
                Check("063 log launch error empty op", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
                string log = AppLogText(h.LogDir);
                Check("063 log launch error fallback", log.Contains("старт=False;") &&
                    log.Contains("; ошибка=" + Strings.EngineLaunchErrorUnknown), log);
            }
            // Автоподбор.
            {
                Harness h = new Harness(tmp, "063-log-autoselect-error");
                h.SaveSettings("general.bat");
                AppController c = h.MakeController();
                h.AutoRunProbe = false;
                h.Engine.Handler = delegate { return FakeEngineHost.NotStarted("auto boom"); };
                Check("063 log autoselect error op", h.RunOp(delegate { return c.TryAutoSelect(); }));
                string log = AppLogText(h.LogDir);
                Check("063 log autoselect error reason", h.LastOutcome.IsError &&
                    log.Contains("Движок: автоподбор; старт=False; код=нет; процессов winws=0; лог=C:\\fake\\engine.log; ошибка=auto boom"),
                    log);
            }
            // Удаление пинов.
            {
                Harness h = new Harness(tmp, "063-log-removepins-error", true);
                h.SaveSettings("general.bat");
                AppController c = h.MakeController();
                h.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
                int calls = 0;
                h.Engine.Handler = delegate (IList<string> args, Action<string> line)
                {
                    calls++;
                    if (calls == 1)
                    {
                        h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 6310));
                        return FakeEngineHost.Result(0);
                    }
                    return FakeEngineHost.NotStarted("pin boom");
                };
                Check("063 log removepins launch op", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
                Check("063 log removepins error op", h.RunOp(delegate { return c.TryRemovePins(); }));
                string log = AppLogText(h.LogDir);
                Check("063 log removepins error reason", h.LastOutcome.IsError &&
                    log.Contains("Движок: удаление пинов; старт=False; код=нет; процессов winws=1; лог=C:\\fake\\engine.log; ошибка=pin boom"),
                    log);
            }
            // Автозапуск при старте: сохранённый ALT — движок не стартовал, автоподбор — причина.
            {
                Harness h = new Harness(tmp, "063-log-startup-error");
                h.SaveSettings("general.bat");
                AppController c = h.MakeController();
                h.Engine.Handler = delegate { return FakeEngineHost.NotStarted("startup boom"); };
                Check("063 log startup error runs", c.TryStartupAutoFlow() && h.WaitIdle());
                string log = AppLogText(h.LogDir);
                Check("063 log startup error reason", c.State.FlowNotice.Length > 0 &&
                    h.Engine.Calls.Count == 2 &&
                    log.Contains("Движок: автоподбор; старт=False; код=нет; процессов winws=0; лог=C:\\fake\\engine.log; ошибка=startup boom") &&
                    log.Contains("startup boom"), log);
            }
            // Автозапуск при старте: закреплённый ALT — старт=False с причиной.
            {
                Harness h = new Harness(tmp, "063-log-startup-pinned-error");
                h.SaveSettings("general.bat");
                AppController c = h.MakeController();
                Check("063 log startup pinned set", c.SetPinnedConfig("general.bat"));
                h.Probe.Handler = delegate { return ProbeFixtures.DiscordFailed(); };
                h.Engine.Handler = delegate { return FakeEngineHost.NotStarted("pinned startup boom"); };
                Check("063 log startup pinned runs", c.TryStartupAutoFlow() && h.WaitIdle());
                string log = AppLogText(h.LogDir);
                Check("063 log startup pinned reason", h.Engine.Calls.Count == 1 &&
                    log.Contains("Движок: запуск ALT; старт=False; код=нет; процессов winws=0; лог=C:\\fake\\engine.log; ошибка=pinned startup boom"),
                    log);
            }

            // ---------- Цепочка при уже работающем сохранённом ALT (воспроизведение 16:04:55).

            // 6. active.json совпадает: нет движка, нет ложного «старт=False», active.json не перезаписан.
            {
                Harness h = new Harness(tmp, "063-chain-live");
                h.SaveSettings("general (ALT 2).bat");
                BypassProcessInfo proc = FakeProcessApi.Proc("winws2", 6311);
                h.Processes.Processes.Add(proc);
                DateTime started = new DateTime(2026, 12, 21, 13, 4, 14, DateTimeKind.Utc);
                h.Active.Save(MakeActive063("general (ALT 2).bat", "manual", started, proc));
                WriteLastChoiceFile(h, "general (ALT 2).bat");
                h.Flowseal = new FakeFlowsealUpdateService();
                h.SelfUpdate = new FakeSelfUpdateService();
                AppController c = h.MakeController();
                h.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
                h.Engine.Handler = delegate { return FakeEngineHost.Result(9); };
                Check("063 chain live op", h.RunOp(delegate { return c.TryRunChain(); }));
                ActiveRun saved = h.Active.Load();
                string log = AppLogText(h.LogDir);
                string expectedSummary = string.Format(Strings.ChainSummaryFormat, Strings.ChainFlowsealNoChange,
                    Strings.ChainTrayNoChange,
                    string.Format(Strings.ChainSavedAlreadyRunningFormat, "general (ALT 2).bat"),
                    Strings.ChainDiscordOk, Strings.ChainYoutubeOk);
                Check("063 chain live outcome", h.LastOutcome != null && h.LastOutcome.Kind == OperationKind.Chain &&
                    h.LastOutcome.IsSuccess && !h.LastOutcome.IsError && h.LastOutcome.Message == expectedSummary &&
                    c.State.FlowNotice == "" && c.State.ClaimedConfig == "general (ALT 2).bat" &&
                    c.State.ClaimedSource == "manual" && c.State.IconKind == TrayIconKind.Running &&
                    c.State.Verdict.Color == StatusColor.Green && c.State.StatusTitle == Strings.VerdictGreenTitle &&
                    !c.State.Verdict.Remarks.Contains(Strings.RemarkNoLaunchData) &&
                    !c.State.Tooltip.Contains("нет данных о запуске"),
                    h.LastOutcome == null ? "null" : h.LastOutcome.Title + "|" + h.LastOutcome.Message +
                    "|note=" + c.State.FlowNotice + "|claim=" + c.State.ClaimedConfig + "/" + c.State.ClaimedSource +
                    "|icon=" + c.State.IconKind + "|color=" + c.State.Verdict.Color + "|title=" + c.State.StatusTitle);
                Check("063 chain live no engine no false start", h.Engine.Calls.Count == 0 && h.Probe.Calls == 2 &&
                    !log.Contains("Движок: запуск ALT") && !log.Contains("старт=False"),
                    "eng=" + h.Engine.Calls.Count + " probe=" + h.Probe.Calls + " log=" + log);
                Check("063 chain live active kept", saved != null && saved.Config == "general (ALT 2).bat" &&
                    saved.StartedAtUtc.ToUniversalTime().Ticks == started.Ticks &&
                    saved.Processes.Count == 1 && saved.Processes[0].Pid == 6311,
                    saved == null ? "no active" : saved.StartedAtUtc.ToString("o"));
                Check("063 chain live decision log", log.Contains(
                        "живой процесс winws2 (PID 6311) совпал с ALT general (ALT 2).bat") &&
                    log.Contains(string.Format(Strings.ChainSavedAlreadyRunningFormat, "general (ALT 2).bat")) &&
                    log.Contains(string.Format(Strings.ActiveAlreadyMatchesLogFormat, "general (ALT 2).bat")),
                    log);
            }

            // 7. active.json устарел: цепочка распознаёт живой ALT по last-config и восстанавливает active без движка.
            {
                Harness h = new Harness(tmp, "063-chain-restore");
                h.SaveSettings("general (ALT 2).bat");
                BypassProcessInfo proc = FakeProcessApi.Proc("winws2", 6312);
                h.Processes.Processes.Add(proc);
                BypassProcessInfo old = FakeProcessApi.Proc("winws2", 6001);
                h.Active.Save(MakeActive063("general.bat", "manual",
                    new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc), old));
                WriteLastChoiceFile(h, "general (ALT 2).bat");
                h.Flowseal = new FakeFlowsealUpdateService();
                h.SelfUpdate = new FakeSelfUpdateService();
                AppController c = h.MakeController();
                h.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
                h.Engine.Handler = delegate { return FakeEngineHost.Result(9); };
                Check("063 chain restore op", h.RunOp(delegate { return c.TryRunChain(); }));
                ActiveRun saved = h.Active.Load();
                string log = AppLogText(h.LogDir);
                Check("063 chain restore outcome", h.LastOutcome != null && h.LastOutcome.IsSuccess &&
                    !h.LastOutcome.IsError && c.State.FlowNotice == "" && h.Engine.Calls.Count == 0 &&
                    h.Probe.Calls == 2 && saved != null && saved.Config == "general (ALT 2).bat" &&
                    saved.Source == "manual" && saved.Processes.Count == 1 && saved.Processes[0].Pid == 6312,
                    h.LastOutcome == null ? "null" : h.LastOutcome.Message + "|eng=" + h.Engine.Calls.Count +
                    "|saved=" + (saved == null ? "null" : saved.Config + "/" + saved.Processes[0].Pid));
                Check("063 chain restore log", log.Contains("active.json сброшен: не совпадает с живым процессом") &&
                    log.Contains("источник: last-config; active.json отсутствует; конфиг определён по last-config.txt") &&
                    log.Contains(string.Format(Strings.ActiveRestoredFromLiveLogFormat, "general (ALT 2).bat")) &&
                    !log.Contains("Движок: запуск ALT") && !log.Contains("старт=False"),
                    log);
            }

            // 8. Гонка: запуск пришёл во время завершения цепочки при уже работающем процессе ->
            // движок не запускается и ошибка не показывается.
            {
                Harness h = new Harness(tmp, "063-chain-race");
                h.SaveSettings("general (ALT 2).bat");
                BypassProcessInfo proc = FakeProcessApi.Proc("winws2", 6313);
                h.Processes.Processes.Add(proc);
                DateTime started = new DateTime(2026, 12, 21, 13, 4, 14, DateTimeKind.Utc);
                h.Active.Save(MakeActive063("general (ALT 2).bat", "manual", started, proc));
                WriteLastChoiceFile(h, "general (ALT 2).bat");
                h.Flowseal = new FakeFlowsealUpdateService();
                h.SelfUpdate = new FakeSelfUpdateService();
                AppController c = h.MakeController();
                bool raceLaunch = true;
                bool raceAuto = true;
                bool raceStartup = true;
                h.Probe.Handler = delegate
                {
                    if (h.Probe.Calls == 2)
                    {
                        // Завершение шага 3/4 цепочки: пользовательские «Запустить»/«Автоподбор»/старт-таймер.
                        raceLaunch = c.TryStartLaunchAlt();
                        raceAuto = c.TryAutoSelect();
                        raceStartup = c.TryStartupAutoFlow();
                    }
                    return ProbeFixtures.Ok();
                };
                h.Engine.Handler = delegate { return FakeEngineHost.Result(9); };
                Check("063 chain race op", h.RunOp(delegate { return c.TryRunChain(); }));
                ActiveRun saved = h.Active.Load();
                string log = AppLogText(h.LogDir);
                Check("063 chain race no engine no error", !raceLaunch && !raceAuto && !raceStartup &&
                    h.Engine.Calls.Count == 0 && h.Probe.Calls == 2 &&
                    h.LastOutcome != null && h.LastOutcome.IsSuccess && !h.LastOutcome.IsError &&
                    c.State.FlowNotice == "" && c.State.ClaimedConfig == "general (ALT 2).bat" &&
                    saved != null && saved.StartedAtUtc.ToUniversalTime().Ticks == started.Ticks &&
                    !log.Contains("Движок: запуск ALT") && !log.Contains("старт=False"),
                    "launch=" + raceLaunch + " auto=" + raceAuto + " startup=" + raceStartup +
                    " eng=" + h.Engine.Calls.Count + " probe=" + h.Probe.Calls + " note=" + c.State.FlowNotice +
                    " log=" + log);
            }
        }
    }
}
