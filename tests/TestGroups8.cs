using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using ZapretTray.Core;
using ZapretTray.UI;

namespace ZapretTray.Tests
{
    internal static partial class TestMain
    {
        // ================================================================ 0.5.0: StartupAutoFlow (прямые тесты)

        private sealed class StartupCase
        {
            public string Root;
            public string LocalAppData;
            public string LogDir;
            public string Dir;
            public FakeProcessApi Processes = new FakeProcessApi();
            public FakeServiceProbe Services = new FakeServiceProbe();
            public FakeEngineHost Engine = new FakeEngineHost();
            public FakeProbeService Probe = new FakeProbeService();
            public List<string> ConfirmCalls = new List<string>();
            public Func<string, bool> ConfirmHandler;
            public NetworkStatus Network;
            public string KnownManual = "";
            public bool CancelFlag;
        }

        private static StartupCase NewStartupCase(string tmp, string name)
        {
            StartupCase fc = new StartupCase();
            fc.Root = Path.Combine(tmp, "flow-" + name);
            fc.LocalAppData = Path.Combine(fc.Root, "local");
            fc.Dir = Path.Combine(fc.Root, "flowseal");
            fc.LogDir = Path.Combine(fc.LocalAppData, "ZapretTray", "logs");
            Directory.CreateDirectory(Path.Combine(fc.Dir, "bin"));
            File.WriteAllText(Path.Combine(fc.Dir, "bin", "winws2.exe"), "stub");
            foreach (string bat in new string[] { "general.bat", "general (ALT 2).bat", "general (ALT 10).bat", "service.bat" })
                File.WriteAllText(Path.Combine(fc.Dir, bat), "@echo off");
            fc.Engine.LogDirectory = fc.LogDir;
            return fc;
        }

        private static void StartupLast(StartupCase fc, string config)
        {
            string dir = Path.Combine(fc.LocalAppData, "discord-media-hosts-fix");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "last-config.txt"), config, Encoding.Default);
        }

        private static void StartupProcess(StartupCase fc, int pid)
        {
            fc.Processes.Processes.Clear();
            fc.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", pid));
        }

        private static bool StartupArgs(IList<string> args, List<string> expected)
        {
            return JoinArgs(args) == JoinArgs(expected);
        }

        private static StartupFlowResult RunStartupFlow(StartupCase fc, StartupFlowRequest request, bool includeYoutube = true)
        {
            BypassMonitor monitor = new BypassMonitor(fc.Processes, fc.Services, new FakeNetworkProvider());
            StartupAutoFlow flow = new StartupAutoFlow(fc.Engine, fc.Probe,
                delegate { return monitor.GetBypassSnapshot(true); },
                delegate { return fc.Network != null ? fc.Network : new NetworkStatus { Kind = NetworkStatusKind.Normal }; },
                fc.LocalAppData, fc.LogDir, fc.Dir, null, null,
                delegate { return fc.CancelFlag; }, null, includeYoutube);
            return flow.Run(request, delegate (string purpose)
            {
                fc.ConfirmCalls.Add(purpose ?? "");
                return fc.ConfirmHandler != null && fc.ConfirmHandler(purpose);
            }, delegate (BypassSnapshot snap) { return fc.KnownManual; });
        }

        private static void TestStartupFlow(string tmp)
        {
            // ---- (c) сохранённый ALT работает (Discord + YouTube OK) -> оставить, без автоподбора.
            StartupCase saved = NewStartupCase(tmp, "saved-ok");
            saved.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            saved.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (StartupArgs(args, EngineCommands.LaunchAlt(saved.Dir, "general (ALT 2).bat")))
                {
                    StartupProcess(saved, 1001);
                    StartupLast(saved, "general (ALT 2).bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            StartupFlowRequest reqSaved = new StartupFlowRequest();
            reqSaved.SelectedConfig = "general (ALT 2).bat";
            StartupFlowResult rSaved = RunStartupFlow(saved, reqSaved);
            Check("flow saved ok outcome", rSaved.Outcome == StartupFlowOutcome.SavedOk && rSaved.Config == "general (ALT 2).bat" &&
                rSaved.Source == "settings" && rSaved.Launched && rSaved.LeftLive && rSaved.DiscordOk && rSaved.YoutubeOk &&
                rSaved.SelectedConfig == "general (ALT 2).bat" && rSaved.SaveSelected && !rSaved.Pinned && !rSaved.AutoSelectRan,
                rSaved.Outcome + "|" + rSaved.Config + "|" + rSaved.Reason);
            Check("flow saved ok engine once", saved.Engine.Calls.Count == 1 &&
                StartupArgs(saved.Engine.Calls[0], EngineCommands.LaunchAlt(saved.Dir, "general (ALT 2).bat")) && saved.Probe.Calls == 1 &&
                saved.ConfirmCalls.Count == 0, "eng=" + saved.Engine.Calls.Count + " probe=" + saved.Probe.Calls);
            Check("flow saved ok log", AppLogText(saved.LogDir).Contains(string.Format(Strings.StartupFlowLogSavedOkFormat, "general (ALT 2).bat")));

            // ---- (c) сохранённый уже запущен и известен -> без запуска движка, только проверка.
            StartupCase savedLive = NewStartupCase(tmp, "saved-live");
            StartupProcess(savedLive, 1002);
            savedLive.KnownManual = "general (ALT 2).bat";
            savedLive.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            savedLive.Engine.Handler = delegate { return FakeEngineHost.Result(9); };
            StartupFlowRequest reqLive = new StartupFlowRequest();
            reqLive.SelectedConfig = "general (ALT 2).bat";
            reqLive.DiscordRunning = true;
            StartupFlowResult rLive = RunStartupFlow(savedLive, reqLive);
            Check("flow saved live outcome", rLive.Outcome == StartupFlowOutcome.SavedOk && !rLive.Launched && rLive.LeftLive &&
                savedLive.Engine.Calls.Count == 0 && savedLive.Probe.Calls == 1 && savedLive.ConfirmCalls.Count == 0,
                rLive.Outcome + "|eng=" + savedLive.Engine.Calls.Count + "|confirm=" + savedLive.ConfirmCalls.Count);

            // ---- (d) чистый старт: general.bat не работает -> автоподбор без кнопки, победитель ALT 2.
            StartupCase clean = NewStartupCase(tmp, "clean-autoselect");
            clean.Probe.Handler = delegate
            {
                return clean.Probe.Calls == 1 ? ProbeFixtures.DiscordFailed() : ProbeFixtures.Ok();
            };
            clean.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (StartupArgs(args, EngineCommands.LaunchAlt(clean.Dir, "general.bat")))
                {
                    StartupProcess(clean, 1010);
                    StartupLast(clean, "general.bat");
                    return FakeEngineHost.Result(0);
                }
                if (StartupArgs(args, EngineCommands.AutoSelect(clean.Dir)))
                {
                    StartupProcess(clean, 1011);
                    StartupLast(clean, "general (ALT 2).bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            StartupFlowRequest reqClean = new StartupFlowRequest();
            StartupFlowResult rClean = RunStartupFlow(clean, reqClean);
            Check("flow clean start autoselect", rClean.Outcome == StartupFlowOutcome.AutoSelected && rClean.AutoSelectRan &&
                rClean.Config == "general (ALT 2).bat" && rClean.Winner == "general (ALT 2).bat" && rClean.Source == "auto" &&
                rClean.Launched && rClean.LeftLive && rClean.DiscordOk && rClean.YoutubeOk && rClean.SaveSelected &&
                rClean.SelectedConfig == "general (ALT 2).bat" && rClean.TotalConfigs == 3 && rClean.CheckedCount == 1 &&
                rClean.CheckedNames == "general (ALT 2).bat" && rClean.SavedCandidate == "general.bat",
                rClean.Outcome + "|" + rClean.Config + "|" + rClean.CheckedNames + "|" + rClean.Reason);
            Check("flow clean start engine calls", clean.Engine.Calls.Count == 2 &&
                StartupArgs(clean.Engine.Calls[0], EngineCommands.LaunchAlt(clean.Dir, "general.bat")) &&
                StartupArgs(clean.Engine.Calls[1], EngineCommands.AutoSelect(clean.Dir)) && clean.Probe.Calls == 2,
                "eng=" + clean.Engine.Calls.Count + " probe=" + clean.Probe.Calls);
            Check("flow clean start log", AppLogText(clean.LogDir).Contains(Strings.StartupFlowLogStart) &&
                AppLogText(clean.LogDir).Contains(string.Format(Strings.StartupSavedFailedNoteFormat, "general.bat", Strings.StartupDiscordNotOkReason)));

            // ---- (c) сохранённый не сработал -> (d) автоподбор.
            StartupCase savedFail = NewStartupCase(tmp, "saved-fail-autoselect");
            savedFail.Probe.Handler = delegate
            {
                return savedFail.Probe.Calls == 1 ? ProbeFixtures.DiscordFailed() : ProbeFixtures.Ok();
            };
            savedFail.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (StartupArgs(args, EngineCommands.LaunchAlt(savedFail.Dir, "general.bat")))
                {
                    StartupProcess(savedFail, 1020);
                    StartupLast(savedFail, "general.bat");
                    return FakeEngineHost.Result(0);
                }
                if (StartupArgs(args, EngineCommands.AutoSelect(savedFail.Dir)))
                {
                    StartupProcess(savedFail, 1021);
                    StartupLast(savedFail, "general (ALT 10).bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            StartupFlowRequest reqSavedFail = new StartupFlowRequest();
            reqSavedFail.SelectedConfig = "general.bat";
            StartupFlowResult rSavedFail = RunStartupFlow(savedFail, reqSavedFail);
            Check("flow saved fail to autoselect", rSavedFail.Outcome == StartupFlowOutcome.AutoSelected &&
                rSavedFail.Config == "general (ALT 10).bat" && rSavedFail.Source == "auto" && rSavedFail.AutoSelectRan &&
                savedFail.Engine.Calls.Count == 2 && savedFail.Probe.Calls == 2 &&
                savedFail.Engine.Calls[0][0] == "-ZapretDir" && JoinArgs(savedFail.Engine.Calls[0]) == JoinArgs(EngineCommands.LaunchAlt(savedFail.Dir, "general.bat")),
                rSavedFail.Outcome + "|" + rSavedFail.Config);

            // ---- (c) движок не подтвердил сохранённый ALT -> (d) автоподбор без лишней проверки saved.
            StartupCase savedEngineFail = NewStartupCase(tmp, "saved-engine-fail");
            savedEngineFail.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            savedEngineFail.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (StartupArgs(args, EngineCommands.AutoSelect(savedEngineFail.Dir)))
                {
                    StartupProcess(savedEngineFail, 1031);
                    StartupLast(savedEngineFail, "general (ALT 2).bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            StartupFlowRequest reqSavedEngineFail = new StartupFlowRequest();
            reqSavedEngineFail.SelectedConfig = "general.bat";
            StartupFlowResult rSavedEngineFail = RunStartupFlow(savedEngineFail, reqSavedEngineFail);
            Check("flow saved engine fail to autoselect", rSavedEngineFail.Outcome == StartupFlowOutcome.AutoSelected &&
                rSavedEngineFail.Config == "general (ALT 2).bat" && savedEngineFail.Engine.Calls.Count == 2 &&
                savedEngineFail.Probe.Calls == 1, rSavedEngineFail.Outcome + "|eng=" + savedEngineFail.Engine.Calls.Count + "|probe=" + savedEngineFail.Probe.Calls);

            // ---- (c) fallback: неизвестный selected -> last-config.txt -> general.bat.
            StartupCase lastCase = NewStartupCase(tmp, "last-config");
            StartupLast(lastCase, "general (ALT 10).bat");
            lastCase.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            lastCase.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (StartupArgs(args, EngineCommands.LaunchAlt(lastCase.Dir, "general (ALT 10).bat")))
                {
                    StartupProcess(lastCase, 1040);
                    StartupLast(lastCase, "general (ALT 10).bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            StartupFlowRequest reqLast = new StartupFlowRequest();
            reqLast.SelectedConfig = "missing.bat";
            StartupFlowResult rLast = RunStartupFlow(lastCase, reqLast);
            Check("flow fallback last-config", rLast.Outcome == StartupFlowOutcome.SavedOk && rLast.Source == "last-config" &&
                rLast.Config == "general (ALT 10).bat" && rLast.SavedCandidate == "general (ALT 10).bat", rLast.Source + "|" + rLast.Config);
            StartupCase generalCase = NewStartupCase(tmp, "general-fallback");
            generalCase.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            generalCase.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (StartupArgs(args, EngineCommands.LaunchAlt(generalCase.Dir, "general.bat")))
                {
                    StartupProcess(generalCase, 1041);
                    StartupLast(generalCase, "general.bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            StartupFlowRequest reqGeneral = new StartupFlowRequest();
            reqGeneral.SelectedConfig = "missing.bat";
            StartupFlowResult rGeneral = RunStartupFlow(generalCase, reqGeneral);
            Check("flow fallback general", rGeneral.Outcome == StartupFlowOutcome.SavedOk && rGeneral.Source == "general" &&
                rGeneral.Config == "general.bat", rGeneral.Source + "|" + rGeneral.Config);

            // ---- (b) закреплённый ALT работает -> только он, без автоподбора.
            StartupCase pinned = NewStartupCase(tmp, "pinned-ok");
            pinned.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            pinned.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (StartupArgs(args, EngineCommands.LaunchAlt(pinned.Dir, "general (ALT 2).bat")))
                {
                    StartupProcess(pinned, 2001);
                    StartupLast(pinned, "general (ALT 2).bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            StartupFlowRequest reqPinned = new StartupFlowRequest();
            reqPinned.PinnedConfig = "general (ALT 2).bat";
            reqPinned.SelectedConfig = "general.bat";
            StartupFlowResult rPinned = RunStartupFlow(pinned, reqPinned);
            Check("flow pinned ok", rPinned.Outcome == StartupFlowOutcome.PinnedOk && rPinned.Pinned && rPinned.Config == "general (ALT 2).bat" &&
                rPinned.Source == "pinned" && rPinned.Launched && rPinned.LeftLive && rPinned.DiscordOk && rPinned.YoutubeOk &&
                !rPinned.SaveSelected && rPinned.SelectedConfig == "" && !rPinned.AutoSelectRan,
                rPinned.Outcome + "|" + rPinned.Config + "|" + rPinned.Reason);
            Check("flow pinned ok engine only pinned", pinned.Engine.Calls.Count == 1 &&
                StartupArgs(pinned.Engine.Calls[0], EngineCommands.LaunchAlt(pinned.Dir, "general (ALT 2).bat")) && pinned.Probe.Calls == 1,
                pinned.Engine.Calls.Count + "/" + pinned.Probe.Calls);

            // ---- (b) закреплённый уже запущен и известен -> проверить без перезапуска и без вопроса про Discord.
            StartupCase pinnedLive = NewStartupCase(tmp, "pinned-live");
            StartupProcess(pinnedLive, 2002);
            pinnedLive.KnownManual = "general (ALT 2).bat";
            pinnedLive.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            pinnedLive.Engine.Handler = delegate { return FakeEngineHost.Result(9); };
            StartupFlowRequest reqPinnedLive = new StartupFlowRequest();
            reqPinnedLive.PinnedConfig = "general (ALT 2).bat";
            reqPinnedLive.DiscordRunning = true;
            StartupFlowResult rPinnedLive = RunStartupFlow(pinnedLive, reqPinnedLive);
            Check("flow pinned live", rPinnedLive.Outcome == StartupFlowOutcome.PinnedOk && rPinnedLive.Pinned && !rPinnedLive.Launched &&
                rPinnedLive.LeftLive && pinnedLive.Engine.Calls.Count == 0 && pinnedLive.Probe.Calls == 1 && pinnedLive.ConfirmCalls.Count == 0,
                rPinnedLive.Outcome + "|eng=" + pinnedLive.Engine.Calls.Count + "|confirm=" + pinnedLive.ConfirmCalls.Count);

            // ---- (b) закреплённый не работает -> честный статус, без автоподбора.
            StartupCase pinnedFail = NewStartupCase(tmp, "pinned-fail");
            pinnedFail.Probe.Handler = delegate { return ProbeFixtures.DiscordFailed(); };
            pinnedFail.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (StartupArgs(args, EngineCommands.LaunchAlt(pinnedFail.Dir, "general.bat")))
                {
                    StartupProcess(pinnedFail, 2003);
                    StartupLast(pinnedFail, "general.bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            StartupFlowRequest reqPinnedFail = new StartupFlowRequest();
            reqPinnedFail.PinnedConfig = "general.bat";
            StartupFlowResult rPinnedFail = RunStartupFlow(pinnedFail, reqPinnedFail);
            Check("flow pinned fail no autoselect", rPinnedFail.Outcome == StartupFlowOutcome.PinnedFailed && rPinnedFail.Pinned &&
                rPinnedFail.Config == "general.bat" && !rPinnedFail.AutoSelectRan && rPinnedFail.Launched && rPinnedFail.LeftLive &&
                rPinnedFail.Reason.Contains("Закреплённый ALT") && rPinnedFail.Reason.Contains("Автоподбор не запускался") &&
                rPinnedFail.Reason.Contains(Strings.StartupDiscordNotOkReason) && !rPinnedFail.SaveSelected,
                rPinnedFail.Outcome + "|" + rPinnedFail.Reason);
            Check("flow pinned fail engine only pinned", pinnedFail.Engine.Calls.Count == 1 &&
                StartupArgs(pinnedFail.Engine.Calls[0], EngineCommands.LaunchAlt(pinnedFail.Dir, "general.bat")) && pinnedFail.Probe.Calls == 1,
                pinnedFail.Engine.Calls.Count + "/" + pinnedFail.Probe.Calls);

            // ---- (b) закреплённый не найден -> PinnedFailed без движка.
            StartupCase pinnedMissing = NewStartupCase(tmp, "pinned-missing");
            StartupFlowRequest reqPinnedMissing = new StartupFlowRequest();
            reqPinnedMissing.PinnedConfig = "general (ALT 99).bat";
            StartupFlowResult rPinnedMissing = RunStartupFlow(pinnedMissing, reqPinnedMissing);
            Check("flow pinned missing", rPinnedMissing.Outcome == StartupFlowOutcome.PinnedFailed && rPinnedMissing.Pinned &&
                rPinnedMissing.Reason.Contains("не найден") && pinnedMissing.Engine.Calls.Count == 0 && pinnedMissing.Probe.Calls == 0,
                rPinnedMissing.Reason);

            // ---- (b) закреплённый: Discord OK, YouTube не OK -> PinnedOk (жёлтый по обычной логике).
            StartupCase pinnedYt = NewStartupCase(tmp, "pinned-youtube");
            pinnedYt.Probe.Handler = delegate { return ProbeFixtures.YoutubeFailed(); };
            pinnedYt.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (StartupArgs(args, EngineCommands.LaunchAlt(pinnedYt.Dir, "general (ALT 2).bat")))
                {
                    StartupProcess(pinnedYt, 2004);
                    StartupLast(pinnedYt, "general (ALT 2).bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            StartupFlowRequest reqPinnedYt = new StartupFlowRequest();
            reqPinnedYt.PinnedConfig = "general (ALT 2).bat";
            StartupFlowResult rPinnedYt = RunStartupFlow(pinnedYt, reqPinnedYt);
            Check("flow pinned youtube warning stays pinned", rPinnedYt.Outcome == StartupFlowOutcome.PinnedOk && rPinnedYt.DiscordOk &&
                !rPinnedYt.YoutubeOk && !rPinnedYt.AutoSelectRan, rPinnedYt.Outcome + "|yt=" + rPinnedYt.YoutubeOk);

            // ---- (a) служба / конфликт -> Blocked, ничего не запускается; VPN (0.6.1) — только предупреждение.
            StartupCase svc = NewStartupCase(tmp, "blocked-service");
            svc.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 3001));
            svc.Services.SetProcessService("zapret", 3001, "Running");
            svc.Engine.Handler = delegate { return FakeEngineHost.Result(0); };
            StartupFlowRequest reqSvc = new StartupFlowRequest();
            reqSvc.SelectedConfig = "general.bat";
            StartupFlowResult rSvc = RunStartupFlow(svc, reqSvc);
            Check("flow blocked service", rSvc.Outcome == StartupFlowOutcome.Blocked &&
                rSvc.BlockedReason == string.Format(Strings.ChainAutoSelectBlockedServiceFormat, "zapret") &&
                svc.Engine.Calls.Count == 0 && svc.Probe.Calls == 0, rSvc.BlockedReason);
            StartupCase conflict = NewStartupCase(tmp, "blocked-conflict");
            conflict.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 3010));
            conflict.Processes.Processes.Add(FakeProcessApi.Proc("winws.exe", 3011));
            StartupFlowResult rConflict = RunStartupFlow(conflict, reqSvc);
            Check("flow blocked conflict", rConflict.Outcome == StartupFlowOutcome.Blocked &&
                rConflict.BlockedReason == Strings.ChainAutoSelectBlockedConflict &&
                conflict.Engine.Calls.Count == 0 && conflict.Probe.Calls == 0, rConflict.BlockedReason);
            // ---- 0.6.1: VPN с маршрутом по умолчанию не блокирует StartupAutoFlow — все ветки работают.
            StartupCase vpnPinned = NewStartupCase(tmp, "vpn-pinned");
            vpnPinned.Network = new NetworkStatus { Kind = NetworkStatusKind.VpnDefault, AdapterNames = "WireGuard Tunnel" };
            vpnPinned.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            vpnPinned.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (StartupArgs(args, EngineCommands.LaunchAlt(vpnPinned.Dir, "general (ALT 2).bat")))
                {
                    StartupProcess(vpnPinned, 3101);
                    StartupLast(vpnPinned, "general (ALT 2).bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            StartupFlowRequest reqVpnPinned = new StartupFlowRequest();
            reqVpnPinned.PinnedConfig = "general (ALT 2).bat";
            reqVpnPinned.SelectedConfig = "general.bat";
            StartupFlowResult rVpnPinned = RunStartupFlow(vpnPinned, reqVpnPinned);
            Check("flow vpn pinned ok", rVpnPinned.Outcome == StartupFlowOutcome.PinnedOk && rVpnPinned.Pinned &&
                rVpnPinned.Config == "general (ALT 2).bat" && rVpnPinned.Launched && rVpnPinned.LeftLive &&
                rVpnPinned.DiscordOk && rVpnPinned.YoutubeOk && !rVpnPinned.AutoSelectRan &&
                vpnPinned.Engine.Calls.Count == 1 && vpnPinned.Probe.Calls == 1,
                rVpnPinned.Outcome + "|" + rVpnPinned.BlockedReason + "|eng=" + vpnPinned.Engine.Calls.Count);

            StartupCase vpnSaved = NewStartupCase(tmp, "vpn-saved");
            vpnSaved.Network = new NetworkStatus { Kind = NetworkStatusKind.VpnDefault, AdapterNames = "WireGuard Tunnel" };
            vpnSaved.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            vpnSaved.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (StartupArgs(args, EngineCommands.LaunchAlt(vpnSaved.Dir, "general.bat")))
                {
                    StartupProcess(vpnSaved, 3102);
                    StartupLast(vpnSaved, "general.bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            StartupFlowRequest reqVpnSaved = new StartupFlowRequest();
            reqVpnSaved.SelectedConfig = "general.bat";
            StartupFlowResult rVpnSaved = RunStartupFlow(vpnSaved, reqVpnSaved);
            Check("flow vpn saved ok", rVpnSaved.Outcome == StartupFlowOutcome.SavedOk && rVpnSaved.Config == "general.bat" &&
                rVpnSaved.Launched && rVpnSaved.LeftLive && rVpnSaved.DiscordOk && rVpnSaved.YoutubeOk &&
                !rVpnSaved.AutoSelectRan && vpnSaved.Engine.Calls.Count == 1 && vpnSaved.Probe.Calls == 1,
                rVpnSaved.Outcome + "|" + rVpnSaved.Reason + "|eng=" + vpnSaved.Engine.Calls.Count);

            // Чистый старт (general.bat не OK) -> автоподбор при активном VPN.
            StartupCase vpnAuto = NewStartupCase(tmp, "vpn-autoselect");
            vpnAuto.Network = new NetworkStatus { Kind = NetworkStatusKind.VpnDefault, AdapterNames = "WireGuard Tunnel" };
            vpnAuto.Probe.Handler = delegate { return vpnAuto.Probe.Calls == 1 ? ProbeFixtures.DiscordFailed() : ProbeFixtures.Ok(); };
            vpnAuto.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (StartupArgs(args, EngineCommands.LaunchAlt(vpnAuto.Dir, "general.bat")))
                {
                    StartupProcess(vpnAuto, 3103);
                    StartupLast(vpnAuto, "general.bat");
                    return FakeEngineHost.Result(0);
                }
                if (StartupArgs(args, EngineCommands.AutoSelect(vpnAuto.Dir)))
                {
                    StartupProcess(vpnAuto, 3104);
                    StartupLast(vpnAuto, "general (ALT 2).bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            StartupFlowRequest reqVpnAuto = new StartupFlowRequest();
            StartupFlowResult rVpnAuto = RunStartupFlow(vpnAuto, reqVpnAuto);
            Check("flow vpn clean start runs autoselect", rVpnAuto.Outcome == StartupFlowOutcome.AutoSelected &&
                rVpnAuto.AutoSelectRan && rVpnAuto.Config == "general (ALT 2).bat" && rVpnAuto.Launched &&
                rVpnAuto.DiscordOk && rVpnAuto.YoutubeOk && vpnAuto.Engine.Calls.Count == 2,
                rVpnAuto.Outcome + "|" + rVpnAuto.Reason + "|eng=" + vpnAuto.Engine.Calls.Count + "|probe=" + vpnAuto.Probe.Calls);
            StartupCase noCfg = NewStartupCase(tmp, "blocked-noconfigs");
            foreach (string bat in Directory.GetFiles(noCfg.Dir, "*.bat")) File.Delete(bat);
            StartupFlowResult rNoCfg = RunStartupFlow(noCfg, reqSvc);
            Check("flow blocked no configs", rNoCfg.Outcome == StartupFlowOutcome.Blocked &&
                rNoCfg.BlockedReason == Strings.ReasonNoConfigs && noCfg.Engine.Calls.Count == 0, rNoCfg.BlockedReason);

            // ---- отказ от перезапуска открытого Discord -> движок не запускается, причина «автоподбор отменён».
            StartupCase declinePinned = NewStartupCase(tmp, "decline-pinned");
            declinePinned.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            declinePinned.ConfirmHandler = delegate { return false; };
            StartupFlowRequest reqDeclinePinned = new StartupFlowRequest();
            reqDeclinePinned.PinnedConfig = "general (ALT 2).bat";
            reqDeclinePinned.DiscordRunning = true;
            StartupFlowResult rDeclinePinned = RunStartupFlow(declinePinned, reqDeclinePinned);
            Check("flow decline pinned", rDeclinePinned.Outcome == StartupFlowOutcome.Declined && rDeclinePinned.Declined &&
                rDeclinePinned.Reason == Strings.StartupFlowDeclinedReason && rDeclinePinned.Reason.Contains("Автоподбор отменён") &&
                !rDeclinePinned.Launched && !rDeclinePinned.LeftLive && declinePinned.Engine.Calls.Count == 0 && declinePinned.Probe.Calls == 0 &&
                declinePinned.ConfirmCalls.Count == 1 && declinePinned.ConfirmCalls[0] == "general (ALT 2).bat",
                rDeclinePinned.Outcome + "|" + rDeclinePinned.Reason + "|" + string.Join(",", declinePinned.ConfirmCalls.ToArray()));
            StartupCase declineSaved = NewStartupCase(tmp, "decline-saved");
            declineSaved.ConfirmHandler = delegate { return false; };
            StartupFlowRequest reqDeclineSaved = new StartupFlowRequest();
            reqDeclineSaved.SelectedConfig = "general (ALT 2).bat";
            reqDeclineSaved.DiscordRunning = true;
            StartupFlowResult rDeclineSaved = RunStartupFlow(declineSaved, reqDeclineSaved);
            Check("flow decline saved", rDeclineSaved.Outcome == StartupFlowOutcome.Declined && rDeclineSaved.Reason == Strings.StartupFlowDeclinedReason &&
                declineSaved.Engine.Calls.Count == 0 && declineSaved.Probe.Calls == 0 && declineSaved.ConfirmCalls.Count == 1 &&
                declineSaved.ConfirmCalls[0] == "general (ALT 2).bat", rDeclineSaved.Outcome + "|" + rDeclineSaved.Reason);
            // Отказ в ветке (d): сохранённый уже работает (без перезапуска), не OK -> автоподбор просит подтверждение с пустым ALT.
            StartupCase declineAuto = NewStartupCase(tmp, "decline-auto");
            StartupProcess(declineAuto, 3020);
            declineAuto.KnownManual = "general.bat";
            declineAuto.Probe.Handler = delegate { return ProbeFixtures.DiscordFailed(); };
            declineAuto.ConfirmHandler = delegate { return false; };
            StartupFlowRequest reqDeclineAuto = new StartupFlowRequest();
            reqDeclineAuto.SelectedConfig = "general.bat";
            reqDeclineAuto.DiscordRunning = true;
            StartupFlowResult rDeclineAuto = RunStartupFlow(declineAuto, reqDeclineAuto);
            Check("flow decline autoselect", rDeclineAuto.Outcome == StartupFlowOutcome.Declined && rDeclineAuto.Declined &&
                rDeclineAuto.Reason == Strings.StartupFlowDeclinedReason && declineAuto.Engine.Calls.Count == 0 && declineAuto.Probe.Calls == 1 &&
                declineAuto.ConfirmCalls.Count == 1 && declineAuto.ConfirmCalls[0] == "",
                rDeclineAuto.Outcome + "|" + string.Join(",", declineAuto.ConfirmCalls.ToArray()));

            // ---- подтверждение перезапуска Discord запрашивается один раз на весь сценарий.
            StartupCase confirmOnce = NewStartupCase(tmp, "confirm-once");
            confirmOnce.Probe.Handler = delegate
            {
                return confirmOnce.Probe.Calls == 1 ? ProbeFixtures.DiscordFailed() : ProbeFixtures.Ok();
            };
            confirmOnce.ConfirmHandler = delegate { return true; };
            confirmOnce.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (StartupArgs(args, EngineCommands.LaunchAlt(confirmOnce.Dir, "general.bat")))
                {
                    StartupProcess(confirmOnce, 3030);
                    StartupLast(confirmOnce, "general.bat");
                    return FakeEngineHost.Result(0);
                }
                if (StartupArgs(args, EngineCommands.AutoSelect(confirmOnce.Dir)))
                {
                    StartupProcess(confirmOnce, 3031);
                    StartupLast(confirmOnce, "general (ALT 2).bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            StartupFlowRequest reqConfirmOnce = new StartupFlowRequest();
            reqConfirmOnce.SelectedConfig = "general.bat";
            reqConfirmOnce.DiscordRunning = true;
            StartupFlowResult rConfirmOnce = RunStartupFlow(confirmOnce, reqConfirmOnce);
            Check("flow confirm once per scenario", rConfirmOnce.Outcome == StartupFlowOutcome.AutoSelected &&
                confirmOnce.ConfirmCalls.Count == 1 && confirmOnce.ConfirmCalls[0] == "general.bat" &&
                confirmOnce.Engine.Calls.Count == 2 && confirmOnce.Probe.Calls == 2,
                rConfirmOnce.Outcome + "|confirm=" + confirmOnce.ConfirmCalls.Count + "|eng=" + confirmOnce.Engine.Calls.Count);

            // ---- отмена пользователем перед автоподбором -> AutoSelectCancelled, движок автоподбора не запускается.
            StartupCase cancel = NewStartupCase(tmp, "cancel");
            cancel.Probe.Handler = delegate
            {
                cancel.CancelFlag = true;
                return ProbeFixtures.DiscordFailed();
            };
            cancel.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (StartupArgs(args, EngineCommands.LaunchAlt(cancel.Dir, "general.bat")))
                {
                    StartupProcess(cancel, 3040);
                    StartupLast(cancel, "general.bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            StartupFlowRequest reqCancel = new StartupFlowRequest();
            reqCancel.SelectedConfig = "general.bat";
            StartupFlowResult rCancel = RunStartupFlow(cancel, reqCancel);
            Check("flow cancelled before autoselect", rCancel.Outcome == StartupFlowOutcome.AutoSelectCancelled &&
                rCancel.Reason == Strings.StartupFlowCancelledReason && !rCancel.AutoSelectRan && !rCancel.Launched &&
                cancel.Engine.Calls.Count == 1 && cancel.Probe.Calls == 1,
                rCancel.Outcome + "|" + rCancel.Reason + "|eng=" + cancel.Engine.Calls.Count);
        }

        // ================================================================ 0.5.0: StartupAutoFlow через AppController

        private static void TestStartupController(string tmp)
        {
            // Чистый старт: general.bat не работает -> автоподбор без кнопки, ALT 2 сохраняется, active = auto.
            Harness h = new Harness(tmp, "startup-clean");
            h.SaveSettings("");
            AppController c = h.MakeController();
            h.Probe.Handler = delegate
            {
                return h.Probe.Calls == 1 ? ProbeFixtures.DiscordFailed() : ProbeFixtures.Ok();
            };
            h.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (JoinArgs(args) == JoinArgs(EngineCommands.LaunchAlt(h.ZapretDir, "general.bat")))
                {
                    h.Processes.Processes.Clear();
                    h.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 1101));
                    WriteLastChoiceFile(h, "general.bat");
                    return FakeEngineHost.Result(0);
                }
                if (JoinArgs(args) == JoinArgs(EngineCommands.AutoSelect(h.ZapretDir)))
                {
                    h.Processes.Processes.Clear();
                    h.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 1102));
                    WriteLastChoiceFile(h, "general (ALT 2).bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            Check("startup controller clean runs", c.TryStartupAutoFlow() && h.WaitIdle());
            Check("startup controller clean outcome", !c.State.IsBusy && c.HasStartupAutoFlowRun && !c.State.ChainRunning &&
                c.State.SelectedConfig == "general (ALT 2).bat" && c.State.ClaimedConfig == "general (ALT 2).bat" &&
                c.State.ClaimedSource == "auto" && c.State.IconKind == TrayIconKind.Running &&
                c.State.FlowNotice == "" && c.State.PinnedConfig == "" && !c.State.IsPinned &&
                h.Engine.Calls.Count == 2 && h.Probe.Calls == 2 && h.CompletedCount == 0 && h.AutoProbeCount == 0,
                "sel=" + c.State.SelectedConfig + " claim=" + c.State.ClaimedConfig + "/" + c.State.ClaimedSource +
                " icon=" + c.State.IconKind + " note=" + c.State.FlowNotice + " eng=" + h.Engine.Calls.Count + " probe=" + h.Probe.Calls);
            bool hc;
            AppSettings savedSettings = h.Settings.Load(out hc);
            ActiveRun savedActive = h.Active.Load();
            Check("startup controller clean persisted", !hc && savedSettings != null && savedSettings.SelectedConfig == "general (ALT 2).bat" &&
                savedSettings.PinnedConfig == "" && savedActive != null && savedActive.Config == "general (ALT 2).bat" && savedActive.Source == "auto",
                savedSettings == null ? "no settings" : savedSettings.SelectedConfig + "|" + (savedActive == null ? "no active" : savedActive.Source));
            int engineBefore = h.Engine.Calls.Count;
            int probeBefore = h.Probe.Calls;
            Check("startup controller runs once per start", !c.TryStartupAutoFlow() && !c.TryStartupAutoFlow() &&
                h.Engine.Calls.Count == engineBefore && h.Probe.Calls == probeBefore && c.HasStartupAutoFlowRun);

            // Неудача автоподбора при старте: честный статус, один запуск за старт, без повторов.
            Harness hf = new Harness(tmp, "startup-fail");
            hf.SaveSettings("");
            AppController cf = hf.MakeController();
            hf.Engine.Handler = delegate { return FakeEngineHost.Result(9); };
            Check("startup controller fail runs", cf.TryStartupAutoFlow() && hf.WaitIdle());
            Check("startup controller fail outcome", !cf.State.IsBusy && cf.HasStartupAutoFlowRun && cf.State.FlowNotice.StartsWith("Автоподбор не подтверждён", StringComparison.Ordinal) &&
                cf.State.FlowNotice.Contains("сохранённый ALT") && cf.State.FlowNotice.Contains("автоподбор:") &&
                cf.State.StatusDescription == cf.State.FlowNotice && cf.State.IconKind == TrayIconKind.Off &&
                hf.Engine.Calls.Count == 2 && hf.Probe.Calls == 0 && hf.CompletedCount == 0,
                "note=" + cf.State.FlowNotice + " icon=" + cf.State.IconKind + " eng=" + hf.Engine.Calls.Count + " probe=" + hf.Probe.Calls);
            int failEngine = hf.Engine.Calls.Count;
            Check("startup controller fail no retry", !cf.TryStartupAutoFlow() && hf.Engine.Calls.Count == failEngine);

            // Закреплённый ALT при старте: только он, статус Running, tooltip и строка закрепления.
            Harness hp = new Harness(tmp, "startup-pinned");
            hp.SaveSettings("general.bat");
            AppController cp = hp.MakeController();
            Check("startup pinned set", cp.SetPinnedConfig("general (ALT 2).bat"));
            hp.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            hp.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (JoinArgs(args) == JoinArgs(EngineCommands.LaunchAlt(hp.ZapretDir, "general (ALT 2).bat")))
                {
                    hp.Processes.Processes.Clear();
                    hp.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 1201));
                    WriteLastChoiceFile(hp, "general (ALT 2).bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            Check("startup pinned runs", cp.TryStartupAutoFlow() && hp.WaitIdle());
            string pinnedLine = StatusEvaluator.PinnedLine("general (ALT 2).bat");
            Check("startup pinned outcome", !cp.State.IsBusy && cp.State.IsPinned && cp.State.PinnedConfig == "general (ALT 2).bat" &&
                cp.State.SelectedConfig == "general (ALT 2).bat" && cp.State.IconKind == TrayIconKind.Running &&
                cp.State.ClaimedConfig == "general (ALT 2).bat" && cp.State.ClaimedSource == "manual" &&
                cp.State.PinnedLine == pinnedLine && cp.State.Tooltip.Contains(pinnedLine) && cp.State.Tooltip.Contains("Закреплён:") &&
                hp.Engine.Calls.Count == 1 && hp.Probe.Calls == 1 && hp.CompletedCount == 0,
                "sel=" + cp.State.SelectedConfig + " icon=" + cp.State.IconKind + " tip=" + cp.State.Tooltip + " eng=" + hp.Engine.Calls.Count);
            AppSettings hpReload; bool hpCorrupt;
            hpReload = hp.Settings.Load(out hpCorrupt);
            Check("startup pinned persisted", !hpCorrupt && hpReload != null && hpReload.PinnedConfig == "general (ALT 2).bat" &&
                hpReload.SelectedConfig == "general (ALT 2).bat", hpReload == null ? "null" : hpReload.PinnedConfig + "|" + hpReload.SelectedConfig);

            // Закреплённый ALT не работает: без автоподбора, причина в статусе и tooltip.
            Harness hpf = new Harness(tmp, "startup-pinned-fail");
            hpf.SaveSettings("general.bat");
            AppController cpf = hpf.MakeController();
            Check("startup pinned fail set", cpf.SetPinnedConfig("general.bat"));
            hpf.Probe.Handler = delegate { return ProbeFixtures.DiscordFailed(); };
            hpf.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (JoinArgs(args) == JoinArgs(EngineCommands.LaunchAlt(hpf.ZapretDir, "general.bat")))
                {
                    hpf.Processes.Processes.Clear();
                    hpf.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 1211));
                    WriteLastChoiceFile(hpf, "general.bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            Check("startup pinned fail runs", cpf.TryStartupAutoFlow() && hpf.WaitIdle());
            Check("startup pinned fail outcome", !cpf.State.IsBusy && cpf.State.IsPinned && cpf.State.IconKind == TrayIconKind.DiscordFailed &&
                cpf.State.FlowNotice.Contains("Закреплённый ALT") && cpf.State.FlowNotice.Contains("Автоподбор не запускался") &&
                cpf.State.StatusDescription == cpf.State.FlowNotice &&
                cpf.State.Tooltip.Contains(StatusEvaluator.PinnedLine("general.bat")) &&
                hpf.Engine.Calls.Count == 1 && hpf.Probe.Calls == 1 && hpf.Engine.Calls[0][2] == "-Config" && hpf.Engine.Calls[0][3] == "general.bat",
                "icon=" + cpf.State.IconKind + " note=" + cpf.State.FlowNotice + " tip=" + cpf.State.Tooltip + " eng=" + hpf.Engine.Calls.Count);
            bool stillPinned; AppSettings pfSettings = hpf.Settings.Load(out stillPinned);
            Check("startup pinned fail keeps pin", !stillPinned && pfSettings != null && pfSettings.PinnedConfig == "general.bat");

            // Отказ от перезапуска открытого Discord: движок не запускается, причина «автоподбор отменён», без повторов.
            Harness hd = new Harness(tmp, "startup-decline");
            hd.SaveSettings("general (ALT 2).bat");
            AppController cd = hd.MakeController();
            hd.Discord.Running.Add("Discord");
            int declineConfirms = 0;
            string declineArg = null;
            cd.StartupDiscordRestartConfirmation = delegate (string purpose) { declineConfirms++; declineArg = purpose; return false; };
            hd.Engine.Handler = delegate { return FakeEngineHost.Result(9); };
            Check("startup decline runs", cd.TryStartupAutoFlow() && hd.WaitIdle());
            Check("startup decline outcome", !cd.State.IsBusy && cd.State.FlowNotice == Strings.StartupFlowDeclinedReason &&
                cd.State.FlowNotice.Contains("Автоподбор отменён") && cd.State.IconKind == TrayIconKind.Off &&
                cd.State.StatusDescription == Strings.StartupFlowDeclinedReason &&
                declineConfirms == 1 && declineArg == "general (ALT 2).bat" && hd.Engine.Calls.Count == 0 && hd.Probe.Calls == 0 &&
                hd.CompletedCount == 0,
                "note=" + cd.State.FlowNotice + " confirms=" + declineConfirms + " arg=" + declineArg + " eng=" + hd.Engine.Calls.Count);
            Check("startup decline no retry", !cd.TryStartupAutoFlow() && declineConfirms == 1 && hd.Engine.Calls.Count == 0);
            bool declCorrupt; AppSettings declSettings = hd.Settings.Load(out declCorrupt);
            Check("startup decline settings untouched", !declCorrupt && declSettings != null && declSettings.SelectedConfig == "general (ALT 2).bat" &&
                declSettings.PinnedConfig == "");

            // Открытый Discord + подтверждение: один вопрос на весь сценарий, затем автоподбор.
            Harness hq = new Harness(tmp, "startup-confirm");
            hq.SaveSettings("");
            AppController cq = hq.MakeController();
            hq.Discord.Running.Add("Discord");
            int confirmQ = 0;
            string confirmQArg = null;
            cq.StartupDiscordRestartConfirmation = delegate (string purpose) { confirmQ++; confirmQArg = purpose; return true; };
            hq.Probe.Handler = delegate { return hq.Probe.Calls == 1 ? ProbeFixtures.DiscordFailed() : ProbeFixtures.Ok(); };
            hq.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (JoinArgs(args) == JoinArgs(EngineCommands.LaunchAlt(hq.ZapretDir, "general.bat")))
                {
                    hq.Processes.Processes.Clear();
                    hq.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 1221));
                    WriteLastChoiceFile(hq, "general.bat");
                    return FakeEngineHost.Result(0);
                }
                if (JoinArgs(args) == JoinArgs(EngineCommands.AutoSelect(hq.ZapretDir)))
                {
                    hq.Processes.Processes.Clear();
                    hq.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 1222));
                    WriteLastChoiceFile(hq, "general (ALT 2).bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            Check("startup confirm runs", cq.TryStartupAutoFlow() && hq.WaitIdle());
            Check("startup confirm once then autoselect", confirmQ == 1 && confirmQArg == "general.bat" &&
                cq.State.SelectedConfig == "general (ALT 2).bat" && cq.State.ClaimedSource == "auto" && cq.State.IconKind == TrayIconKind.Running &&
                hq.Engine.Calls.Count == 2 && hq.Probe.Calls == 2,
                "confirm=" + confirmQ + " arg=" + confirmQArg + " sel=" + cq.State.SelectedConfig + " eng=" + hq.Engine.Calls.Count);

            // Не сконфигурировано: TryStartupAutoFlow не запускается и не помечает флаг.
            Harness hu = new Harness(tmp, "startup-unconfigured");
            AppController cu = hu.MakeController();
            Check("startup unconfigured refused", !cu.TryStartupAutoFlow() && !cu.HasStartupAutoFlowRun && hu.Engine.Calls.Count == 0);

            // 0.6.0: автоподключение при старте выключено -> только пассивный статус, ручные действия работают.
            Harness hoff = new Harness(tmp, "startup-autoconnect-off");
            AppSettings offSettings = new AppSettings();
            offSettings.ZapretDir = hoff.ZapretDir;
            offSettings.SelectedConfig = "general.bat";
            offSettings.AutoConnectOnStart = false;
            hoff.Settings.Save(offSettings);
            hoff.Flowseal = new FakeFlowsealUpdateService();
            hoff.SelfUpdate = new FakeSelfUpdateService();
            AppController coff = hoff.MakeController();
            hoff.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            hoff.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (JoinArgs(args) == JoinArgs(EngineCommands.LaunchAlt(hoff.ZapretDir, "general.bat")))
                {
                    hoff.Processes.Processes.Clear();
                    hoff.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 1241));
                    WriteLastChoiceFile(hoff, "general.bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            Check("startup autoConnect off passive", !coff.State.AutoConnectOnStart && coff.State.AutostartWithWindows &&
                !coff.TryStartupAutoFlow() && !coff.HasStartupAutoFlowRun && hoff.Engine.Calls.Count == 0 && hoff.Probe.Calls == 0,
                "ac=" + coff.State.AutoConnectOnStart + " ran=" + coff.HasStartupAutoFlowRun + " eng=" + hoff.Engine.Calls.Count);
            Check("startup autoConnect off manual chain works", hoff.RunOp(delegate { return coff.TryRunChain(); }) &&
                hoff.LastOutcome != null && hoff.LastOutcome.Kind == OperationKind.Chain && hoff.LastOutcome.IsSuccess &&
                hoff.Engine.Calls.Count == 1 && hoff.Probe.Calls == 2 && !coff.State.ChainRunning && coff.State.IconKind == TrayIconKind.Running,
                hoff.LastOutcome == null ? "null" : hoff.LastOutcome.Title + "|" + hoff.LastOutcome.Message);

            // 0.6.1: VPN с маршрутом по умолчанию не блокирует StartupAutoFlow и цепочку.
            Harness hv = new Harness(tmp, "startup-vpn");
            hv.SaveSettings("general.bat");
            hv.Network.Snapshot = VpnDefaultSnapshot();
            AppController cvpn = hv.MakeController();
            hv.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            hv.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (JoinArgs(args) == JoinArgs(EngineCommands.LaunchAlt(hv.ZapretDir, "general.bat")))
                {
                    hv.Processes.Processes.Clear();
                    hv.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 1251));
                    WriteLastChoiceFile(hv, "general.bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            Check("startup vpn runs", cvpn.TryStartupAutoFlow() && hv.WaitIdle());
            Check("startup vpn green with warning", !cvpn.State.IsBusy && cvpn.State.IconKind == TrayIconKind.Running &&
                cvpn.State.Verdict.Color == StatusColor.Green && cvpn.State.ClaimedConfig == "general.bat" &&
                cvpn.State.Network != null && cvpn.State.Network.Kind == NetworkStatusKind.VpnDefault &&
                cvpn.State.Verdict.Checks[2].Mark == CheckMark.Warn &&
                cvpn.State.Verdict.Checks[2].Status.Contains("WireGuard Tunnel") &&
                cvpn.State.Verdict.Checks[2].Hint.Contains("обходу это не мешает") &&
                hv.Engine.Calls.Count == 1 && hv.Probe.Calls == 1,
                "icon=" + cvpn.State.IconKind + " color=" + cvpn.State.Verdict.Color +
                " net=" + (cvpn.State.Network == null ? "null" : cvpn.State.Network.Kind.ToString()));

            Harness hvc = new Harness(tmp, "startup-vpn-chain");
            hvc.SaveSettings("general.bat");
            hvc.Network.Snapshot = VpnDefaultSnapshot();
            hvc.Flowseal = new FakeFlowsealUpdateService();
            hvc.SelfUpdate = new FakeSelfUpdateService();
            AppController cvpnc = hvc.MakeController();
            hvc.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            hvc.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (JoinArgs(args) == JoinArgs(EngineCommands.LaunchAlt(hvc.ZapretDir, "general.bat")))
                {
                    hvc.Processes.Processes.Clear();
                    hvc.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 1252));
                    WriteLastChoiceFile(hvc, "general.bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            Check("startup vpn chain runs", hvc.RunOp(delegate { return cvpnc.TryRunChain(); }) &&
                hvc.LastOutcome != null && hvc.LastOutcome.Kind == OperationKind.Chain && hvc.LastOutcome.IsSuccess &&
                hvc.Engine.Calls.Count == 1 && hvc.Probe.Calls == 2 && !cvpnc.State.ChainRunning &&
                cvpnc.State.IconKind == TrayIconKind.Running &&
                cvpnc.State.Network != null && cvpnc.State.Network.Kind == NetworkStatusKind.VpnDefault,
                hvc.LastOutcome == null ? "null" : hvc.LastOutcome.Title + "|" + hvc.LastOutcome.Message +
                "|eng=" + hvc.Engine.Calls.Count + "|probe=" + hvc.Probe.Calls);

            // Шаг 3 цепочки: закреплённый ALT — только он, без автоподбора, без дублирующей проверки на шаге 4.
            Harness hch = new Harness(tmp, "startup-chain-pinned");
            hch.SaveSettings("general.bat");
            FakeFlowsealUpdateService fsu = new FakeFlowsealUpdateService();
            FakeSelfUpdateService tsu = new FakeSelfUpdateService();
            hch.Flowseal = fsu;
            hch.SelfUpdate = tsu;
            AppController cch = hch.MakeController();
            Check("startup chain pinned set", cch.SetPinnedConfig("general (ALT 2).bat"));
            hch.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            hch.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (JoinArgs(args) == JoinArgs(EngineCommands.LaunchAlt(hch.ZapretDir, "general (ALT 2).bat")))
                {
                    hch.Processes.Processes.Clear();
                    hch.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 1231));
                    WriteLastChoiceFile(hch, "general (ALT 2).bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            Check("startup chain pinned op", hch.RunOp(delegate { return cch.TryRunChain(); }));
            string chainPinnedSummary = string.Format(Strings.ChainSummaryFormat, Strings.ChainFlowsealNoChange, Strings.ChainTrayNoChange,
                string.Format(Strings.ChainAltFormat, "general (ALT 2).bat"), Strings.ChainDiscordOk, Strings.ChainYoutubeOk);
            Check("startup chain pinned outcome", hch.LastOutcome != null && hch.LastOutcome.Kind == OperationKind.Chain &&
                hch.LastOutcome.IsSuccess && hch.LastOutcome.Title == Strings.ChainDoneTitle &&
                hch.LastOutcome.Message == chainPinnedSummary,
                hch.LastOutcome == null ? "null" : hch.LastOutcome.Title + "|" + hch.LastOutcome.Message);
            Check("startup chain pinned engine only pinned", hch.Engine.Calls.Count == 1 &&
                JoinArgs(hch.Engine.Calls[0]) == JoinArgs(EngineCommands.LaunchAlt(hch.ZapretDir, "general (ALT 2).bat")) &&
                hch.Probe.Calls == 2 && cch.State.IsPinned && cch.State.PinnedConfig == "general (ALT 2).bat" &&
                cch.State.SelectedConfig == "general (ALT 2).bat" && cch.State.ClaimedConfig == "general (ALT 2).bat" &&
                cch.State.ClaimedSource == "manual",
                "eng=" + hch.Engine.Calls.Count + " probe=" + hch.Probe.Calls + " pin=" + cch.State.PinnedConfig);
        }

        // ================================================================ 0.5.0: фиксация ALT (pin/unpin)

        private static void TestPin(string tmp)
        {
            // settings.json: pinnedConfig сохраняется, старые файлы читаются, неизвестные поля сохраняются.
            string lad = Path.Combine(tmp, "pin-settings-local");
            SettingsStore store = new SettingsStore(lad);
            string full = store.FilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllText(full, "{\"schema\":1,\"zapretDir\":\"C:\\\\Flowseal\",\"selectedConfig\":\"general.bat\",\"futureOption\":\"keep-me\",\"futureNumber\":7}",
                new UTF8Encoding(false));
            bool corrupt = true;
            AppSettings old = store.Load(out corrupt);
            Check("pin old settings readable", !corrupt && old != null && old.PinnedConfig == "" &&
                old.SelectedConfig == "general.bat" && old.ExtraFields != null && old.ExtraFields.ContainsKey("futureOption") &&
                old.ExtraFields.ContainsKey("futureNumber"), corrupt ? "corrupt" : (old == null ? "null" : old.PinnedConfig));
            old.PinnedConfig = "general (ALT 2).bat";
            store.Save(old);
            string savedText = File.ReadAllText(full, new UTF8Encoding(false));
            Check("pin settings saved with extras", savedText.Contains("\"pinnedConfig\"") && savedText.Contains("\"general (ALT 2).bat\"") &&
                savedText.Contains("keep-me") && savedText.Contains("futureNumber"), savedText);
            bool corrupt2 = true;
            AppSettings reloaded = store.Load(out corrupt2);
            Check("pin settings reloaded", !corrupt2 && reloaded != null && reloaded.PinnedConfig == "general (ALT 2).bat" &&
                reloaded.ExtraFields != null && reloaded.ExtraFields.ContainsKey("futureOption"));
            reloaded.PinnedConfig = "";
            store.Save(reloaded);
            bool corrupt3 = true;
            AppSettings cleared = store.Load(out corrupt3);
            Check("pin settings cleared", !corrupt3 && cleared != null && cleared.PinnedConfig == "" && cleared.ExtraFields.ContainsKey("futureOption"));

            // Контроллер: закрепление/снятие, состояние, запись, extras.
            Harness h = new Harness(tmp, "pin-controller");
            string raw = "{\"schema\":1,\"zapretDir\":\"" + h.ZapretDir.Replace("\\", "\\\\") +
                "\",\"selectedConfig\":\"general (ALT 2).bat\",\"futureOption\":\"keep-me\"}";
            Directory.CreateDirectory(Path.GetDirectoryName(h.Settings.FilePath));
            File.WriteAllText(h.Settings.FilePath, raw, new UTF8Encoding(false));
            AppController c = h.MakeController();
            Check("pin controller initial", c.State.Configured && !c.State.IsPinned && c.State.PinnedConfig == "" && c.State.PinnedLine == "" &&
                c.State.SelectedConfig == "general (ALT 2).bat");
            Check("pin set valid", c.SetPinnedConfig("general.bat"));
            string pinnedLine = StatusEvaluator.PinnedLine("general.bat");
            Check("pin state set", c.State.IsPinned && c.State.PinnedConfig == "general.bat" && c.State.PinnedLine == pinnedLine &&
                pinnedLine.Contains("Закреплён:") && pinnedLine.Contains("автоподбор его не меняет") &&
                c.State.Tooltip.Contains(pinnedLine),
                c.State.PinnedLine + "|" + c.State.Tooltip);
            bool corruptC = true;
            AppSettings cs = h.Settings.Load(out corruptC);
            Check("pin controller persisted", !corruptC && cs != null && cs.PinnedConfig == "general.bat" &&
                cs.ExtraFields != null && cs.ExtraFields.ContainsKey("futureOption") &&
                File.ReadAllText(h.Settings.FilePath, new UTF8Encoding(false)).Contains("keep-me"));
            Check("pin set invalid rejected", !c.SetPinnedConfig("missing.bat") && c.State.PinnedConfig == "general.bat");
            Check("pin clear", c.ClearPinnedConfig() && !c.State.IsPinned && c.State.PinnedConfig == "" && c.State.PinnedLine == "" &&
                c.State.Tooltip.IndexOf("Закреплён:", StringComparison.Ordinal) < 0, c.State.Tooltip);
            AppSettings csCleared = h.Settings.Load(out corruptC);
            Check("pin clear persisted", !corruptC && csCleared != null && csCleared.PinnedConfig == "");

            // Смена папки: pin сохраняется только если такой ALT есть в новой папке; extras сохраняются.
            Harness hz = new Harness(tmp, "pin-folder");
            hz.SaveSettings("general.bat");
            AppController cz = hz.MakeController();
            Check("pin folder set", cz.SetPinnedConfig("general (ALT 10).bat"));
            string dirB = Path.Combine(hz.Root, "flowseal-b");
            Directory.CreateDirectory(Path.Combine(dirB, "bin"));
            File.WriteAllText(Path.Combine(dirB, "bin", "winws2.exe"), "stub");
            File.WriteAllText(Path.Combine(dirB, "general.bat"), "@echo off");
            File.WriteAllText(Path.Combine(dirB, "general (ALT 2).bat"), "@echo off");
            string errB = cz.SetZapretDirectory(dirB);
            Check("pin folder clears missing pin", errB == null && hz.Controller.State.Configured && !hz.Controller.State.IsPinned &&
                hz.Controller.State.PinnedConfig == "", errB + "|" + hz.Controller.State.PinnedConfig);
            Check("pin folder set existing", hz.Controller.SetPinnedConfig("general (ALT 2).bat"));
            string dirC = Path.Combine(hz.Root, "flowseal-c");
            Directory.CreateDirectory(Path.Combine(dirC, "bin"));
            File.WriteAllText(Path.Combine(dirC, "bin", "winws2.exe"), "stub");
            File.WriteAllText(Path.Combine(dirC, "general.bat"), "@echo off");
            File.WriteAllText(Path.Combine(dirC, "general (ALT 2).bat"), "@echo off");
            string errC = hz.Controller.SetZapretDirectory(dirC);
            Check("pin folder keeps existing pin", errC == null && hz.Controller.State.IsPinned &&
                hz.Controller.State.PinnedConfig == "general (ALT 2).bat", errC + "|" + hz.Controller.State.PinnedConfig);

            // Ручной выбор другого ALT при закреплённом: вопрос «Сменить закреплённый ALT?» (дефолт «Нет»).
            Harness hs = new Harness(tmp, "pin-select");
            hs.SaveSettings("general.bat");
            AppController csel = hs.MakeController();
            Check("pin select setup", csel.SetPinnedConfig("general.bat"));
            int asked = 0;
            string askedArg = null;
            // Без обработчика подтверждения — «Нет»: выбор не меняется, вопрос не задаётся.
            Check("pin select default no handler", !csel.SelectConfig("general (ALT 2).bat") &&
                csel.State.SelectedConfig == "general.bat" && csel.State.PinnedConfig == "general.bat" && asked == 0,
                "sel=" + csel.State.SelectedConfig + " pin=" + csel.State.PinnedConfig + " asked=" + asked);
            csel.PinnedChangeConfirmation = delegate (string name) { asked++; askedArg = name; return false; };
            asked = 0;
            Check("pin select declined", !csel.SelectConfig("general (ALT 2).bat") && asked == 1 && askedArg == "general (ALT 2).bat" &&
                csel.State.SelectedConfig == "general.bat" && csel.State.PinnedConfig == "general.bat",
                asked + "|" + askedArg + "|" + csel.State.SelectedConfig);
            csel.PinnedChangeConfirmation = delegate (string name) { asked++; askedArg = name; return true; };
            asked = 0;
            Check("pin select confirmed", csel.SelectConfig("general (ALT 2).bat") && csel.State.SelectedConfig == "general (ALT 2).bat" &&
                csel.State.PinnedConfig == "general (ALT 2).bat" && asked == 1 && askedArg == "general (ALT 2).bat",
                asked + "|" + csel.State.PinnedConfig);
            // Выбор того же закреплённого ALT вопроса не задаёт.
            asked = 0;
            Check("pin select same no question", csel.SelectConfig("general (ALT 2).bat") && asked == 0);

            // «Запустить» при закреплённом и выбранном другом: спросить, Да -> перезакрепить и запустить.
            Harness hl = new Harness(tmp, "pin-launch");
            AppSettings ls = new AppSettings();
            ls.ZapretDir = hl.ZapretDir;
            ls.SelectedConfig = "general.bat";
            ls.PinnedConfig = "general (ALT 2).bat";
            hl.Settings.Save(ls);
            AppController cl = hl.MakeController();
            Check("pin launch setup", cl.State.IsPinned && cl.State.PinnedConfig == "general (ALT 2).bat" &&
                cl.State.SelectedConfig == "general.bat");
            cl.PinnedChangeConfirmation = delegate { return false; };
            int engBefore = hl.Engine.Calls.Count;
            Check("pin launch declined", !cl.TryStartLaunchAlt() && hl.Engine.Calls.Count == engBefore &&
                cl.State.PinnedConfig == "general (ALT 2).bat" && cl.State.SelectedConfig == "general.bat");
            int launchAsked = 0;
            string launchArg = null;
            cl.PinnedChangeConfirmation = delegate (string name) { launchAsked++; launchArg = name; return true; };
            hl.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                hl.Processes.Processes.Clear();
                hl.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 1301));
                WriteLastChoiceFile(hl, "general.bat");
                return FakeEngineHost.Result(0);
            };
            Check("pin launch confirmed op", hl.RunOp(delegate { return cl.TryStartLaunchAlt(); }));
            Check("pin launch confirmed", launchAsked == 1 && launchArg == "general.bat" &&
                cl.State.PinnedConfig == "general.bat" && cl.State.SelectedConfig == "general.bat" &&
                hl.Engine.Calls.Count == 1 && JoinArgs(hl.Engine.Calls[0]) == JoinArgs(EngineCommands.LaunchAlt(hl.ZapretDir, "general.bat")),
                launchAsked + "|" + launchArg + "|" + cl.State.PinnedConfig + "|" + hl.Engine.Calls.Count);
            // Без обработчика — «Нет»: запуск не начинается.
            Harness hl2 = new Harness(tmp, "pin-launch-default");
            AppSettings ls2 = new AppSettings();
            ls2.ZapretDir = hl2.ZapretDir;
            ls2.SelectedConfig = "general.bat";
            ls2.PinnedConfig = "general (ALT 2).bat";
            hl2.Settings.Save(ls2);
            AppController cl2 = hl2.MakeController();
            Check("pin launch default no", !cl2.TryStartLaunchAlt() && hl2.Engine.Calls.Count == 0 &&
                cl2.State.PinnedConfig == "general (ALT 2).bat" && cl2.State.SelectedConfig == "general.bat");
            // Запуск закреплённого (selected == pinned) вопроса не задаёт.
            AppSettings ls3 = new AppSettings();
            ls3.ZapretDir = hl2.ZapretDir;
            ls3.SelectedConfig = "general (ALT 2).bat";
            ls3.PinnedConfig = "general (ALT 2).bat";
            hl2.Settings.Save(ls3);
            AppController cl3 = hl2.MakeController();
            string launchSameArg = null;
            cl3.PinnedChangeConfirmation = delegate (string name) { launchSameArg = name; return false; };
            hl2.Engine.Handler = delegate
            {
                hl2.Processes.Processes.Clear();
                hl2.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 1302));
                WriteLastChoiceFile(hl2, "general (ALT 2).bat");
                return FakeEngineHost.Result(0);
            };
            Check("pin launch same no question", hl2.RunOp(delegate { return cl3.TryStartLaunchAlt(); }) && launchSameArg == null &&
                cl3.State.PinnedConfig == "general (ALT 2).bat", launchSameArg);

            // Явный автоподбор при закреплённом: спросить «Снять закрепление и подобрать?»; победитель не закрепляется.
            Harness ha = new Harness(tmp, "pin-autoselect");
            ha.SaveSettings("general.bat");
            AppController ca = ha.MakeController();
            Check("pin autoselect setup", ca.SetPinnedConfig("general (ALT 2).bat"));
            ca.PinnedAutoSelectConfirmation = delegate { return false; };
            ha.Engine.Handler = delegate { return FakeEngineHost.Result(9); };
            Check("pin autoselect declined", !ca.TryAutoSelect() && ha.Engine.Calls.Count == 0 &&
                ca.State.IsPinned && ca.State.PinnedConfig == "general (ALT 2).bat");
            Harness ha2 = new Harness(tmp, "pin-autoselect-default");
            ha2.SaveSettings("general.bat");
            AppController ca2 = ha2.MakeController();
            Check("pin autoselect default setup", ca2.SetPinnedConfig("general (ALT 2).bat"));
            ha2.Engine.Handler = delegate { return FakeEngineHost.Result(9); };
            Check("pin autoselect default no", !ca2.TryAutoSelect() && ha2.Engine.Calls.Count == 0 &&
                ca2.State.IsPinned && ca2.State.PinnedConfig == "general (ALT 2).bat");
            int autoAsked = 0;
            string autoArg = null;
            ca.PinnedAutoSelectConfirmation = delegate (string pinnedName) { autoAsked++; autoArg = pinnedName; return true; };
            ha.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            ha.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (JoinArgs(args) == JoinArgs(EngineCommands.AutoSelect(ha.ZapretDir)))
                {
                    ha.Processes.Processes.Clear();
                    ha.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 1401));
                    WriteLastChoiceFile(ha, "general (ALT 10).bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            Check("pin autoselect confirmed op", ha.RunOp(delegate { return ca.TryAutoSelect(); }));
            Check("pin autoselect confirmed", autoAsked == 1 && autoArg == "general (ALT 2).bat" &&
                !ca.State.IsPinned && ca.State.PinnedConfig == "" && ca.State.SelectedConfig == "general (ALT 10).bat" &&
                ha.Engine.Calls.Count == 1 && JoinArgs(ha.Engine.Calls[0]) == JoinArgs(EngineCommands.AutoSelect(ha.ZapretDir)),
                autoAsked + "|" + autoArg + "|" + ca.State.PinnedConfig + "|" + ca.State.SelectedConfig + "|" + ha.Engine.Calls.Count);
            bool corruptA; AppSettings autoSettings = ha.Settings.Load(out corruptA);
            Check("pin autoselect winner not pinned", !corruptA && autoSettings != null && autoSettings.PinnedConfig == "" &&
                autoSettings.SelectedConfig == "general (ALT 10).bat");
        }

        // ================================================================ 0.5.0: ConfirmDialog / MessageDialog (поверх всех окон)

        private static void TestDialogs(string tmp)
        {
            // ConfirmDialog: Да/Нет, по умолчанию «Нет», TopMost на время показа, ShowInTaskbar, закрытие снимает TopMost.
            using (ConfirmDialog dlg = new ConfirmDialog(Strings.StartupDiscordRestartTitle, Strings.StartupDiscordRestartHeader,
                Strings.StartupDiscordRestartQuestion, 1.0f))
            {
                Check("dialog confirm texts", dlg.Text == Strings.StartupDiscordRestartTitle && dlg.HeadingText == Strings.StartupDiscordRestartHeader &&
                    dlg.MessageText == Strings.StartupDiscordRestartQuestion && dlg.YesButton.Text == Strings.DialogButtonYes &&
                    dlg.NoButton.Text == Strings.DialogButtonNo && AllButtonsHaveAccessibleName(dlg));
                Check("dialog confirm default no", dlg.AcceptButton == dlg.NoButton && dlg.CancelButton == dlg.NoButton &&
                    dlg.DialogResult == DialogResult.No && dlg.NoButton.DialogResult == DialogResult.No &&
                    dlg.YesButton.DialogResult == DialogResult.Yes && dlg.NoButton.StyleKind == FlatButtonStyle.Primary &&
                    dlg.YesButton.StyleKind == FlatButtonStyle.Secondary);
                Check("dialog confirm geometry", dlg.YesButton.Height == 32 && dlg.NoButton.Height == 32 &&
                    dlg.YesButton.Width == 112 && dlg.NoButton.Width == 112 && dlg.Glyph.Kind == MessageDialogKind.Question &&
                    dlg.Glyph.Width == 40 && dlg.Glyph.Height == 40 && dlg.BackColor == Theme.PageBackground);
                bool topDuring = false, taskbarDuring = false, visibleDuring = false;
                dlg.StartPosition = FormStartPosition.Manual;
                dlg.Location = new Point(-32000, -32000);
                dlg.Shown += delegate
                {
                    topDuring = dlg.TopMost;
                    taskbarDuring = dlg.ShowInTaskbar;
                    visibleDuring = dlg.Visible;
                    ClickFlatButton(dlg.NoButton);
                };
                DialogResult noResult = DialogOnTop.ShowModal(dlg, null);
                Check("dialog confirm modal no", noResult == DialogResult.No && topDuring && taskbarDuring && visibleDuring && !dlg.TopMost,
                    noResult + "|top=" + topDuring + "|task=" + taskbarDuring + "|after=" + dlg.TopMost);
            }
            using (ConfirmDialog dlgYes = new ConfirmDialog(Strings.PinnedDialogTitle, Strings.PinnedQuestionChangeHeader, "Сменить?", 1.0f))
            using (Form hiddenOwner = new Form())
            {
                hiddenOwner.StartPosition = FormStartPosition.Manual;
                hiddenOwner.Location = new Point(-32000, -32000);
                hiddenOwner.ClientSize = new Size(100, 60);
                // Владелец скрыт: диалог всё равно показывается сам по себе и поверх.
                bool topYes = false;
                dlgYes.StartPosition = FormStartPosition.Manual;
                dlgYes.Location = new Point(-32000, -32000);
                dlgYes.Shown += delegate
                {
                    topYes = dlgYes.TopMost && dlgYes.ShowInTaskbar && dlgYes.Visible;
                    ClickFlatButton(dlgYes.YesButton);
                };
                DialogResult yesResult = DialogOnTop.ShowModal(dlgYes, hiddenOwner);
                Check("dialog confirm modal yes hidden owner", yesResult == DialogResult.Yes && topYes && !dlgYes.TopMost,
                    yesResult + "|top=" + topYes + "|after=" + dlgYes.TopMost);
            }
            // Владелец видим: показ модальный с owner, TopMost также ставится на время показа.
            using (ConfirmDialog owned = new ConfirmDialog("T", "H", "M", 1.0f))
            using (Form visibleOwner = new Form())
            {
                visibleOwner.StartPosition = FormStartPosition.Manual;
                visibleOwner.Location = new Point(-32000, -32000);
                visibleOwner.ClientSize = new Size(200, 120);
                visibleOwner.Show();
                Application.DoEvents();
                bool ownedTop = false;
                owned.StartPosition = FormStartPosition.Manual;
                owned.Location = new Point(-32000, -32000);
                owned.Shown += delegate
                {
                    ownedTop = owned.TopMost && owned.ShowInTaskbar && owned.Visible && ReferenceEquals(owned.Owner, visibleOwner);
                    ClickFlatButton(owned.NoButton);
                };
                DialogResult rOwned = DialogOnTop.ShowModal(owned, visibleOwner);
                Check("dialog confirm visible owner", rOwned == DialogResult.No && ownedTop && !owned.TopMost,
                    rOwned + "|top=" + ownedTop + "|after=" + owned.TopMost);
                visibleOwner.Close();
            }

            // MessageDialog: Info / Warning / Error, OK, акценты-иконки, TopMost на время показа.
            MessageDialog[] kinds = new MessageDialog[]
            {
                MessageDialog.Info("I", "Информация", "Текст", 1.0f),
                MessageDialog.Warning("W", "Предупреждение", "Текст", 1.0f),
                MessageDialog.Error("E", "Ошибка", "Текст", 1.0f)
            };
            MessageDialogKind[] expectedKinds = new MessageDialogKind[] { MessageDialogKind.Info, MessageDialogKind.Warning, MessageDialogKind.Error };
            Color[] expectedAccents = new Color[] { Theme.AccentBlue, Theme.AccentYellow, Theme.AccentRed };
            for (int i = 0; i < kinds.Length; i++)
            {
                using (MessageDialog md = kinds[i])
                {
                    Check("dialog message " + expectedKinds[i], md.Kind == expectedKinds[i] && md.OkButton.Text == Strings.DialogButtonOk &&
                        md.AcceptButton == md.OkButton && md.CancelButton == md.OkButton && md.DialogResult == DialogResult.OK &&
                        md.Glyph.Kind == expectedKinds[i] && DialogGlyph.AccentFor(expectedKinds[i]) == expectedAccents[i] &&
                        DialogGlyph.AccentFor(expectedKinds[i]).ToArgb() == expectedAccents[i].ToArgb() &&
                        !string.IsNullOrEmpty(md.Glyph.AccessibleName) && AllButtonsHaveAccessibleName(md) &&
                        md.OkButton.Height == 32 && md.OkButton.Width == 112,
                        md.Kind + "|" + md.OkButton.Text + "|" + md.OkButton.Height);
                    bool topMsg = false, taskMsg = false;
                    md.StartPosition = FormStartPosition.Manual;
                    md.Location = new Point(-32000, -32000);
                    md.Shown += delegate
                    {
                        topMsg = md.TopMost && md.ShowInTaskbar && md.Visible;
                        taskMsg = md.OkButton.Focused;
                        ClickFlatButton(md.OkButton);
                    };
                    DialogResult okResult = DialogOnTop.ShowModal(md, null);
                    Check("dialog message modal " + expectedKinds[i], okResult == DialogResult.OK && topMsg && !md.TopMost,
                        okResult + "|top=" + topMsg + "|after=" + md.TopMost + "|focus=" + taskMsg);
                }
            }

            // Рендер тёмных диалогов и прямоугольной геометрии 0 px.
            using (ConfirmDialog shot = new ConfirmDialog(Strings.StartupDiscordRestartTitle, Strings.StartupDiscordRestartHeader,
                Strings.StartupDiscordRestartQuestion, 1.0f))
            {
                shot.StartPosition = FormStartPosition.Manual;
                shot.Location = new Point(-32000, -32000);
                shot.Show();
                Application.DoEvents();
                using (Bitmap bmp = DarkShot(shot, shot.Width, shot.Height))
                {
                    double luma = DarkMeanLuma(bmp);
                    Check("dialog dark render", luma > 0 && luma < 85, luma.ToString("0.0"));
                }
                shot.Close();
            }
            using (MessageDialog shotErr = MessageDialog.Error("Ошибка", "Ошибка", "Текст ошибки", 1.0f))
            {
                shotErr.StartPosition = FormStartPosition.Manual;
                shotErr.Location = new Point(-32000, -32000);
                shotErr.Show();
                Application.DoEvents();
                using (Bitmap bmp = DarkShot(shotErr, shotErr.Width, shotErr.Height))
                {
                    double luma = DarkMeanLuma(bmp);
                    Check("dialog error dark render", luma > 0 && luma < 85, luma.ToString("0.0"));
                }
                shotErr.Close();
            }
        }

        // ================================================================ 0.5.0: геометрия 0 px (рендер углов)

        private static void TestGeometry(string tmp)
        {
            // Карточка без тени: заливка и рамка строго до угла (0,0), без скругления.
            using (CardPanel card = new CardPanel())
            using (Bitmap bmp = new Bitmap(160, 80))
            {
                card.UiScale = 1f;
                card.DrawShadow = false;
                card.Size = new Size(160, 80);
                card.DrawToBitmap(bmp, new Rectangle(0, 0, 160, 80));
                Check("geometry card square corners", bmp.GetPixel(0, 0).ToArgb() == Theme.CardBorder.ToArgb() &&
                    bmp.GetPixel(1, 1).ToArgb() == Theme.CardBackground.ToArgb() &&
                    bmp.GetPixel(80, 0).ToArgb() == Theme.CardBorder.ToArgb() &&
                    bmp.GetPixel(159, 79).ToArgb() == Theme.CardBorder.ToArgb() &&
                    bmp.GetPixel(158, 78).ToArgb() == Theme.CardBackground.ToArgb(),
                    bmp.GetPixel(0, 0) + "|" + bmp.GetPixel(1, 1) + "|" + bmp.GetPixel(80, 0) + "|" + bmp.GetPixel(159, 79) + "|" + bmp.GetPixel(158, 78));
            }
            // Карточка с мягкой тенью: рамка у угла (inset=4) на месте, скруглённой дуги нет.
            using (CardPanel shadowCard = new CardPanel())
            using (Bitmap bmp = new Bitmap(160, 80))
            {
                shadowCard.UiScale = 1f;
                shadowCard.Size = new Size(160, 80);
                shadowCard.DrawToBitmap(bmp, new Rectangle(0, 0, 160, 80));
                Check("geometry card shadow square", bmp.GetPixel(4, 4).ToArgb() == Theme.CardBorder.ToArgb() &&
                    bmp.GetPixel(155, 74).ToArgb() == Theme.CardBorder.ToArgb() &&
                    bmp.GetPixel(20, 20).ToArgb() == Theme.CardBackground.ToArgb() &&
                    bmp.GetPixel(3, 3).ToArgb() != Theme.CardBackground.ToArgb(),
                    bmp.GetPixel(4, 4) + "|" + bmp.GetPixel(155, 74) + "|" + bmp.GetPixel(20, 20) + "|" + bmp.GetPixel(3, 3));
            }
            // Баннер: прямоугольная полоса во всю ширину, рамка 1 px, акцент слева 4 px.
            using (BannerPanel banner = new BannerPanel(1f, 1f))
            using (Bitmap bmp = new Bitmap(400, 96))
            {
                banner.SetContent(StatusColor.Green, TrayIconKind.Running, "Заголовок", "Пояснение");
                banner.Size = new Size(400, 96);
                banner.DrawToBitmap(bmp, new Rectangle(0, 0, 400, 96));
                Theme.BannerPalette pal = Theme.BannerPaletteFor(StatusColor.Green);
                Check("geometry banner strip", bmp.GetPixel(0, 0).ToArgb() == pal.Border.ToArgb() &&
                    bmp.GetPixel(0, 40).ToArgb() == pal.Border.ToArgb() &&
                    bmp.GetPixel(1, 40).ToArgb() == pal.Accent.ToArgb() &&
                    bmp.GetPixel(3, 40).ToArgb() == pal.Accent.ToArgb() &&
                    bmp.GetPixel(4, 40).ToArgb() == pal.Background.ToArgb() &&
                    bmp.GetPixel(399, 40).ToArgb() == pal.Border.ToArgb() &&
                    bmp.GetPixel(398, 40).ToArgb() == pal.Background.ToArgb() &&
                    bmp.GetPixel(1, 1).ToArgb() == pal.Accent.ToArgb(),
                    bmp.GetPixel(0, 0) + "|" + bmp.GetPixel(1, 40) + "|" + bmp.GetPixel(4, 40) + "|" + bmp.GetPixel(3, 40));
            }
            // Кнопки: 0 px, 1 px рамка, прямоугольные углы (не фон родителя), единая высота 32.
            using (Form host = new Form())
            using (Panel panel = new Panel())
            {
                host.StartPosition = FormStartPosition.Manual;
                host.Location = new Point(-32000, -32000);
                host.ClientSize = new Size(300, 120);
                panel.BackColor = Theme.PageBackground;
                panel.Size = new Size(300, 120);
                host.Controls.Add(panel);
                FlatButton primary = new FlatButton();
                primary.StyleKind = FlatButtonStyle.Primary;
                primary.Text = "Подобрать";
                primary.Size = new Size(120, Theme.ButtonHeight);
                primary.Location = new Point(8, 8);
                FlatButton secondary = new FlatButton();
                secondary.StyleKind = FlatButtonStyle.Secondary;
                secondary.Text = "Закрыть";
                secondary.Size = new Size(120, Theme.ButtonHeight);
                secondary.Location = new Point(140, 8);
                panel.Controls.Add(primary);
                panel.Controls.Add(secondary);
                host.Show();
                Application.DoEvents();
                using (Bitmap bmp = new Bitmap(300, 120))
                {
                    panel.DrawToBitmap(bmp, new Rectangle(0, 0, 300, 120));
                    Color pCorner = bmp.GetPixel(8, 8);
                    Color pFill = bmp.GetPixel(68, 16);
                    Color pTopEdge = bmp.GetPixel(68, 8);
                    Color sCorner = bmp.GetPixel(140, 8);
                    Color sFill = bmp.GetPixel(200, 16);
                    Check("geometry buttons square", primary.Height == 32 && secondary.Height == 32 &&
                        pCorner.ToArgb() == Theme.PrimaryButtonPressed.ToArgb() && pCorner.ToArgb() != Theme.PageBackground.ToArgb() &&
                        pFill.ToArgb() == Theme.PrimaryButton.ToArgb() && pTopEdge.ToArgb() == Theme.PrimaryButtonPressed.ToArgb() &&
                        sCorner.ToArgb() == Theme.SecondaryBorder.ToArgb() && sFill.ToArgb() == Theme.SecondaryButton.ToArgb() &&
                        bmp.GetPixel(7, 8).ToArgb() == Theme.PageBackground.ToArgb(),
                        pCorner + "|" + pFill + "|" + pTopEdge + "|" + sCorner + "|" + sFill);
                }
                // Чекбокс: квадрат 0 px, рамка 1 px; фокусное кольцо прямоугольное.
                FlatCheckBox check = new FlatCheckBox();
                check.Text = Strings.PinCheckBox;
                check.BackColor = Theme.CardBackground;
                check.Size = new Size(240, 28);
                check.Location = new Point(8, 60);
                panel.Controls.Add(check);
                using (Bitmap bmp = new Bitmap(240, 28))
                {
                    check.DrawToBitmap(bmp, new Rectangle(0, 0, 240, 28));
                    Check("geometry checkbox square", bmp.GetPixel(4, 4).ToArgb() == Theme.SecondaryBorder.ToArgb() &&
                        bmp.GetPixel(5, 5).ToArgb() == Theme.InputBackground.ToArgb() &&
                        bmp.GetPixel(3, 4).ToArgb() == Theme.CardBackground.ToArgb(),
                        bmp.GetPixel(4, 4) + "|" + bmp.GetPixel(5, 5));
                }
                // Поле ввода в рамке: 0 px, 1 px рамка.
                InputHostPanel inputHost = new InputHostPanel();
                inputHost.BackColor = Theme.CardBackground;
                inputHost.Size = new Size(200, 32);
                inputHost.Padding = new Padding(8, 6, 8, 6);
                DarkTextBox box = new DarkTextBox();
                box.Dock = DockStyle.Fill;
                inputHost.Controls.Add(box);
                panel.Controls.Add(inputHost);
                using (Bitmap bmp = new Bitmap(200, 32))
                {
                    inputHost.DrawToBitmap(bmp, new Rectangle(0, 0, 200, 32));
                    Check("geometry input square", bmp.GetPixel(0, 0).ToArgb() == Theme.InputBorder.ToArgb() &&
                        bmp.GetPixel(1, 1).ToArgb() == Theme.InputBackground.ToArgb(),
                        bmp.GetPixel(0, 0) + "|" + bmp.GetPixel(1, 1));
                }
                // DarkComboBox: закрытое поле 0 px, 1 px рамка.
                DarkComboBox combo = new DarkComboBox();
                combo.BackColor = Theme.CardBackground;
                combo.Size = new Size(220, 28);
                combo.Items.Add("general.bat");
                combo.SelectedIndex = 0;
                panel.Controls.Add(combo);
                using (Bitmap bmp = new Bitmap(220, 28))
                {
                    combo.DrawToBitmap(bmp, new Rectangle(0, 0, 220, 28));
                    Check("geometry combo square", bmp.GetPixel(0, 0).ToArgb() == Theme.InputBorder.ToArgb() &&
                        bmp.GetPixel(1, 1).ToArgb() == Theme.InputBackground.ToArgb(),
                        bmp.GetPixel(0, 0) + "|" + bmp.GetPixel(1, 1));
                }
                host.Close();
            }
            // Значок-акцент диалога: прямоугольная плашка 0 px.
            using (DialogGlyph glyph = new DialogGlyph())
            using (Bitmap bmp = new Bitmap(40, 40))
            {
                glyph.Kind = MessageDialogKind.Error;
                glyph.BackColor = Theme.CardBackground;
                glyph.Size = new Size(40, 40);
                glyph.DrawToBitmap(bmp, new Rectangle(0, 0, 40, 40));
                Check("geometry dialog glyph square", bmp.GetPixel(0, 0).ToArgb() == Theme.AccentRed.ToArgb() &&
                    bmp.GetPixel(1, 1).ToArgb() == Theme.InputBackground.ToArgb(),
                    bmp.GetPixel(0, 0) + "|" + bmp.GetPixel(1, 1));
            }
        }

        // ================================================================ 0.6.5: иконка трея и приложения — ASCII-енот

        private static void TestIconsStatic(string tmp)
        {
            // Цвета статуса (палитра 0.5.0-0.6.5).
            Check("icon-static running green", IconFactory.IndicatorColor(TrayIconKind.Running).ToArgb() == Theme.AccentGreen.ToArgb() &&
                Theme.AccentGreen.ToArgb() == Color.FromArgb(0x36, 0xCC, 0x86).ToArgb());
            Check("icon-static busy blue", IconFactory.IndicatorColor(TrayIconKind.Busy).ToArgb() == Theme.AccentBlue.ToArgb() &&
                Theme.AccentBlue.ToArgb() == Color.FromArgb(0x5A, 0x9B, 0xFF).ToArgb());
            Check("icon-static not configured gray", IconFactory.IndicatorColor(TrayIconKind.NotConfigured).ToArgb() == Color.FromArgb(0xC6, 0xD0, 0xDD).ToArgb());
            TrayIconKind[] yellowKinds = new TrayIconKind[]
            {
                TrayIconKind.VpnDefault, TrayIconKind.ServiceManaged, TrayIconKind.ServiceInstalledWarning,
                TrayIconKind.UnknownConfig, TrayIconKind.KnownWarning, TrayIconKind.NotChecked, TrayIconKind.YoutubeWarning
            };
            bool yellowOk = true;
            foreach (TrayIconKind k in yellowKinds)
                if (IconFactory.IndicatorColor(k).ToArgb() != Theme.AccentYellow.ToArgb()) yellowOk = false;
            Check("icon-static yellow kinds", yellowOk && Theme.AccentYellow.ToArgb() == Color.FromArgb(0xF5, 0xB9, 0x42).ToArgb());
            TrayIconKind[] redKinds = new TrayIconKind[]
            {
                TrayIconKind.Off, TrayIconKind.Conflict, TrayIconKind.DiscordFailed, TrayIconKind.EngineError
            };
            bool redOk = true;
            foreach (TrayIconKind k in redKinds)
                if (IconFactory.IndicatorColor(k).ToArgb() != Theme.AccentRed.ToArgb()) redOk = false;
            Check("icon-static red kinds", redOk && Theme.AccentRed.ToArgb() == Color.FromArgb(0xF0, 0x65, 0x65).ToArgb());
            Check("icon-static neutral fallback", IconFactory.IndicatorColor((TrayIconKind)999).ToArgb() == Theme.AccentNeutral.ToArgb());

            // 0.6.5: один и тот же ASCII-енот на тёмной подложке #121821 для всех статусов и размеров 16/32;
            // альфа-маска (силуэт) совпадает, различаются только пиксели самого енота (его цвет).
            Array kinds = Enum.GetValues(typeof(TrayIconKind));
            int[] sizes = new int[] { 16, 32 };
            int bgArgb = RaccoonArt.TrayBackColor.ToArgb();
            foreach (int size in sizes)
            {
                using (Bitmap reference = IconFactory.CreateStatusBitmap(TrayIconKind.Off, size))
                {
                    bool alphaSame = true;
                    bool inkMaskSame = true;
                    bool diffOnlyInk = true;
                    bool inkColorsOk = true;
                    string inkBad = "";
                    int diffKinds = 0;
                    foreach (TrayIconKind kind in kinds)
                    {
                        using (Bitmap bmp = IconFactory.CreateStatusBitmap(kind, size))
                        {
                            bool differs = false;
                            for (int yy = 0; yy < size; yy++)
                            {
                                for (int xx = 0; xx < size; xx++)
                                {
                                    Color a = reference.GetPixel(xx, yy);
                                    Color b = bmp.GetPixel(xx, yy);
                                    if (a.A != b.A) alphaSame = false;
                                    bool aInk = a.ToArgb() != bgArgb;
                                    bool bInk = b.ToArgb() != bgArgb;
                                    if (aInk != bInk) inkMaskSame = false;
                                    if (a.ToArgb() != b.ToArgb())
                                    {
                                        differs = true;
                                        if (!aInk || !bInk) diffOnlyInk = false;
                                    }
                                }
                            }
                            if (differs) diffKinds++;
                            Color expected = IconFactory.IndicatorColor(kind);
                            Color ink = InkPixel(bmp);
                            if (!DarkNear(ink, expected, size == 32 ? 28 : 60))
                            {
                                inkColorsOk = false;
                                inkBad += kind + "=" + ink + " vs " + expected + "; ";
                            }
                        }
                    }
                    Check("icon-static ink colors " + size, inkColorsOk, inkBad);
                    Check("icon-static alpha mask same " + size, alphaSame);
                    Check("icon-static ink mask same " + size, inkMaskSame);
                    Check("icon-static differences only ink " + size, diffOnlyInk && diffKinds >= 4, "diffKinds=" + diffKinds);
                    Check("icon-static dark backing " + size, reference.GetPixel(0, 0).ToArgb() == bgArgb, reference.GetPixel(0, 0).ToString());
                }
            }

            // Одинаковые цвета -> одинаковая иконка (Off и DiscordFailed оба красные).
            using (Bitmap a = IconFactory.CreateStatusBitmap(TrayIconKind.Off, 32))
            using (Bitmap b = IconFactory.CreateStatusBitmap(TrayIconKind.DiscordFailed, 32))
            {
                bool identical = true;
                for (int yy = 0; yy < 32 && identical; yy++)
                    for (int xx = 0; xx < 32 && identical; xx++)
                        if (a.GetPixel(xx, yy).ToArgb() != b.GetPixel(xx, yy).ToArgb()) identical = false;
                Check("icon-static same color same icon", identical);
            }

            // Иконка читается на тёмной и светлой панели задач: тёмная подложка #121821 и цветной енот.
            using (Bitmap running = IconFactory.CreateStatusBitmap(TrayIconKind.Running, 32))
            using (Bitmap darkBg = CompositeOn(running, Color.FromArgb(0x0E, 0x13, 0x1B)))
            using (Bitmap lightBg = CompositeOn(running, Color.White))
            {
                int greenOnDark = 0, greenOnLight = 0, darkTileOnLight = 0;
                for (int yy = 0; yy < 32; yy++)
                    for (int xx = 0; xx < 32; xx++)
                    {
                        Color d = darkBg.GetPixel(xx, yy);
                        Color l = lightBg.GetPixel(xx, yy);
                        if (DarkNear(d, Theme.AccentGreen, 40)) greenOnDark++;
                        if (DarkNear(l, Theme.AccentGreen, 40)) greenOnLight++;
                        if (l.R < 60 && l.G < 60 && l.B < 70) darkTileOnLight++;
                    }
                Check("icon-static dark taskbar visible", greenOnDark >= 20, "green=" + greenOnDark);
                Check("icon-static light taskbar visible", darkTileOnLight >= 400 && greenOnLight >= 20,
                    "tile=" + darkTileOnLight + " green=" + greenOnLight);
            }

            // app.ico — тот же зелёный ASCII-енот (Running), без точки статуса и без вектора.
            using (Bitmap app = IconFactory.CreateAppBitmap(32))
            using (Bitmap running32 = IconFactory.CreateStatusBitmap(TrayIconKind.Running, 32))
            {
                bool identical = true;
                for (int yy = 0; yy < 32 && identical; yy++)
                    for (int xx = 0; xx < 32 && identical; xx++)
                        if (app.GetPixel(xx, yy).ToArgb() != running32.GetPixel(xx, yy).ToArgb()) identical = false;
                Check("icon-static app bitmap same as green running", identical);
            }
            // PNG-кадр 32 из app.ico (напрямую, т.к. Icon.ToBitmap в .NET Framework не декодирует PNG-кадры).
            byte[] icoBytes = new EmbeddedAssets().Read(EngineInfo.AppIconResourceName);
            using (Bitmap frame32 = LoadIcoPngFrame(icoBytes, 32))
            using (Bitmap expected = IconFactory.CreateAppBitmap(32))
            {
                bool same = frame32 != null && frame32.Width == 32 && frame32.Height == 32;
                if (same)
                {
                    for (int yy = 0; yy < 32 && same; yy++)
                        for (int xx = 0; xx < 32 && same; xx++)
                            if (frame32.GetPixel(xx, yy).ToArgb() != expected.GetPixel(xx, yy).ToArgb()) same = false;
                }
                Check("icon-static app.ico 32 matches green ASCII raccoon", same);
            }
            using (Icon appIcon = IconFactory.CreateAppIcon(32))
                Check("icon-static app.ico loads via Icon", appIcon.Width == 32 && appIcon.Height == 32);

            // app.ico: 8 PNG-кадров 16/20/24/32/48/64/128/256, 32 bpp, статичный.
            byte[] ico = new EmbeddedAssets().Read(EngineInfo.AppIconResourceName);
            int count = BitConverter.ToUInt16(ico, 4);
            int[] expectedSizes = new int[] { 16, 20, 24, 32, 48, 64, 128, 256 };
            bool headerOk = ico.Length > 6 && ico[0] == 0 && ico[1] == 0 && ico[2] == 1 && ico[3] == 0 && count == expectedSizes.Length;
            bool sizesOk = headerOk;
            bool pngOk = headerOk;
            bool bppOk = headerOk;
            if (headerOk)
            {
                for (int i = 0; i < count; i++)
                {
                    int off = 6 + 16 * i;
                    int w = ico[off] == 0 ? 256 : ico[off];
                    int h = ico[off + 1] == 0 ? 256 : ico[off + 1];
                    int bpp = BitConverter.ToUInt16(ico, off + 6);
                    int dataOff = (int)BitConverter.ToUInt32(ico, off + 12);
                    if (w != expectedSizes[i] || h != expectedSizes[i]) sizesOk = false;
                    if (bpp != 32) bppOk = false;
                    if (dataOff + 8 > ico.Length || ico[dataOff] != 0x89 || ico[dataOff + 1] != 0x50
                        || ico[dataOff + 2] != 0x4E || ico[dataOff + 3] != 0x47) pngOk = false;
                }
            }
            Check("icon-static app.ico 8 sizes", sizesOk, "count=" + count);
            Check("icon-static app.ico png frames", pngOk && bppOk);

            string iconSource = File.ReadAllText(Path.Combine(Path.Combine(Path.Combine(_root, "src"), "ZapretTray"), "UI", "IconFactory.cs"), Encoding.UTF8);
            Check("icon-static source comment", iconSource.Contains("Форма всегда одна (ASCII-арт 64x30") &&
                iconSource.Contains("статус — только цвет енота") &&
                iconSource.Contains("Других фигур и точек нет"));
            Check("icon-static png sheet exists", File.Exists(Path.Combine(Path.Combine(_root, "docs"), "screenshots", "tray-icons-100.png")));
        }

        // ================================================================ 0.5.1: багфикс

        [DllImport("user32.dll", EntryPoint = "SendMessageW")]
        private static extern IntPtr BugfixSendMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

        private static void TestBugfix051(string tmp)
        {
            // ---------- 0. Пометка «Пины hosts»: найденный блок — инфо-марка «i», не «!».
            Eq("bugfix mark info char", "i", new CheckRow { Mark = CheckMark.Info }.MarkText);
            Eq("bugfix mark warn char stays", "!", new CheckRow { Mark = CheckMark.Warn }.MarkText);
            Check("bugfix mark info blue", Theme.MarkInfo == Theme.AccentBlue && Theme.MarkColor(CheckMark.Info) == Theme.AccentBlue &&
                Theme.MarkColor(CheckMark.Warn) == Theme.MarkWarn && Theme.MarkColor(CheckMark.Ok) == Theme.MarkOk &&
                Theme.MarkColor(CheckMark.Fail) == Theme.MarkFail && Theme.MarkColor(CheckMark.None) == Theme.MarkNone);
            Check("bugfix mark info contrast", Theme.ContrastRatio(Theme.MarkInfo, Theme.CardBackground) >= 4.5,
                Theme.ContrastRatio(Theme.MarkInfo, Theme.CardBackground).ToString("0.00"));
            {
                AppState s = VerdictBase();
                s.Hosts = new HostsBlockStatus
                {
                    Available = true,
                    HasBlock = true,
                    BlockCount = 1,
                    HostLineCount = 2,
                    Addresses = new List<string> { "162.159.141.232", "162.159.131.233" }
                };
                StatusVerdict v = VerdictOf(s);
                CheckRow row = CheckRowById(v, "hosts");
                Eq("bugfix hosts found mark info", "i", row.MarkText);
                Check("bugfix hosts found mark info enum", row.Mark == CheckMark.Info);
                Eq("bugfix hosts found text", "блок найден: строк 2, адресов 2 — можно удалить кнопкой „Удалить пины из hosts“", row.Status);
                Check("bugfix hosts found verdict green", v.Color == StatusColor.Green, v.Color.ToString());
                s.Hosts = new HostsBlockStatus
                {
                    Available = true,
                    HasBlock = true,
                    BlockCount = 2,
                    HostLineCount = 3,
                    Addresses = new List<string> { "1.1.1.1" }
                };
                CheckRow multi = CheckRowById(VerdictOf(s), "hosts");
                Eq("bugfix hosts multiple mark info", "i", multi.MarkText);
                Eq("bugfix hosts multiple text", "блок найден: блоков 2, строк 3, адресов 1 — можно удалить кнопкой „Удалить пины из hosts“", multi.Status);
                s.Hosts = new HostsBlockStatus { Available = true, HasBlock = false, Addresses = new List<string>() };
                CheckRow none = CheckRowById(VerdictOf(s), "hosts");
                Check("bugfix hosts not found ok", none.Mark == CheckMark.Ok && none.MarkText == "✓" && none.Status == "блок не найден",
                    none.MarkText + "|" + none.Status);
                s.Hosts = new HostsBlockStatus { Available = false, Error = "нет доступа" };
                CheckRow fail = CheckRowById(VerdictOf(s), "hosts");
                Check("bugfix hosts unavailable fail", fail.Mark == CheckMark.Fail && fail.MarkText == "✕" &&
                    fail.Status == "не удалось прочитать: нет доступа", fail.MarkText + "|" + fail.Status);
                // Прочие предупреждения остаются «!» (служба установлена).
                AppState sw = VerdictBase();
                sw.InstalledZapretService = true;
                CheckRow svc = CheckRowById(VerdictOf(sw), "service");
                Check("bugfix service still warn", svc.Mark == CheckMark.Warn && svc.MarkText == "!", svc.MarkText);
            }

            // ---------- 2. Порядок блоков и 1. Колесо мыши над ComboBox/чекбоксами/кнопками/карточкой.
            using (Icon appIcon = IconFactory.CreateAppIcon(32))
            {
                using (StatusForm form = new StatusForm(appIcon, 1.0f, 1.0f))
                {
                    form.StartPosition = FormStartPosition.Manual;
                    form.Location = new Point(-32000, -32000);
                    form.ClientSize = new Size(720, 620);
                    form.Show();
                    AppState state = UiState3();
                    state.Updates = FakeUpdateCheckService.UpToDate();
                    if (!state.Configs.Contains("general.bat")) state.Configs.Add("general.bat");
                    if (!state.Configs.Contains("general (ALT 10).bat")) state.Configs.Add("general (ALT 10).bat");
                    StatusEvaluator.Evaluate(state);
                    form.Bind(state);
                    Application.DoEvents();

                    FieldInfo checksF = typeof(StatusForm).GetField("_checksCard", BindingFlags.Instance | BindingFlags.NonPublic);
                    FieldInfo actionsF = typeof(StatusForm).GetField("_actionsCard", BindingFlags.Instance | BindingFlags.NonPublic);
                    FieldInfo detailsF = typeof(StatusForm).GetField("_detailsCard", BindingFlags.Instance | BindingFlags.NonPublic);
                    FieldInfo updatesF = typeof(StatusForm).GetField("_updatesCard", BindingFlags.Instance | BindingFlags.NonPublic);
                    CardPanel checksCard = (CardPanel)checksF.GetValue(form);
                    CardPanel actionsCard = (CardPanel)actionsF.GetValue(form);
                    CardPanel detailsCard = (CardPanel)detailsF.GetValue(form);
                    CardPanel updatesCard = (CardPanel)updatesF.GetValue(form);
                    Check("bugfix block order positions", checksCard.Top < actionsCard.Top && actionsCard.Top < detailsCard.Top && detailsCard.Top < updatesCard.Top,
                        checksCard.Top + " < " + actionsCard.Top + " < " + detailsCard.Top + " < " + updatesCard.Top);
                    Check("bugfix block order gap no overlap", checksCard.Bottom <= actionsCard.Top && actionsCard.Bottom <= detailsCard.Top && detailsCard.Bottom <= updatesCard.Top,
                        checksCard.Bottom + "|" + actionsCard.Bottom + "|" + detailsCard.Bottom);
                    Check("bugfix block order titles", checksCard.AccessibleName == Strings.CardChecksTitle && actionsCard.AccessibleName == Strings.CardActionsTitle &&
                        detailsCard.AccessibleName == Strings.GroupState && updatesCard.AccessibleName == Strings.CardUpdatesTitle,
                        checksCard.AccessibleName + "|" + actionsCard.AccessibleName + "|" + detailsCard.AccessibleName + "|" + updatesCard.AccessibleName);
                    Check("bugfix block order tab indexes", checksCard.TabIndex == 0 && actionsCard.TabIndex == 1 &&
                        detailsCard.TabIndex == 2 && updatesCard.TabIndex == 3,
                        checksCard.TabIndex + "|" + actionsCard.TabIndex + "|" + detailsCard.TabIndex + "|" + updatesCard.TabIndex);
                    Panel content = checksCard.Parent as Panel;
                    Check("bugfix block order children", content != null &&
                        content.Controls.GetChildIndex(actionsCard) < content.Controls.GetChildIndex(detailsCard) &&
                        content.Controls.GetChildIndex(detailsCard) < content.Controls.GetChildIndex(updatesCard),
                        content == null ? "no parent" : content.Controls.GetChildIndex(actionsCard) + "|" + content.Controls.GetChildIndex(detailsCard) + "|" + content.Controls.GetChildIndex(updatesCard));

                    // Закрытый ComboBox: колесо не меняет SelectedIndex и прокручивает страницу.
                    ComboBox combo = form.ConfigCombo;
                    Check("bugfix combo visible", combo.Visible && combo.Items.Count >= 2, "visible=" + combo.Visible + " items=" + combo.Items.Count);
                    int startIndex = combo.SelectedIndex;
                    if (startIndex < 0) { combo.SelectedIndex = 0; startIndex = combo.SelectedIndex; }
                    IntPtr wheelDown = new IntPtr(unchecked((int)((-120 & 0xFFFF) << 16)));
                    IntPtr wheelUp = new IntPtr(unchecked((int)((120 & 0xFFFF) << 16)));
                    form.ScrollY = 0;
                    Application.DoEvents();
                    BugfixSendMessage(combo.Handle, Theme.WM_MOUSEWHEEL, wheelDown, IntPtr.Zero);
                    Application.DoEvents();
                    EqInt("bugfix combo wheel keeps selected index", startIndex, combo.SelectedIndex);
                    Check("bugfix combo wheel scrolls page", form.ScrollY > 0, "scrollY=" + form.ScrollY + " max=" + form.MaxScrollY);

                    // Колесо над «Закрепить этот ALT», «Автозапуск…», кнопками и карточкой прокручивает окно.
                    Control[] wheelTargets = new Control[] { form.PinCheck, form.AutostartCheck, form.AutoSelectButton, form.ProbeButton, checksCard };
                    string[] wheelNames = new string[] { "pin check", "autostart check", "auto button", "probe button", "card" };
                    for (int i = 0; i < wheelTargets.Length; i++)
                    {
                        Control target = wheelTargets[i];
                        form.ScrollY = 0;
                        Application.DoEvents();
                        BugfixSendMessage(target.Handle, Theme.WM_MOUSEWHEEL, wheelDown, IntPtr.Zero);
                        Application.DoEvents();
                        Check("bugfix wheel scrolls page over " + wheelNames[i], form.ScrollY > 0, "scrollY=" + form.ScrollY + " max=" + form.MaxScrollY);
                    }
                    // Колесо вверх возвращает страницу обратно; над ComboBox индекс тоже не меняется.
                    // 1.1.0: сначала фокус (он может долистать до чекбокса), затем исходная позиция прокрутки.
                    form.PinCheck.Focus();
                    Application.DoEvents();
                    form.ScrollY = Math.Min(120, form.MaxScrollY);
                    if (form.ScrollY < 10) form.ScrollY = Math.Max(0, form.MaxScrollY);
                    int beforeUp = form.ScrollY;
                    BugfixSendMessage(form.PinCheck.Handle, Theme.WM_MOUSEWHEEL, wheelUp, IntPtr.Zero);
                    Application.DoEvents();
                    Check("bugfix wheel up over pin check", form.ScrollY < beforeUp, beforeUp + " -> " + form.ScrollY);
                    int idxBeforeUp = combo.SelectedIndex;
                    BugfixSendMessage(combo.Handle, Theme.WM_MOUSEWHEEL, wheelUp, IntPtr.Zero);
                    Application.DoEvents();
                    EqInt("bugfix combo wheel up keeps index", idxBeforeUp, combo.SelectedIndex);

                    // Guard исходников 0.5.1.
                    string appDir = Path.Combine(Path.Combine(_root, "src"), "ZapretTray");
                    string themeSource = File.ReadAllText(Path.Combine(Path.Combine(appDir, "UI"), "Theme.cs"), Encoding.UTF8);
                    string statusSource = File.ReadAllText(Path.Combine(Path.Combine(appDir, "UI"), "StatusForm.cs"), Encoding.UTF8);
                    string evalSource = File.ReadAllText(Path.Combine(Path.Combine(appDir, "Core"), "StatusEvaluator.cs"), Encoding.UTF8);
                    Check("bugfix combo wndproc guard", themeSource.Contains("m.Msg == Theme.WM_MOUSEWHEEL && !DroppedDown") &&
                        themeSource.Contains("ForwardWheelToScrollParent") &&
                        themeSource.Contains("SendMessage(scroll.Handle, WM_MOUSEWHEEL, wParam, lParam)"));
                    int actionPos = statusSource.IndexOf("// ---------- «Действия» (0.5.1: над «Состоянием») ----------", StringComparison.Ordinal);
                    int detailsPos = statusSource.IndexOf("// ---------- «Состояние» (бывшие «Подробности») ----------", StringComparison.Ordinal);
                    int updatesPos = statusSource.IndexOf("// ---------- «Обновления и запуск» ----------", StringComparison.Ordinal);
                    Check("bugfix order layout guard", actionPos > 0 && detailsPos > actionPos && updatesPos > detailsPos,
                        actionPos + "|" + detailsPos + "|" + updatesPos);
                    Check("bugfix order child index guard", statusSource.Contains("_content.Controls.SetChildIndex(_actionsCard, 2);"));
                    Check("bugfix hosts mark info source", evalSource.Contains("CheckMark.Info") && evalSource.Contains("Strings.MarkInfo"));
                    form.AllowClose = true;
                    form.Close();
                }
            }
        }

        /// <summary>0.6.5: достаёт PNG-кадр указанного размера из ICO (без Icon.ToBitmap, который ломает PNG-кадры).</summary>
        private static Bitmap LoadIcoPngFrame(byte[] ico, int size)
        {
            if (ico == null || ico.Length < 6) return null;
            int count = BitConverter.ToUInt16(ico, 4);
            for (int i = 0; i < count; i++)
            {
                int entry = 6 + 16 * i;
                int w = ico[entry] == 0 ? 256 : ico[entry];
                if (w != size) continue;
                int length = (int)BitConverter.ToUInt32(ico, entry + 8);
                int offset = (int)BitConverter.ToUInt32(ico, entry + 12);
                if (offset + length > ico.Length || length < 8) return null;
                using (MemoryStream ms = new MemoryStream(ico, offset, length, false))
                using (Bitmap decoded = new Bitmap(ms))
                {
                    return new Bitmap(decoded);
                }
            }
            return null;
        }

        private static Bitmap CompositeOn(Bitmap icon, Color background)
        {
            Bitmap result = new Bitmap(icon.Width, icon.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(result))
            {
                g.Clear(background);
                g.DrawImage(icon, new Rectangle(0, 0, icon.Width, icon.Height));
            }
            return result;
        }
    }
}
