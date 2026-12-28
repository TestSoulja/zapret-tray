using System;
using System.Collections.Generic;
using System.IO;
using ZapretTray.Core;
using ZapretTray.UI;

namespace ZapretTray.Tests
{
    internal static partial class TestMain
    {
        // ================================================================ 0.6.4: подхват живого ALT → «Всё работает»

        private static void SaveSettings064(Harness h, string selected, string pinned, bool autoConnect)
        {
            AppSettings s = new AppSettings();
            s.ZapretDir = h.ZapretDir;
            s.SelectedConfig = selected ?? "";
            s.PinnedConfig = pinned ?? "";
            s.AutoConnectOnStart = autoConnect;
            h.Settings.Save(s);
        }

        private static bool IsGreenRunning064(AppState state)
        {
            return state != null && state.Verdict != null
                && state.Verdict.Color == StatusColor.Green
                && state.IconKind == TrayIconKind.Running
                && state.StatusTitle == Strings.VerdictGreenTitle
                && state.StatusTitle == "Всё работает"
                && !state.Verdict.Remarks.Contains(Strings.RemarkNoLaunchData)
                && !state.Tooltip.Contains("нет данных о запуске");
        }

        private static void TestBugfix064(string tmp)
        {
            // ---------- StatusEvaluator напрямую: AdoptedLive без LastLaunch.

            {
                AppState s = VerdictBase();
                s.LastLaunch = null;
                s.AdoptedLive = true;
                s.Probe = ProbeFixtures.Ok();
                StatusVerdict v = VerdictOf(s);
                Check("064 verdict adopted ok green", v.Color == StatusColor.Green &&
                    s.IconKind == TrayIconKind.Running && v.Title == "Всё работает" &&
                    !v.Remarks.Contains(Strings.RemarkNoLaunchData) &&
                    !v.Description.Contains("не подтверждён"),
                    v.Color + "/" + s.IconKind + "/" + v.Title + "/" + v.Description);
                s.Probe = null;
                v = VerdictOf(s);
                Check("064 verdict adopted no probe yellow not checked", v.Color == StatusColor.Yellow &&
                    s.IconKind == TrayIconKind.NotChecked && v.Title == Strings.VerdictYellowTitle &&
                    v.Description.Contains(Strings.RemarkNotChecked) &&
                    !v.Remarks.Contains(Strings.RemarkNoLaunchData) &&
                    !v.Description.Contains("не подтверждён"),
                    v.Color + "/" + s.IconKind + "/" + v.Title + "/" + v.Description);
                s.Probe = ProbeFixtures.YoutubeLimited();
                v = VerdictOf(s);
                Check("064 verdict adopted youtube limited yellow", v.Color == StatusColor.Yellow &&
                    s.IconKind == TrayIconKind.YoutubeWarning &&
                    !v.Remarks.Contains(Strings.RemarkNoLaunchData),
                    v.Color + "/" + s.IconKind + "/" + v.Description);
                s.Probe = ProbeFixtures.YoutubeFailed();
                v = VerdictOf(s);
                Check("064 verdict adopted youtube failed yellow", v.Color == StatusColor.Yellow &&
                    s.IconKind == TrayIconKind.YoutubeWarning &&
                    !v.Remarks.Contains(Strings.RemarkNoLaunchData),
                    v.Color + "/" + s.IconKind + "/" + v.Description);
                s.Probe = ProbeFixtures.DiscordFailed();
                v = VerdictOf(s);
                Check("064 verdict adopted discord failed red", v.Color == StatusColor.Red &&
                    s.IconKind == TrayIconKind.DiscordFailed && v.Title == Strings.VerdictRedTitle &&
                    !v.Remarks.Contains(Strings.RemarkNoLaunchData),
                    v.Color + "/" + s.IconKind + "/" + v.Description);
                s.Probe = ProbeFixtures.Ok();
                s.AdoptedLive = false;
                s.ConfigKnown = false;
                s.ClaimedConfig = "";
                v = VerdictOf(s);
                Check("064 verdict external unknown stays unknown config", v.Color == StatusColor.Yellow &&
                    s.IconKind == TrayIconKind.UnknownConfig && v.Description.Contains("конфиг неизвестен"),
                    v.Color + "/" + s.IconKind + "/" + v.Description);
            }

            // ---------- Точный сценарий инцидента 16:25: старт с живым ALT по active.json + OK-проба →
            // «Всё работает», иконка Running, без кнопки и без перезапуска движка.

            {
                Harness h = new Harness(tmp, "064-startup-live-green");
                SaveSettings064(h, "general (ALT 2).bat", "", true);
                DateTime procStartClock = new DateTime(2026, 12, 21, 13, 25, 3, DateTimeKind.Utc);
                h.Clock = delegate { return procStartClock; };
                h.Engine.LatestLog = "C:\\fake\\engine-20261221-160410.log";
                BypassProcessInfo proc = FakeProcessApi.Proc("winws2", 24564);
                h.Processes.Processes.Add(proc);
                DateTime started = new DateTime(2026, 12, 21, 13, 4, 14, DateTimeKind.Utc);
                h.Active.Save(MakeActive063("general (ALT 2).bat", "manual", started, proc));
                WriteLastChoiceFile(h, "general (ALT 2).bat");
                AppController c = h.MakeController();
                h.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
                h.Engine.Handler = delegate { return FakeEngineHost.Result(9); };
                Check("064 startup live runs", c.TryStartupAutoFlow() && h.WaitIdle());
                ActiveRun saved = h.Active.Load();
                string log = AppLogText(h.LogDir);
                LastEngineInfo launch = c.State.LastLaunch;
                Check("064 startup live green running", IsGreenRunning064(c.State) &&
                    c.State.ClaimedConfig == "general (ALT 2).bat" && c.State.ClaimedSource == "manual" &&
                    c.State.FlowNotice == "" && h.Engine.Calls.Count == 0 && h.Probe.Calls == 1,
                    "color=" + c.State.Verdict.Color + " icon=" + c.State.IconKind + " title=" + c.State.StatusTitle +
                    " desc=" + c.State.StatusDescription + " tip=" + c.State.Tooltip +
                    " eng=" + h.Engine.Calls.Count + " probe=" + h.Probe.Calls);
                Check("064 startup live last launch filled", launch != null &&
                    launch.Kind == OperationKind.LaunchAlt && launch.Started && launch.ExitCode == 0 &&
                    launch.AtLocal == procStartClock.ToLocalTime() &&
                    launch.LogPath == "C:\\fake\\engine-20261221-160410.log" &&
                    launch.LaunchError == "" &&
                    launch.DisplayName == string.Format(Strings.OperationLaunchDisplayFormat, "general (ALT 2).bat"),
                    launch == null ? "null" : launch.Kind + "|" + launch.Started + "|" + launch.ExitCode + "|" +
                    launch.AtLocal.ToString("o") + "|" + launch.LogPath + "|" + launch.DisplayName);
                Check("064 startup live active kept", saved != null && saved.Config == "general (ALT 2).bat" &&
                    saved.Source == "manual" && saved.StartedAtUtc.ToUniversalTime().Ticks == started.Ticks &&
                    saved.Processes.Count == 1 && saved.Processes[0].Pid == 24564,
                    saved == null ? "no active" : saved.StartedAtUtc.ToString("o") + "|" + saved.Processes[0].Pid);
                Check("064 startup live logs", log.Contains(
                        "найден живой bypass winws2 (PID 24564); конфиг: «general (ALT 2).bat» (источник: active.json; active.json совпадает с живым процессом)") &&
                    log.Contains("живой процесс winws2 (PID 24564) совпал с ALT general (ALT 2).bat") &&
                    log.Contains(string.Format(Strings.ActiveAlreadyMatchesLogFormat, "general (ALT 2).bat")) &&
                    !log.Contains("Движок:") && !log.Contains("старт=False"), log);
            }

            // ---------- Источник active.json = auto → LastLaunch.Kind = AutoSelect.

            {
                Harness h = new Harness(tmp, "064-startup-live-auto-source");
                SaveSettings064(h, "general (ALT 2).bat", "", true);
                BypassProcessInfo proc = FakeProcessApi.Proc("winws2", 6401);
                h.Processes.Processes.Add(proc);
                h.Active.Save(MakeActive063("general (ALT 2).bat", "auto",
                    new DateTime(2026, 12, 21, 13, 10, 0, DateTimeKind.Utc), proc));
                AppController c = h.MakeController();
                h.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
                h.Engine.Handler = delegate { return FakeEngineHost.Result(9); };
                Check("064 startup auto source runs", c.TryStartupAutoFlow() && h.WaitIdle());
                LastEngineInfo launch = c.State.LastLaunch;
                Check("064 startup auto source autoselect kind", IsGreenRunning064(c.State) &&
                    c.State.ClaimedSource == "auto" && h.Engine.Calls.Count == 0 &&
                    launch != null && launch.Kind == OperationKind.AutoSelect && launch.Started &&
                    launch.ExitCode == 0 && launch.DisplayName == Strings.OperationAutoSelectDisplay,
                    launch == null ? "null" : launch.Kind + "|" + launch.DisplayName + "|" +
                    c.State.Verdict.Color + "/" + c.State.IconKind);
            }

            // ---------- Автоподключение выключено: active.json совпадает, пробы нет → жёлтый «не проверено»,
            // после «Проверить» с OK → зелёный без «не подтверждён».

            {
                Harness h = new Harness(tmp, "064-autoconnect-off-probe");
                SaveSettings064(h, "general (ALT 2).bat", "", false);
                DateTime fixedUtc = new DateTime(2026, 12, 21, 13, 25, 3, DateTimeKind.Utc);
                h.Clock = delegate { return fixedUtc; };
                h.Engine.LatestLog = "C:\\fake\\engine-20261221-160410.log";
                BypassProcessInfo proc = FakeProcessApi.Proc("winws2", 6402);
                h.Processes.Processes.Add(proc);
                DateTime started = new DateTime(2026, 12, 21, 13, 4, 14, DateTimeKind.Utc);
                h.Active.Save(MakeActive063("general (ALT 2).bat", "manual", started, proc));
                AppController c = h.MakeController();
                Check("064 autoconnect off no startup flow", !c.TryStartupAutoFlow());
                string before = c.State.Verdict == null ? "" :
                    c.State.Verdict.Color + "|" + c.State.IconKind + "|" + c.State.StatusTitle + "|" +
                    c.State.StatusDescription + "|" + c.State.Tooltip + "|" + c.State.ConfigKnown + "|" +
                    c.State.AdoptedLive + "|" + (c.State.LastLaunch == null ? "null" : c.State.LastLaunch.Kind.ToString());
                Check("064 no probe yellow not checked", c.State.Verdict != null &&
                    c.State.Verdict.Color == StatusColor.Yellow && c.State.IconKind == TrayIconKind.NotChecked &&
                    c.State.StatusTitle == Strings.VerdictYellowTitle &&
                    c.State.StatusDescription.Contains(Strings.RemarkNotChecked) &&
                    !c.State.Verdict.Remarks.Contains(Strings.RemarkNoLaunchData) &&
                    !c.State.StatusDescription.Contains("не подтверждён") &&
                    c.State.ConfigKnown && c.State.AdoptedLive && c.State.LastLaunch == null,
                    before);
                h.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
                h.Engine.Handler = delegate { return FakeEngineHost.Result(9); };
                Check("064 probe ok runs", h.RunProbe());
                LastEngineInfo launch = c.State.LastLaunch;
                Check("064 probe ok green", IsGreenRunning064(c.State) && h.Probe.Calls == 1 &&
                    h.Engine.Calls.Count == 0 && launch != null && launch.Kind == OperationKind.LaunchAlt &&
                    launch.Started && launch.ExitCode == 0 && launch.AtLocal == fixedUtc.ToLocalTime() &&
                    launch.LogPath == "C:\\fake\\engine-20261221-160410.log",
                    "color=" + c.State.Verdict.Color + " icon=" + c.State.IconKind + " title=" + c.State.StatusTitle +
                    " desc=" + c.State.StatusDescription + " launch=" +
                    (launch == null ? "null" : launch.Kind + "|" + launch.Started + "|" + launch.ExitCode + "|" + launch.LogPath));
            }

            // ---------- «Проверить» с не OK-пробой у подхваченного живого ALT → жёлтый/красный по правилам,
            // LastLaunch не заполняется, «не подтверждён» не пишется.

            {
                Harness h = new Harness(tmp, "064-probe-failed");
                SaveSettings064(h, "general (ALT 2).bat", "", false);
                BypassProcessInfo proc = FakeProcessApi.Proc("winws2", 6403);
                h.Processes.Processes.Add(proc);
                h.Active.Save(MakeActive063("general (ALT 2).bat", "manual",
                    new DateTime(2026, 12, 21, 13, 4, 14, DateTimeKind.Utc), proc));
                AppController c = h.MakeController();
                h.Probe.Handler = delegate { return ProbeFixtures.DiscordFailed(); };
                Check("064 probe discord failed runs", h.RunProbe());
                StatusVerdict v1 = c.State.Verdict;
                Check("064 probe discord failed red", v1.Color == StatusColor.Red &&
                    c.State.IconKind == TrayIconKind.DiscordFailed &&
                    v1.Title == Strings.VerdictRedTitle && !v1.Remarks.Contains(Strings.RemarkNoLaunchData) &&
                    !v1.Description.Contains("не подтверждён") && c.State.LastLaunch == null,
                    v1.Color + "/" + c.State.IconKind + "/" + v1.Description + "/" +
                    (c.State.LastLaunch == null ? "null" : c.State.LastLaunch.Kind.ToString()));
                h.Probe.Handler = delegate { return ProbeFixtures.YoutubeFailed(); };
                Check("064 probe youtube failed runs", h.RunProbe());
                StatusVerdict v2 = c.State.Verdict;
                Check("064 probe youtube failed yellow", v2.Color == StatusColor.Yellow &&
                    c.State.IconKind == TrayIconKind.YoutubeWarning &&
                    v2.Title == Strings.VerdictYellowTitle && !v2.Remarks.Contains(Strings.RemarkNoLaunchData) &&
                    !v2.Description.Contains("не подтверждён") && c.State.LastLaunch == null && h.Probe.Calls == 2,
                    v2.Color + "/" + c.State.IconKind + "/" + v2.Description);
            }

            // ---------- Закреплённый ALT подхвачен, Discord OK, YouTube limited → по текущим правилам жёлтый,
            // но запуск сессии подтверждён (LastLaunch заполнен) и «не подтверждён» нет.

            {
                Harness h = new Harness(tmp, "064-pinned-live-limited");
                SaveSettings064(h, "general.bat", "general (ALT 2).bat", true);
                BypassProcessInfo proc = FakeProcessApi.Proc("winws2", 6404);
                h.Processes.Processes.Add(proc);
                h.Active.Save(MakeActive063("general (ALT 2).bat", "manual",
                    new DateTime(2026, 12, 21, 13, 4, 14, DateTimeKind.Utc), proc));
                AppController c = h.MakeController();
                h.Probe.Handler = delegate { return ProbeFixtures.YoutubeLimited(); };
                h.Engine.Handler = delegate { return FakeEngineHost.Result(9); };
                Check("064 pinned live limited runs", c.TryStartupAutoFlow() && h.WaitIdle());
                LastEngineInfo launch = c.State.LastLaunch;
                Check("064 pinned live limited yellow current rules", c.State.Verdict.Color == StatusColor.Yellow &&
                    c.State.IconKind == TrayIconKind.YoutubeWarning &&
                    c.State.StatusTitle == Strings.VerdictYellowTitle &&
                    !c.State.Verdict.Remarks.Contains(Strings.RemarkNoLaunchData) &&
                    h.Engine.Calls.Count == 0 && h.Probe.Calls == 1 && launch != null &&
                    launch.Kind == OperationKind.LaunchAlt && launch.Started && launch.ExitCode == 0,
                    "color=" + c.State.Verdict.Color + " icon=" + c.State.IconKind + " desc=" + c.State.StatusDescription +
                    " eng=" + h.Engine.Calls.Count + " launch=" + (launch == null ? "null" : launch.Kind + "|" + launch.Started));
            }

            // ---------- Шаг 3 цепочки: подхват живого ALT по active.json + OK-проба → зелёный, LastLaunch заполнен.

            {
                Harness h = new Harness(tmp, "064-chain-live-green");
                SaveSettings064(h, "general (ALT 2).bat", "", true);
                DateTime fixedUtc = new DateTime(2026, 12, 21, 13, 25, 3, DateTimeKind.Utc);
                h.Clock = delegate { return fixedUtc; };
                h.Engine.LatestLog = "C:\\fake\\engine-20261221-160410.log";
                BypassProcessInfo proc = FakeProcessApi.Proc("winws2", 6405);
                h.Processes.Processes.Add(proc);
                DateTime started = new DateTime(2026, 12, 21, 13, 4, 14, DateTimeKind.Utc);
                h.Active.Save(MakeActive063("general (ALT 2).bat", "manual", started, proc));
                WriteLastChoiceFile(h, "general (ALT 2).bat");
                h.Flowseal = new FakeFlowsealUpdateService();
                h.SelfUpdate = new FakeSelfUpdateService();
                AppController c = h.MakeController();
                h.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
                h.Engine.Handler = delegate { return FakeEngineHost.Result(9); };
                Check("064 chain live op", h.RunOp(delegate { return c.TryRunChain(); }));
                ActiveRun saved = h.Active.Load();
                string log = AppLogText(h.LogDir);
                LastEngineInfo launch = c.State.LastLaunch;
                Check("064 chain live green running", h.LastOutcome != null && h.LastOutcome.IsSuccess &&
                    !h.LastOutcome.IsError && h.Engine.Calls.Count == 0 && h.Probe.Calls == 2 &&
                    IsGreenRunning064(c.State) && c.State.ClaimedConfig == "general (ALT 2).bat" &&
                    c.State.ClaimedSource == "manual" && c.State.FlowNotice == "",
                    "color=" + c.State.Verdict.Color + " icon=" + c.State.IconKind + " title=" + c.State.StatusTitle +
                    " desc=" + c.State.StatusDescription + " eng=" + h.Engine.Calls.Count + " probe=" + h.Probe.Calls);
                Check("064 chain live last launch filled", launch != null &&
                    launch.Kind == OperationKind.LaunchAlt && launch.Started && launch.ExitCode == 0 &&
                    launch.AtLocal == fixedUtc.ToLocalTime() &&
                    launch.LogPath == "C:\\fake\\engine-20261221-160410.log",
                    launch == null ? "null" : launch.Kind + "|" + launch.Started + "|" + launch.ExitCode + "|" + launch.LogPath);
                Check("064 chain live active kept", saved != null && saved.Config == "general (ALT 2).bat" &&
                    saved.StartedAtUtc.ToUniversalTime().Ticks == started.Ticks &&
                    saved.Processes.Count == 1 && saved.Processes[0].Pid == 6405 &&
                    !log.Contains("Движок:") && !log.Contains("старт=False"),
                    saved == null ? "no active" : saved.StartedAtUtc.ToString("o") + "|" + saved.Processes[0].Pid);
            }

            // ---------- Внешний чужой winws2 без active.json (ConfigKnown=false) → как раньше UnknownConfig.

            {
                Harness h = new Harness(tmp, "064-external-unknown");
                SaveSettings064(h, "general (ALT 2).bat", "", false);
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 6406));
                AppController c = h.MakeController();
                h.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
                h.Engine.Handler = delegate { return FakeEngineHost.Result(9); };
                Check("064 external unknown probe runs", h.RunProbe());
                StatusVerdict v = c.State.Verdict;
                Check("064 external unknown stays unknown config", v != null &&
                    v.Color == StatusColor.Yellow && c.State.IconKind == TrayIconKind.UnknownConfig &&
                    v.Title == Strings.VerdictYellowTitle && !c.State.ConfigKnown && !c.State.AdoptedLive &&
                    c.State.ClaimedConfig == "" && c.State.LastLaunch == null && h.Engine.Calls.Count == 0,
                    "color=" + v.Color + " icon=" + c.State.IconKind + " known=" + c.State.ConfigKnown +
                    " adopted=" + c.State.AdoptedLive + " claim=" + c.State.ClaimedConfig +
                    " launch=" + (c.State.LastLaunch == null ? "null" : c.State.LastLaunch.Kind.ToString()) +
                    " desc=" + v.Description);
            }
        }
    }
}
