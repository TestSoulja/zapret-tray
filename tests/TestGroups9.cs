using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using ZapretTray;
using ZapretTray.Core;
using ZapretTray.UI;

namespace ZapretTray.Tests
{
    internal static partial class TestMain
    {
        private static int CountTextOccurrences(string text, string needle)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(needle)) return 0;
            int count = 0;
            int index = 0;
            while ((index = text.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
            {
                count++;
                index += needle.Length;
            }
            return count;
        }

        private static string MethodBlock(string source, string signature, int maxLength)
        {
            int index = source.IndexOf(signature, StringComparison.Ordinal);
            if (index < 0) return "";
            int length = Math.Min(maxLength, source.Length - index);
            return source.Substring(index, length);
        }

        private static void TestConsoleHide(string tmp)
        {
            // --- 0.6.2: статические правила и реальный hider (безопасные no-op вызовы).
            Check("hide class console", ConsoleWindowHider.IsConsoleClass("ConsoleWindowClass"));
            Check("hide class cascadia", ConsoleWindowHider.IsConsoleClass("CASCADIA_HOSTING_WINDOW_CLASS"));
            Check("hide class foreign rejected", !ConsoleWindowHider.IsConsoleClass("Notepad") &&
                !ConsoleWindowHider.IsConsoleClass("") && !ConsoleWindowHider.IsConsoleClass(null));
            Check("hide bypass names", ConsoleWindowHider.IsBypassProcessName("winws") &&
                ConsoleWindowHider.IsBypassProcessName("winws2") &&
                ConsoleWindowHider.IsBypassProcessName("WINWS2.EXE") &&
                ConsoleWindowHider.IsBypassProcessName("winws.exe"));
            Check("hide bypass foreign rejected", !ConsoleWindowHider.IsBypassProcessName("conhost") &&
                !ConsoleWindowHider.IsBypassProcessName("winws3") &&
                !ConsoleWindowHider.IsBypassProcessName("powershell") &&
                !ConsoleWindowHider.IsBypassProcessName("") &&
                !ConsoleWindowHider.IsBypassProcessName(null));
            EqInt("hide sw hide constant", 0, ConsoleWindowHider.SW_HIDE);
            Eq("hide console class constant", "ConsoleWindowClass", ConsoleWindowHider.ConsoleClassName);
            Eq("hide cascadia class constant", "CASCADIA_HOSTING_WINDOW_CLASS", ConsoleWindowHider.CascadiaClassName);
            ConsoleWindowHider realHider = new ConsoleWindowHider();
            EqInt("hide pid zero noop", 0, realHider.HideForProcess(0));
            EqInt("hide pid negative noop", 0, realHider.HideForProcess(-7));

            // --- Guard-проверки исходников: P/Invoke, классы окон, ShowWindow(SW_HIDE), точки вызова.
            string appDir = Path.Combine(Path.Combine(_root, "src"), "ZapretTray");
            string hiderSource = File.ReadAllText(Path.Combine(Path.Combine(appDir, "Core"), "ConsoleWindowHider.cs"), Encoding.UTF8);
            Check("hide source pinvoke enumwindows", hiderSource.Contains("EnumWindows") &&
                hiderSource.Contains("GetWindowThreadProcessId") && hiderSource.Contains("GetClassName") &&
                hiderSource.Contains("ShowWindow") && hiderSource.Contains("ShowWindow(hWnd, SW_HIDE)") &&
                hiderSource.Contains("GetWindow(current, GW_OWNER)"), hiderSource);
            Check("hide source classes and constants", hiderSource.Contains("ConsoleWindowClass") &&
                hiderSource.Contains("CASCADIA_HOSTING_WINDOW_CLASS") &&
                hiderSource.Contains("public const int SW_HIDE = 0;") &&
                hiderSource.Contains("[DllImport(\"user32.dll\")]") &&
                hiderSource.Contains("[DllImport(\"user32.dll\", CharSet = CharSet.Unicode)]"));
            string controllerSource = File.ReadAllText(Path.Combine(Path.Combine(appDir, "Core"), "AppController.cs"), Encoding.UTF8);
            string refreshLightBlock = MethodBlock(controllerSource, "public void RefreshLight(bool background)", 1100);
            string beforeMenuBlock = MethodBlock(controllerSource, "public void RefreshBeforeMenu()", 600);
            Check("hide refresh light calls hider in both branches",
                CountTextOccurrences(refreshLightBlock, "EnsureBypassConsoleHidden();") == 2, refreshLightBlock);
            Check("hide refresh before menu calls hider",
                CountTextOccurrences(beforeMenuBlock, "EnsureBypassConsoleHidden();") == 1, beforeMenuBlock);
            string programSource = File.ReadAllText(Path.Combine(appDir, "Program.cs"), Encoding.UTF8);
            Check("hide program wires real hider", programSource.Contains("new ConsoleWindowHider()"));
            string traySource = File.ReadAllText(Path.Combine(Path.Combine(appDir, "UI"), "TrayIcon.cs"), Encoding.UTF8);
            string trayStartBlock = MethodBlock(traySource, "private void ConfirmAndStart()", 400);
            string trayAutoBlock = MethodBlock(traySource, "private void ConfirmAndAutoSelect()", 500);
            string trayChainBlock = MethodBlock(traySource, "private void RunChain(bool resume)", 350);
            string trayShowBlock = MethodBlock(traySource, "private void ShowStatus()", 500);
            Check("hide tray launch handlers do not show status",
                trayStartBlock.Contains("_controller.TryStartLaunchAlt()") && !trayStartBlock.Contains("ShowStatus") &&
                !trayStartBlock.Contains("_statusForm.Show") &&
                trayAutoBlock.Contains("_controller.TryAutoSelect()") && !trayAutoBlock.Contains("ShowStatus") &&
                !trayAutoBlock.Contains("_statusForm.Show") &&
                trayChainBlock.Contains("_controller.TryRunChain(resume)") && !trayChainBlock.Contains("ShowStatus") &&
                !trayChainBlock.Contains("_statusForm.Show"),
                trayStartBlock + "|" + trayAutoBlock + "|" + trayChainBlock);
            Check("hide tray status opens only by click or open",
                CountTextOccurrences(traySource, "_statusForm.Show()") == 1 &&
                trayShowBlock.Contains("_statusForm.Show()") &&
                traySource.Contains("if (e.Button == MouseButtons.Left) ShowStatus();") &&
                traySource.Contains("_notifyIcon.BalloonTipClicked += delegate { ShowStatus(); };") &&
                traySource.Contains("_menuOpen = CreateAction(Strings.MenuOpenStatus, delegate { ShowStatus(); });") &&
                CountTextOccurrences(traySource, "ShowStatus();") == 3,
                CountTextOccurrences(traySource, "ShowStatus();").ToString());

            // --- ALT: скрытие после запуска, повтор в RefreshLight/RefreshBeforeMenu, no-op после остановки.
            Harness h = new Harness(tmp, "hide-alt");
            h.SaveSettings("general.bat");
            h.AutoRunProbe = false;
            h.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (JoinArgs(args) == JoinArgs(EngineCommands.LaunchAlt(h.ZapretDir, "general.bat")))
                {
                    h.Processes.Processes.Clear();
                    h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 2101));
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            AppController c = h.MakeController();
            Check("hide alt launch runs", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
            Check("hide alt launch hides own pid", h.ConsoleHider.Calls.Count == 1 && h.ConsoleHider.Calls[0] == 2101 &&
                c.State.ClaimedConfig == "general.bat", "calls=" + string.Join(",", h.ConsoleHider.Calls.Select(p => p.ToString()).ToArray()));
            int before = h.ConsoleHider.Calls.Count;
            c.RefreshLight();
            Check("hide alt refresh light repeats", h.ConsoleHider.Calls.Count == before + 1 &&
                h.ConsoleHider.Calls[h.ConsoleHider.Calls.Count - 1] == 2101);
            before = h.ConsoleHider.Calls.Count;
            c.RefreshLight(true);
            Check("hide alt background refresh repeats", h.ConsoleHider.Calls.Count == before + 1 &&
                h.ConsoleHider.Calls[h.ConsoleHider.Calls.Count - 1] == 2101);
            before = h.ConsoleHider.Calls.Count;
            c.RefreshBeforeMenu();
            Check("hide alt menu refresh repeats", h.ConsoleHider.Calls.Count == before + 1 &&
                h.ConsoleHider.Calls[h.ConsoleHider.Calls.Count - 1] == 2101);

            // Перезапуск ALT (тот же трей): скрывается новый PID, старый больше не трогается.
            h.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                h.Processes.Processes.Clear();
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 2102));
                return FakeEngineHost.Result(0);
            };
            int callsBeforeRestart = h.ConsoleHider.Calls.Count;
            Check("hide alt restart runs", h.RunOp(delegate { return c.TryStartLaunchAlt(); }));
            Check("hide alt restart hides new pid", h.ConsoleHider.Calls.Count == callsBeforeRestart + 1 &&
                h.ConsoleHider.Calls[h.ConsoleHider.Calls.Count - 1] == 2102);
            int callsAfterRestart = h.ConsoleHider.Calls.Count;
            c.RefreshLight();
            Check("hide alt restart refresh only new pid", h.ConsoleHider.Calls.Count == callsAfterRestart + 1 &&
                h.ConsoleHider.Calls[h.ConsoleHider.Calls.Count - 1] == 2102);
            c.RefreshBeforeMenu();
            Check("hide alt restart menu only new pid", h.ConsoleHider.Calls[h.ConsoleHider.Calls.Count - 1] == 2102);

            // Остановка: ничего не скрываем, после остановки — no-op.
            int callsBeforeStop = h.ConsoleHider.Calls.Count;
            Check("hide alt stop runs", h.RunOp(delegate { return c.TryStopBypass(); }));
            Check("hide alt stop no hider call", h.ConsoleHider.Calls.Count == callsBeforeStop);
            c.RefreshLight();
            c.RefreshLight(true);
            c.RefreshBeforeMenu();
            Check("hide alt after stop no hider call", h.ConsoleHider.Calls.Count == callsBeforeStop &&
                c.State.Processes.Count == 0);
            // Тот же PID, но другой процесс (другое время старта) — уже чужой, не трогаем.
            h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 2102, new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
            c.RefreshLight();
            c.RefreshLight(true);
            c.RefreshBeforeMenu();
            Check("hide alt foreign same pid not touched", h.ConsoleHider.Calls.Count == callsBeforeStop,
                "calls=" + h.ConsoleHider.Calls.Count + " before=" + callsBeforeStop);
            h.Processes.Processes.Clear();

            // --- Движок не запустился / нет процесса — hider не вызывается.
            Harness hFail = new Harness(tmp, "hide-fail");
            hFail.SaveSettings("general.bat");
            hFail.AutoRunProbe = false;
            hFail.Engine.Handler = delegate { return FakeEngineHost.NotStarted("fake launch error"); };
            AppController cfail = hFail.MakeController();
            Check("hide fail launch completes", hFail.RunOp(delegate { return cfail.TryStartLaunchAlt(); }));
            cfail.RefreshLight();
            cfail.RefreshBeforeMenu();
            Check("hide fail no hider call", hFail.ConsoleHider.Calls.Count == 0 && cfail.State.Processes.Count == 0);

            // --- Чужой ручной обход (не запускался треем, нет active.json) — не трогаем.
            Harness hForeign = new Harness(tmp, "hide-foreign");
            hForeign.SaveSettings("general.bat");
            hForeign.AutoRunProbe = false;
            hForeign.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 2201));
            AppController cforeign = hForeign.MakeController();
            cforeign.RefreshLight();
            cforeign.RefreshLight(true);
            cforeign.RefreshBeforeMenu();
            Check("hide foreign manual not touched", hForeign.ConsoleHider.Calls.Count == 0 &&
                cforeign.State.BypassKind == BypassKind.RunningManual && cforeign.State.ClaimedConfig == "",
                "calls=" + hForeign.ConsoleHider.Calls.Count + " kind=" + cforeign.State.BypassKind);

            // --- Служба zapret — не трогаем.
            Harness hService = new Harness(tmp, "hide-service");
            hService.SaveSettings("general.bat");
            hService.AutoRunProbe = false;
            hService.Services.SetProcessService("zapret", 2301, "Running");
            hService.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 2301));
            AppController cservice = hService.MakeController();
            cservice.RefreshLight();
            cservice.RefreshLight(true);
            cservice.RefreshBeforeMenu();
            Check("hide service not touched", hService.ConsoleHider.Calls.Count == 0 &&
                cservice.State.BypassKind == BypassKind.ServiceManaged,
                "calls=" + hService.ConsoleHider.Calls.Count + " kind=" + cservice.State.BypassKind);

            // --- Конфликт (два ручных процесса) — не трогаем.
            Harness hConflict = new Harness(tmp, "hide-conflict");
            hConflict.SaveSettings("general.bat");
            hConflict.AutoRunProbe = false;
            hConflict.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 2351));
            hConflict.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 2352));
            AppController cconflict = hConflict.MakeController();
            cconflict.RefreshLight();
            cconflict.RefreshBeforeMenu();
            Check("hide conflict not touched", hConflict.ConsoleHider.Calls.Count == 0 &&
                cconflict.State.BypassKind == BypassKind.Conflict,
                "calls=" + hConflict.ConsoleHider.Calls.Count + " kind=" + cconflict.State.BypassKind);

            // --- Автоподбор (комбинированный): скрывается PID победителя.
            Harness hAuto = new Harness(tmp, "hide-auto");
            hAuto.SaveSettings("general.bat");
            hAuto.AutoRunProbe = false;
            ScriptedAuto auto = new ScriptedAuto(hAuto);
            auto.AutoWinner = "general.bat";
            auto.NextPid = 2501;
            hAuto.Engine.Handler = auto.Handle;
            ProbeByConfig(hAuto, null, ProbeFixtures.Ok());
            AppController cauto = hAuto.MakeController();
            Check("hide autoselect runs", hAuto.RunOp(delegate { return cauto.TryAutoSelect(); }));
            Check("hide autoselect hides winner pid", hAuto.LastOutcome != null && hAuto.LastOutcome.IsSuccess &&
                cauto.State.ClaimedConfig == "general.bat" &&
                hAuto.ConsoleHider.Calls.Count == 1 && hAuto.ConsoleHider.Calls[0] == 2501,
                "calls=" + string.Join(",", hAuto.ConsoleHider.Calls.Select(p => p.ToString()).ToArray()) +
                " claim=" + cauto.State.ClaimedConfig);
            int autoCalls = hAuto.ConsoleHider.Calls.Count;
            cauto.RefreshLight();
            Check("hide autoselect refresh repeats", hAuto.ConsoleHider.Calls.Count == autoCalls + 1 &&
                hAuto.ConsoleHider.Calls[hAuto.ConsoleHider.Calls.Count - 1] == 2501);

            // --- Автозапуск при старте: скрывается PID запущенного обхода.
            Harness hStartup = new Harness(tmp, "hide-startup");
            hStartup.SaveSettings("general.bat");
            hStartup.AutoRunProbe = false;
            hStartup.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            hStartup.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (JoinArgs(args) == JoinArgs(EngineCommands.LaunchAlt(hStartup.ZapretDir, "general.bat")))
                {
                    hStartup.Processes.Processes.Clear();
                    hStartup.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 2601));
                    WriteLastChoiceFile(hStartup, "general.bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            AppController cstartup = hStartup.MakeController();
            Check("hide startup runs", cstartup.TryStartupAutoFlow() && hStartup.WaitIdle());
            Check("hide startup hides launched pid", cstartup.State.ClaimedConfig == "general.bat" &&
                hStartup.ConsoleHider.Calls.Count == 1 && hStartup.ConsoleHider.Calls[0] == 2601,
                "calls=" + string.Join(",", hStartup.ConsoleHider.Calls.Select(p => p.ToString()).ToArray()));

            // --- Цепочка: скрывается PID обхода, запущенного цепочкой.
            Harness hChain = new Harness(tmp, "hide-chain");
            hChain.SaveSettings("general.bat");
            hChain.AutoRunProbe = false;
            hChain.Flowseal = new FakeFlowsealUpdateService();
            hChain.SelfUpdate = new FakeSelfUpdateService();
            AppController cchain = hChain.MakeController();
            hChain.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            hChain.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (JoinArgs(args) == JoinArgs(EngineCommands.LaunchAlt(hChain.ZapretDir, "general.bat")))
                {
                    hChain.Processes.Processes.Clear();
                    hChain.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 2701));
                    WriteLastChoiceFile(hChain, "general.bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            Check("hide chain runs", hChain.RunOp(delegate { return cchain.TryRunChain(); }));
            Check("hide chain hides launched pid", hChain.LastOutcome != null && hChain.LastOutcome.IsSuccess &&
                cchain.State.ClaimedConfig == "general.bat" &&
                hChain.ConsoleHider.Calls.Count == 1 && hChain.ConsoleHider.Calls[0] == 2701,
                "calls=" + string.Join(",", hChain.ConsoleHider.Calls.Select(p => p.ToString()).ToArray()) +
                " claim=" + cchain.State.ClaimedConfig);

            // --- Трей: запуск Start/AutoSelect из меню/контроллера не показывает StatusForm.
            Harness hTray = new Harness(tmp, "hide-tray");
            hTray.SaveSettings("general.bat");
            hTray.AutoRunProbe = false;
            hTray.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            hTray.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (JoinArgs(args) == JoinArgs(EngineCommands.LaunchAlt(hTray.ZapretDir, "general.bat")))
                {
                    hTray.Processes.Processes.Clear();
                    hTray.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 3101));
                    WriteLastChoiceFile(hTray, "general.bat");
                    return FakeEngineHost.Result(0);
                }
                if (JoinArgs(args) == JoinArgs(EngineCommands.AutoSelect(hTray.ZapretDir)))
                {
                    hTray.Processes.Processes.Clear();
                    hTray.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 3102));
                    WriteLastChoiceFile(hTray, "general.bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            AppController ctray = hTray.MakeController();
            TrayAppContext tray = null;
            try
            {
                tray = new TrayAppContext(ctray, new StartupArguments());
                FieldInfo statusField = typeof(TrayAppContext).GetField("_statusForm", BindingFlags.Instance | BindingFlags.NonPublic);
                StatusForm form = statusField == null ? null : statusField.GetValue(tray) as StatusForm;
                Check("hide tray status initially hidden", form != null && !form.Visible);
                MethodInfo confirmStart = typeof(TrayAppContext).GetMethod("ConfirmAndStart", BindingFlags.Instance | BindingFlags.NonPublic);
                hTray.Completed.Reset();
                hTray.LastOutcome = null;
                Check("hide tray start handler found", confirmStart != null);
                if (confirmStart != null) confirmStart.Invoke(tray, new object[0]);
                Check("hide tray start completes", hTray.Completed.Wait(7000) && hTray.WaitIdle());
                Check("hide tray start status hidden and pid hidden", form != null && !form.Visible &&
                    ctray.State.ClaimedConfig == "general.bat" && hTray.ConsoleHider.Calls.Contains(3101),
                    "visible=" + (form != null && form.Visible) + " calls=" + string.Join(",", hTray.ConsoleHider.Calls.Select(p => p.ToString()).ToArray()));
                hTray.Completed.Reset();
                hTray.LastOutcome = null;
                Check("hide tray autoselect starts", ctray.TryAutoSelect());
                Check("hide tray autoselect completes", hTray.Completed.Wait(7000) && hTray.WaitIdle());
                Check("hide tray autoselect status hidden and pid hidden", form != null && !form.Visible &&
                    hTray.ConsoleHider.Calls.Contains(3102) &&
                    hTray.LastOutcome != null && hTray.LastOutcome.IsSuccess,
                    "visible=" + (form != null && form.Visible) + " calls=" + string.Join(",", hTray.ConsoleHider.Calls.Select(p => p.ToString()).ToArray()) +
                    " outcome=" + (hTray.LastOutcome == null ? "null" : hTray.LastOutcome.Title));
            }
            finally
            {
                if (tray != null)
                {
                    try { tray.Dispose(); }
                    catch (Exception) { }
                }
            }
        }
    }
}
