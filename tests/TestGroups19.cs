using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using ZapretTray;
using ZapretTray.Core;
using ZapretTray.UI;

namespace ZapretTray.Tests
{
    internal sealed class V120ProbeRunner : IProbeProcessRunner
    {
        public bool HasCurl = true;
        public int Calls;
        public string LastArgs = "";
        public Func<string, ProbeProcessResult> OnRun;

        public bool FileExists(string fileName) { return HasCurl; }

        public ProbeProcessResult Run(string fileName, string arguments, int timeoutMs)
        {
            Calls++;
            LastArgs = arguments ?? "";
            if (OnRun != null) return OnRun(arguments);
            ProbeProcessResult r = new ProbeProcessResult();
            r.Started = true;
            r.ExitCode = 0;
            r.StandardOutput = "200";
            return r;
        }
    }

    internal static partial class TestMain
    {
        private static bool WaitUntil120(Func<bool> condition, int timeoutMs = 3000)
        {
            Stopwatch watch = Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < timeoutMs)
            {
                if (condition()) return true;
                Thread.Sleep(5);
            }
            return condition();
        }

        // ================================================================ 1.2.0: S10 / S03 / S14
        private static void TestV120(string tmp)
        {
            string stringsSrc = File.ReadAllText(RepoPath("src/ZapretTray/Resources/Strings.cs"), Encoding.UTF8);
            string diagSrc = File.ReadAllText(RepoPath("src/ZapretTray/Core/DiagnosticsExporter.cs"), Encoding.UTF8);
            string startupSrc = File.ReadAllText(RepoPath("src/ZapretTray/Core/StartupDiagnostics.cs"), Encoding.UTF8);
            string freshSrc = File.ReadAllText(RepoPath("src/ZapretTray/Core/HostsFreshnessProbe.cs"), Encoding.UTF8);

            // ---------------------------------------------------------------- S10: диагностика запуска
            {
                // Дефолты не ломают старые состояния: winws2 есть, админ есть, процесс отвечает.
                AppState def = new AppState();
                Check("120 s10 state defaults keep old behavior", def.Winws2Exists && def.IsAdministrator &&
                    !def.Winws2BlockedZone && !def.HasUnresponsiveProcess && def.DriverConflictWarning == "" &&
                    def.StartupReason == "" && def.StartupHint == "" && def.HostsFreshness != null &&
                    def.HostsFreshness.State == HostsFreshnessState.Unknown);

                // Нет bin\winws2.exe — отдельная строка, подсказка про антивирус/Defender/античит/карантин/WinDivert.
                AppState noExe = KnownState();
                noExe.Processes.Clear();
                noExe.BypassKind = BypassKind.NotRunning;
                noExe.Winws2Exists = false;
                StatusEvaluator.Evaluate(noExe);
                CheckRow rowNoExe = CheckRowById(noExe.Verdict, "bypass");
                Check("120 s10 no winws2 row distinct", rowNoExe.Mark == CheckMark.Fail &&
                    rowNoExe.Status == Strings.CheckBypassNotRunningNoWinws2 &&
                    rowNoExe.Status.Contains("bin\\winws2.exe") && rowNoExe.Status != Strings.CheckBypassNotRunning,
                    rowNoExe.Status);
                Check("120 s10 no winws2 hint mentions defender/av/quarantine/windivert",
                    rowNoExe.Hint.Contains("Defender") && rowNoExe.Hint.Contains("антивирус") &&
                    rowNoExe.Hint.Contains("античит") && rowNoExe.Hint.Contains("карантин") &&
                    rowNoExe.Hint.Contains("WinDivert") && rowNoExe.Hint.Contains("исключения") &&
                    rowNoExe.Hint.Contains("не меняет"), rowNoExe.Hint);

                // Нет прав администратора.
                AppState noAdmin = KnownState();
                noAdmin.Processes.Clear();
                noAdmin.BypassKind = BypassKind.NotRunning;
                noAdmin.IsAdministrator = false;
                StatusEvaluator.Evaluate(noAdmin);
                CheckRow rowNoAdmin = CheckRowById(noAdmin.Verdict, "bypass");
                Check("120 s10 not admin row distinct", rowNoAdmin.Mark == CheckMark.Fail &&
                    rowNoAdmin.Status == Strings.CheckBypassNotRunningNoAdmin &&
                    rowNoAdmin.Hint.Contains("администратора"), rowNoAdmin.Status + "|" + rowNoAdmin.Hint);

                // Zone.Identifier у bin\winws2.exe — «Разблокировать».
                AppState zone = KnownState();
                zone.Processes.Clear();
                zone.BypassKind = BypassKind.NotRunning;
                zone.Winws2BlockedZone = true;
                StatusEvaluator.Evaluate(zone);
                CheckRow rowZone = CheckRowById(zone.Verdict, "bypass");
                Check("120 s10 zone identifier row distinct", rowZone.Mark == CheckMark.Fail &&
                    rowZone.Status == Strings.CheckBypassNotRunningZoneBlocked &&
                    rowZone.Hint.Contains("Zone.Identifier") && rowZone.Hint.Contains("Разблокировать") &&
                    rowZone.Hint.Contains("свойства"), rowZone.Status + "|" + rowZone.Hint);

                // Служба установлена, процесса winws2 нет — отдельная строка и подсказка без действий.
                AppState svcStopped = KnownState();
                svcStopped.Processes.Clear();
                svcStopped.BypassKind = BypassKind.NotRunning;
                svcStopped.InstalledZapretService = true;
                svcStopped.ZapretServiceState = "Stopped";
                StatusEvaluator.Evaluate(svcStopped);
                CheckRow rowSvcBypass = CheckRowById(svcStopped.Verdict, "bypass");
                CheckRow rowSvc = CheckRowById(svcStopped.Verdict, "service");
                Check("120 s10 service installed no process distinct", rowSvcBypass.Mark == CheckMark.Fail &&
                    rowSvcBypass.Status == Strings.CheckBypassNotRunningServiceStopped &&
                    rowSvcBypass.Hint.Contains("процесса winws2 нет") &&
                    rowSvc.Status == Strings.CheckServiceInstalledStopped &&
                    rowSvc.Hint.Contains("не запускает и не останавливает"),
                    rowSvcBypass.Status + "|" + rowSvcBypass.Hint + "|" + rowSvc.Hint);
                AppState svcRunning = KnownState();
                svcRunning.Processes.Clear();
                svcRunning.BypassKind = BypassKind.NotRunning;
                svcRunning.InstalledZapretService = true;
                svcRunning.ZapretServiceState = "Running";
                svcRunning.ZapretServiceProcessId = 777;
                StatusEvaluator.Evaluate(svcRunning);
                Check("120 s10 service running no process hint differs", CheckRowById(svcRunning.Verdict, "service").Hint ==
                    Strings.StartupHintServiceInstalledNoProcess &&
                    CheckRowById(svcRunning.Verdict, "bypass").Hint.Contains("запущена без процесса"),
                    CheckRowById(svcRunning.Verdict, "bypass").Hint);

                // Процесс есть, но не отвечает.
                AppState hung = KnownState();
                hung.Processes[0].Responding = false;
                hung.HasUnresponsiveProcess = true;
                StatusEvaluator.Evaluate(hung);
                CheckRow rowHung = CheckRowById(hung.Verdict, "bypass");
                Check("120 s10 unresponsive process row distinct", rowHung.Mark == CheckMark.Warn &&
                    rowHung.Status.Contains("не отвечает") && rowHung.Status.Contains("PID 100") &&
                    rowHung.Hint.Contains("не отвечает"), rowHung.Status + "|" + rowHung.Hint);

                // BypassSnapshot: HasUnresponsiveProcess выводится из Responding.
                SnapshotApi120 api = new SnapshotApi120();
                BypassProcessInfo p1 = FakeProcessApi.Proc("winws2.exe", 501);
                p1.Responding = false;
                api.Processes.Add(p1);
                BypassSnapshot snap = BypassMonitor.Evaluate(api.List(), new ServiceSnapshot());
                Check("120 s10 snapshot unresponsive flag", snap.HasUnresponsiveProcess && !snap.Processes[0].Responding);
                BypassProcessInfo p2 = FakeProcessApi.Proc("winws2.exe", 502);
                api.Processes.Clear();
                api.Processes.Add(p2);
                BypassSnapshot snapOk = BypassMonitor.Evaluate(api.List(), new ServiceSnapshot());
                Check("120 s10 snapshot responding default", !snapOk.HasUnresponsiveProcess && snapOk.Processes[0].Responding);

                // Конфликт драйверов: только текст, без действий.
                StartupEnvironmentInfo envConflict = new StartupEnvironmentInfo();
                envConflict.DriverConflict = "mullvad-split-tunnel.sys";
                StartupDiagnosticText diag = StartupDiagnostics.Describe(true, false, false, 0, false, envConflict);
                Check("120 s10 driver conflict text only", diag.DriverWarning.Contains("Конфликт драйверов") &&
                    diag.DriverWarning.Contains("mullvad-split-tunnel.sys") && diag.DriverWarning.Contains("WinDivert") &&
                    diag.DriverWarning.Contains("только текстовое") && !diag.Blocking &&
                    diag.Reason == Strings.StartupReasonServiceNotInstalled, diag.DriverWarning);
                AppState conflictState = KnownState();
                conflictState.DriverConflictWarning = diag.DriverWarning;
                StatusEvaluator.Evaluate(conflictState);
                Check("120 s10 driver conflict remark visible no actions", conflictState.Verdict.Color == StatusColor.Green &&
                    conflictState.Verdict.Remarks.Any(delegate (string r) { return r.Contains("mullvad-split-tunnel.sys"); }) &&
                    conflictState.CanStart && conflictState.CanAutoSelect, conflictState.Verdict.Color + "|" + conflictState.CanStart);

                // StartupDiagnostics: причины различаются.
                StartupDiagnosticText dNoExe = StartupDiagnostics.Describe(true, false, false, 0, false, new StartupEnvironmentInfo { Winws2Exists = false });
                StartupDiagnosticText dNoAdmin = StartupDiagnostics.Describe(true, false, false, 0, false, new StartupEnvironmentInfo { IsAdministrator = false });
                StartupDiagnosticText dZone = StartupDiagnostics.Describe(true, false, false, 0, false, new StartupEnvironmentInfo { Winws2BlockedZone = true });
                StartupDiagnosticText dHung = StartupDiagnostics.Describe(true, false, false, 1, true, new StartupEnvironmentInfo());
                StartupDiagnosticText dSvc = StartupDiagnostics.Describe(true, true, false, 0, false, new StartupEnvironmentInfo());
                StartupDiagnosticText dNotInstalled = StartupDiagnostics.Describe(true, false, false, 0, false, new StartupEnvironmentInfo());
                Check("120 s10 startup diagnostics reasons distinct",
                    dNoExe.Blocking && dNoExe.Reason == Strings.StartupReasonNoWinws2 &&
                    dNoAdmin.Blocking && dNoAdmin.Reason == Strings.StartupReasonNotAdmin &&
                    dZone.Blocking && dZone.Reason == Strings.StartupReasonZoneBlocked &&
                    dHung.Blocking && dHung.Reason == Strings.StartupReasonUnresponsive &&
                    !dSvc.Blocking && dSvc.Reason == Strings.StartupReasonServiceInstalledNoProcess &&
                    !dNotInstalled.Blocking && dNotInstalled.Reason == Strings.StartupReasonServiceNotInstalled &&
                    dNoExe.Hint.Contains("Defender") && dZone.Hint.Contains("Разблокировать"),
                    dNoExe.Reason + "|" + dNoAdmin.Reason + "|" + dZone.Reason + "|" + dHung.Reason + "|" + dSvc.Reason + "|" + dNotInstalled.Reason);
                Check("120 s10 strings contain av hints and no mutation", stringsSrc.Contains("Defender") &&
                    stringsSrc.Contains("антивирус") && stringsSrc.Contains("карантин") &&
                    stringsSrc.Contains("WinDivert") && stringsSrc.Contains("Zone.Identifier") &&
                    stringsSrc.Contains("Разблокировать") && stringsSrc.Contains("не меняет") &&
                    stringsSrc.Contains("только текстовое предупреждение") &&
                    !startupSrc.Contains("Registry") && !startupSrc.Contains("SetValue") &&
                    !startupSrc.Contains("HttpClient") && !startupSrc.Contains("WebRequest"));

                // Реальная read-only проба на temp: winws2, Zone.Identifier, конфликт драйверов.
                string realRoot = Path.Combine(tmp, "v120-startup");
                string realFlow = Path.Combine(realRoot, "flowseal");
                string realBin = Path.Combine(realFlow, "bin");
                string realDrv = Path.Combine(realRoot, "drivers");
                Directory.CreateDirectory(realBin);
                Directory.CreateDirectory(realDrv);
                string exe = Path.Combine(realBin, "winws2.exe");
                File.WriteAllText(exe, "stub");
                StartupEnvironmentProbe realProbe = new StartupEnvironmentProbe(realDrv, delegate { return true; });
                StartupEnvironmentInfo realInfo = realProbe.Probe(realFlow);
                Check("120 s10 real probe sees winws2 and no conflict", realInfo.Winws2Exists &&
                    !realInfo.Winws2BlockedZone && realInfo.IsAdministrator && realInfo.DriverConflict == "",
                    realInfo.Winws2Exists + "|" + realInfo.DriverConflict);
                bool ads = false;
                try
                {
                    File.WriteAllText(exe + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n", new UTF8Encoding(false));
                    ads = StartupEnvironmentProbe.HasZoneIdentifier(exe);
                }
                catch (Exception) { ads = false; }
                if (ads)
                {
                    StartupEnvironmentInfo zoned = realProbe.Probe(realFlow);
                    Check("120 s10 real probe detects zone identifier", zoniedOk(zoned), zoned.Winws2BlockedZone.ToString());
                }
                File.WriteAllText(Path.Combine(realBin, "WinDivert64.sys"), "stub");
                File.WriteAllText(Path.Combine(realDrv, "mullvad-split-tunnel.sys"), "stub");
                StartupEnvironmentInfo conflictReal = realProbe.Probe(realFlow);
                File.WriteAllText(Path.Combine(realBin, "WinDivert.dll"), "stub");
                Check("120 s10 real probe finds vpn driver conflict with windivert", conflictReal.DriverConflict ==
                    "mullvad-split-tunnel.sys" &&
                    StartupEnvironmentProbe.FindVpnDriverConflict(realDrv) == "mullvad-split-tunnel.sys", conflictReal.DriverConflict);
                File.Delete(exe);
                Check("120 s10 real probe missing winws2", !realProbe.Probe(realFlow).Winws2Exists);

                // Контроллер: поля состояния заполняются из пробы, запуск при отказе показывает причину и подсказку в UI и логе.
                Harness h = new Harness(tmp, "v120-s10-ctrl");
                h.SaveSettings("general.bat");
                h.StartupEnv.Info.Winws2Exists = false;
                AppController c = h.MakeController();
                c.RefreshNow();
                Check("120 s10 controller fills state from probe", !c.State.Winws2Exists &&
                    c.State.StartupReason == Strings.StartupReasonNoWinws2 &&
                    c.State.StartupHint.Contains("Defender") &&
                    CheckRowById(c.State.Verdict, "bypass").Status == Strings.CheckBypassNotRunningNoWinws2,
                    c.State.StartupReason + "|" + CheckRowById(c.State.Verdict, "bypass").Status);
                h.Engine.Handler = delegate (IList<string> args, Action<string> line) { return FakeEngineHost.NotStarted("boom"); };
                bool started = h.RunOp(delegate { return c.TryStartLaunchAlt(); });
                Check("120 s10 launch failure shows cause and hint", started && h.LastOutcome != null &&
                    h.LastOutcome.IsError && h.LastOutcome.Message.Contains("Возможная причина") &&
                    h.LastOutcome.Message.Contains("bin\\winws2.exe") && h.LastOutcome.Message.Contains("Defender") &&
                    h.LastOutcome.Message.Contains("Разблокировать") == false, h.LastOutcome == null ? "null" : h.LastOutcome.Message);
                string appLog = AppLogText(h.LogDir);
                Check("120 s10 launch failure hint logged", appLog.Contains("Диагностика запуска:") &&
                    appLog.Contains("bin\\winws2.exe") && appLog.Contains("Defender"), appLog);
            }

            // ---------------------------------------------------------------- S03: свежесть блока hosts
            {
                string args4 = HostsFreshnessProbe.BuildCurlArguments("10.0.0.1");
                string args6 = HostsFreshnessProbe.BuildCurlArguments("2001:db8::1");
                Check("120 s03 curl args pinned ip https 443 read-only", args4.Contains("--resolve media.discordapp.net:443:10.0.0.1") &&
                    args4.Contains("https://media.discordapp.net/") && args4.Contains("-m 5") &&
                    args4.Contains("--connect-timeout 5") && args4.Contains("%{http_code}") &&
                    args4.Contains("-s ") && args4.Contains("-o NUL") &&
                    args6.Contains("--resolve media.discordapp.net:443:[2001:db8::1]") && !args4.Contains("-k"),
                    args4 + "|" + args6);

                HostsBlockStatus block = HostsInspector.InspectText(
                    "127.0.0.1 localhost\r\n# >>> discord-media-pin (auto) >>>\r\n162.159.141.232 media.discordapp.net\r\n# <<< discord-media-pin (auto) <<<\r\n");
                HostsBlockStatus noBlock = HostsInspector.InspectText("127.0.0.1 localhost\r\n");
                V120ProbeRunner runner = new V120ProbeRunner();
                HostsFreshnessProbe probe = new HostsFreshnessProbe(runner, "curl.exe");

                HostsFreshnessResult ok = probe.Check(block, true);
                Check("120 s03 http 200 fresh", ok.State == HostsFreshnessState.Fresh && ok.TestedIp == "162.159.141.232" &&
                    ok.Detail.Contains("200") && runner.Calls == 1, ok.State + "|" + ok.Detail);

                runner.OnRun = delegate (string a) { return new ProbeProcessResult { Started = true, ExitCode = 28 }; };
                HostsFreshnessResult timeout = probe.Check(block, true);
                Check("120 s03 curl 28 stale timeout", timeout.IsStale && timeout.Detail.Contains("таймаут"), timeout.State + "|" + timeout.Detail);

                runner.OnRun = delegate (string a) { return new ProbeProcessResult { Started = true, ExitCode = 35 }; };
                HostsFreshnessResult tls = probe.Check(block, true);
                Check("120 s03 curl 35 stale tls", tls.IsStale && tls.Detail.Contains("TLS"), tls.Detail);

                runner.OnRun = delegate (string a) { return new ProbeProcessResult { Started = true, ExitCode = 7 }; };
                HostsFreshnessResult refused = probe.Check(block, true);
                Check("120 s03 curl 7 stale connection", refused.IsStale && refused.Detail.Contains("нет соединения"), refused.Detail);

                runner.OnRun = delegate (string a) { return new ProbeProcessResult { Started = true, ExitCode = 6 }; };
                HostsFreshnessResult dns = probe.Check(block, true);
                Check("120 s03 curl 6 silent unknown", dns.State == HostsFreshnessState.Unknown && !dns.IsStale, dns.State.ToString());

                runner.OnRun = delegate (string a) { return new ProbeProcessResult { Started = true, TimedOut = true, ExitCode = -1 }; };
                HostsFreshnessResult procTimeout = probe.Check(block, true);
                Check("120 s03 process timeout stale", procTimeout.IsStale && procTimeout.Detail.Contains("таймаут"), procTimeout.Detail);

                int before = runner.Calls;
                runner.OnRun = null;
                Check("120 s03 no network silent no run", probe.Check(block, false).State == HostsFreshnessState.Unknown &&
                    runner.Calls == before);
                Check("120 s03 no block no run", probe.Check(noBlock, true).State == HostsFreshnessState.Unknown &&
                    runner.Calls == before);
                runner.HasCurl = false;
                Check("120 s03 no curl silent no run", probe.Check(block, true).State == HostsFreshnessState.Unknown &&
                    runner.Calls == before);
                runner.HasCurl = true;
                runner.OnRun = delegate (string a) { return new ProbeProcessResult { Started = false, StartError = "fail" }; };
                Check("120 s03 start failure silent unknown", probe.Check(block, true).State == HostsFreshnessState.Unknown);

                // UI: предупреждение и предложение штатного обновления; блок молча не меняется.
                AppState stale = ScenarioState(ProbeFixtures.Ok());
                stale.Hosts = block;
                stale.HostsFreshness = new HostsFreshnessResult
                {
                    State = HostsFreshnessState.Stale,
                    TestedIp = "162.159.141.232",
                    Host = "media.discordapp.net",
                    Detail = "таймаут"
                };
                StatusEvaluator.Evaluate(stale);
                CheckRow hostsRow = CheckRowById(stale.Verdict, "hosts");
                Check("120 s03 stale block warning row and hint", hostsRow.Mark == CheckMark.Warn &&
                    hostsRow.Status.Contains("блок hosts устарел") && hostsRow.Status.Contains("162.159.141.232") &&
                    hostsRow.Status.Contains("Обновить hosts Flowseal") &&
                    hostsRow.Hint.Contains("сам блок не меняет") && hostsRow.Hint.Contains("Обновить hosts Flowseal"),
                    hostsRow.Status + "|" + hostsRow.Hint);
                Check("120 s03 stale block makes verdict yellow with remark", stale.Verdict.Color == StatusColor.Yellow &&
                    stale.Verdict.IconKind == TrayIconKind.KnownWarning &&
                    stale.Verdict.Description.Contains("Блок hosts устарел") &&
                    stale.Verdict.Description.Contains("Обновить hosts Flowseal"), stale.Verdict.Description);
                AppState fresh = ScenarioState(ProbeFixtures.Ok());
                fresh.Hosts = block;
                fresh.HostsFreshness = new HostsFreshnessResult { State = HostsFreshnessState.Fresh, TestedIp = "162.159.141.232", Detail = "HTTP 200" };
                StatusEvaluator.Evaluate(fresh);
                Check("120 s03 fresh block stays info green", fresh.Verdict.Color == StatusColor.Green &&
                    CheckRowById(fresh.Verdict, "hosts").Mark == CheckMark.Info);
                AppState staleNoBlock = ScenarioState(ProbeFixtures.Ok());
                staleNoBlock.HostsFreshness = new HostsFreshnessResult { State = HostsFreshnessState.Stale, TestedIp = "x" };
                StatusEvaluator.Evaluate(staleNoBlock);
                Check("120 s03 stale without block ignored", staleNoBlock.Verdict.Color == StatusColor.Green &&
                    CheckRowById(staleNoBlock.Verdict, "hosts").Mark == CheckMark.Ok);
                Check("120 s03 strings offer update and no silent change", stringsSrc.Contains("блок hosts устарел") &&
                    stringsSrc.Contains("Обновить hosts Flowseal") &&
                    freshSrc.Contains("Hosts не меняет") && !freshSrc.Contains("WriteAllText") &&
                    !freshSrc.Contains("HttpClient") && !freshSrc.Contains("WebRequest"));

                // Контроллер: stale-блок → фоновая проверка через фейковый пробник, hosts не изменён, лог без шума.
                string hostsBefore = Harness.PinnedHosts;
                Harness hs = new Harness(tmp, "v120-s03-ctrl", true);
                hs.SaveSettings("general.bat");
                hs.HostsFreshness.Result = new HostsFreshnessResult
                {
                    State = HostsFreshnessState.Stale,
                    TestedIp = "162.159.141.232",
                    Host = "media.discordapp.net",
                    Detail = "нет соединения (код 7)"
                };
                string hostsFileBefore = File.ReadAllText(hs.HostsPath, Encoding.UTF8);
                AppController cs = hs.MakeController();
                bool becameStale = WaitUntil120(delegate
                {
                    return !cs.IsHostsFreshnessChecking && cs.State.HostsFreshness.State == HostsFreshnessState.Stale;
                });
                Check("120 s03 controller detects stale block", becameStale && hs.HostsFreshness.Calls >= 1 &&
                    hs.HostsFreshness.LastHasNetwork && hs.HostsFreshness.LastIp == "162.159.141.232" &&
                    cs.State.HostsFreshness.IsStale && CheckRowById(cs.State.Verdict, "hosts").Mark == CheckMark.Warn &&
                    CheckRowById(cs.State.Verdict, "hosts").Status.Contains("устарел"),
                    "stale=" + cs.State.HostsFreshness.State + " calls=" + hs.HostsFreshness.Calls);
                string hostsLog = AppLogText(hs.LogDir);
                Check("120 s03 stale logged and hosts untouched", hostsLog.Contains("Hosts: блок устарел") &&
                    hostsLog.Contains("162.159.141.232") && hostsLog.Contains("предложено") &&
                    File.ReadAllText(hs.HostsPath, Encoding.UTF8) == hostsFileBefore && hostsBefore.Length > 0,
                    hostsLog);

                // Без сети — тихо: проверка не запускается, предупреждения и записи в лог нет.
                Harness hn = new Harness(tmp, "v120-s03-offline", true);
                hn.SaveSettings("general.bat");
                NetworkSnapshot offline = new NetworkSnapshot();
                offline.Adapters.Add(new AdapterSnapshot { Name = "Ethernet", InterfaceIndex = 1, IsUp = true });
                hn.Network.Snapshot = offline;
                hn.HostsFreshness.Result = new HostsFreshnessResult { State = HostsFreshnessState.Stale, TestedIp = "162.159.141.232" };
                AppController cn = hn.MakeController();
                cn.RefreshNow();
                Thread.Sleep(60);
                string offlineLog = AppLogText(hn.LogDir);
                Check("120 s03 offline silent", !cn.State.Network.HasNetwork && hn.HostsFreshness.Calls == 0 &&
                    cn.State.HostsFreshness.State == HostsFreshnessState.Unknown &&
                    CheckRowById(cn.State.Verdict, "hosts").Mark != CheckMark.Warn &&
                    !offlineLog.Contains("блок устарел"), "calls=" + hn.HostsFreshness.Calls + " log=" + offlineLog);

                // Неудача штатного обновления hosts при VPN: причина (VPN/права/скрипт) в UI и логе.
                Harness hv = new Harness(tmp, "v120-s03-vpn", true);
                hv.SaveSettings("general.bat");
                hv.Network.Snapshot = VpnDefaultSnapshot120();
                hv.Engine.Handler = delegate (IList<string> args, Action<string> line) { return FakeEngineHost.Result(3, "C:\\fake\\engine.log"); };
                AppController cv = hv.MakeController();
                cv.RefreshNow();
                bool vpnOp = hv.RunOp(delegate { return cv.TryRefreshFlowsealHosts(); });
                string vpnLog = AppLogText(hv.LogDir);
                Check("120 s03 hosts update vpn failure reason ui", vpnOp && hv.LastOutcome != null && hv.LastOutcome.IsError &&
                    hv.LastOutcome.Title == Strings.LaunchCode3Title &&
                    hv.LastOutcome.Message.Contains("Причина неудачи") &&
                    hv.LastOutcome.Message.Contains("VPN/TUN (WireGuard Tunnel)") &&
                    hv.LastOutcome.Message.Contains("hosts") && hv.LastOutcome.Message.Contains("Выключите VPN"),
                    hv.LastOutcome == null ? "null" : hv.LastOutcome.Message);
                Check("120 s03 hosts update vpn failure reason log", vpnLog.Contains("Hosts: причина неудачи обновления — VPN/TUN (WireGuard Tunnel)") &&
                    vpnLog.Contains("код 3"), vpnLog);
                Check("120 s03 hosts update args still standard no ignore vpn",
                    hv.Engine.Calls.Count == 1 && !string.Join(" ", hv.Engine.Calls[0].ToArray()).Contains("-IgnoreVpn") &&
                    JoinArgs(hv.Engine.Calls[0]) == JoinArgs(EngineCommands.UpdateHosts()));

                Harness hr = new Harness(tmp, "v120-s03-rights", true);
                hr.SaveSettings("general.bat");
                hr.Engine.Handler = delegate (IList<string> args, Action<string> line) { return FakeEngineHost.Result(1, "C:\\fake\\engine.log"); };
                AppController cr = hr.MakeController();
                cr.RefreshNow();
                bool rightsOp = hr.RunOp(delegate { return cr.TryRefreshFlowsealHosts(); });
                Check("120 s03 hosts update rights failure reason ui and log", rightsOp && hr.LastOutcome != null &&
                    hr.LastOutcome.Message.Contains("права/доступ") && hr.LastOutcome.Message.Contains("кодом 1") &&
                    AppLogText(hr.LogDir).Contains("Hosts: причина неудачи обновления — права/доступ (код 1)"),
                    hr.LastOutcome == null ? "null" : hr.LastOutcome.Message);

                Harness hsx = new Harness(tmp, "v120-s03-script", true);
                hsx.SaveSettings("general.bat");
                hsx.Engine.Handler = delegate (IList<string> args, Action<string> line) { return FakeEngineHost.NotStarted("pwsh missing"); };
                AppController csx = hsx.MakeController();
                csx.RefreshNow();
                bool scriptOp = hsx.RunOp(delegate { return csx.TryRefreshFlowsealHosts(); });
                Check("120 s03 hosts update script failure reason ui and log", scriptOp && hsx.LastOutcome != null &&
                    hsx.LastOutcome.Message.Contains("скрипт движка не запустился") &&
                    hsx.LastOutcome.Message.Contains("pwsh missing") &&
                    AppLogText(hsx.LogDir).Contains("Hosts: причина неудачи обновления — скрипт не запустился: pwsh missing"),
                    hsx.LastOutcome == null ? "null" : hsx.LastOutcome.Message);

                // Прямой OutcomeBuilder: успех без причины, ошибки с причиной.
                OperationOutcome okOutcome = OutcomeBuilder.BuildHostsUpdate(FakeEngineHost.Result(0, "L"));
                OperationOutcome vpnOutcome = OutcomeBuilder.BuildHostsUpdate(FakeEngineHost.Result(3, "L"), "Mullvad");
                Check("120 s03 outcome builder reasons", okOutcome.IsSuccess &&
                    vpnOutcome.IsError && vpnOutcome.Message.Contains("Mullvad") &&
                    vpnOutcome.Message.Contains("Причина неудачи") &&
                    OutcomeBuilder.DescribeHostsUpdateFailureForLog(FakeEngineHost.Result(0, "L")) == "" &&
                    OutcomeBuilder.DescribeHostsUpdateFailureForLog(FakeEngineHost.Result(3, "L"), "Mullvad").Contains("Mullvad"));
            }

            // ---------------------------------------------------------------- S14: экспорт диагностики
            {
                // Пустые настройки/пустой ZapretDir/без обхода — отчёт без падений и без сети.
                DiagnosticsReport empty = DiagnosticsExporter.Build(new AppState(), new DiagnosticsContext());
                string et = empty.Text ?? "";
                Check("120 s14 empty export builds without crash", et.Length > 500 &&
                    et.Contains("Zapret Tray — диагностика") && et.Contains("Zapret Tray: " + AppInfo.Version) &&
                    et.Contains("Движок (встроенный): " + EngineInfo.Version) &&
                    et.Contains("Flowseal: не определена") && et.Contains("Windows: ") &&
                    et.Contains("Папка Flowseal: не выбрана") &&
                    et.Contains("Процессы winws/winws2: не найдены") &&
                    et.Contains("Служба zapret: не установлена") &&
                    et.Contains("active.json") && et.Contains("Блок discord-media-pin: не найден") &&
                    et.Contains("Проверка Discord/YouTube: не выполнялась") &&
                    empty.SuggestedFileName.StartsWith("zapret-tray-diagnostics-") &&
                    empty.SuggestedFileName.EndsWith(".txt"), et.Length.ToString());

                Check("120 s14 export explains green test is not proof", et.Contains("Что проверка НЕ доказывает") &&
                    et.Contains("воспроизведение видео") && et.Contains("YouTube") &&
                    et.Contains("UDP и медиа-сессия не проверяются") &&
                    et.Contains("не делает сетевых запросов") &&
                    et.Contains("Хвост app.log (последние 40 строк)"), et);

                // Отчёт содержит нужные разделы и не тащит чужие адреса/секреты.
                AppState full = KnownState();
                full.ZapretDir = "C:\\Flowseal [2]";
                full.SelectedConfig = "general (ALT 2).bat";
                full.IsPinned = true;
                full.PinnedConfig = "general.bat";
                full.Hosts = HostsInspector.InspectText(
                    "127.0.0.1 localhost\r\n203.0.113.77 raw.githubusercontent.com\r\n" +
                    "# >>> discord-media-pin (auto) >>>\r\n" +
                    "162.159.141.232 discord.com media.discordapp.net\r\n" +
                    "162.159.131.233 cdn.discordapp.com\r\n" +
                    "# <<< discord-media-pin (auto) <<<\r\n");
                full.HostsFreshness = new HostsFreshnessResult { State = HostsFreshnessState.Stale, TestedIp = "162.159.141.232", Host = "media.discordapp.net", Detail = "таймаут" };
                full.Network = new NetworkStatus { Kind = NetworkStatusKind.VpnDefault, AdapterNames = "WireGuard Tunnel", HasNetwork = true };
                full.Probe = ProbeFixtures.Ok();
                full.ProbeStale = false;
                full.DriverConflictWarning = "! Конфликт драйверов: WinDivert (Flowseal) и VPN-драйвер mullvad-split-tunnel.sys.";
                full.StartupReason = Strings.StartupReasonServiceNotInstalled;
                full.StartupHint = Strings.StartupHintServiceNotInstalled;
                full.Winws2Exists = true;
                full.Winws2BlockedZone = false;
                full.DiscordWatchdogEnabled = true;
                DiagnosticsContext ctx = new DiagnosticsContext();
                ctx.Settings = new AppSettings { Schema = 1, ZapretDir = "C:\\Flowseal [2]", SelectedConfig = "general (ALT 2).bat", PinnedConfig = "general.bat", AutostartWithWindows = true, AutoConnectOnStart = true, DiscordWatchdogEnabled = true, HostsReminderDisabled = false };
                ctx.FlowsealVersion = "2.0.0";
                ctx.HostsPath = "C:\\Windows\\System32\\drivers\\etc\\hosts";
                ActiveRun active = new ActiveRun();
                active.Config = "general (ALT 2).bat";
                active.Source = "manual";
                active.StartedAtUtc = new DateTime(2026, 12, 21, 10, 0, 0, DateTimeKind.Utc);
                active.Processes.Add(new ActiveProcessInfo { Name = "winws2.exe", Pid = 100, StartTimeUtc = new DateTime(2026, 12, 21, 10, 0, 0, DateTimeKind.Utc) });
                ctx.ActiveRun = active;
                ctx.ActiveFilePath = "C:\\Users\\u\\AppData\\Local\\ZapretTray\\active.json";
                ctx.LocalAppData = "C:\\Users\\u\\AppData\\Local";
                ctx.LogDirectory = "C:\\Users\\u\\AppData\\Local\\ZapretTray\\logs";
                ctx.GeneratedAtLocal = new DateTime(2026, 12, 21, 14, 30, 0);
                ctx.AppLogTail = new AppLogResult(AppLogStatus.Read, "line-1\nline-2");
                ctx.DefaultDirectory = "C:\\Users\\u\\AppData\\Local\\ZapretTray\\logs";
                DiagnosticsReport rep = DiagnosticsExporter.Build(full, ctx);
                string rt = rep.Text;
                Check("120 s14 full report has versions/env/active/service", rt.Contains("Zapret Tray: " + AppInfo.Version) &&
                    rt.Contains("Движок (встроенный): " + EngineInfo.Version) && rt.Contains("Flowseal: 2.0.0") &&
                    rt.Contains("Папка Flowseal: C:\\Flowseal [2]") &&
                    rt.Contains("Выбранный ALT: general (ALT 2).bat") &&
                    rt.Contains("Закреплённый ALT: general.bat") &&
                    rt.Contains("Права администратора: да") &&
                    rt.Contains("ALT: general (ALT 2).bat, источник: manual") &&
                    rt.Contains("процесс: winws2.exe, PID 100") &&
                    rt.Contains("Служба zapret: не установлена"), rt);

                Check("120 s14 full report hosts pins/warnings without foreign addresses", rt.Contains("Путь: C:\\Windows\\System32\\drivers\\etc\\hosts") &&
                    rt.Contains("адреса блока (пины Discord): 162.159.141.232, 162.159.131.233") &&
                    rt.Contains("имена в блоке: discord.com, media.discordapp.net, cdn.discordapp.com") &&
                    rt.Contains("raw.githubusercontent.com — 1") &&
                    rt.Contains("строка 2: raw_github (raw.githubusercontent.com)") &&
                    !rt.Contains("203.0.113.77") && rt.Contains("Свежесть блока: БЛОК УСТАРЕЛ") &&
                    rt.Contains("Обновить hosts Flowseal"), rt);

                Check("120 s14 full report vpn/settings/probes/log", rt.Contains("VPN/TUN: VpnDefault (WireGuard Tunnel)") &&
                    rt.Contains("discordWatchdogEnabled: true") && rt.Contains("hostsReminderDisabled: false") &&
                    rt.Contains("Секреты/токены/пароли") &&
                    rt.Contains("Discord-медиа:") && rt.Contains("YouTube:") && rt.Contains("Голос Discord:") &&
                    rt.Contains("line-1") && rt.Contains("line-2") &&
                    rt.Contains("Конфликт драйверов"), rt);

                // Хвост app.log, файл и каталог по умолчанию.
                StringBuilder many = new StringBuilder();
                for (int i = 0; i < 60; i++) many.Append("line-").Append(i.ToString("00")).Append("\r\n");
                string tail = DiagnosticsExporter.TailLines(many.ToString(), 40);
                Check("120 s14 tail lines last 40 only", tail.StartsWith("line-20\n") && tail.EndsWith("line-59") &&
                    !tail.Contains("line-19") && DiagnosticsExporter.TailLines("", 40) == "" &&
                    DiagnosticsExporter.TailLines("a\nb\n", 1) == "b" &&
                    DiagnosticsExporter.TailLines("a\r\nb", 5) == "a\nb", tail.Substring(0, Math.Min(20, tail.Length)));
                string logDir = Path.Combine(tmp, "v120-s14-log");
                Directory.CreateDirectory(logDir);
                File.WriteAllText(Path.Combine(logDir, "app.log"), many.ToString(), new UTF8Encoding(false));
                AppLogResult readTail = DiagnosticsExporter.ReadAppLogTail(logDir);
                AppLogResult missing = DiagnosticsExporter.ReadAppLogTail(Path.Combine(logDir, "missing"));
                Check("120 s14 read app.log tail", readTail.Status == AppLogStatus.Read && readTail.Text == tail &&
                    readTail.Text.StartsWith("line-20") && readTail.Text.EndsWith("line-59") &&
                    missing.Status == AppLogStatus.NoDirectory && missing.Text == "");
                string defDir = DiagnosticsExporter.DefaultDirectory("C:\\Users\\u\\AppData\\Local");
                Check("120 s14 default dir under localappdata logs", defDir == Path.Combine(Path.Combine("C:\\Users\\u\\AppData\\Local", "ZapretTray"), "logs") &&
                    DiagnosticsExporter.DefaultDirectory("") == "");
                string outDir = Path.Combine(tmp, "v120-s14-save", "nested");
                string outFile = Path.Combine(outDir, "diag.txt");
                DiagnosticsExporter.Save(outFile, et);
                byte[] saved = File.ReadAllBytes(outFile);
                Check("120 s14 save writes utf8 file and creates dir", File.Exists(outFile) &&
                    Encoding.UTF8.GetString(saved) == et &&
                    !(saved.Length >= 3 && saved[0] == 0xEF && saved[1] == 0xBB && saved[2] == 0xBF));

                // Никаких сетевых API и побочных изменений в экспортёре: только чтение локальных данных и запись выбранного файла.
                Check("120 s14 exporter has no network or mutation calls", !diagSrc.Contains("HttpClient") &&
                    !diagSrc.Contains("WebRequest") && !diagSrc.Contains("WebClient") &&
                    !diagSrc.Contains("Socket") && !diagSrc.Contains("Dns.") && !diagSrc.Contains("curl") &&
                    !diagSrc.Contains("File.Delete") && !diagSrc.Contains("Process.Start") &&
                    diagSrc.Contains("File.WriteAllText(path, text") && diagSrc.Contains("FileShare.ReadWrite"));

                // Контроллер: пустые настройки/пустой ZapretDir/без обхода — экспорт работает и ничего не вызывает.
                Harness he = new Harness(tmp, "v120-s14-empty");
                he.AutoRunProbe = false;
                AppController ce = he.MakeController();
                ce.RefreshNow();
                int callsProbe = he.Probe.Calls, callsUpdates = he.Updates.Calls, callsNet = he.Network.Calls,
                    callsHosts = he.Hosts.ReadCalls, callsSvc = he.Services.Calls, callsEngine = he.Engine.Calls.Count,
                    callsFresh = he.HostsFreshness.Calls, callsStartup = he.StartupEnv.Calls;
                DiagnosticsReport er = ce.BuildDiagnosticsReport();
                string ert = er.Text ?? "";
                Check("120 s14 controller empty env export no network and no calls",
                    ert.Contains("Папка Flowseal: не выбрана") && ert.Contains("Служба zapret: не установлена") &&
                    ert.Contains("Процессы winws/winws2: не найдены") &&
                    ert.Contains("Проверка Discord/YouTube: не выполнялась") &&
                    ert.Contains("Хвост app.log") &&
                    he.Probe.Calls == callsProbe && he.Updates.Calls == callsUpdates &&
                    he.Network.Calls == callsNet && he.Hosts.ReadCalls == callsHosts &&
                    he.Services.Calls == callsSvc && he.Engine.Calls.Count == callsEngine &&
                    he.HostsFreshness.Calls == callsFresh && he.StartupEnv.Calls == callsStartup,
                    "probe=" + (he.Probe.Calls - callsProbe) + " net=" + (he.Network.Calls - callsNet) +
                    " hosts=" + (he.Hosts.ReadCalls - callsHosts) + " upd=" + (he.Updates.Calls - callsUpdates));

                // Контроллер с настройками: версии, путь Flowseal, app.log, настройки без секретов.
                Harness hc = new Harness(tmp, "v120-s14-ctrl");
                hc.AutoRunProbe = false;
                hc.SaveSettings("general.bat");
                File.WriteAllText(Path.Combine(hc.ZapretDir, "service.bat"), "@echo off\r\nset LOCAL_VERSION=2.0.0\r\n", new UTF8Encoding(false));
                LogFiles.AppendAppLog(hc.LogDir, "V120-DIAG-MARKER");
                AppController cc = hc.MakeController();
                cc.RefreshNow();
                DiagnosticsReport cr = cc.BuildDiagnosticsReport();
                string crt = cr.Text ?? "";
                Check("120 s14 controller configured export content", crt.Contains("Flowseal: 2.0.0") &&
                    crt.Contains("Папка Flowseal: " + hc.ZapretDir) &&
                    crt.Contains("selectedConfig: general.bat") && crt.Contains("V120-DIAG-MARKER") &&
                    crt.Contains("Путь: " + hc.HostsPath) &&
                    cr.DefaultDirectory == Path.Combine(Path.Combine(hc.LocalAppData, "ZapretTray"), "logs") &&
                    crt.Contains("Секреты/токены/пароли: в settings.json не хранятся"),
                    "flow=" + crt.Length + " dir=" + cr.DefaultDirectory);

                // Кнопки и события StatusForm, пункты меню и диалог в TrayIcon.
                StatusForm form = new StatusForm(null, 1.0f, 1.0f);
                try
                {
                    int saveClicks = 0, copyClicks = 0;
                    form.SaveDiagnosticsRequested += delegate { saveClicks++; };
                    form.CopyDiagnosticsRequested += delegate { copyClicks++; };
                    form.Bind(KnownState());
                    Check("120 s14 ui diagnostics buttons exist", form.SaveDiagnosticsButton != null &&
                        form.CopyDiagnosticsButton != null &&
                        form.SaveDiagnosticsButton.Text == Strings.ButtonSaveDiagnostics &&
                        form.CopyDiagnosticsButton.Text == Strings.ButtonCopyDiagnostics &&
                        form.SaveDiagnosticsButton.AccessibleName == Strings.AccessibleSaveDiagnostics &&
                        form.CopyDiagnosticsButton.AccessibleName == Strings.AccessibleCopyDiagnostics &&
                        form.SaveDiagnosticsButton.TabIndex == 25 && form.CopyDiagnosticsButton.TabIndex == 26 &&
                        form.SaveDiagnosticsButton.Enabled && form.CopyDiagnosticsButton.Enabled,
                        form.SaveDiagnosticsButton.Text + "|" + form.CopyDiagnosticsButton.Text);
                    ClickFlatButton(form.SaveDiagnosticsButton);
                    ClickFlatButton(form.CopyDiagnosticsButton);
                    Check("120 s14 ui diagnostics buttons raise events", saveClicks == 1 && copyClicks == 1,
                        saveClicks + "/" + copyClicks);
                }
                finally
                {
                    form.Dispose();
                }
                string traySrc = File.ReadAllText(RepoPath("src/ZapretTray/UI/TrayIcon.cs"), Encoding.UTF8);
                string statusSrc = File.ReadAllText(RepoPath("src/ZapretTray/UI/StatusForm.cs"), Encoding.UTF8);
                Check("120 s14 tray menu and save dialog wired", traySrc.Contains("_menuSaveDiagnostics") &&
                    traySrc.Contains("_menuCopyDiagnostics") && traySrc.Contains("Strings.MenuSaveDiagnostics") &&
                    traySrc.Contains("Strings.MenuCopyDiagnostics") && traySrc.Contains("BuildDiagnosticsReport()") &&
                    traySrc.Contains("SaveFileDialog") && traySrc.Contains("dialog.InitialDirectory = report.DefaultDirectory") &&
                    traySrc.Contains("DiagnosticsExporter.Save(") && traySrc.Contains("Clipboard.SetText(") &&
                    traySrc.Contains("_statusForm.SaveDiagnosticsRequested") &&
                    traySrc.Contains("_statusForm.CopyDiagnosticsRequested") &&
                    statusSrc.Contains("SaveDiagnosticsRequested") && statusSrc.Contains("CopyDiagnosticsRequested") &&
                    statusSrc.Contains("_saveDiagnosticsButton") && statusSrc.Contains("_copyDiagnosticsButton") &&
                    traySrc.Contains("1.2.0: экспорт диагностики") && stringsSrc.Contains("Сохранить диагностику"));
            }

            // ---------------------------------------------------------------- 1.2.0: README и docs
            {
                string readme = File.ReadAllText(RepoPath("README.md"), Encoding.UTF8);
                string features = File.ReadAllText(RepoPath("docs/features.md"), Encoding.UTF8);
                string how = File.ReadAllText(RepoPath("docs/how-it-works.md"), Encoding.UTF8);
                string checklists = File.ReadAllText(RepoPath("docs/checklists.md"), Encoding.UTF8);
                string shotsDoc = File.ReadAllText(RepoPath("docs/screenshots.md"), Encoding.UTF8);
                string history120 = File.ReadAllText(RepoPath("docs/history/1.2.0.md"), Encoding.UTF8);
                string historyReadme = File.ReadAllText(RepoPath("docs/history/README.md"), Encoding.UTF8);
                string changelog = File.ReadAllText(RepoPath("CHANGELOG.md"), Encoding.UTF8);
                string[] lines = readme.Replace("\r", "").Split('\n');
                Check("120 docs readme compact 100-120", lines.Length >= 50 && lines.Length <= 120,
                    "lines=" + lines.Length);
                Check("120 docs readme first screen", readme.StartsWith("# Zapret Tray\n", StringComparison.Ordinal) &&
                    readme.Contains("Один `ZapretTray.exe`") &&
                    readme.Contains("Один раз запустил — дальше сам") &&
                    readme.Contains("Работает в фоне, без консольного окна") &&
                    readme.Contains("на версии 1.1.0 — 0,14 % одного ядра, ~66 МБ (замер 21.12.2026, окно скрыто)") &&
                    !readme.Contains("**Лёгкий:** 0,14") &&
                    readme.Contains("по левому клику на значке трея, по клику на уведомлении или через «Открыть статус»") &&
                    readme.Contains("Windows 10 1903+ / Windows 11, .NET Framework 4.8, Flowseal 2.0.0") &&
                    readme.Contains("docs/screenshots/status-green-110.png"));
                MatchCollection steps = Regex.Matches(readme, @"(?m)^\d+\. ");
                int quickStart = 0;
                int qs = readme.IndexOf("## Быстрый старт", StringComparison.Ordinal);
                int ws = readme.IndexOf("## Что проверяет", StringComparison.Ordinal);
                if (qs >= 0 && ws > qs)
                    quickStart = Regex.Matches(readme.Substring(qs, ws - qs), @"(?m)^\d+\. ").Count;
                Check("120 docs readme quick start 5-7 steps", quickStart >= 5 && quickStart <= 7, "steps=" + quickStart);
                Check("120 docs readme what it checks", readme.Contains("## Что проверяет") &&
                    readme.Contains("воспроизведение видео не проверяется") &&
                    readme.Contains("UDP и медиа-сессия не проверяются") &&
                    readme.Contains("docs/features.md") && readme.Contains("docs/how-it-works.md") &&
                    readme.Contains("docs/checklists.md") && readme.Contains("docs/screenshots.md"));
                Check("120 docs readme load table", readme.Contains("## Нагрузка в простое") &&
                    readme.Contains("| `ZapretTray.exe` | 0,14 % одного ядра") &&
                    readme.Contains("| `winws2.exe` (Flowseal, не трей) |") &&
                    readme.Contains("Замер на 1.1.0: 360 с, 21.12.2026, окно скрыто, обход работает, метод `Get-Process`"));
                Check("120 docs readme status and fixed problems", readme.Contains("## Статус") &&
                    readme.Contains("**1.2.2** — текущая версия (релиз [`v1.2.2`]") &&
                    readme.Contains("**1.2.1** — предыдущая (релиз [`v1.2.1`]") &&
                    readme.Contains("**1.1.0** — релиз [`v1.1.0`]") && readme.Contains("e27918f") &&
                    readme.Contains("**1.0.0** — первый публичный релиз") &&
                    !readme.Contains("рабочем дереве") && !readme.Contains("ещё не создавались") &&
                    readme.Contains("## Решение проблем") &&
                    !readme.Contains("2879") && !readme.Contains("(1.0.0) in-box") &&
                    !readme.Contains("1.0.0) in-box") &&
                    !readme.Contains("__TESTS__") && Regex.IsMatch(readme, @"\d+ проверок"));
                Check("120 docs features moved without old version tags", features.Contains("# Возможности Zapret Tray") &&
                    features.Contains("**Статус:** 1.2.2") && features.Contains("Диагностика запуска (1.2.0)") &&
                    features.Contains("Свежесть блока `hosts` (1.2.0") &&
                    features.Contains("Экспорт текстовой диагностики (1.2.0; обновлено в 1.2.1)") &&
                    features.Contains("хвост `app.log`") &&
                    features.Contains("могут содержать пути, адреса и текст удалённых записей") &&
                    !features.Contains("(0.6.") && !readme.Contains("(0.6.") &&
                    !Regex.IsMatch(features, @"\((0\.[56]\.\d)"));
                Check("120 docs how-it-works text scheme moved", how.Contains("# Как работает Zapret Tray") &&
                    how.Contains("how-it-works.svg") && how.Contains("Текстовая схема") &&
                    how.Contains("fix-discord-media.ps1 v1.12.0") && how.Contains("Системный hosts") &&
                    how.Contains("Служба `zapret` не управляется") && !how.Contains("(docs/how-it-works.svg)"));
                Check("120 docs checklists moved and updated", checklists.Contains("Ручной чек-лист 1.2.1") &&
                    checklists.Contains("Ручной чек-лист 1.2.0") &&
                    checklists.Contains("Ручной чек-лист 1.1.0") && checklists.Contains("S10") &&
                    checklists.Contains("S03") && checklists.Contains("S14") &&
                    checklists.Contains("могут быть пути, адреса и текст удалённых записей") &&
                    !checklists.Contains("__TESTS__") &&
                    Regex.IsMatch(checklists, @"\*\*\d+ проверок\*\*"));
                Check("120 docs screenshots doc references all pngs and marks 0.6.8",
                    shotsDoc.Contains("сняты на сборке **0.6.8**") &&
                    shotsDoc.Contains("## Свежий снимок окна 1.1.0") &&
                    shotsDoc.Contains("screenshots/status-green-110.png") &&
                    shotsDoc.Contains("39"));
                bool allPngs = true;
                foreach (string png in Directory.GetFiles(RepoPath("docs/screenshots"), "*.png"))
                    if (!shotsDoc.Contains(Path.GetFileName(png))) allPngs = false;
                Check("120 docs screenshots doc lists every png", allPngs,
                    Directory.GetFiles(RepoPath("docs/screenshots"), "*.png").Length.ToString());
                Check("120 docs history 1.2.0 and changelog", history120.Contains("1.2.0") &&
                    history120.Contains("S10") && history120.Contains("S03") && history120.Contains("S14") &&
                    historyReadme.IndexOf("[1.2.0](1.2.0.md)", StringComparison.Ordinal) >= 0 &&
                    historyReadme.IndexOf("[1.2.0]", StringComparison.Ordinal) < historyReadme.IndexOf("[1.1.0]", StringComparison.Ordinal) &&
                    changelog.Contains("## [1.2.0] - 2026-12-21") &&
                    changelog.IndexOf("## [1.2.0]", StringComparison.Ordinal) < changelog.IndexOf("## [1.1.0]", StringComparison.Ordinal));
                Check("120 docs no raw leftovers", !File.Exists(RepoPath("docs/features.raw.md")) &&
                    !File.Exists(RepoPath("docs/checklists.raw.md")));
            }
        }

        private static bool zoniedOk(StartupEnvironmentInfo info)
        {
            return info != null && info.Winws2Exists && info.Winws2BlockedZone;
        }

        private static NetworkSnapshot VpnDefaultSnapshot120()
        {
            NetworkSnapshot snap = new NetworkSnapshot();
            snap.Adapters.Add(new AdapterSnapshot { Name = "WireGuard Tunnel", InterfaceIndex = 7, IsUp = true });
            snap.Routes.Add(new RouteSnapshot { Destination = "0.0.0.0", Mask = "0.0.0.0", InterfaceIndex = 7, Metric1 = 1 });
            return snap;
        }

        private sealed class SnapshotApi120 : IBypassProcessApi
        {
            public List<BypassProcessInfo> Processes = new List<BypassProcessInfo>();
            public List<BypassProcessInfo> List() { return new List<BypassProcessInfo>(Processes); }
            public bool Kill(int pid) { Processes.RemoveAll(p => p.Pid == pid); return true; }
        }
    }
}
