using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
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
        private static LastEngineInfo LaunchInfo(int? code, bool started = true, OperationKind kind = OperationKind.LaunchAlt)
        {
            LastEngineInfo l = new LastEngineInfo();
            l.Kind = kind;
            l.DisplayName = kind == OperationKind.LaunchAlt ? "Запуск ALT «general.bat»" : "Удаление пинов из hosts";
            l.Started = started;
            l.ExitCode = code;
            l.AtLocal = new DateTime(2026, 12, 21, 12, 0, 0);
            l.LogPath = "C:\\log\\e.log";
            l.LaunchError = started ? "" : "err";
            return l;
        }

        private static AppState KnownState(string config = "general (ALT 2).bat")
        {
            AppState s = new AppState();
            s.Configured = true;
            s.ZapretDir = "C:\\zapret";
            s.Configs.Add(config);
            s.SelectedConfig = config;
            s.Processes.Add(FakeProcessApi.Proc("winws2", 100));
            s.BypassKind = BypassKind.RunningManual;
            s.ConfigKnown = true;
            s.ClaimedConfig = config;
            s.ClaimedSource = "manual";
            s.Network = new NetworkStatus { Kind = NetworkStatusKind.Normal };
            s.Hosts = new HostsBlockStatus { HasBlock = false };
            LastEngineInfo l = LaunchInfo(0);
            s.LastEngine = l;
            s.LastLaunch = l;
            s.CanStart = true;
            s.CanStop = true;
            return s;
        }

        // ---------------------------------------------------------------- status evaluator
        private static void TestStatus(string tmp)
        {
            AppState s = new AppState();
            TrayStatusEvaluator.Evaluate(s);
            Check("status not configured", s.IconKind == TrayIconKind.NotConfigured && s.Tooltip == "Zapret: не настроено" && s.Tooltip.Length <= 63);

            s = KnownState();
            TrayStatusEvaluator.Evaluate(s);
            Check("status green", s.IconKind == TrayIconKind.Running && s.Tooltip == "Zapret: работает · ALT 2 · запущен", s.Tooltip);
            Check("status green title", s.StatusTitle == "Работает: ALT 2", s.StatusTitle);
            Check("status green mentions engine code 0", s.StatusDescription.Contains("кодом 0"));
            Check("status tooltip no Discord OK", !s.Tooltip.Contains("Discord OK") && !s.Tooltip.Contains("YouTube OK"));
            Check("status green length", s.Tooltip.Length <= 63);

            // Busy has the highest priority.
            s.IsBusy = true;
            s.BusyElapsed = TimeSpan.FromSeconds(65);
            s.BusyTitle = "Запуск: general.bat";
            TrayStatusEvaluator.Evaluate(s);
            Check("status busy blue", s.IconKind == TrayIconKind.Busy && s.Tooltip == "Zapret: выполняется… 01:05", s.Tooltip);
            Check("status busy title", s.StatusTitle == Strings.StatusBusyTitle);
            s.IsBusy = false;

            // Not configured wins over everything except busy.
            s = KnownState();
            s.Configured = false;
            TrayStatusEvaluator.Evaluate(s);
            Check("status not configured priority", s.IconKind == TrayIconKind.NotConfigured);

            // Off.
            s = KnownState();
            s.Processes.Clear();
            s.BypassKind = BypassKind.NotRunning;
            s.ConfigKnown = false;
            s.ClaimedConfig = "";
            TrayStatusEvaluator.Evaluate(s);
            Check("status off red", s.IconKind == TrayIconKind.Off && s.Tooltip == "Zapret: выключен");

            // Conflict.
            s = KnownState();
            s.Processes.Add(FakeProcessApi.Proc("winws", 101));
            s.BypassKind = BypassKind.Conflict;
            s.ConfigKnown = false;
            s.ClaimedConfig = "";
            TrayStatusEvaluator.Evaluate(s);
            Check("status conflict red", s.IconKind == TrayIconKind.Conflict && s.Tooltip == "Zapret: конфликт процессов winws");

            // VPN default route.
            s = KnownState();
            s.Network = new NetworkStatus { Kind = NetworkStatusKind.VpnDefault, AdapterNames = "WireGuard Tunnel" };
            TrayStatusEvaluator.Evaluate(s);
            Check("status vpn default yellow", s.IconKind == TrayIconKind.VpnDefault && s.Tooltip == "Zapret: работает через VPN", s.Tooltip);

            // VPN adapter active but idle does not change the state.
            s = KnownState();
            s.Network = new NetworkStatus { Kind = NetworkStatusKind.VpnIdle, AdapterNames = "WireGuard" };
            TrayStatusEvaluator.Evaluate(s);
            Check("status vpn idle stays green", s.IconKind == TrayIconKind.Running, s.IconKind.ToString());

            // Service managed.
            s = KnownState();
            s.BypassKind = BypassKind.ServiceManaged;
            s.RunningServiceName = "zapret";
            s.ConfigKnown = false;
            s.ClaimedConfig = "";
            TrayStatusEvaluator.Evaluate(s);
            Check("status service managed yellow", s.IconKind == TrayIconKind.ServiceManaged && s.Tooltip == "Zapret: управляется службой zapret", s.Tooltip);

            // Unknown config (external launch).
            s = KnownState();
            s.ConfigKnown = false;
            s.ClaimedConfig = "";
            TrayStatusEvaluator.Evaluate(s);
            Check("status unknown config yellow", s.IconKind == TrayIconKind.UnknownConfig && s.Tooltip == "Zapret: работает, конфиг неизвестен");

            // Known config, but no ALT launch in this session (e.g. after tray restart or only pin removal).
            s = KnownState();
            s.LastLaunch = null;
            s.LastEngine = LaunchInfo(0, true, OperationKind.RemovePins);
            TrayStatusEvaluator.Evaluate(s);
            Check("status known without launch is yellow", s.IconKind == TrayIconKind.KnownWarning && s.Tooltip.Contains("нет данных о запуске"), s.Tooltip);

            s = KnownState();
            s.LastLaunch = LaunchInfo(null, false, OperationKind.LaunchAlt);
            TrayStatusEvaluator.Evaluate(s);
            Check("status launch not started is yellow", s.IconKind == TrayIconKind.KnownWarning && s.Tooltip.Contains("запуск движка не удался"), s.Tooltip);

            s = KnownState();
            s.LastLaunch = LaunchInfo(2, true, OperationKind.LaunchAlt);
            TrayStatusEvaluator.Evaluate(s);
            Check("status code 2 warning", s.IconKind == TrayIconKind.KnownWarning && s.Tooltip.Contains("медиа не подтверждено") && s.StatusTitle.Contains("медиа не подтверждено"), s.Tooltip);
            Check("status code 2 not green", s.IconKind != TrayIconKind.Running);

            s = KnownState();
            s.LastLaunch = LaunchInfo(3, true, OperationKind.LaunchAlt);
            TrayStatusEvaluator.Evaluate(s);
            Check("status code 3 warning", s.IconKind == TrayIconKind.KnownWarning && s.Tooltip.Contains("код 3"), s.Tooltip);

            s = KnownState();
            s.LastLaunch = LaunchInfo(7, true, OperationKind.LaunchAlt);
            TrayStatusEvaluator.Evaluate(s);
            Check("status other code warning", s.IconKind == TrayIconKind.KnownWarning && s.Tooltip.Contains("код 7"), s.Tooltip);

            s = KnownState();
            s.InstalledZapretService = true;
            s.ZapretServiceState = "Stopped";
            TrayStatusEvaluator.Evaluate(s);
            Check("status installed service warning", s.IconKind == TrayIconKind.ServiceInstalledWarning && s.Tooltip.Contains("служба zapret установлена"), s.Tooltip);

            // Short config names.
            Eq("short name general", "general", TrayStatusEvaluator.ShortConfigName("general.bat"));
            Eq("short name ALT", "ALT 2", TrayStatusEvaluator.ShortConfigName("general (ALT 2).bat"));
            Eq("short name ALT 11", "ALT 11", TrayStatusEvaluator.ShortConfigName("general (ALT 11).bat"));
            Eq("short name other", "custom", TrayStatusEvaluator.ShortConfigName("custom.bat"));
            Eq("short name path", "ALT 5", TrayStatusEvaluator.ShortConfigName("C:\\x\\general (ALT 5).bat"));
            Eq("short name empty", "", TrayStatusEvaluator.ShortConfigName(""));

            // Tooltip helpers.
            Eq("clamp tooltip short", "abc", TrayStatusEvaluator.ClampTooltip("abc"));
            string longText = new string('x', 80);
            string clamped = TrayStatusEvaluator.ClampTooltip(longText);
            Check("clamp tooltip 63", clamped.Length == 63 && clamped.EndsWith("…"), clamped.Length.ToString());
            Eq("clamp tooltip null", Strings.AppTitle, TrayStatusEvaluator.ClampTooltip(null));
            Eq("elapsed zero", "00:00", TrayStatusEvaluator.FormatElapsed(TimeSpan.Zero));
            Eq("elapsed 65s", "01:05", TrayStatusEvaluator.FormatElapsed(TimeSpan.FromSeconds(65)));
            Eq("elapsed negative", "00:00", TrayStatusEvaluator.FormatElapsed(TimeSpan.FromSeconds(-5)));

            // Extreme names never exceed the 63-char Windows limit.
            AppState big = KnownState("general (" + new string('A', 150) + ").bat");
            TrayStatusEvaluator.Evaluate(big);
            Check("status tooltip long config clamped", big.Tooltip.Length <= 63, big.Tooltip.Length.ToString());
            big = KnownState();
            big.BypassKind = BypassKind.ServiceManaged;
            big.RunningServiceName = "very-long-service-name-" + new string('s', 100);
            TrayStatusEvaluator.Evaluate(big);
            Check("status tooltip long service clamped", big.Tooltip.Length <= 63, big.Tooltip.Length.ToString());
            big = KnownState();
            big.LastLaunch = LaunchInfo(123456);
            TrayStatusEvaluator.Evaluate(big);
            Check("status tooltip code clamped", big.Tooltip.Length <= 63);

            // No state advertises step-2 checks.
            foreach (int code in new int[] { 0, 1, 2, 3, 9 })
            {
                AppState st = KnownState();
                st.LastLaunch = LaunchInfo(code);
                TrayStatusEvaluator.Evaluate(st);
                Check("status no fake OK wording code " + code, !st.Tooltip.Contains("Discord OK") && !st.Tooltip.Contains("YouTube OK") &&
                    !st.StatusTitle.Contains("Discord OK") && !st.StatusTitle.Contains("YouTube OK"));
            }
            Check("status busy elapsed format", TrayStatusEvaluator.FormatElapsed(TimeSpan.FromSeconds(3725)) == "62:05");
        }

        // ---------------------------------------------------------------- outcome builder
        private static void TestOutcomes(string tmp)
        {
            EngineRunResult ok = FakeEngineHost.Result(0, "C:\\log\\e.log");
            OperationOutcome o = OutcomeBuilder.BuildLaunch(ok, "general.bat", true, true, 1, false, "");
            Check("outcome launch success", o.IsSuccess && o.Title == Strings.LaunchSuccessTitle && o.Message.Contains("general.bat") && o.LogPath == "C:\\log\\e.log");

            o = OutcomeBuilder.BuildLaunch(ok, "general.bat", true, false, 1, false, "");
            Check("outcome code0 not claimed is warning", o.IsWarning && !o.IsError && o.Title == Strings.LaunchNotConfirmedTitle);

            o = OutcomeBuilder.BuildLaunch(ok, "general.bat", false, false, 0, false, "");
            Check("outcome code0 no process is error", o.IsError && o.Title == Strings.LaunchNoProcessTitle && o.Message.Contains("не считается успехом"));

            o = OutcomeBuilder.BuildLaunch(ok, "general.bat", true, false, 1, true, "");
            Check("outcome code0 conflict is warning", o.IsWarning && o.Message.Contains("конфликт"), o.Message);

            o = OutcomeBuilder.BuildLaunch(ok, "general.bat", true, false, 1, false, "disk full");
            Check("outcome active save failure is warning", o.IsWarning && o.Message.Contains("active.json") && o.Message.Contains("disk full"), o.Message);

            o = OutcomeBuilder.BuildLaunch(FakeEngineHost.Result(2, "L"), "general.bat", true, true, 1, false, "");
            Check("outcome code2 claimed is warning", o.IsWarning && o.Title == Strings.LaunchCode2Title && o.Message.Contains("оговоркой") && o.Message.Contains("L"));

            o = OutcomeBuilder.BuildLaunch(FakeEngineHost.Result(2, "L"), "general.bat", true, false, 1, false, "");
            Check("outcome code2 live not claimed is warning", o.IsWarning && o.Message.Contains("конфиг не подтверждён"));

            o = OutcomeBuilder.BuildLaunch(FakeEngineHost.Result(2, "L"), "general.bat", false, false, 0, false, "");
            Check("outcome code2 no process is error", o.IsError && o.Title == Strings.LaunchCode2Title && o.Message.Contains("bypass не запущен"));

            o = OutcomeBuilder.BuildLaunch(FakeEngineHost.Result(3, "L"), "general.bat", false, false, 0, false, "");
            Check("outcome code3 vpn error", o.IsError && o.Title == Strings.LaunchCode3Title &&
                o.Message.Contains("VPN") && o.Message.Contains("split tunneling") && o.Message.Contains("Автоматически обходить") && o.Message.Contains("L"), o.Message);

            o = OutcomeBuilder.BuildLaunch(FakeEngineHost.Result(1, "L"), "general.bat", false, false, 0, false, "");
            Check("outcome code1 error", o.IsError && o.Title == Strings.LaunchCode1Title && o.Message.Contains("L"));

            o = OutcomeBuilder.BuildLaunch(FakeEngineHost.Result(7, "L"), "general.bat", true, false, 1, false, "");
            Check("outcome other code error", o.IsError && o.Title.Contains("7") && o.Message.Contains("winws") && o.Message.Contains("L"));

            o = OutcomeBuilder.BuildLaunch(FakeEngineHost.NotStarted("boom"), "general.bat", false, false, 0, false, "");
            Check("outcome not started error", o.IsError && o.Title == Strings.LaunchStartFailedTitle && o.Message.Contains("boom") && o.Message.Contains("PowerShell 5.1"));
            o = OutcomeBuilder.BuildLaunch(null, "general.bat", false, false, 0, false, "");
            Check("outcome null result error", o.IsError && o.Title == Strings.LaunchStartFailedTitle);

            o = OutcomeBuilder.BuildRemove(FakeEngineHost.Result(0, "L"), false);
            Check("outcome remove success", o.IsSuccess && o.Title == Strings.RemoveSuccessTitle);
            o = OutcomeBuilder.BuildRemove(FakeEngineHost.Result(0, "L"), true);
            Check("outcome remove still pinned is error", o.IsError && o.Title == Strings.RemoveStillPinnedTitle && o.Message.Contains("L"));
            o = OutcomeBuilder.BuildRemove(FakeEngineHost.Result(3, "L"), false);
            Check("outcome remove code3 error", o.IsError && o.Title == Strings.LaunchCode3Title);
            o = OutcomeBuilder.BuildRemove(FakeEngineHost.Result(2, "L"), false);
            Check("outcome remove code2 error", o.IsError && o.Title == Strings.LaunchCode2Title && !o.Message.Contains("bypass не запущен"), o.Message);
            o = OutcomeBuilder.BuildRemove(FakeEngineHost.NotStarted("x"), false);
            Check("outcome remove not started error", o.IsError && o.Title == Strings.LaunchStartFailedTitle);
            o = OutcomeBuilder.BuildRemove(FakeEngineHost.Result(1, "L"), false);
            Check("outcome remove code1 error", o.IsError && o.Title == Strings.LaunchCode1Title);

            StopResult sr = new StopResult { Kind = StopResultKind.Stopped };
            o = OutcomeBuilder.BuildStop(sr);
            Check("outcome stop success", o.IsSuccess && o.Title == Strings.StopSuccessTitle);
            o = OutcomeBuilder.BuildStop(new StopResult { Kind = StopResultKind.NotRunning });
            Check("outcome stop not running warning", o.IsWarning && o.Title == Strings.StopNotRunningTitle);
            o = OutcomeBuilder.BuildStop(new StopResult { Kind = StopResultKind.RefusedService, ServiceName = "zapret" });
            Check("outcome stop refused service error", o.IsError && o.Title == Strings.StopRefusedServiceTitle && o.Message.Contains("zapret"));
            o = OutcomeBuilder.BuildStop(new StopResult { Kind = StopResultKind.StillRunning });
            Check("outcome stop still running error", o.IsError && o.Title == Strings.StopStillRunningTitle);
            o = OutcomeBuilder.BuildStop(new StopResult { Kind = StopResultKind.Error, Error = "x" });
            Check("outcome stop error", o.IsError && o.Title == Strings.StopErrorTitle && o.Message.Contains("x"));
            o = OutcomeBuilder.BuildStop(null);
            Check("outcome stop null error", o.IsError && o.Title == Strings.StopErrorTitle);
        }

        // ---------------------------------------------------------------- controller with fakes
        private static void TestController(string tmp)
        {
            bool corrupt;
            // 1. First run, validation, setting the folder.
            {
                Harness h = new Harness(tmp, "firstrun");
                AppController c = h.MakeController();
                Check("ctrl first run not configured", !c.State.Configured && c.State.IconKind == TrayIconKind.NotConfigured && !c.State.CanStart && c.State.CanChooseFolder && !c.SettingsWereCorrupt);
                Eq("ctrl not configured tooltip", Strings.TooltipNotConfigured, c.State.Tooltip);
                string invalid = c.SetZapretDirectory(Path.Combine(h.Root, "no-such"));
                Check("ctrl invalid folder rejected", !string.IsNullOrEmpty(invalid) && !File.Exists(h.Settings.FilePath));
                string noWinws = Path.Combine(h.Root, "empty");
                Directory.CreateDirectory(noWinws);
                Check("ctrl folder without winws2 rejected", !string.IsNullOrEmpty(c.SetZapretDirectory(noWinws)));
                string err = c.SetZapretDirectory(h.ZapretDir);
                Check("ctrl set folder ok", err == null, err ?? "");
                Check("ctrl configured after set", c.State.Configured && c.State.SelectedConfig == "general.bat" && c.State.IconKind == TrayIconKind.Off &&
                    c.State.CanStart && !c.State.CanStop && c.State.CanOpenZapretFolder && c.State.CanSelectConfig);
                AppSettings loaded = h.Settings.Load(out corrupt);
                Check("ctrl settings saved", loaded != null && !corrupt && loaded.ZapretDir == h.ZapretDir && loaded.SelectedConfig == "general.bat");
                Check("ctrl configs listed", c.State.Configs.Count == 3 && c.State.Configs.Contains("general (ALT 2).bat"));
                Check("ctrl no pins disables remove", !c.State.CanRemovePins && c.State.CanRestartDiscord && c.State.CanExit);
            }

            // 2. Default selection: last-config -> general.bat -> first natural.
            {
                Harness h = new Harness(tmp, "lastcfg");
                string lastDir = Path.Combine(h.LocalAppData, "discord-media-hosts-fix");
                Directory.CreateDirectory(lastDir);
                File.WriteAllText(Path.Combine(lastDir, "last-config.txt"), "general (ALT 10).bat", Encoding.Default);
                AppController c = h.MakeController();
                c.SetZapretDirectory(h.ZapretDir);
                Check("ctrl default from last-config", c.State.SelectedConfig == "general (ALT 10).bat", c.State.SelectedConfig);

                // Re-applying the same folder keeps a still-valid saved selection.
                Check("ctrl same folder keeps saved selection", c.SetZapretDirectory(h.ZapretDir) == null && c.State.SelectedConfig == "general (ALT 10).bat", c.State.SelectedConfig);
            }
            {
                Harness h = new Harness(tmp, "lastcfg-bad");
                string lastDir = Path.Combine(h.LocalAppData, "discord-media-hosts-fix");
                Directory.CreateDirectory(lastDir);
                File.WriteAllText(Path.Combine(lastDir, "last-config.txt"), "missing.bat", Encoding.Default);
                AppController c = h.MakeController();
                Check("ctrl default falls back to general.bat", c.SetZapretDirectory(h.ZapretDir) == null && c.State.SelectedConfig == "general.bat", c.State.SelectedConfig);
            }
            {
                Harness h = new Harness(tmp, "nogen");
                string folder = Path.Combine(h.Root, "flow-nogen");
                Directory.CreateDirectory(Path.Combine(folder, "bin"));
                File.WriteAllText(Path.Combine(folder, "bin", "winws2.exe"), "stub");
                File.WriteAllText(Path.Combine(folder, "general (ALT 10).bat"), "@echo off");
                File.WriteAllText(Path.Combine(folder, "general (ALT 2).bat"), "@echo off");
                AppController c = h.MakeController();
                Check("ctrl set folder without general.bat", c.SetZapretDirectory(folder) == null);
                Check("ctrl default first natural", c.State.SelectedConfig == "general (ALT 2).bat", c.State.SelectedConfig + " | " + string.Join(",", c.State.Configs.ToArray()));
            }

            // 3. Saved selection wins; changing the selection persists.
            {
                Harness h = new Harness(tmp, "saved");
                h.SaveSettings("general (ALT 2).bat");
                string lastDir = Path.Combine(h.LocalAppData, "discord-media-hosts-fix");
                Directory.CreateDirectory(lastDir);
                File.WriteAllText(Path.Combine(lastDir, "last-config.txt"), "general (ALT 10).bat", Encoding.Default);
                AppController c = h.MakeController();
                Check("ctrl saved selection wins", c.State.SelectedConfig == "general (ALT 2).bat", c.State.SelectedConfig);
                Check("ctrl select config true", c.SelectConfig("general (ALT 10).bat") && c.State.SelectedConfig == "general (ALT 10).bat");
                AppSettings loaded = h.Settings.Load(out corrupt);
                Check("ctrl select persisted", loaded != null && loaded.SelectedConfig == "general (ALT 10).bat");
                Check("ctrl select missing false", !c.SelectConfig("missing.bat") && c.State.SelectedConfig == "general (ALT 10).bat");
                Check("ctrl select same config true", c.SelectConfig("general (ALT 10).bat"));
            }

            // 4. Launch success: new PID, active.json, green status.
            {
                Harness h = new Harness(tmp, "launch-ok");
                h.SaveSettings("general.bat");
                h.Engine.Handler = delegate (IList<string> a, Action<string> line)
                {
                    h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                    return FakeEngineHost.Result(0, "C:\\logs\\e.log");
                };
                AppController c = h.MakeController();
                Check("ctrl launch op started", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
                OperationOutcome o = h.LastOutcome;
                Check("ctrl launch success outcome", o != null && o.IsSuccess && o.Title == Strings.LaunchSuccessTitle, o == null ? "null" : o.Title + " " + o.Message);
                EqInt("ctrl launch engine calls", 1, h.Engine.Calls.Count);
                Eq("ctrl launch engine args", string.Join("|", EngineCommands.LaunchAlt(h.ZapretDir, "general.bat").ToArray()), string.Join("|", h.Engine.Calls[0].ToArray()));
                AppState s = c.State;
                Check("ctrl launch state", s.BypassKind == BypassKind.RunningManual && s.Processes.Count == 1 && s.ConfigKnown && s.ClaimedConfig == "general.bat" &&
                    s.IconKind == TrayIconKind.Running && s.CanStop && s.CanStart && !s.IsBusy && s.CanExit);
                Check("ctrl launch green tooltip", s.Tooltip == "Zapret: работает · general · запущен", s.Tooltip);
                Check("ctrl launch last engine", s.LastEngine != null && s.LastEngine.Kind == OperationKind.LaunchAlt && s.LastEngine.Started && s.LastEngine.ExitCode == 0 && s.LastLaunch == s.LastEngine);
                ActiveRun run = h.Active.Load();
                Check("ctrl active written", run != null && run.Config == "general.bat" && run.Source == "manual" && run.Processes.Count == 1 && run.Processes[0].Pid == 100);
                EqInt("ctrl single completion event", 1, h.CompletedCount);
            }

            // 5. Code 0 without a live process is not a success.
            {
                Harness h = new Harness(tmp, "launch-noproc");
                h.SaveSettings("general.bat");
                h.Engine.Handler = delegate { return FakeEngineHost.Result(0, "C:\\logs\\e.log"); };
                AppController c = h.MakeController();
                Check("ctrl launch code0 no process op", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
                Check("ctrl launch code0 no process error", h.LastOutcome.IsError && h.LastOutcome.Title == Strings.LaunchNoProcessTitle && h.LastOutcome.Message.Contains("C:\\logs\\e.log"));
                Check("ctrl launch code0 no process state", c.State.IconKind == TrayIconKind.Off && !c.State.ConfigKnown && !File.Exists(h.Active.FilePath));
            }

            // 6. Code 0 with the same PID is not claimed.
            {
                Harness h = new Harness(tmp, "launch-samepid");
                h.SaveSettings("general.bat");
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                h.Engine.Handler = delegate { return FakeEngineHost.Result(0, "L"); };
                AppController c = h.MakeController();
                Check("ctrl same pid initial unknown", c.State.BypassKind == BypassKind.RunningManual && !c.State.ConfigKnown && c.State.IconKind == TrayIconKind.UnknownConfig);
                Check("ctrl same pid op", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
                Check("ctrl same pid warning", h.LastOutcome.IsWarning && !h.LastOutcome.IsError && h.LastOutcome.Title == Strings.LaunchNotConfirmedTitle &&
                    h.LastOutcome.Message.Contains("не изменился"), h.LastOutcome.Message);
                Check("ctrl same pid not claimed", !c.State.ConfigKnown && c.State.IconKind == TrayIconKind.UnknownConfig && !File.Exists(h.Active.FilePath));
            }

            // 7. Switching from a known run to a new PID replaces the claim.
            {
                Harness h = new Harness(tmp, "launch-switch");
                h.SaveSettings("general.bat");
                ActiveRun old = new ActiveRun();
                old.Config = "general (ALT 2).bat";
                ActiveProcessInfo op = new ActiveProcessInfo();
                op.Name = "winws2"; op.Pid = 100; op.StartTimeUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(100);
                old.Processes.Add(op);
                h.Active.Save(old);
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100, op.StartTimeUtc));
                h.Engine.Handler = delegate
                {
                    h.Processes.Processes.Clear();
                    h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 200));
                    return FakeEngineHost.Result(0, "L");
                };
                AppController c = h.MakeController();
                Check("ctrl switch initial known warning", c.State.ConfigKnown && c.State.ClaimedConfig == "general (ALT 2).bat" && c.State.IconKind == TrayIconKind.KnownWarning);
                Check("ctrl switch op", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
                Check("ctrl switch success", h.LastOutcome.IsSuccess && c.State.ClaimedConfig == "general.bat" && c.State.LastEngine.ExitCode == 0);
                ActiveRun run = h.Active.Load();
                Check("ctrl switch active replaced", run != null && run.Config == "general.bat" && run.Processes[0].Pid == 200);
            }

            // 8. Code 2 with a live process keeps the warning and writes active.json.
            {
                Harness h = new Harness(tmp, "launch-code2");
                h.SaveSettings("general.bat");
                h.Engine.Handler = delegate
                {
                    h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                    return FakeEngineHost.Result(2, "C:\\logs\\e2.log");
                };
                AppController c = h.MakeController();
                Check("ctrl code2 live op", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
                OperationOutcome o = h.LastOutcome;
                Check("ctrl code2 live warning outcome", o.IsWarning && !o.IsError && o.Title == Strings.LaunchCode2Title && o.Message.Contains("оговоркой") && o.Message.Contains("C:\\logs\\e2.log"), o.Title + " " + o.Message);
                Check("ctrl code2 live claimed", c.State.ConfigKnown && c.State.ClaimedConfig == "general.bat" && c.State.IconKind == TrayIconKind.KnownWarning && c.State.Tooltip.Contains("медиа не подтверждено"), c.State.Tooltip);
                Check("ctrl code2 active written", File.Exists(h.Active.FilePath) && h.Active.Load() != null);
            }

            // 9. Code 2 without a process is an error.
            {
                Harness h = new Harness(tmp, "launch-code2b");
                h.SaveSettings("general.bat");
                h.Engine.Handler = delegate { return FakeEngineHost.Result(2, "L"); };
                AppController c = h.MakeController();
                Check("ctrl code2 no process op", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
                Check("ctrl code2 no process error", h.LastOutcome.IsError && h.LastOutcome.Title == Strings.LaunchCode2Title && c.State.IconKind == TrayIconKind.Off && !File.Exists(h.Active.FilePath));
            }

            // 10. Code 3: VPN explanation, engine called once, nothing else changes.
            {
                Harness h = new Harness(tmp, "launch-code3");
                h.SaveSettings("general.bat");
                h.Engine.Handler = delegate { return FakeEngineHost.Result(3, "C:\\logs\\e3.log"); };
                AppController c = h.MakeController();
                Check("ctrl code3 op", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
                Check("ctrl code3 error vpn", h.LastOutcome.IsError && h.LastOutcome.Title == Strings.LaunchCode3Title &&
                    h.LastOutcome.Message.Contains("VPN") && h.LastOutcome.Message.Contains("split tunneling") && h.LastOutcome.Message.Contains("C:\\logs\\e3.log"));
                EqInt("ctrl code3 engine called once", 1, h.Engine.Calls.Count);
                Check("ctrl code3 no active", !File.Exists(h.Active.FilePath) && c.State.IconKind == TrayIconKind.Off);
            }

            // 11. Code 1 and engine-not-started.
            {
                Harness h = new Harness(tmp, "launch-code1");
                h.SaveSettings("general.bat");
                h.Engine.Handler = delegate { return FakeEngineHost.Result(1, "C:\\logs\\e1.log"); };
                AppController c = h.MakeController();
                Check("ctrl code1 op", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
                Check("ctrl code1 error", h.LastOutcome.IsError && h.LastOutcome.Title == Strings.LaunchCode1Title && h.LastOutcome.Message.Contains("C:\\logs\\e1.log") && !c.State.ConfigKnown);
            }
            {
                Harness h = new Harness(tmp, "launch-notstarted");
                h.SaveSettings("general.bat");
                h.Engine.Handler = delegate { return FakeEngineHost.NotStarted("powershell missing"); };
                AppController c = h.MakeController();
                Check("ctrl not started op", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
                Check("ctrl not started outcome", h.LastOutcome.IsError && h.LastOutcome.Title == Strings.LaunchStartFailedTitle && h.LastOutcome.Message.Contains("powershell missing"));
                Check("ctrl not started state", c.State.LastEngine != null && !c.State.LastEngine.Started && c.State.LastEngine.ExitCode == null && c.State.IconKind == TrayIconKind.Off);
            }

            // 12. Code 0 but conflict after launch: warning, config not claimed.
            {
                Harness h = new Harness(tmp, "launch-conflict");
                h.SaveSettings("general.bat");
                h.Engine.Handler = delegate
                {
                    h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                    h.Processes.Processes.Add(FakeProcessApi.Proc("winws", 101));
                    return FakeEngineHost.Result(0, "L");
                };
                AppController c = h.MakeController();
                Check("ctrl conflict op", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
                Check("ctrl conflict outcome warning", h.LastOutcome.IsWarning && h.LastOutcome.Title == Strings.LaunchNotConfirmedTitle && h.LastOutcome.Message.Contains("конфликт"), h.LastOutcome.Message);
                Check("ctrl conflict state", c.State.BypassKind == BypassKind.Conflict && !c.State.ConfigKnown && c.State.IconKind == TrayIconKind.Conflict &&
                    !c.State.CanStart && c.State.CanStop && !c.State.CanSelectConfig && !File.Exists(h.Active.FilePath));
            }

            // 13. Service-managed, mixed conflict, two manual processes.
            {
                Harness h = new Harness(tmp, "svc-managed");
                h.SaveSettings("general.bat");
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                h.Services.SetProcessService("zapret", 100, "Running");
                AppController c = h.MakeController();
                AppState s = c.State;
                Check("ctrl service managed state", s.BypassKind == BypassKind.ServiceManaged && s.RunningServiceName == "zapret" && s.IconKind == TrayIconKind.ServiceManaged);
                Check("ctrl service blocks start stop select", !s.CanStart && !s.CanStop && !s.CanSelectConfig && s.StopBlockedReason.Contains("zapret") && s.StartBlockedReason.Contains("zapret"));
                Check("ctrl service tooltip", s.Tooltip == "Zapret: управляется службой zapret" && s.Tooltip.Length <= 63);
                Check("ctrl service actions refuse", !c.TryStartLaunchAlt() && !c.TryStopBypass() && !c.SelectConfig("general.bat"));
                EqInt("ctrl service no engine calls", 0, h.Engine.Calls.Count);
                Check("ctrl service stop never kills", h.Processes.Killed.Count == 0 && h.Processes.Processes.Count == 1);
            }
            {
                Harness h = new Harness(tmp, "svc-conflict");
                h.SaveSettings("general.bat");
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws", 101));
                h.Services.SetProcessService("zapret", 100, "Running");
                AppController c = h.MakeController();
                AppState s = c.State;
                Check("ctrl mixed conflict state", s.BypassKind == BypassKind.Conflict && s.AnyServiceOwned && s.RunningServiceName == "zapret" && s.IconKind == TrayIconKind.Conflict && !s.ConfigKnown);
                Check("ctrl mixed conflict blocks stop and start", !s.CanStart && !s.CanStop && s.StopBlockedReason.Contains("zapret"));
                Check("ctrl mixed conflict tooltip", s.Tooltip == "Zapret: конфликт процессов winws");
            }
            {
                Harness h = new Harness(tmp, "two-manual");
                h.SaveSettings("general.bat");
                ActiveRun old = new ActiveRun();
                old.Config = "general.bat";
                ActiveProcessInfo ap = new ActiveProcessInfo();
                ap.Name = "winws2"; ap.Pid = 100; ap.StartTimeUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(100);
                old.Processes.Add(ap);
                h.Active.Save(old);
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100, ap.StartTimeUtc));
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws", 101));
                AppController c = h.MakeController();
                AppState s = c.State;
                Check("ctrl two manual conflict state", s.BypassKind == BypassKind.Conflict && s.IconKind == TrayIconKind.Conflict && !s.CanStart && s.CanStop && !s.CanSelectConfig && !s.ConfigKnown && !File.Exists(h.Active.FilePath));
                Check("ctrl conflict clears stale active", !File.Exists(h.Active.FilePath));
                Check("ctrl conflict launch refused", !c.TryStartLaunchAlt());
            }

            // 14. Busy blocks actions, exit and folder changes; completion unlocks.
            {
                Harness h = new Harness(tmp, "busy");
                h.SaveSettings("general.bat");
                ManualResetEventSlim entered = new ManualResetEventSlim(false);
                ManualResetEventSlim gate = new ManualResetEventSlim(false);
                h.Engine.Handler = delegate
                {
                    entered.Set();
                    gate.Wait(7000);
                    h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                    return FakeEngineHost.Result(0, "L");
                };
                AppController c = h.MakeController();
                int changedBefore = h.StateChangedCount;
                h.Completed.Reset();
                Check("ctrl busy launch started", c.TryStartLaunchAlt());
                Check("ctrl busy entered engine", entered.Wait(3000));
                AppState s = c.State;
                Check("ctrl busy state", s.IsBusy && s.BusyKind == OperationKind.LaunchAlt && s.IconKind == TrayIconKind.Busy && s.Tooltip.StartsWith("Zapret: выполняется… "), s.Tooltip);
                Check("ctrl busy tooltip length", s.Tooltip.Length <= 63);
                Check("ctrl busy blocks everything", !s.CanStart && !s.CanStop && !s.CanSelectConfig && !s.CanRemovePins && !s.CanRestartDiscord && !s.CanChooseFolder && !s.CanExit);
                Check("ctrl busy exit reason", s.ExitBlockedReason == Strings.ReasonBusy);
                Check("ctrl busy attempts refused", !c.TryStopBypass() && !c.TryStartLaunchAlt() && !c.SelectConfig("general (ALT 2).bat") && !c.TryRemovePins() && !c.TryRestartDiscord() && c.SetZapretDirectory(h.ZapretDir) != null);
                Check("ctrl busy state changed events", h.StateChangedCount > changedBefore);
                c.TickBusy();
                Check("ctrl busy tick keeps busy", c.State.IsBusy && c.State.IconKind == TrayIconKind.Busy);
                gate.Set();
                Check("ctrl busy completed", h.Completed.Wait(7000));
                Check("ctrl busy released", !c.State.IsBusy && c.State.CanExit && c.State.CanChooseFolder && c.State.IconKind == TrayIconKind.Running && h.LastOutcome.IsSuccess);
            }

            // 15. Active save failure -> warning outcome, config not claimed.
            {
                Harness h = new Harness(tmp, "active-save-fail");
                h.SaveSettings("general.bat");
                Directory.CreateDirectory(h.Active.FilePath); // makes saving active.json fail
                h.Engine.Handler = delegate
                {
                    h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                    return FakeEngineHost.Result(0, "L");
                };
                AppController c = h.MakeController();
                Check("ctrl active save fail op", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
                Check("ctrl active save fail warning", h.LastOutcome.IsWarning && h.LastOutcome.Title == Strings.LaunchNotConfirmedTitle &&
                    h.LastOutcome.Message.Contains("active.json"), h.LastOutcome.Message);
                Check("ctrl active save fail not claimed", !c.State.ConfigKnown && c.State.BypassKind == BypassKind.RunningManual && c.State.IconKind == TrayIconKind.UnknownConfig);
            }

            // 16. Stop manual bypass: active.json cleared, hosts and last-config untouched.
            {
                Harness h = new Harness(tmp, "stop-ok");
                h.SaveSettings("general.bat");
                ActiveRun run = new ActiveRun();
                run.Config = "general.bat";
                ActiveProcessInfo ap = new ActiveProcessInfo();
                ap.Name = "winws2"; ap.Pid = 100; ap.StartTimeUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(100);
                run.Processes.Add(ap);
                h.Active.Save(run);
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100, ap.StartTimeUtc));
                string hostsBefore = File.ReadAllText(h.HostsPath);
                AppController c = h.MakeController();
                Check("ctrl stop initial known warning", c.State.ConfigKnown && c.State.ClaimedConfig == "general.bat" && c.State.IconKind == TrayIconKind.KnownWarning && c.State.Tooltip.Contains("нет данных о запуске"), c.State.Tooltip);
                Check("ctrl stop op", h.RunOp(delegate { return c.TryStopBypass(); }));
                Check("ctrl stop success", h.LastOutcome.IsSuccess && h.LastOutcome.Title == Strings.StopSuccessTitle);
                Check("ctrl stop state", c.State.Processes.Count == 0 && c.State.BypassKind == BypassKind.NotRunning && c.State.IconKind == TrayIconKind.Off && !c.State.CanStop);
                Check("ctrl stop cleared active", !File.Exists(h.Active.FilePath));
                Check("ctrl stop no engine call", h.Engine.Calls.Count == 0);
                Check("ctrl stop hosts untouched", File.ReadAllText(h.HostsPath) == hostsBefore);
                Check("ctrl stop last-config not created", !File.Exists(FlowsealConfigs.LastChoicePath(h.LocalAppData)));
            }

            // 17. Stop with two manual processes is allowed and stops both.
            {
                Harness h = new Harness(tmp, "stop-two");
                h.SaveSettings("general.bat");
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws", 101));
                AppController c = h.MakeController();
                Check("ctrl two manual can stop", c.State.CanStop && c.State.BypassKind == BypassKind.Conflict);
                Check("ctrl stop two op", h.RunOp(delegate { return c.TryStopBypass(); }));
                Check("ctrl stop two success", h.LastOutcome.IsSuccess && c.State.Processes.Count == 0 && h.Processes.Killed.Count == 2 && c.State.IconKind == TrayIconKind.Off);
            }

            // 18. Stop is refused for service-owned processes even if the state is stale.
            {
                Harness h = new Harness(tmp, "stop-svc-stale");
                h.SaveSettings("general.bat");
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                AppController c = h.MakeController();
                Check("ctrl stop stale initial can stop", c.State.CanStop);
                h.Services.SetProcessService("zapret", 100, "Running");
                // TryStopBypass re-reads processes and service ownership first: the freshly detected service blocks the stop.
                Check("ctrl stop stale refused after refresh", !c.TryStopBypass());
                Check("ctrl stop stale refreshed to service state", c.State.Processes.Count == 1 && h.Processes.Killed.Count == 0 && c.State.BypassKind == BypassKind.ServiceManaged && c.State.IconKind == TrayIconKind.ServiceManaged && !c.State.CanStop);
                EqInt("ctrl stop stale no operation", 0, h.CompletedCount);
                // Even a direct stopper call with a stale snapshot must refuse to kill service-owned processes.
                StopResult direct = new BypassStopper(h.Processes, h.Services).StopManual();
                Check("ctrl stop stale stopper refuses", direct.Kind == StopResultKind.RefusedService && direct.ServiceName == "zapret" && h.Processes.Killed.Count == 0);
            }

            // 19. Launch, then remove pins: status stays green, last launch is preserved.
            {
                Harness h = new Harness(tmp, "pins-flow", true);
                h.SaveSettings("general.bat");
                int step = 0;
                h.Engine.Handler = delegate
                {
                    step++;
                    if (step == 1)
                    {
                        h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                        return FakeEngineHost.Result(0, "C:\\logs\\launch.log");
                    }
                    File.WriteAllText(h.HostsPath, "127.0.0.1 localhost\r\n", new UTF8Encoding(false));
                    return FakeEngineHost.Result(0, "C:\\logs\\remove.log");
                };
                AppController c = h.MakeController();
                Check("ctrl pins initially enabled", c.State.Hosts.HasBlock && c.State.CanRemovePins);
                Check("ctrl pins launch op", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
                Check("ctrl pins launch green", c.State.IconKind == TrayIconKind.Running);
                Check("ctrl pins remove op", h.RunOp(delegate { return c.TryRemovePins(); }));
                OperationOutcome o = h.LastOutcome;
                Check("ctrl pins remove success", o.IsSuccess && o.Title == Strings.RemoveSuccessTitle, o.Title + " " + o.Message);
                Check("ctrl pins remove args", h.Engine.Calls.Count == 2 && string.Join("|", h.Engine.Calls[1].ToArray()) == "-Remove|-RestartDiscord|-NoPrompt", h.Engine.Calls.Count == 2 ? string.Join("|", h.Engine.Calls[1].ToArray()) : "no call");
                AppState s = c.State;
                Check("ctrl pins removed state", !s.Hosts.HasBlock && !s.CanRemovePins);
                Check("ctrl pins remove keeps green", s.IconKind == TrayIconKind.Running, s.IconKind + " " + s.Tooltip);
                Check("ctrl pins remove keeps last launch", s.LastLaunch != null && s.LastLaunch.Kind == OperationKind.LaunchAlt && s.LastEngine != null && s.LastEngine.Kind == OperationKind.RemovePins);
                Check("ctrl pins remove keeps config", s.ConfigKnown && s.ClaimedConfig == "general.bat");
            }

            // 20. Remove pins: disabled without a block, error when still pinned, code 3 explanation.
            {
                Harness h = new Harness(tmp, "pins-none");
                h.SaveSettings("general.bat");
                AppController c = h.MakeController();
                Check("ctrl no pins remove disabled", !c.State.CanRemovePins && c.State.RemovePinsBlockedReason == Strings.ReasonNoPins && !c.TryRemovePins());
                EqInt("ctrl no pins no engine call", 0, h.Engine.Calls.Count);
            }
            {
                Harness h = new Harness(tmp, "pins-still", true);
                h.SaveSettings("general.bat");
                h.Engine.Handler = delegate { return FakeEngineHost.Result(0, "C:\\logs\\remove0.log"); };
                AppController c = h.MakeController();
                Check("ctrl pins still op", h.RunOp(delegate { return c.TryRemovePins(); }));
                Check("ctrl pins still error", h.LastOutcome.IsError && h.LastOutcome.Title == Strings.RemoveStillPinnedTitle && h.LastOutcome.Message.Contains("C:\\logs\\remove0.log"), h.LastOutcome.Title + " " + h.LastOutcome.Message);
                Check("ctrl pins still enabled", c.State.CanRemovePins && c.State.Hosts.HasBlock);
            }
            {
                Harness h = new Harness(tmp, "pins-code3", true);
                h.SaveSettings("general.bat");
                h.Engine.Handler = delegate { return FakeEngineHost.Result(3, "C:\\logs\\remove3.log"); };
                AppController c = h.MakeController();
                Check("ctrl pins code3 op", h.RunOp(delegate { return c.TryRemovePins(); }));
                Check("ctrl pins code3 error", h.LastOutcome.IsError && h.LastOutcome.Title == Strings.LaunchCode3Title && h.LastOutcome.Message.Contains("split tunneling") && c.State.Hosts.HasBlock);
            }

            // 21. Restart Discord via controller: busy lock + outcomes + no engine calls.
            {
                Harness h = new Harness(tmp, "discord-restart");
                h.SaveSettings("general.bat");
                h.Discord.Running.Add("Discord");
                h.Discord.Gate.Reset();
                AppController c = h.MakeController();
                h.Completed.Reset();
                Check("ctrl discord restart started", c.TryRestartDiscord());
                Check("ctrl discord busy entered", h.Discord.Entered.Wait(3000) && c.State.IsBusy && c.State.BusyKind == OperationKind.RestartDiscord);
                Check("ctrl discord busy blocks", !c.State.CanRestartDiscord && !c.State.CanExit && !c.State.CanChooseFolder && c.State.IconKind == TrayIconKind.Busy);
                h.Discord.Gate.Set();
                Check("ctrl discord restart completed", h.Completed.Wait(7000));
                Check("ctrl discord outcome success", h.LastOutcome.IsSuccess && h.LastOutcome.Title == Strings.DiscordRestartSuccessTitle && h.LastOutcome.Message.Contains("Discord"));
                Check("ctrl discord no engine calls", h.Engine.Calls.Count == 0 && !c.State.IsBusy && c.State.CanExit);
                EqInt("ctrl discord restart calls", 1, h.Discord.RestartCalls);
            }
            {
                Harness h = new Harness(tmp, "discord-throw");
                h.SaveSettings("general.bat");
                h.Discord.Handler = delegate { throw new InvalidOperationException("discord boom"); };
                AppController c = h.MakeController();
                Check("ctrl discord throw op", h.RunOp(delegate { return c.TryRestartDiscord(); }));
                Check("ctrl discord throw outcome error", h.LastOutcome.IsError && h.LastOutcome.Title == Strings.DiscordRestartAllFailedTitle && h.LastOutcome.Message.Contains("discord boom"), h.LastOutcome.Title + " " + h.LastOutcome.Message);
                Check("ctrl discord throw unlocks", !c.State.IsBusy && c.State.CanExit);
            }
            {
                Harness h = new Harness(tmp, "discord-none");
                h.SaveSettings("general.bat");
                AppController c = h.MakeController();
                Check("ctrl discord none op", h.RunOp(delegate { return c.TryRestartDiscord(); }));
                Check("ctrl discord none warning", h.LastOutcome.IsWarning && h.LastOutcome.Title == Strings.DiscordNotRunningTitle);
                EqInt("ctrl discord channels none", 0, c.GetRunningDiscordChannels().Count);
            }

            // 22. active.json survives a tray restart and is validated by PID + start time + name + config list.
            {
                Harness h = new Harness(tmp, "restore-ok");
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
                Check("ctrl restore known config", c.State.ConfigKnown && c.State.ClaimedConfig == "general (ALT 2).bat" && c.State.ClaimedSource == "manual");
                Check("ctrl restore yellow until launch", c.State.IconKind == TrayIconKind.KnownWarning && c.State.Tooltip == "Zapret: работает, ALT 2, нет данных о запуске", c.State.Tooltip);
                Check("ctrl restore keeps active file", File.Exists(h.Active.FilePath));

                // Auto-launch in this session turns green.
                h.Engine.Handler = delegate
                {
                    h.Processes.Processes.Clear();
                    h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 300));
                    return FakeEngineHost.Result(0, "L");
                };
                Check("ctrl restore launch op", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
                Check("ctrl restore turns green", c.State.IconKind == TrayIconKind.Running && c.State.LastLaunch != null && c.State.LastLaunch.Kind == OperationKind.LaunchAlt);
            }
            {
                Harness h = new Harness(tmp, "restore-pidreuse");
                h.SaveSettings("general.bat");
                ActiveRun run = new ActiveRun();
                run.Config = "general.bat";
                ActiveProcessInfo ap = new ActiveProcessInfo();
                ap.Name = "winws2"; ap.Pid = 100; ap.StartTimeUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(100);
                run.Processes.Add(ap);
                h.Active.Save(run);
                BypassProcessInfo reused = FakeProcessApi.Proc("winws2", 100, ap.StartTimeUtc.AddTicks(12345));
                h.Processes.Processes.Add(reused);
                AppController c = h.MakeController();
                Check("ctrl restore rejects pid reuse", !c.State.ConfigKnown && c.State.ClaimedConfig == "" && c.State.IconKind == TrayIconKind.UnknownConfig);
                Check("ctrl restore pid reuse cleared active", !File.Exists(h.Active.FilePath));
            }
            {
                Harness h = new Harness(tmp, "restore-config-gone");
                h.SaveSettings("general.bat");
                ActiveRun run = new ActiveRun();
                run.Config = "removed-config.bat";
                ActiveProcessInfo ap = new ActiveProcessInfo();
                ap.Name = "winws2"; ap.Pid = 100; ap.StartTimeUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(100);
                run.Processes.Add(ap);
                h.Active.Save(run);
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100, ap.StartTimeUtc));
                AppController c = h.MakeController();
                Check("ctrl restore config missing from folder", !c.State.ConfigKnown && c.State.IconKind == TrayIconKind.UnknownConfig && !File.Exists(h.Active.FilePath));
            }
            {
                Harness h = new Harness(tmp, "restore-service");
                h.SaveSettings("general.bat");
                ActiveRun run = new ActiveRun();
                run.Config = "general.bat";
                ActiveProcessInfo ap = new ActiveProcessInfo();
                ap.Name = "winws2"; ap.Pid = 100; ap.StartTimeUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(100);
                run.Processes.Add(ap);
                h.Active.Save(run);
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100, ap.StartTimeUtc));
                h.Services.SetProcessService("zapret", 100, "Running");
                AppController c = h.MakeController();
                Check("ctrl restore service-managed not claimed", !c.State.ConfigKnown && c.State.IconKind == TrayIconKind.ServiceManaged && !File.Exists(h.Active.FilePath));
            }

            // 23. RefreshLight drops the claim when the process disappears.
            {
                Harness h = new Harness(tmp, "refresh-drop");
                h.SaveSettings("general.bat");
                h.Engine.Handler = delegate
                {
                    h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                    return FakeEngineHost.Result(0, "L");
                };
                AppController c = h.MakeController();
                Check("ctrl refresh launch", h.RunOp(delegate { return c.TryStartLaunchAlt(); }) && c.State.IconKind == TrayIconKind.Running);
                h.Processes.Processes.Clear();
                c.RefreshLight();
                Check("ctrl refresh drop state", !c.State.ConfigKnown && c.State.IconKind == TrayIconKind.Off && !File.Exists(h.Active.FilePath));
                Check("ctrl refresh light uses cached service/network", h.Services.Calls >= 1);
            }

            // 24. Settings corrupt / invalid folder on startup.
            {
                Harness h = new Harness(tmp, "corrupt");
                Directory.CreateDirectory(Path.GetDirectoryName(h.Settings.FilePath));
                File.WriteAllText(h.Settings.FilePath, "{ broken", new UTF8Encoding(false));
                AppController c = h.MakeController();
                Check("ctrl corrupt settings flag", c.SettingsWereCorrupt && File.Exists(h.Settings.BadFilePath) && !File.Exists(h.Settings.FilePath) && !c.State.Configured);
                Check("ctrl corrupt settings log", File.Exists(Path.Combine(h.LogDirectory, "app.log")) && File.ReadAllText(Path.Combine(h.LogDirectory, "app.log"), Encoding.UTF8).Contains("settings.json"));
            }
            {
                Harness h = new Harness(tmp, "invalid-dir");
                AppSettings s = new AppSettings();
                s.ZapretDir = Path.Combine(h.Root, "gone");
                s.SelectedConfig = "general.bat";
                h.Settings.Save(s);
                AppController c = h.MakeController();
                Check("ctrl existing settings but invalid folder", !c.State.Configured && !c.SettingsWereCorrupt && c.State.IconKind == TrayIconKind.NotConfigured && c.State.CanChooseFolder && !c.State.CanStart);
                Check("ctrl invalid folder keeps settings file", File.Exists(h.Settings.FilePath));
            }

            // 25. Changing folder resets the claim and keeps working.
            {
                Harness h = new Harness(tmp, "folder-change");
                h.SaveSettings("general.bat");
                h.Engine.Handler = delegate
                {
                    h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                    return FakeEngineHost.Result(0, "L");
                };
                AppController c = h.MakeController();
                Check("ctrl folder launch", h.RunOp(delegate { return c.TryStartLaunchAlt(); }) && File.Exists(h.Active.FilePath));
                string folder2 = Path.Combine(h.Root, "flow2");
                Directory.CreateDirectory(Path.Combine(folder2, "bin"));
                File.WriteAllText(Path.Combine(folder2, "bin", "winws2.exe"), "stub");
                File.WriteAllText(Path.Combine(folder2, "general (ALT 2).bat"), "@echo off");
                Check("ctrl folder change ok", c.SetZapretDirectory(folder2) == null);
                Check("ctrl folder change resets claim", !c.State.ConfigKnown && c.State.IconKind == TrayIconKind.UnknownConfig && !File.Exists(h.Active.FilePath) && c.State.ZapretDir == folder2 && c.State.SelectedConfig == "general (ALT 2).bat");
            }
        }

        // ---------------------------------------------------------------- icons
        private static void TestIcons(string tmp)
        {
            Array kinds = Enum.GetValues(typeof(TrayIconKind));
            Check("icons kind count", kinds.Length >= 10, kinds.Length.ToString());
            int[] sizes = new int[] { 16, 20, 24, 32 };
            foreach (TrayIconKind kind in kinds)
            {
                foreach (int size in sizes)
                {
                    using (Icon icon = IconFactory.CreateStatusIcon(kind, size))
                    {
                        Check("icon " + kind + " " + size + "px", icon != null && icon.Width == size && icon.Height == size, icon == null ? "null" : icon.Width + "x" + icon.Height);
                    }
                }
            }

            // Shape/colour families are distinguishable: blue, gray, red, yellow, green.
            Color[] samples = new Color[kinds.Length];
            int index = 0;
            foreach (TrayIconKind kind in kinds)
            {
                using (Bitmap bmp = IconFactory.CreateStatusBitmap(kind, 32))
                {
                    samples[index++] = AverageOpaque(bmp);
                }
            }
            Func<TrayIconKind, Color> color = delegate (TrayIconKind k) { return samples[(int)k]; };
            Color busy = color(TrayIconKind.Busy);
            Color gray = color(TrayIconKind.NotConfigured);
            Color red = color(TrayIconKind.Off);
            Color yellow = color(TrayIconKind.VpnDefault);
            Color green = color(TrayIconKind.Running);
            Check("icon busy blue", busy.B > busy.R + 20, busy.ToString());
            Check("icon not configured gray", Math.Abs(gray.R - gray.B) < 15 && Math.Abs(gray.R - gray.G) < 15 && gray.R < 220, gray.ToString());
            Check("icon off red", red.R > red.G + 40 && red.R > red.B + 40, red.ToString());
            Check("icon vpn yellow", yellow.R > yellow.B + 60 && yellow.G > yellow.B + 40, yellow.ToString());
            Check("icon running green", green.G > green.R + 30 && green.G > green.B + 20, green.ToString());
            Check("icon conflict same red family as off", Math.Abs(color(TrayIconKind.Conflict).R - red.R) < 30);
            Check("icon warning kinds yellow", color(TrayIconKind.UnknownConfig).R > color(TrayIconKind.UnknownConfig).B + 60 &&
                color(TrayIconKind.ServiceManaged).R > color(TrayIconKind.ServiceManaged).B + 60);

            using (Icon app32 = IconFactory.CreateAppIcon(32))
            {
                Check("app icon 32", app32 != null && app32.Width == 32 && app32.Height == 32);
            }
            using (Icon app16 = IconFactory.CreateAppIcon(16))
            {
                Check("app icon 16", app16 != null && app16.Width == 16 && app16.Height == 16);
            }
            Check("tray size within 16..32", IconFactory.DefaultTraySize >= 16 && IconFactory.DefaultTraySize <= 32);
            bool threw = Throws<InvalidOperationException>(delegate { IconFactory.LoadAppIcon(32, new FakeAssets()); }) != null;
            Check("app icon missing resource throws", threw);

            using (Icon appIcon = IconFactory.CreateAppIcon(32))
            using (AboutForm form = new AboutForm(AppInfo.Version, new EmbeddedAssets()))
            {
                Check("about form constructs", form != null);
            }
            string licenseText = AboutForm.BuildLicenseText(new EmbeddedAssets());
            Check("about license text has MIT", licenseText.Contains("MIT License") && licenseText.Contains("Copyright (c) 2026 TestSoulja"));
            Check("about license text has engine notice", licenseText.Contains("discord-media-hosts-fix") && licenseText.Contains("1c1c14c62b7858fe8189bac96db241290fe5d6a4") &&
                licenseText.Contains("9b1547a556ea0c3e01a75dd246c28c31a19c17a9e637d9f35f43b47ce275f0f1") && licenseText.Contains("CRLF"));
            Check("about license text has two MIT blocks", CountOccurrences(licenseText, "MIT License") >= 2);
            string missing = AboutForm.BuildLicenseText(new FakeAssets());
            Check("about license text missing resource", missing.Contains("Не удалось прочитать встроенный ресурс"), missing);
        }

        private static Color AverageOpaque(Bitmap bmp)
        {
            long r = 0, g = 0, b = 0, n = 0;
            for (int y = 0; y < bmp.Height; y++)
            {
                for (int x = 0; x < bmp.Width; x++)
                {
                    Color c = bmp.GetPixel(x, y);
                    if (c.A < 200) continue;
                    r += c.R; g += c.G; b += c.B; n++;
                }
            }
            if (n == 0) return Color.Empty;
            return Color.FromArgb((int)(r / n), (int)(g / n), (int)(b / n));
        }

        private static int CountOccurrences(string text, string needle)
        {
            int count = 0, index = 0;
            while ((index = text.IndexOf(needle, index, StringComparison.Ordinal)) >= 0) { count++; index += needle.Length; }
            return count;
        }

        // ---------------------------------------------------------------- logs
        private static void TestLogs(string tmp)
        {
            string dir = Path.Combine(tmp, "rot");
            Directory.CreateDirectory(dir);
            for (int i = 0; i < 25; i++)
            {
                string f = Path.Combine(dir, "engine-20261221-0000" + i.ToString("00") + ".log");
                File.WriteAllText(f, "x");
                File.SetLastWriteTimeUtc(f, new DateTime(2026, 1, 1, 0, 0, i, DateTimeKind.Utc));
            }
            File.WriteAllText(Path.Combine(dir, "app.log"), "a");
            File.WriteAllText(Path.Combine(dir, "other.txt"), "a");
            LogFiles.RotateEngineLogs(dir, 20);
            string[] engineLogs = Directory.GetFiles(dir, "engine-*.log");
            EqInt("rotation keeps 20 engine logs", 20, engineLogs.Length);
            Check("rotation removes oldest", !File.Exists(Path.Combine(dir, "engine-20261221-000000.log")) && !File.Exists(Path.Combine(dir, "engine-20261221-000004.log")));
            Check("rotation keeps newest", File.Exists(Path.Combine(dir, "engine-20261221-000024.log")) && File.Exists(Path.Combine(dir, "engine-20261221-000005.log")));
            Check("rotation keeps other files", File.Exists(Path.Combine(dir, "app.log")) && File.Exists(Path.Combine(dir, "other.txt")));
            Eq("latest engine log", Path.Combine(dir, "engine-20261221-000024.log"), LogFiles.GetLatestEngineLog(dir));
            Eq("latest engine log missing dir", "", LogFiles.GetLatestEngineLog(Path.Combine(tmp, "no-such-dir")));
            LogFiles.RotateEngineLogs(Path.Combine(tmp, "no-such-dir"), 20);
            Check("rotation missing dir is no-op", true);
            string createdDir = Path.Combine(tmp, "newlogs", "nested");
            string first = LogFiles.CreateEngineLogPath(createdDir, new DateTime(2026, 2, 3, 4, 5, 6));
            Check("create log path makes dir", Directory.Exists(createdDir) && Path.GetFileName(first) == "engine-20260203-040506.log");

            string appDir = Path.Combine(tmp, "applog");
            LogFiles.AppendAppLog(appDir, "hello world");
            string appLog = Path.Combine(appDir, "app.log");
            Check("app log created", File.Exists(appLog) && File.ReadAllText(appLog, Encoding.UTF8).Contains("hello world"));
            for (int i = 0; i < 40; i++) LogFiles.AppendAppLog(appDir, "message " + i + " " + new string('z', 30), 120);
            Check("app log rotated", File.Exists(appLog + ".1") && File.Exists(appLog));
            Check("app log bounded", new FileInfo(appLog).Length <= 400, new FileInfo(appLog).Length.ToString());
            LogFiles.AppendAppLog("", "ignored");
            Check("app log empty dir no-op", true);
        }

        // ---------------------------------------------------------------- single instance guard
        private static void TestGuard(string tmp)
        {
            string name = "Local\\ZapretTray.Test." + Guid.NewGuid().ToString("N");
            using (SingleInstanceGuard g1 = new SingleInstanceGuard(name))
            {
                Check("guard first is owner", g1.IsOwner);
                using (SingleInstanceGuard g2 = new SingleInstanceGuard(name))
                {
                    Check("guard second is not owner", !g2.IsOwner);
                }
                using (SingleInstanceGuard g3 = new SingleInstanceGuard(name))
                {
                    Check("guard third is not owner", !g3.IsOwner);
                }
            }
            using (SingleInstanceGuard g4 = new SingleInstanceGuard(name))
            {
                Check("guard owner after release", g4.IsOwner);
            }
            Check("guard mutex name is session-local", SingleInstanceGuard.DefaultMutexName.StartsWith("Local\\ZapretTray.SingleInstance.", StringComparison.Ordinal));
            SingleInstanceGuard g5 = new SingleInstanceGuard(name);
            g5.Dispose();
            g5.Dispose();
            Check("guard double dispose safe", true);
        }
    }
}
