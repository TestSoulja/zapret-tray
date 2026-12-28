using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ZapretTray;
using ZapretTray.Core;

namespace ZapretTray.Tests
{
    internal static partial class TestMain
    {
        // ================================================================ Сценарии стенда S01–S14 (уровень A, без сети)
        // Фиксируют, что 1.1.0 делает по каждому сценарию, и явно отмечают вскрытые дыры (без молчаливой починки).

        private static void TestScenarios(string tmp)
        {
            string probeSrc = File.ReadAllText(RepoPath("src/ZapretTray/Core/ProbeService.cs"), Encoding.UTF8);
            string voiceSrc = File.ReadAllText(RepoPath("src/ZapretTray/Core/DiscordVoiceProbe.cs"), Encoding.UTF8);
            string watchdogSrc = File.ReadAllText(RepoPath("src/ZapretTray/Core/DiscordWatchdog.cs"), Encoding.UTF8);
            string stringsSrc = File.ReadAllText(RepoPath("src/ZapretTray/Resources/Strings.cs"), Encoding.UTF8);

            // ---------- S01. YouTube: сайт/превью/redirector зелёные, media-чанки не проверяются.
            {
                ProbeResults r = ProbeFixtures.Ok();
                YoutubeProbeStatus y = new YoutubeProbeStatus();
                y.State = ProbeConstants.StateOk;
                y.Reason = ProbeConstants.ReasonOk;
                y.HttpCode = "204";
                y.ExitCode = 0;
                y.ElapsedMs = 320;
                y.SubProbes.Add(ScenarioSub("site", "сайт", "www.youtube.com", ProbeConstants.StateOk, ProbeConstants.ReasonOk, "200"));
                y.SubProbes.Add(ScenarioSub("preview", "превью", "i.ytimg.com", ProbeConstants.StateOk, ProbeConstants.ReasonOk, "200"));
                y.SubProbes.Add(ScenarioSub("video", "видео", "redirector.googlevideo.com", ProbeConstants.StateOk, ProbeConstants.ReasonOk, "204"));
                r.Youtube = y;
                AppState s = ScenarioState(r);
                CheckRow yt = CheckRowById(s.Verdict, "youtube");
                Check("scn S01 1.1.0 three subprobes green", s.Verdict.Color == StatusColor.Green && yt.Mark == CheckMark.Ok &&
                    yt.Status.Contains("сайт 200") && yt.Status.Contains("превью 200") && yt.Status.Contains("видео 204"), yt.Status);
                Check("scn S01 title limited to site/preview/video", Strings.CheckYoutube == "YouTube (сайт, превью, видео)" &&
                    !s.Verdict.Description.Contains("воспроизвед"), s.Verdict.Description);
                Check("scn S01 media chunks and rtmps not probed (false green gap)", yt.Mark == CheckMark.Ok &&
                    s.Verdict.Color == StatusColor.Green && !probeSrc.Contains("a.rtmps.youtube.com") &&
                    !probeSrc.Contains("rr1---") && !probeSrc.Contains("rr*---"), "media-chunk hosts отсутствуют в ProbeService");
            }

            // ---------- S02. YouTube: превью timeout, видео-хост отвечает; hosts с чужим пином i.ytimg.com.
            {
                ProbeResults r = ProbeFixtures.Ok();
                YoutubeProbeStatus y = new YoutubeProbeStatus();
                y.State = ProbeConstants.StatePartial;
                y.Reason = ProbeConstants.ReasonTimeout;
                y.ExitCode = 28;
                y.ElapsedMs = 6300;
                y.SubProbes.Add(ScenarioSub("site", "сайт", "www.youtube.com", ProbeConstants.StateOk, ProbeConstants.ReasonOk, "200"));
                y.SubProbes.Add(ScenarioSub("preview", "превью", "i.ytimg.com", ProbeConstants.StateFailed, ProbeConstants.ReasonTimeout, "000"));
                y.SubProbes.Add(ScenarioSub("video", "видео", "redirector.googlevideo.com", ProbeConstants.StateOk, ProbeConstants.ReasonOk, "204"));
                r.Youtube = y;
                AppState s = ScenarioState(r);
                CheckRow yt = CheckRowById(s.Verdict, "youtube");
                Check("scn S02 1.1.0 preview failure makes youtube partial yellow", s.Verdict.Color == StatusColor.Yellow &&
                    s.IconKind == TrayIconKind.YoutubeWarning && yt.Mark == CheckMark.Warn &&
                    yt.Status.Contains("превью") && yt.Status.Contains("i.ytimg.com") && yt.Status.Contains("таймаут"), yt.Status + "|" + s.Verdict.Color);
                bool anyRemark = s.Verdict.Remarks.Any(delegate (string x) { return x.Contains("превью") && x.Contains("i.ytimg.com"); });
                Check("scn S02 remark names preview and host", anyRemark, string.Join(" | ", s.Verdict.Remarks.ToArray()));

                string s02Dir = Path.Combine(tmp, "scn-s02-hosts");
                Directory.CreateDirectory(s02Dir);
                string s02Hosts = Path.Combine(s02Dir, "hosts");
                string s02Text = "127.0.0.1 localhost\r\n127.0.0.1 i.ytimg.com\r\n";
                File.WriteAllText(s02Hosts, s02Text, new UTF8Encoding(false));
                HostsBlockStatus scanned = HostsInspector.InspectFile(s02Hosts);
                Check("scn S02 1.1.0 foreign ytimg pin detected", scanned.Available && scanned.HasProblems &&
                    scanned.YtimgPinCount == 1 && scanned.Problems[0].Hosts == "i.ytimg.com", scanned.YtimgPinCount + "/" + scanned.ProblemCount);
                HostsFixResult fixedResult = HostsRepair.Fix(s02Hosts, new DateTime(2026, 12, 21, 20, 0, 0));
                Check("scn S02 fix removes pin with backup", fixedResult.Ok && fixedResult.RemovedCount == 1 &&
                    File.Exists(fixedResult.BackupPath) && HostsInspector.InspectFile(s02Hosts).YtimgPinCount == 0,
                    fixedResult.Ok + "/" + fixedResult.RemovedCount + "/" + fixedResult.Error);

                // Hosts только для чтения: починка не портит оригинал и возвращает понятную ошибку.
                string roPath = Path.Combine(s02Dir, "hosts-ro");
                File.WriteAllText(roPath, s02Text, new UTF8Encoding(false));
                File.SetAttributes(roPath, FileAttributes.ReadOnly);
                HostsFixResult roResult;
                try { roResult = HostsRepair.Fix(roPath, new DateTime(2026, 12, 21, 20, 1, 0)); }
                finally { File.SetAttributes(roPath, FileAttributes.Normal); }
                Check("scn S02 read-only hosts gives error and keeps original", !roResult.Ok &&
                    !string.IsNullOrEmpty(roResult.Error) && File.ReadAllText(roPath, Encoding.UTF8) == s02Text,
                    roResult.Ok + "/" + roResult.Error);
            }

            // ---------- S03. Discord media timeout при живом cdn; старый блок пинов в hosts.
            {
                ProbeResults r = ProbeFixtures.Ok();
                DiscordProbeStatus d = new DiscordProbeStatus();
                d.Hosts.Add(new HostProbeResult { Host = ProbeConstants.DiscordMediaHost, ResolveIp = ProbeConstants.DiscordMediaIp, ExitCode = 28, Reason = ProbeConstants.ReasonTimeout, Served = false, ElapsedMs = 6000 });
                d.Hosts.Add(new HostProbeResult { Host = ProbeConstants.DiscordCdnHost, ResolveIp = ProbeConstants.DiscordCdnIp, ExitCode = 0, HttpCode = "200", Reason = ProbeConstants.ReasonOk, Served = true, ElapsedMs = 110 });
                d.State = ProbeConstants.StatePartial;
                d.Reason = ProbeConstants.ReasonTimeout;
                d.ElapsedMs = 6110;
                r.Discord = d;
                AppState s = ScenarioState(r);
                CheckRow row = CheckRowById(s.Verdict, "discord");
                Check("scn S03 1.1.0 discord partial visible yellow", s.Verdict.Color == StatusColor.Yellow && row.Mark == CheckMark.Warn &&
                    row.Status.Contains("частично") && s.Verdict.Remarks.Any(delegate (string x) { return x.Contains("Discord"); }), row.Status + "|" + s.Verdict.Color);

                string oldBlock = "127.0.0.1 localhost\r\n" +
                    "# >>> discord-media-pin (auto) >>>\r\n" +
                    "10.0.0.1 media.discordapp.net\r\n" +
                    "# <<< discord-media-pin (auto) <<<\r\n";
                HostsBlockStatus oldScan = HostsInspector.InspectText(oldBlock);
                Check("scn S03 old block detected (freshness checked read-only)", oldScan.Available && oldScan.HasBlock &&
                    oldScan.HostLineCount == 1 && !oldScan.HasProblems && oldScan.Addresses.Contains("10.0.0.1"),
                    oldScan.HostLineCount + "/" + oldScan.ProblemCount);
                AppState hostState = KnownState();
                hostState.Hosts = oldScan;
                StatusEvaluator.Evaluate(hostState);
                Check("scn S03 block in hosts is info not error", CheckRowById(hostState.Verdict, "hosts").Mark == CheckMark.Info &&
                    hostState.Verdict.Color == StatusColor.Green);
                hostState.HostsFreshness = new HostsFreshnessResult
                {
                    State = HostsFreshnessState.Stale,
                    TestedIp = "10.0.0.1",
                    Host = "media.discordapp.net",
                    Detail = "нет соединения (код 7)"
                };
                StatusEvaluator.Evaluate(hostState);
                CheckRow staleRow = CheckRowById(hostState.Verdict, "hosts");
                Check("scn S03 stale ip warns and offers hosts update", staleRow.Mark == CheckMark.Warn &&
                    staleRow.Status.Contains("блок hosts устарел") && staleRow.Status.Contains("10.0.0.1") &&
                    staleRow.Hint.Contains("Обновить hosts Flowseal") && staleRow.Hint.Contains("сам блок не меняет") &&
                    hostState.Verdict.Color == StatusColor.Yellow && hostState.Verdict.Remarks.Any(delegate (string x)
                    { return x.Contains("Блок hosts устарел") && x.Contains("Обновить hosts Flowseal"); }),
                    staleRow.Status + "|" + hostState.Verdict.Color);
                Check("scn S03 engine never passes -IgnoreVpn (gap)", !EngineCommands.RemovePins().Contains("-IgnoreVpn") &&
                    !EngineCommands.UpdateHosts().Contains("-IgnoreVpn") && !EngineCommands.LaunchAlt("C:\\zapret", "general.bat").Contains("-IgnoreVpn"));
            }

            // ---------- S04. Discord ok, но отправка файлов/GIF и images-ext не проверяются.
            {
                AppState s = ScenarioState(ProbeFixtures.Ok());
                Check("scn S04 1.1.0 green, file upload and extras not probed (gap)", s.Verdict.Color == StatusColor.Green &&
                    !probeSrc.Contains("storage.googleapis.com") && !probeSrc.Contains("images-ext") &&
                    !stringsSrc.Contains("storage.googleapis.com") && !stringsSrc.Contains("отправка файлов"),
                    s.Verdict.Color + " / probe/strings без storage.googleapis/images-ext");
            }

            // ---------- S05. Голос: TCP 2053–8443 timeout, 443 открыт.
            {
                ProbeResults r = ProbeFixtures.Ok();
                r.Voice = ProbeFixtures.VoiceFailed();
                AppState s = ScenarioState(r);
                CheckRow v = CheckRowById(s.Verdict, "discordVoice");
                Check("scn S05 1.1.0 voice tcp failed shown, verdict stays green", s.Verdict.Color == StatusColor.Green &&
                    v.Mark == CheckMark.Fail && v.Status.Contains("UDP не проверяется") &&
                    s.Verdict.Description.Contains("Discord-медиа OK") && s.Verdict.Description.Contains("YouTube OK"), v.Status + "|" + s.Verdict.Description);
                Check("scn S05 voice is only diagnostics, not auto-select criterion", !s.Verdict.Description.Contains("голос") &&
                    s.CanAutoSelect && !s.Verdict.Remarks.Any(delegate (string x) { return x.Contains("голос"); }));
                Check("scn S05 ports 2053..8443, TCP 443 not diagnosed (gap)", string.Join(",", ProbeConstants.DiscordVoicePorts.Select(delegate (int p) { return p.ToString(); }).ToArray()) == "2053,2083,2087,2096,8443" &&
                    !ProbeConstants.DiscordVoicePorts.Contains(443));
            }

            // ---------- S06. Голос: TCP открыт, UDP голоса режется (стенд: blackhole вне репо).
            {
                ProbeResults r = ProbeFixtures.Ok();
                AppState s = ScenarioState(r);
                CheckRow v = CheckRowById(s.Verdict, "discordVoice");
                Check("scn S06 1.1.0 udp blackhole looks green (false-green gap)", s.Verdict.Color == StatusColor.Green &&
                    v.Mark == CheckMark.Ok && v.Status.Contains("UDP не проверяется") && !s.Probe.Voice.UdpChecked, v.Status);
                Check("scn S06 no udp sockets in voice probe (gap)", !voiceSrc.Contains("SocketType.Dgram") &&
                    !voiceSrc.Contains("UdpClient") && !voiceSrc.Contains("19294") && !voiceSrc.Contains("50000") &&
                    voiceSrc.Contains("«UDP не проверяется»") == false && voiceSrc.Contains("UDP не проверяется"));
                Check("scn S06 watchdog also only tcp/udp-not-checked", !watchdogSrc.Contains("UdpClient") && !probeSrc.Contains("UDP 19294"));
            }

            // ---------- S07. Обрывы во времени: watchdog opt-in 7 мин / смена сети 30 с / алерт 30 мин, без автодействий.
            {
                Check("scn S07 watchdog opt-in and intervals", DiscordWatchdog.DefaultInterval == TimeSpan.FromMinutes(7) &&
                    DiscordWatchdog.NetworkChangeMinGap == TimeSpan.FromSeconds(30) && DiscordWatchdog.AlertCooldown == TimeSpan.FromMinutes(30));
                Check("scn S07 watchdog text honest, no youtube/udp", Strings.DiscordWatchdogCheckBox.Contains("раз в 7 минут") &&
                    Strings.DiscordWatchdogCheckBox.Contains("смене сети") && !Strings.DiscordWatchdogCheckBox.Contains("YouTube") &&
                    !Strings.DiscordWatchdogCheckBox.Contains("UDP"));
                Check("scn S07 watchdog never auto-restarts or changes alt", !watchdogSrc.Contains("TryAutoSelect") &&
                    !watchdogSrc.Contains("TryStart") && !watchdogSrc.Contains("LaunchAlt") &&
                    !watchdogSrc.Contains("YoutubeProbe") && !watchdogSrc.Contains("CheckYoutube"));
                // Кратковременный обрыв между проверками (окно 7 мин) не ловится — зафиксировано интервалом.
                Check("scn S07 transient outage between checks missed (gap)", DiscordWatchdog.DefaultInterval.TotalMinutes == 7 &&
                    DiscordWatchdog.AlertCooldown.TotalMinutes == 30);
            }

            // ---------- S08. Все ALT красные / нет рабочего ALT.
            {
                ProbeResults allFail = ProbeFixtures.DiscordFailed();
                allFail.Youtube = ProbeFixtures.YoutubeFailed().Youtube;
                AppState s = ScenarioState(allFail);
                Check("scn S08 1.1.0 all failed -> red, not green", s.Verdict.Color == StatusColor.Red &&
                    CheckRowById(s.Verdict, "discord").Mark == CheckMark.Fail && CheckRowById(s.Verdict, "youtube").Mark == CheckMark.Fail);
                AppState limited = ScenarioState(ProbeFixtures.YoutubeLimited());
                Check("scn S08 youtube limited -> yellow warning, not green", limited.Verdict.Color == StatusColor.Yellow &&
                    limited.Verdict.IconKind == TrayIconKind.YoutubeWarning && CheckRowById(limited.Verdict, "youtube").Mark == CheckMark.Warn);
            }

            // ---------- S09. Служба/путь/права/PowerShell: путь с кириллицей/скобками, отсутствие winws2.
            {
                string baseDir = Path.Combine(tmp, "scn-s09");
                string noBin = Path.Combine(baseDir, "nobin");
                Directory.CreateDirectory(noBin);
                File.WriteAllText(Path.Combine(noBin, "general.bat"), "@echo off");
                string errNoBin = FlowsealConfigs.ValidateFolder(noBin);
                Check("scn S09 missing winws2 diagnosed", errNoBin != null && errNoBin.Contains("bin\\winws2.exe"), errNoBin ?? "null");
                string empty = Path.Combine(baseDir, "empty");
                Directory.CreateDirectory(empty);
                string errEmpty = FlowsealConfigs.ValidateFolder(empty);
                Check("scn S09 empty folder diagnosed", errEmpty != null && !string.IsNullOrEmpty(errEmpty), errEmpty ?? "null");
                string exotic = Path.Combine(baseDir, "путь [1]");
                Directory.CreateDirectory(Path.Combine(exotic, "bin"));
                File.WriteAllText(Path.Combine(exotic, "bin", "winws2.exe"), "stub");
                File.WriteAllText(Path.Combine(exotic, "general.bat"), "@echo off");
                Check("scn S09 cyrillic/brackets path accepted without warning (gap)", FlowsealConfigs.ValidateFolder(exotic) == null);
                string flowsealConfigsSrc = File.ReadAllText(RepoPath("src/ZapretTray/Core/FlowsealConfigs.cs"), Encoding.UTF8);
                Check("scn S09 no path hints in folder validation (gap)", !flowsealConfigsSrc.Contains("PowerShell") &&
                    !flowsealConfigsSrc.Contains("разблокировать") && !flowsealConfigsSrc.Contains("кириллиц"));
            }

            // ---------- S10. Defender/антивирус блокирует winws2; служба установлена, процесс не стартует.
            {
                AppState notInstalled = KnownState();
                notInstalled.InstalledZapretService = false;
                StatusEvaluator.Evaluate(notInstalled);
                AppState installed = KnownState();
                installed.InstalledZapretService = true;
                installed.ZapretServiceState = "Running";
                installed.ZapretServiceProcessId = 777;
                StatusEvaluator.Evaluate(installed);
                Check("scn S10 service not installed vs installed distinguished", CheckRowById(notInstalled.Verdict, "service").Mark == CheckMark.Ok &&
                    CheckRowById(notInstalled.Verdict, "service").Status == Strings.CheckServiceNotInstalled &&
                    CheckRowById(installed.Verdict, "service").Mark == CheckMark.Warn &&
                    CheckRowById(installed.Verdict, "service").Status.Contains("777"),
                    CheckRowById(installed.Verdict, "service").Status);
                AppState missing = KnownState();
                missing.Processes.Clear();
                missing.BypassKind = BypassKind.NotRunning;
                missing.Winws2Exists = false;
                StatusEvaluator.Evaluate(missing);
                CheckRow missRow = CheckRowById(missing.Verdict, "bypass");
                Check("scn S10 missing winws2 gives Defender/antivirus/quarantine hints", missRow.Status == Strings.CheckBypassNotRunningNoWinws2 &&
                    missRow.Hint.Contains("Defender") && missRow.Hint.Contains("антивирус") &&
                    missRow.Hint.Contains("античит") && missRow.Hint.Contains("карантин") &&
                    missRow.Hint.Contains("WinDivert") && missRow.Hint.Contains("исключения") &&
                    stringsSrc.Contains("Defender") && stringsSrc.Contains("антивирус") && stringsSrc.Contains("карантин"),
                    missRow.Status + "|" + missRow.Hint);
                AppState zoned = KnownState();
                zoned.Processes.Clear();
                zoned.BypassKind = BypassKind.NotRunning;
                zoned.Winws2BlockedZone = true;
                StatusEvaluator.Evaluate(zoned);
                Check("scn S10 zone identifier suggests unblock", CheckRowById(zoned.Verdict, "bypass").Hint.Contains("Разблокировать") &&
                    CheckRowById(zoned.Verdict, "bypass").Status == Strings.CheckBypassNotRunningZoneBlocked);
                AppState hung = KnownState();
                hung.Processes[0].Responding = false;
                hung.HasUnresponsiveProcess = true;
                StatusEvaluator.Evaluate(hung);
                Check("scn S10 unresponsive process diagnosed", CheckRowById(hung.Verdict, "bypass").Status.Contains("не отвечает") &&
                    CheckRowById(hung.Verdict, "bypass").Mark == CheckMark.Warn);
                AppState conflictDrv = KnownState();
                conflictDrv.DriverConflictWarning = string.Format(Strings.DriverConflictWarningFormat, "mullvad-split-tunnel.sys");
                StatusEvaluator.Evaluate(conflictDrv);
                Check("scn S10 driver conflict warning text only", conflictDrv.Verdict.Remarks.Any(delegate (string x)
                    { return x.Contains("mullvad-split-tunnel.sys") && x.Contains("только текстовое предупреждение"); }) &&
                    conflictDrv.Verdict.Color == StatusColor.Green && conflictDrv.CanStart);
            }

            // ---------- S11. VPN/WARP/Exitlag: только предупреждение, без действий с адаптерами.
            {
                AppState s = KnownState();
                s.Network = new NetworkStatus { Kind = NetworkStatusKind.VpnDefault, AdapterNames = "WireGuard Tunnel", HasNetwork = true };
                StatusEvaluator.Evaluate(s);
                CheckRow vpn = CheckRowById(s.Verdict, "vpn");
                Check("scn S11 1.1.0 vpn warning only, verdict green", s.Verdict.Color == StatusColor.Green &&
                    vpn.Mark == CheckMark.Warn && vpn.Hint.Contains("VPN/TUN") && s.CanAutoSelect && s.CanStart,
                    vpn.Status + "|" + vpn.Hint);
                Check("scn S11 tray never passes -IgnoreVpn nor handles WARP/Exitlag (gap)", !EngineCommands.LaunchAlt("C:\\zapret", "general.bat").Contains("-IgnoreVpn") &&
                    !stringsSrc.Contains("WARP") && !stringsSrc.Contains("Exitlag"));
            }

            // ---------- S12. Сторонние сервисы и raw.githubusercontent.com в hosts.
            {
                AppState s = ScenarioState(ProbeFixtures.Ok());
                Check("scn S12 1.1.0 green, third-party services not probed (gap)", s.Verdict.Color == StatusColor.Green &&
                    !probeSrc.Contains("steamcommunity.com") && !probeSrc.Contains("drive.usercontent.google.com") &&
                    !probeSrc.Contains("cloudflare.com"));
                string dir = Path.Combine(tmp, "scn-s12-hosts");
                Directory.CreateDirectory(dir);
                string hosts = Path.Combine(dir, "hosts");
                File.WriteAllText(hosts, "127.0.0.1 localhost\r\n185.199.108.133 raw.githubusercontent.com\r\n", new UTF8Encoding(false));
                HostsBlockStatus scan = HostsInspector.InspectFile(hosts);
                AppState hs = KnownState();
                hs.Hosts = scan;
                StatusEvaluator.Evaluate(hs);
                CheckRow row = CheckRowById(hs.Verdict, "hosts");
                Check("scn S12 1.1.0 raw.githubusercontent.com warned", scan.HasProblems && scan.RawGithubCount == 1 &&
                    row.Mark == CheckMark.Warn && row.Status.Contains("raw.githubusercontent.com — 1") &&
                    row.Hint == Strings.HostsProblemsHint, row.Status + "|" + row.Hint);
                Check("scn S12 fix removes raw entry and keeps backup", HostsRepair.Fix(hosts, new DateTime(2026, 12, 21, 20, 2, 0)).Ok &&
                    !File.ReadAllText(hosts, Encoding.UTF8).Contains("raw.githubusercontent.com"));
            }

            // ---------- S13. Провайдер/ТСПУ: DoH только для YouTube, вердикта «провайдер/ТСПУ» нет.
            {
                Check("scn S13 1.1.0 DoH fallback only for YouTube dns hosts", ProbeConstants.DohGoogleHost == "dns.google" &&
                    ProbeConstants.DohCloudflareHost == "cloudflare-dns.com" &&
                    probeSrc.Contains("DohGoogleUrl") && probeSrc.Contains("DohCloudflareUrl"));
                Check("scn S13 no provider/TSPU/traceroute diagnostics (gap)", !stringsSrc.Contains("ТСПУ") &&
                    !stringsSrc.Contains("traceroute") && !stringsSrc.Contains("Downdetector") &&
                    !stringsSrc.Contains("провайдер"));
            }

            // ---------- S14. Неполная диагностика и экспорт среды.
            {
                Harness h = new Harness(tmp, "scn-s14");
                h.AutoRunProbe = false;
                AppController c = h.MakeController();
                c.RefreshNow();
                Check("scn S14 1.1.0 empty state not configured gray", !c.State.Configured &&
                    c.State.Verdict.Color == StatusColor.Gray && c.State.Verdict.Title == Strings.VerdictGrayTitle &&
                    c.State.ZapretDir == "" && c.State.CanChooseFolder, c.State.Verdict.Title + "|" + c.State.ZapretDir);
                Check("scn S14 state collects hosts/vpn/network/config fields", c.State.Hosts != null &&
                    c.State.Network != null && c.State.Configs != null && c.State.Verdict.Checks.Count >= 8,
                    "checks=" + (c.State.Verdict.Checks == null ? 0 : c.State.Verdict.Checks.Count));
                DiagnosticsReport report = c.BuildDiagnosticsReport();
                string reportText = report.Text ?? "";
                Check("scn S14 diagnostics export builds one text report", reportText.Length > 500 &&
                    reportText.Contains("Zapret Tray — диагностика") && reportText.Contains("Zapret Tray: " + AppInfo.Version) &&
                    reportText.Contains("Движок (встроенный): " + EngineInfo.Version) &&
                    reportText.Contains("Папка Flowseal: не выбрана") &&
                    reportText.Contains("Служба zapret: не установлена") &&
                    reportText.Contains("Хвост app.log") && report.SuggestedFileName.EndsWith(".txt") &&
                    report.DefaultDirectory == Path.Combine(Path.Combine(h.LocalAppData, "ZapretTray"), "logs"),
                    reportText.Length + "|" + report.DefaultDirectory);
                Check("scn S14 export explains green test is not proof", reportText.Contains("Что проверка НЕ доказывает") &&
                    reportText.Contains("воспроизведение видео") && reportText.Contains("UDP и медиа-сессия не проверяются") &&
                    reportText.Contains("не делает сетевых запросов") &&
                    stringsSrc.Contains("Сохранить диагностику") && stringsSrc.Contains("Скопировать"));
            }
        }

        private static YoutubeSubProbeStatus ScenarioSub(string key, string label, string host, string state, string reason, string http)
        {
            YoutubeSubProbeStatus s = new YoutubeSubProbeStatus();
            s.Key = key;
            s.Label = label;
            s.Host = host;
            s.State = state;
            s.Reason = reason;
            s.HttpCode = http;
            s.ExitCode = state == ProbeConstants.StateOk ? 0 : 28;
            s.ElapsedMs = state == ProbeConstants.StateOk ? 80 : 6000;
            return s;
        }

        private static AppState ScenarioState(ProbeResults probe)
        {
            AppState s = KnownState();
            s.Probe = probe;
            s.ProbeStale = false;
            StatusEvaluator.Evaluate(s);
            return s;
        }
    }
}
