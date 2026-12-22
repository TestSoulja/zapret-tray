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
        // ================================================================ шаг 4: DoH

        private static ProbeResults DohOkProbe()
        {
            ProbeResults r = ProbeFixtures.Ok();
            r.Youtube = new YoutubeProbeStatus();
            r.Youtube.State = ProbeConstants.StateOk;
            r.Youtube.Reason = ProbeConstants.ReasonOk;
            r.Youtube.HttpCode = "200";
            r.Youtube.ExitCode = 0;
            r.Youtube.ViaDoh = true;
            r.Youtube.DohServer = ProbeConstants.DohGoogleHost;
            string[] keys = new string[] { "site", "preview", "video" };
            string[] labels = new string[] { "сайт", "превью", "видео" };
            string[] hosts = new string[] { ProbeConstants.YoutubeHost, ProbeConstants.YoutubePreviewHost, ProbeConstants.YoutubeVideoHost };
            for (int i = 0; i < keys.Length; i++)
            {
                YoutubeProbeAttempt system = new YoutubeProbeAttempt();
                system.SubProbe = keys[i];
                system.Path = "system";
                system.ExitCode = 6;
                system.State = ProbeConstants.StateFailed;
                system.Reason = ProbeConstants.ReasonDns;
                system.ElapsedMs = 20;
                r.Youtube.Attempts.Add(system);
                YoutubeProbeAttempt doh = new YoutubeProbeAttempt();
                doh.SubProbe = keys[i];
                doh.Path = "doh";
                doh.Server = ProbeConstants.DohGoogleHost;
                doh.ExitCode = 0;
                doh.HttpCode = "200";
                doh.State = ProbeConstants.StateOk;
                doh.Reason = ProbeConstants.ReasonOk;
                doh.ElapsedMs = 1400;
                r.Youtube.Attempts.Add(doh);
                YoutubeSubProbeStatus sub = new YoutubeSubProbeStatus();
                sub.Key = keys[i];
                sub.Label = labels[i];
                sub.Host = hosts[i];
                sub.State = ProbeConstants.StateOk;
                sub.Reason = ProbeConstants.ReasonOk;
                sub.HttpCode = "200";
                sub.ExitCode = 0;
                sub.BodyBytes = i == 1 ? 2888 : -1;
                sub.ElapsedMs = 466;
                sub.ViaDoh = true;
                sub.DohServer = ProbeConstants.DohGoogleHost;
                sub.Attempts.Add(system);
                sub.Attempts.Add(doh);
                r.Youtube.SubProbes.Add(sub);
            }
            r.Youtube.ElapsedMs = 1400;
            return r;
        }

        private static List<string> YoutubeCallsOf(FakeProbeRunner runner)
        {
            List<string> list = new List<string>();
            foreach (string a in runner.Arguments)
            {
                if (a.IndexOf("youtube.com", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    a.IndexOf("i.ytimg.com", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    a.IndexOf("redirector.googlevideo.com", StringComparison.OrdinalIgnoreCase) >= 0) list.Add(a);
            }
            return list;
        }

        private static ProbeResults RunDohProbe(string tmp, string name, Func<string, int, ProbeProcessResult> ytHandler,
            out FakeProbeRunner runner, out string logDir, int overallLimitMs = 30000)
        {
            logDir = Path.Combine(tmp, "doh-logs-" + name);
            FakeProbeRunner r = new FakeProbeRunner();
            r.Handler = delegate (string a, int t)
            {
                if (a.IndexOf("media.discordapp.net", StringComparison.Ordinal) >= 0) return FakeProbeRunner.Result(0, "200");
                if (a.IndexOf("cdn.discordapp.com", StringComparison.Ordinal) >= 0) return FakeProbeRunner.Result(0, "200");
                return ytHandler(a, t);
            };
            runner = r;
            ProbeService svc = new ProbeService(logDir, r, "C:\\fake\\curl.exe", overallLimitMs,
                delegate { return ProbeFixtures.CheckedAt; }, new FakeDiscordVoiceProbe());
            return svc.Run();
        }

        private static string ReadAppLog(string logDir)
        {
            string p = Path.Combine(logDir, "app.log");
            return File.Exists(p) ? File.ReadAllText(p, Encoding.UTF8) : "";
        }

        private static void TestDoh(string tmp)
        {
            // --- Константы и аргументы curl для подпроб YouTube и DoH.
            Eq("doh google url", "https://dns.google/dns-query", ProbeConstants.DohGoogleUrl);
            Eq("doh google host", "dns.google", ProbeConstants.DohGoogleHost);
            Eq("doh google ip", "8.8.8.8", ProbeConstants.DohGoogleIp);
            Eq("doh cloudflare url", "https://cloudflare-dns.com/dns-query", ProbeConstants.DohCloudflareUrl);
            Eq("doh cloudflare host", "cloudflare-dns.com", ProbeConstants.DohCloudflareHost);
            Eq("doh cloudflare ip", "1.1.1.1", ProbeConstants.DohCloudflareIp);
            EqInt("doh max time", 8, ProbeConstants.DohMaxTimeSec);
            Eq("doh reason text", Strings.ProbeDnsBothFailed, ProbeText.DescribeReason(ProbeConstants.ReasonDnsBoth));
            Eq("doh youtube hosts", "www.youtube.com|i.ytimg.com|redirector.googlevideo.com",
                ProbeConstants.YoutubeHost + "|" + ProbeConstants.YoutubePreviewHost + "|" + ProbeConstants.YoutubeVideoHost);
            Eq("doh youtube urls", "https://www.youtube.com/|https://i.ytimg.com/vi/dQw4w9WgXcQ/default.jpg|https://redirector.googlevideo.com/generate_204",
                ProbeConstants.YoutubeUrl + "|" + ProbeConstants.YoutubePreviewUrl + "|" + ProbeConstants.YoutubeVideoUrl);
            Eq("doh preview args", "-s -o NUL -m 6 -w \"%{http_code} %{size_download}\" https://i.ytimg.com/vi/dQw4w9WgXcQ/default.jpg",
                ProbeService.YoutubePreviewArguments());
            Eq("doh video args", "-s -o NUL -m 6 -w \"%{http_code}\" https://redirector.googlevideo.com/generate_204",
                ProbeService.YoutubeVideoArguments());
            Eq("doh google args",
                "-s -o NUL -m 8 -w \"%{http_code}\" --doh-url https://dns.google/dns-query https://www.youtube.com/",
                ProbeService.YoutubeDohArguments(ProbeConstants.DohGoogleUrl, null, null));
            Eq("doh google resolve args",
                "-s -o NUL -m 8 -w \"%{http_code}\" --doh-url https://dns.google/dns-query --resolve dns.google:443:8.8.8.8 https://www.youtube.com/",
                ProbeService.YoutubeDohArguments(ProbeConstants.DohGoogleUrl, ProbeConstants.DohGoogleHost, ProbeConstants.DohGoogleIp));
            Eq("doh cloudflare resolve args",
                "-s -o NUL -m 8 -w \"%{http_code}\" --doh-url https://cloudflare-dns.com/dns-query --resolve cloudflare-dns.com:443:1.1.1.1 https://www.youtube.com/",
                ProbeService.YoutubeDohArguments(ProbeConstants.DohCloudflareUrl, ProbeConstants.DohCloudflareHost, ProbeConstants.DohCloudflareIp));
            Eq("doh preview google resolve args",
                "-s -o NUL -m 8 -w \"%{http_code} %{size_download}\" --doh-url https://dns.google/dns-query --resolve dns.google:443:8.8.8.8 https://i.ytimg.com/vi/dQw4w9WgXcQ/default.jpg",
                ProbeService.YoutubeDohArguments(ProbeConstants.DohGoogleUrl, ProbeConstants.DohGoogleHost, ProbeConstants.DohGoogleIp,
                    ProbeConstants.YoutubePreviewUrl, ProbeConstants.YoutubePreviewWriteFormat));
            Eq("doh video cloudflare args",
                "-s -o NUL -m 8 -w \"%{http_code}\" --doh-url https://cloudflare-dns.com/dns-query https://redirector.googlevideo.com/generate_204",
                ProbeService.YoutubeDohArguments(ProbeConstants.DohCloudflareUrl, null, null,
                    ProbeConstants.YoutubeVideoUrl, ProbeConstants.YoutubeWriteFormatHttpCode));
            string dohArgs = ProbeService.YoutubeDohArguments(ProbeConstants.DohGoogleUrl, ProbeConstants.DohGoogleHost, ProbeConstants.DohGoogleIp);
            Check("doh args no redirect or insecure", dohArgs.IndexOf(" -L", StringComparison.Ordinal) < 0 &&
                dohArgs.IndexOf(" -k", StringComparison.Ordinal) < 0);

            // --- Системный DNS OK: DoH не вызывается, путь system, все три подпробы.
            {
                FakeProbeRunner runner;
                string logDir;
                ProbeResults r = RunDohProbe(tmp, "sys-ok", delegate (string a, int t)
                {
                    return FakeProbeRunner.Result(0, "200", true, false, 210);
                }, out runner, out logDir);
                Check("doh sys ok state", r.Youtube.State == "ok" && r.Youtube.Reason == "ok" && r.Youtube.HttpCode == "200",
                    r.Youtube.State + "/" + r.Youtube.Reason + "/" + r.Youtube.HttpCode);
                Check("doh sys ok flags", !r.Youtube.ViaDoh && r.Youtube.DohServer == "" && !r.Youtube.DohResolveUsed && !r.Youtube.DnsBothFailed,
                    r.Youtube.ViaDoh + "|" + r.Youtube.DohServer + "|" + r.Youtube.DohResolveUsed + "|" + r.Youtube.DnsBothFailed);
                Check("doh sys ok subprobes", r.Youtube.SubProbes.Count == 3 &&
                    r.Youtube.Site.State == "ok" && r.Youtube.Preview.State == "ok" && r.Youtube.Preview.BodyBytes == 2888 &&
                    r.Youtube.Video.State == "ok" && !r.Youtube.Preview.ViaDoh,
                    r.Youtube.ShortText);
                EqInt("doh sys ok attempts", 3, r.Youtube.Attempts.Count);
                Eq("doh sys ok attempt paths", "system|system|system",
                    r.Youtube.Attempts[0].Path + "|" + r.Youtube.Attempts[1].Path + "|" + r.Youtube.Attempts[2].Path);
                Eq("doh sys ok path label", "system", r.Youtube.PathLabel);
                List<string> calls = YoutubeCallsOf(runner);
                EqInt("doh sys ok calls", 3, calls.Count);
                Eq("doh sys ok args 0", ProbeService.YoutubeArguments(), calls[0]);
                Eq("doh sys ok args 1", ProbeService.YoutubePreviewArguments(), calls[1]);
                Eq("doh sys ok args 2", ProbeService.YoutubeVideoArguments(), calls[2]);
                Check("doh sys ok log", ReadAppLog(logDir).Contains("YouTube=ok/ok (сайт 200, превью 200, видео 200) [путь=system, попыток=3]"), ReadAppLog(logDir));
            }

            // --- Системный DNS exit 6 -> DoH dns.google 200: ok + ViaDoh у каждой подпробы.
            {
                FakeProbeRunner runner;
                string logDir;
                ProbeResults r = RunDohProbe(tmp, "google-ok", delegate (string a, int t)
                {
                    if (a.Contains("--resolve dns.google:443:8.8.8.8")) return FakeProbeRunner.Result(0, "000");
                    if (a.Contains("--doh-url https://dns.google/dns-query")) return FakeProbeRunner.Result(0, "200", true, false, 1400);
                    return FakeProbeRunner.Result(6, "000", true, false, 30);
                }, out runner, out logDir);
                Check("doh google ok state", r.Youtube.State == "ok" && r.Youtube.Reason == "ok" && r.Youtube.HttpCode == "200",
                    r.Youtube.State + "/" + r.Youtube.Reason + "/" + r.Youtube.HttpCode);
                Check("doh google ok flags", r.Youtube.ViaDoh && r.Youtube.DohServer == "dns.google" &&
                    !r.Youtube.DohResolveUsed && !r.Youtube.DnsBothFailed,
                    r.Youtube.ViaDoh + "|" + r.Youtube.DohServer + "|" + r.Youtube.DohResolveUsed + "|" + r.Youtube.DnsBothFailed);
                Eq("doh google ok elapsed", "4200", r.Youtube.ElapsedMs.ToString());
                EqInt("doh google ok attempts", 6, r.Youtube.Attempts.Count);
                Eq("doh google ok attempt subprobes", "site|site|preview|preview|video|video",
                    string.Join("|", r.Youtube.Attempts.ConvertAll(a => a.SubProbe).ToArray()));
                Eq("doh google ok path 0", "system", r.Youtube.Attempts[0].Path);
                Eq("doh google ok path 1", "doh", r.Youtube.Attempts[1].Path);
                Eq("doh google ok server 1", "dns.google", r.Youtube.Attempts[1].Server);
                Check("doh google ok attempt 0 dns", r.Youtube.Attempts[0].ExitCode == 6 &&
                    r.Youtube.Attempts[0].State == "failed" && r.Youtube.Attempts[0].Reason == "dns");
                Check("doh google ok subprobes via doh", r.Youtube.Site.ViaDoh && r.Youtube.Preview.ViaDoh && r.Youtube.Video.ViaDoh &&
                    r.Youtube.Site.DohServer == "dns.google" && r.Youtube.Preview.BodyBytes == 2888);
                Eq("doh google ok label", "doh:dns.google", r.Youtube.PathLabel);
                List<string> calls = YoutubeCallsOf(runner);
                EqInt("doh google ok calls", 6, calls.Count);
                Eq("doh google ok args 0", ProbeService.YoutubeArguments(), calls[0]);
                Eq("doh google ok args 1", ProbeService.YoutubeDohArguments(ProbeConstants.DohGoogleUrl, null, null), calls[1]);
                Eq("doh google ok args 3",
                    ProbeService.YoutubeDohArguments(ProbeConstants.DohGoogleUrl, null, null, ProbeConstants.YoutubePreviewUrl, ProbeConstants.YoutubePreviewWriteFormat),
                    calls[3]);
                Eq("doh google ok args 5",
                    ProbeService.YoutubeDohArguments(ProbeConstants.DohGoogleUrl, null, null, ProbeConstants.YoutubeVideoUrl, ProbeConstants.YoutubeWriteFormatHttpCode),
                    calls[5]);
                Check("doh google ok timeouts bounded", runner.Timeouts.Count == 8 && runner.Timeouts.All(t => t > 0 && t <= 30000),
                    "timeouts=" + runner.Timeouts.Count);
                Check("doh google ok log", ReadAppLog(logDir).Contains("YouTube=ok/ok (сайт 200, превью 200, видео 200) [путь=doh:dns.google, попыток=6]"), ReadAppLog(logDir));
            }

            // --- Exit 6 уже на DoH-хосте -> --resolve dns.google:443:8.8.8.8 -> 200 (все три подпробы).
            {
                FakeProbeRunner runner;
                string logDir;
                ProbeResults r = RunDohProbe(tmp, "google-resolve", delegate (string a, int t)
                {
                    if (a.Contains("--resolve dns.google:443:8.8.8.8")) return FakeProbeRunner.Result(0, "200", true, false, 1500);
                    if (a.Contains("--doh-url https://dns.google/dns-query")) return FakeProbeRunner.Result(6, "000", true, false, 40);
                    return FakeProbeRunner.Result(6, "000", true, false, 30);
                }, out runner, out logDir);
                Check("doh resolve ok state", r.Youtube.State == "ok" && r.Youtube.ViaDoh && r.Youtube.DohServer == "dns.google" &&
                    r.Youtube.DohResolveUsed && !r.Youtube.DnsBothFailed,
                    r.Youtube.State + "|" + r.Youtube.DohServer + "|" + r.Youtube.DohResolveUsed);
                EqInt("doh resolve ok attempts", 9, r.Youtube.Attempts.Count);
                Eq("doh resolve ok path 2", "doh-resolve", r.Youtube.Attempts[2].Path);
                Eq("doh resolve ok ip", "8.8.8.8", r.Youtube.Attempts[2].ResolveIp);
                Eq("doh resolve ok path 8", "doh-resolve", r.Youtube.Attempts[8].Path);
                Eq("doh resolve ok label", "doh:dns.google+resolve", r.Youtube.PathLabel);
                List<string> calls = YoutubeCallsOf(runner);
                EqInt("doh resolve ok calls", 9, calls.Count);
                Eq("doh resolve ok args 2",
                    ProbeService.YoutubeDohArguments(ProbeConstants.DohGoogleUrl, ProbeConstants.DohGoogleHost, ProbeConstants.DohGoogleIp),
                    calls[2]);
                Eq("doh resolve ok preview args 5",
                    ProbeService.YoutubeDohArguments(ProbeConstants.DohGoogleUrl, ProbeConstants.DohGoogleHost, ProbeConstants.DohGoogleIp,
                        ProbeConstants.YoutubePreviewUrl, ProbeConstants.YoutubePreviewWriteFormat),
                    calls[5]);
                Check("doh resolve ok log", ReadAppLog(logDir).Contains("YouTube=ok/ok (сайт 200, превью 200, видео 200) [путь=doh:dns.google+resolve, попыток=9]"),
                    ReadAppLog(logDir));
            }

            // --- dns.google не ответил (не DNS-ошибка, exit 28) -> cloudflare-dns.com 200.
            {
                FakeProbeRunner runner;
                string logDir;
                ProbeResults r = RunDohProbe(tmp, "cloudflare-ok", delegate (string a, int t)
                {
                    if (a.Contains("--doh-url https://cloudflare-dns.com/dns-query")) return FakeProbeRunner.Result(0, "200", true, false, 1350);
                    if (a.Contains("--doh-url https://dns.google/dns-query")) return FakeProbeRunner.Result(28, "000", true, false, 8000);
                    return FakeProbeRunner.Result(6, "000", true, false, 30);
                }, out runner, out logDir);
                Check("doh cloudflare ok state", r.Youtube.State == "ok" && r.Youtube.ViaDoh &&
                    r.Youtube.DohServer == "cloudflare-dns.com" && !r.Youtube.DohResolveUsed,
                    r.Youtube.State + "|" + r.Youtube.DohServer + "|" + r.Youtube.DohResolveUsed);
                EqInt("doh cloudflare ok attempts", 9, r.Youtube.Attempts.Count);
                Eq("doh cloudflare ok google timeout", "timeout", r.Youtube.Attempts[1].Reason);
                Check("doh cloudflare ok no resolve after timeout", !r.Youtube.Attempts[1].ResolveUsed && r.Youtube.Attempts[2].Server == "cloudflare-dns.com");
                Eq("doh cloudflare ok label", "doh:cloudflare-dns.com", r.Youtube.PathLabel);
                List<string> calls = YoutubeCallsOf(runner);
                EqInt("doh cloudflare ok calls", 9, calls.Count);
                Eq("doh cloudflare ok args 2", ProbeService.YoutubeDohArguments(ProbeConstants.DohCloudflareUrl, null, null), calls[2]);
                Eq("doh cloudflare ok video args 8",
                    ProbeService.YoutubeDohArguments(ProbeConstants.DohCloudflareUrl, null, null, ProbeConstants.YoutubeVideoUrl, ProbeConstants.YoutubeWriteFormatHttpCode),
                    calls[8]);
            }

            // --- Оба DoH-хоста не резолвятся без --resolve -> cloudflare с --resolve 1.1.1.1 -> 200.
            {
                FakeProbeRunner runner;
                string logDir;
                ProbeResults r = RunDohProbe(tmp, "cloudflare-resolve", delegate (string a, int t)
                {
                    if (a.Contains("--resolve cloudflare-dns.com:443:1.1.1.1")) return FakeProbeRunner.Result(0, "200", true, false, 1450);
                    return FakeProbeRunner.Result(6, "000", true, false, 30);
                }, out runner, out logDir);
                Check("doh cf resolve ok state", r.Youtube.State == "ok" && r.Youtube.ViaDoh &&
                    r.Youtube.DohServer == "cloudflare-dns.com" && r.Youtube.DohResolveUsed,
                    r.Youtube.State + "|" + r.Youtube.DohServer + "|" + r.Youtube.DohResolveUsed);
                EqInt("doh cf resolve ok attempts", 15, r.Youtube.Attempts.Count);
                Check("doh cf resolve ok paths", r.Youtube.Attempts[2].Path == "doh-resolve" && r.Youtube.Attempts[2].Server == "dns.google" &&
                    r.Youtube.Attempts[4].Path == "doh-resolve" && r.Youtube.Attempts[4].ResolveIp == "1.1.1.1" &&
                    r.Youtube.Attempts[14].Path == "doh-resolve" && r.Youtube.Attempts[14].ResolveIp == "1.1.1.1" &&
                    r.Youtube.Site.Attempts.Count == 5 && r.Youtube.Preview.Attempts.Count == 5 && r.Youtube.Video.Attempts.Count == 5 &&
                    r.Youtube.PathLabel == "doh:cloudflare-dns.com+resolve", r.Youtube.PathLabel);
                List<string> calls = YoutubeCallsOf(runner);
                EqInt("doh cf resolve ok calls", 15, calls.Count);
                Eq("doh cf resolve ok args 2",
                    ProbeService.YoutubeDohArguments(ProbeConstants.DohGoogleUrl, ProbeConstants.DohGoogleHost, ProbeConstants.DohGoogleIp),
                    calls[2]);
                Eq("doh cf resolve ok args 4",
                    ProbeService.YoutubeDohArguments(ProbeConstants.DohCloudflareUrl, ProbeConstants.DohCloudflareHost, ProbeConstants.DohCloudflareIp),
                    calls[4]);
                Check("doh cf resolve ok log", ReadAppLog(logDir).Contains("путь=doh:cloudflare-dns.com+resolve, попыток=15"), ReadAppLog(logDir));
            }

            // --- Все попытки DNS (exit 6) -> failed/dns_system_and_doh, честная причина и хосты.
            {
                FakeProbeRunner runner;
                string logDir;
                ProbeResults r = RunDohProbe(tmp, "all-dns-fail", delegate (string a, int t)
                {
                    return FakeProbeRunner.Result(6, "000", true, false, 30);
                }, out runner, out logDir);
                Check("doh all dns fail state", r.Youtube.State == "failed" && r.Youtube.Reason == ProbeConstants.ReasonDnsBoth &&
                    r.Youtube.DnsBothFailed && !r.Youtube.ViaDoh && r.Youtube.DohServer == "" && !r.Youtube.DohResolveUsed,
                    r.Youtube.State + "|" + r.Youtube.Reason + "|" + r.Youtube.DnsBothFailed);
                EqInt("doh all dns fail attempts", 15, r.Youtube.Attempts.Count);
                Eq("doh all dns fail label", "dns_system_and_doh", r.Youtube.PathLabel);
                Eq("doh all dns fail reason text", Strings.ProbeDnsBothFailed, ProbeText.DescribeReason(r.Youtube.Reason));
                EqInt("doh all dns fail calls", 15, YoutubeCallsOf(runner).Count);
                Check("doh all dns fail subprobe hosts", r.Youtube.Site.DnsBothFailed && r.Youtube.Preview.DnsBothFailed && r.Youtube.Video.DnsBothFailed &&
                    r.Youtube.ShortText == "сайт: www.youtube.com dns_system_and_doh, превью: i.ytimg.com dns_system_and_doh, видео: redirector.googlevideo.com dns_system_and_doh",
                    r.Youtube.ShortText);
                Check("doh all dns fail log", ReadAppLog(logDir).Contains(
                    "YouTube=failed/dns_system_and_doh (сайт: www.youtube.com dns_system_and_doh, превью: i.ytimg.com dns_system_and_doh, видео: redirector.googlevideo.com dns_system_and_doh) [путь=dns_system_and_doh, попыток=15]"),
                    ReadAppLog(logDir));
            }

            // --- Классификация прежняя: exit 5 (и 28/35) — без DoH; 28/35 -> failed.
            {
                FakeProbeRunner runner;
                string logDir;
                ProbeResults r = RunDohProbe(tmp, "exit5", delegate (string a, int t)
                {
                    return FakeProbeRunner.Result(5, "000");
                }, out runner, out logDir);
                Check("doh exit5 failed dns", r.Youtube.State == "failed" && r.Youtube.Reason == "dns" &&
                    !r.Youtube.ViaDoh && !r.Youtube.DnsBothFailed && r.Youtube.Attempts.Count == 3 &&
                    r.Youtube.Site.State == "failed" && r.Youtube.Preview.State == "failed" && r.Youtube.Video.State == "failed",
                    r.Youtube.State + "/" + r.Youtube.Reason + "/" + r.Youtube.Attempts.Count);
                EqInt("doh exit5 no doh calls", 3, YoutubeCallsOf(runner).Count);
                Eq("doh exit5 args", ProbeService.YoutubeArguments(), YoutubeCallsOf(runner)[0]);
                Check("doh exit5 log", ReadAppLog(logDir).Contains(
                    "YouTube=failed/dns (сайт: www.youtube.com dns, превью: i.ytimg.com dns, видео: redirector.googlevideo.com dns) [путь=system, попыток=3]"),
                    ReadAppLog(logDir));
            }
            {
                FakeProbeRunner runner;
                string logDir;
                ProbeResults r = RunDohProbe(tmp, "exit28", delegate (string a, int t)
                {
                    return FakeProbeRunner.Result(28, "000");
                }, out runner, out logDir);
                Check("doh exit28 no fallback", r.Youtube.State == "failed" && r.Youtube.Reason == "timeout" &&
                    r.Youtube.Attempts.Count == 3 && YoutubeCallsOf(runner).Count == 3,
                    r.Youtube.State + "/" + r.Youtube.Reason + "/" + YoutubeCallsOf(runner).Count);
            }
            {
                FakeProbeRunner runner;
                string logDir;
                ProbeResults r = RunDohProbe(tmp, "exit35", delegate (string a, int t)
                {
                    return FakeProbeRunner.Result(35, "000");
                }, out runner, out logDir);
                Check("doh exit35 no fallback", r.Youtube.State == "failed" && r.Youtube.Reason == "tls" &&
                    r.Youtube.Attempts.Count == 3 && YoutubeCallsOf(runner).Count == 3,
                    r.Youtube.State + "/" + r.Youtube.Reason + "/" + YoutubeCallsOf(runner).Count);
            }

            // --- Limited через DoH: 429 на dns.google (без resolve) и 429 на resolve-попытке.
            {
                FakeProbeRunner runner;
                string logDir;
                ProbeResults r = RunDohProbe(tmp, "doh-429", delegate (string a, int t)
                {
                    if (a.Contains("--doh-url https://dns.google/dns-query")) return FakeProbeRunner.Result(0, "429", true, false, 1200);
                    return FakeProbeRunner.Result(6, "000");
                }, out runner, out logDir);
                Check("doh limited state", r.Youtube.State == "partial" && r.Youtube.Reason == "http_429" &&
                    r.Youtube.HttpCode == "429" && r.Youtube.ViaDoh && r.Youtube.DohServer == "dns.google" &&
                    !r.Youtube.DohResolveUsed && !r.Youtube.DnsBothFailed,
                    r.Youtube.State + "|" + r.Youtube.Reason + "|" + r.Youtube.ViaDoh + "|" + r.Youtube.DohServer);
                EqInt("doh limited attempts", 6, r.Youtube.Attempts.Count);
                Eq("doh limited label", "doh:dns.google", r.Youtube.PathLabel);
                EqInt("doh limited calls", 6, YoutubeCallsOf(runner).Count);
                Check("doh limited log", ReadAppLog(logDir).Contains(
                    "YouTube=partial/http_429 (сайт: www.youtube.com http_429 (429), превью: i.ytimg.com http_429 (429), видео 429) [путь=doh:dns.google, попыток=6]"),
                    ReadAppLog(logDir));
            }
            {
                FakeProbeRunner runner;
                string logDir;
                ProbeResults r = RunDohProbe(tmp, "doh-resolve-429", delegate (string a, int t)
                {
                    if (a.Contains("--resolve dns.google:443:8.8.8.8")) return FakeProbeRunner.Result(0, "429", true, false, 1300);
                    if (a.Contains("--doh-url https://dns.google/dns-query")) return FakeProbeRunner.Result(6, "000");
                    return FakeProbeRunner.Result(6, "000");
                }, out runner, out logDir);
                Check("doh resolve limited state", r.Youtube.State == "partial" && r.Youtube.ViaDoh && r.Youtube.DohResolveUsed &&
                    r.Youtube.DohServer == "dns.google" && r.Youtube.PathLabel == "doh:dns.google+resolve",
                    r.Youtube.State + "|" + r.Youtube.DohResolveUsed + "|" + r.Youtube.PathLabel);
                EqInt("doh resolve limited attempts", 9, r.Youtube.Attempts.Count);
            }

            // --- DoH-fallback только для сбойной подпробы: сайт system exit 6 -> DoH, превью и видео — system OK.
            {
                FakeProbeRunner runner;
                string logDir;
                ProbeResults r = RunDohProbe(tmp, "doh-only-site", delegate (string a, int t)
                {
                    if (a.Contains("--doh-url https://dns.google/dns-query")) return FakeProbeRunner.Result(0, "200", true, false, 900);
                    if (a.Contains("https://www.youtube.com/")) return FakeProbeRunner.Result(6, "000", true, false, 30);
                    return FakeProbeRunner.Result(0, "200", true, false, 100);
                }, out runner, out logDir);
                Check("doh only site state", r.Youtube.State == "ok" && r.Youtube.ViaDoh && r.Youtube.DohServer == "dns.google" &&
                    r.Youtube.Site.ViaDoh && r.Youtube.Site.Attempts.Count == 2 &&
                    !r.Youtube.Preview.ViaDoh && r.Youtube.Preview.Attempts.Count == 1 &&
                    !r.Youtube.Video.ViaDoh && r.Youtube.Video.Attempts.Count == 1 &&
                    r.Youtube.Attempts.Count == 4,
                    r.Youtube.ShortText + " attempts=" + r.Youtube.Attempts.Count);
                EqInt("doh only site calls", 4, YoutubeCallsOf(runner).Count);
                Check("doh only site log", ReadAppLog(logDir).Contains(
                    "YouTube=ok/ok (сайт 200, превью 200, видео 200) [путь=doh:dns.google, попыток=4]"), ReadAppLog(logDir));
            }

            // --- Превью через DoH вернуло 200 с пустым телом -> partial/empty_body (не OK).
            {
                FakeProbeRunner runner;
                string logDir;
                ProbeResults r = RunDohProbe(tmp, "doh-preview-empty", delegate (string a, int t)
                {
                    if (a.Contains("--doh-url https://dns.google/dns-query"))
                    {
                        if (a.Contains("i.ytimg.com")) return FakeProbeRunner.Result(0, "200 0", true, false, 500);
                        return FakeProbeRunner.Result(0, "200", true, false, 500);
                    }
                    return FakeProbeRunner.Result(6, "000", true, false, 30);
                }, out runner, out logDir);
                Check("doh preview empty partial", r.Youtube.State == "partial" && r.Youtube.Reason == "empty_body" &&
                    r.Youtube.Preview.ViaDoh && r.Youtube.Preview.State == "failed" && r.Youtube.Preview.BodyBytes == 0 &&
                    r.Youtube.Site.State == "ok" && r.Youtube.Video.State == "ok" && r.Youtube.Attempts.Count == 6,
                    r.Youtube.State + "/" + r.Youtube.Reason + " " + r.Youtube.ShortText);
                Check("doh preview empty log", ReadAppLog(logDir).Contains(
                    "YouTube=partial/empty_body (сайт 200, превью: i.ytimg.com empty_body (200), видео 200) [путь=doh:dns.google, попыток=6]"),
                    ReadAppLog(logDir));
            }

            // --- Общий лимит: таймаут на DoH-попытке -> error/overall_timeout, дальше подпробы не идём.
            {
                FakeProbeRunner runner;
                string logDir;
                ProbeResults r = RunDohProbe(tmp, "doh-timeout", delegate (string a, int t)
                {
                    if (a.Contains("--doh-url https://dns.google/dns-query")) return FakeProbeRunner.Result(-1, "", true, true, 8000);
                    return FakeProbeRunner.Result(6, "000");
                }, out runner, out logDir, 30000);
                Check("doh overall timeout state", r.Youtube.State == "error" && r.Youtube.Reason == "overall_timeout" &&
                    !r.Youtube.ViaDoh && !r.Youtube.DnsBothFailed, r.Youtube.State + "/" + r.Youtube.Reason);
                Check("doh overall timeout stops subprobes", r.Youtube.SubProbes.Count == 1 && r.Youtube.Attempts.Count == 2 &&
                    r.Youtube.Site.State == "error" && r.Youtube.Preview == null && r.Youtube.Video == null,
                    "subs=" + r.Youtube.SubProbes.Count + " attempts=" + r.Youtube.Attempts.Count);
                EqInt("doh overall timeout yt calls", 2, YoutubeCallsOf(runner).Count);
                Check("doh overall timeout timeouts bounded", runner.Timeouts.All(t => t > 0 && t <= 30000));
                Check("doh overall timeout log", ReadAppLog(logDir).Contains(
                    "YouTube=error/overall_timeout (сайт: www.youtube.com overall_timeout) [путь=system+doh_failed, попыток=2]"),
                    ReadAppLog(logDir));
            }

            // --- UI: строка проверки, баннер и причина.
            {
                AppState s = VerdictBase();
                s.ClaimedSource = "auto";
                s.Probe = DohOkProbe();
                StatusVerdict v = VerdictOf(s);
                Check("doh verdict green", v.Color == StatusColor.Green && s.IconKind == TrayIconKind.Running, v.Color + "/" + s.IconKind);
                Eq("doh verdict green description",
                    "Bypass подобран автоматически · ALT 2 · Discord-медиа OK · YouTube (через DoH): OK", v.Description);
                Eq("doh verdict youtube row", "OK (через DoH) · сайт 200, превью 200, видео 200 · 1.4 с", CheckRowById(v, "youtube").Status);
                Check("doh verdict youtube row ok", CheckRowById(v, "youtube").Mark == CheckMark.Ok);
                Eq("doh verdict tooltip", "Zapret: работает · ALT 2 · Discord OK · YouTube OK", v.Tooltip);
                Eq("doh chain youtube summary", Strings.ChainYoutubeOkDoh, ChainCoordinator.YoutubeSummary(s.Probe));
            }
            {
                AppState s = VerdictBase();
                YoutubeProbeStatus y = new YoutubeProbeStatus();
                y.State = ProbeConstants.StateLimited;
                y.Reason = ProbeConstants.ReasonHttp429;
                y.HttpCode = "429";
                y.ExitCode = 0;
                y.ElapsedMs = 1400;
                y.ViaDoh = true;
                y.DohServer = ProbeConstants.DohCloudflareHost;
                s.Probe.Youtube = y;
                StatusVerdict v = VerdictOf(s);
                Check("doh limited verdict yellow", v.Color == StatusColor.Yellow && s.IconKind == TrayIconKind.YoutubeWarning,
                    v.Color + "/" + s.IconKind);
                Eq("doh limited verdict description", "YouTube: ограничен — HTTP 429", v.Description);
                Eq("doh limited youtube row", "ограничен (через DoH) · HTTP 429 · 1.4 с", CheckRowById(v, "youtube").Status);
                Check("doh limited youtube row warn", CheckRowById(v, "youtube").Mark == CheckMark.Warn);
            }
            {
                AppState s = VerdictBase();
                YoutubeProbeStatus y = new YoutubeProbeStatus();
                y.State = ProbeConstants.StateFailed;
                y.Reason = ProbeConstants.ReasonDnsBoth;
                y.ExitCode = 6;
                y.ElapsedMs = 8000;
                y.DnsBothFailed = true;
                s.Probe.Youtube = y;
                StatusVerdict v = VerdictOf(s);
                Check("doh both fail verdict yellow", v.Color == StatusColor.Yellow && s.IconKind == TrayIconKind.YoutubeWarning,
                    v.Color + "/" + s.IconKind);
                Check("doh both fail description", v.Description.Contains("YouTube: не отвечает — DNS не разрешился (системный DNS и DoH)"),
                    v.Description);
                Eq("doh both fail youtube row", "не отвечает (DNS не разрешился (системный DNS и DoH)) · 8.0 с", CheckRowById(v, "youtube").Status);
                Check("doh both fail youtube row fail", CheckRowById(v, "youtube").Mark == CheckMark.Fail);
            }
        }

        // ================================================================ шаг 4: комбинированный автоподбор

        private sealed class ScriptedAuto
        {
            public Harness H;
            public Dictionary<string, int> ConfigExit = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            public string AutoWinner = "";
            public int AutoExit = 0;
            public bool AutoLive = true;
            public int NextPid = 300;
            public List<string> ConfigOrder = new List<string>();

            public ScriptedAuto(Harness h)
            {
                H = h;
            }

            public EngineRunResult Handle(IList<string> args, Action<string> line)
            {
                string config = null;
                for (int i = 0; i < args.Count - 1; i++)
                {
                    if (args[i] == "-Config") config = args[i + 1];
                }
                if (config == null)
                {
                    if (AutoExit == 0)
                    {
                        if (AutoLive)
                        {
                            H.Processes.Processes.Clear();
                            H.Processes.Processes.Add(FakeProcessApi.Proc("winws2", NextPid++));
                        }
                        if (!string.IsNullOrEmpty(AutoWinner)) WriteLastConfig(H, AutoWinner);
                    }
                    return FakeEngineHost.Result(AutoExit, "C:\\logs\\auto.log");
                }
                ConfigOrder.Add(config);
                int exit = 0;
                if (!ConfigExit.TryGetValue(config, out exit)) exit = 0;
                if (exit == 0)
                {
                    H.Processes.Processes.Clear();
                    H.Processes.Processes.Add(FakeProcessApi.Proc("winws2", NextPid++));
                    WriteLastConfig(H, config);
                }
                return FakeEngineHost.Result(exit, "C:\\logs\\alt-" + config + ".log");
            }
        }

        private static void ProbeByConfig(Harness h, IDictionary<string, ProbeResults> map, ProbeResults fallback = null)
        {
            h.Probe.Handler = delegate
            {
                string cfg = FlowsealConfigs.ReadLastChoice(h.LocalAppData);
                ProbeResults r;
                if (map != null && map.TryGetValue(cfg, out r)) return r;
                return fallback ?? ProbeFixtures.Ok();
            };
        }

        private static void CaptureAutoProgress(AppState s, List<string> log)
        {
            string p = s == null ? "" : (s.AutoSelectProgressText ?? "");
            if (p.Length == 0) return;
            int cut = p.LastIndexOf(" · ", StringComparison.Ordinal);
            if (cut > 0) p = p.Substring(0, cut);
            if (log.Count == 0 || log[log.Count - 1] != p) log.Add(p);
        }

        private static void TestCombinedAuto(string tmp)
        {
            TestAutoOptions(tmp);
            {
                Harness h = new Harness(tmp, "cancel-first-engine");
                h.SaveSettings("general.bat");
                AppController c = h.MakeController();
                bool interrupted = false;
                h.Engine.Handler = delegate
                {
                    c.TryCancelAutoSelect();
                    interrupted = h.Engine.Attempt != null && h.Engine.Attempt.StopRequested();
                    return FakeEngineHost.Result(-1);
                };
                Check("cancel first engine returns idle", h.RunOp(c.TryAutoSelect) &&
                    interrupted && h.LastOutcome.Title == Strings.AutoSelectCancelledTitle && !c.State.IsBusy && h.Probe.Calls == 0 &&
                    h.LastOutcome.Message.Contains("проверено 0 из 3 конфигов.") &&
                    !h.LastOutcome.Message.Contains("()") && !h.LastOutcome.Message.Contains("Оставлен") &&
                    h.Engine.Calls.Count == 1, h.LastOutcome.Message);
            }
            // --- B5: тексты кнопки, подтверждения и прогресса.
            Check("comb hint text", Strings.HintAutoSelect.Contains("Подберёт конфиг, где работают Discord и YouTube"),
                Strings.HintAutoSelect);
            Check("comb confirm text", Strings.ConfirmAutoSelect.Contains("Criterion") == false &&
                Strings.ConfirmAutoSelect.Contains("Discord-медиа И YouTube (сайт, превью и видео-хост)") &&
                Strings.ConfirmAutoSelect.Contains("ALT") && !Strings.ConfirmAutoSelect.Contains("не влияет"),
                Strings.ConfirmAutoSelect);
            Check("comb confirm discord text", Strings.ConfirmAutoSelectDiscord.Contains("Discord-медиа И YouTube (сайт, превью и видео-хост)") &&
                !Strings.ConfirmAutoSelectDiscord.Contains("не влияет"), Strings.ConfirmAutoSelectDiscord);
            Eq("comb progress format", "Автоподбор с YouTube: проверка ALT {0}/{1} — {2}", Strings.AutoSelectProgressFormat);
            Check("comb success mentions counts", Strings.AutoSelectSuccessMessageFormat.Contains("{1}") &&
                Strings.AutoSelectSuccessMessageFormat.Contains("{2}") && Strings.AutoSelectSuccessMessageFormat.Contains("проверено конфигов"),
                Strings.AutoSelectSuccessMessageFormat);

            // --- Первый кандидат (general.bat): YouTube failed; ALT 2: Discord+YouTube OK -> выбран второй, перебор остановлен.
            {
                Harness h = new Harness(tmp, "comb-second");
                h.SaveSettings("general.bat");
                Eq("comb order natural", "general (ALT 2).bat|general (ALT 10).bat|general.bat",
                    string.Join("|", FlowsealConfigs.List(h.ZapretDir).ToArray()));
                ScriptedAuto auto = new ScriptedAuto(h);
                auto.AutoWinner = "general.bat";
                h.Engine.Handler = auto.Handle;
                Dictionary<string, ProbeResults> probes = new Dictionary<string, ProbeResults>(StringComparer.OrdinalIgnoreCase);
                probes["general.bat"] = ProbeFixtures.YoutubeFailed();
                probes["general (ALT 2).bat"] = ProbeFixtures.Ok();
                probes["general (ALT 10).bat"] = ProbeFixtures.Ok();
                ProbeByConfig(h, probes);
                AppController c = h.MakeController();
                List<string> progress = new List<string>();
                c.StateChanged += delegate { CaptureAutoProgress(c.State, progress); };
                Check("comb second op", h.RunOp(delegate { return c.TryAutoSelect(); }));
                EqInt("comb second engine calls", 2, h.Engine.Calls.Count);
                Check("comb second auto args", JoinArgs(h.Engine.Calls[0]) == JoinArgs(EngineCommands.AutoSelect(h.ZapretDir)));
                Check("comb second alt args", JoinArgs(h.Engine.Calls[1]) ==
                    JoinArgs(EngineCommands.LaunchAlt(h.ZapretDir, "general (ALT 2).bat")), JoinArgs(h.Engine.Calls[1]));
                Eq("comb second config order", "general (ALT 2).bat", string.Join("|", auto.ConfigOrder.ToArray()));
                Check("comb second outcome", h.LastOutcome.IsSuccess && h.LastOutcome.Kind == OperationKind.AutoSelect &&
                    h.LastOutcome.Title == Strings.AutoSelectSuccessTitle &&
                    h.LastOutcome.Message.Contains("general (ALT 2).bat") && h.LastOutcome.Message.Contains("2 из 3"),
                    h.LastOutcome.Title + "|" + h.LastOutcome.Message);
                Check("comb second state", c.State.SelectedConfig == "general (ALT 2).bat" && c.State.ClaimedConfig == "general (ALT 2).bat" &&
                    c.State.ClaimedSource == "auto", c.State.SelectedConfig + "|" + c.State.ClaimedConfig + "|" + c.State.ClaimedSource);
                ActiveRun run = h.Active.Load();
                Check("comb second active", run != null && run.Config == "general (ALT 2).bat" && run.Source == "auto" &&
                    run.Processes.Count == 1 && run.Processes[0].Pid == 301,
                    run == null ? "null" : run.Config + "|" + run.Processes[0].Pid);
                Check("comb second verdict green", c.State.Verdict.Color == StatusColor.Green,
                    c.State.Verdict.Color + "|" + c.State.Verdict.Description);
                EqInt("comb second probes", 2, h.Probe.Calls);
                EqInt("comb second no extra event", 0, h.AutoProbeCount);
                // Прогресс: кандидат движка, затем проверка ALT 3/3 (general.bat), затем ALT 1/3 (ALT 2).
                string expectedProgress = string.Join("|", new string[]
                {
                    Strings.AutoSelectProgressCandidate,
                    string.Format(Strings.AutoSelectProgressFormat, 3, 3, "general.bat"),
                    string.Format(Strings.AutoSelectProgressFormat, 1, 3, "general (ALT 2).bat")
                });
                Eq("comb second progress", expectedProgress, string.Join("|", progress.ToArray()));
                string log = AppLogText(h.LogDir);
                Check("comb second log progress", log.Contains("Автоподбор с YouTube: проверка ALT 1/3 — general (ALT 2).bat") &&
                    log.Contains("Автоподбор с YouTube: выбран ALT «general (ALT 2).bat» (проверено 2 из 3)"), log);
            }

            // --- Натуральный порядок: ALT 2 проверяется раньше ALT 10; ALT 10 OK -> стоп, general.bat (кандидат) не повторяется.
            {
                Harness h = new Harness(tmp, "comb-order");
                h.SaveSettings("general.bat");
                ScriptedAuto auto = new ScriptedAuto(h);
                auto.AutoWinner = "general.bat";
                h.Engine.Handler = auto.Handle;
                Dictionary<string, ProbeResults> probes = new Dictionary<string, ProbeResults>(StringComparer.OrdinalIgnoreCase);
                probes["general.bat"] = ProbeFixtures.YoutubeFailed();
                probes["general (ALT 2).bat"] = ProbeFixtures.YoutubeLimited();
                probes["general (ALT 10).bat"] = ProbeFixtures.Ok();
                ProbeByConfig(h, probes);
                AppController c = h.MakeController();
                List<string> progress = new List<string>();
                c.StateChanged += delegate { CaptureAutoProgress(c.State, progress); };
                Check("comb order op", h.RunOp(delegate { return c.TryAutoSelect(); }));
                Check("comb order winner", h.LastOutcome.IsSuccess && c.State.ClaimedConfig == "general (ALT 10).bat" &&
                    h.LastOutcome.Message.Contains("3 из 3"), h.LastOutcome.Title + "|" + h.LastOutcome.Message);
                Eq("comb order engine configs", "general (ALT 2).bat|general (ALT 10).bat", string.Join("|", auto.ConfigOrder.ToArray()));
                EqInt("comb order engine calls", 3, h.Engine.Calls.Count);
                EqInt("comb order probes", 3, h.Probe.Calls);
                string expectedProgress = string.Join("|", new string[]
                {
                    Strings.AutoSelectProgressCandidate,
                    string.Format(Strings.AutoSelectProgressFormat, 3, 3, "general.bat"),
                    string.Format(Strings.AutoSelectProgressFormat, 1, 3, "general (ALT 2).bat"),
                    string.Format(Strings.AutoSelectProgressFormat, 2, 3, "general (ALT 10).bat")
                });
                Eq("comb order progress", expectedProgress, string.Join("|", progress.ToArray()));
                ActiveRun run = h.Active.Load();
                Check("comb order active", run != null && run.Config == "general (ALT 10).bat" && run.Processes[0].Pid == 302,
                    run == null ? "null" : run.Config + "|" + run.Processes[0].Pid);
            }

            // --- Все ALT без YouTube: перебор всех, восстановление первого Discord-OK, жёлтый итог.
            {
                Harness h = new Harness(tmp, "comb-all-fail");
                h.SaveSettings("general.bat");
                ScriptedAuto auto = new ScriptedAuto(h);
                auto.AutoWinner = "general.bat";
                h.Engine.Handler = auto.Handle;
                Dictionary<string, ProbeResults> probes = new Dictionary<string, ProbeResults>(StringComparer.OrdinalIgnoreCase);
                probes["general.bat"] = ProbeFixtures.YoutubeFailed();
                probes["general (ALT 2).bat"] = ProbeFixtures.YoutubeLimited();
                probes["general (ALT 10).bat"] = ProbeFixtures.YoutubeFailed();
                ProbeByConfig(h, probes);
                AppController c = h.MakeController();
                Check("comb all fail op", h.RunOp(delegate { return c.TryAutoSelect(); }));
                OperationOutcome o = h.LastOutcome;
                Check("comb all fail warning", o.IsWarning && !o.IsError && o.Title == Strings.AutoSelectYoutubeFailedTitle &&
                    o.Message.Contains("Discord OK, YouTube не работает ни на одном из 3 конфигов") &&
                    o.Message.Contains("проверено: general.bat, general (ALT 2).bat, general (ALT 10).bat") &&
                    o.Message.Contains("Оставлен рабочий Discord-конфиг ALT «general.bat»") &&
                    !o.Message.Contains(Strings.AutoSelectRestoreFailedNoteFormat.Substring(0, 10)),
                    o.Title + "|" + o.Message);
                Eq("comb all fail engine configs", "general (ALT 2).bat|general (ALT 10).bat|general.bat",
                    string.Join("|", auto.ConfigOrder.ToArray()));
                EqInt("comb all fail engine calls", 4, h.Engine.Calls.Count);
                Check("comb all fail restore args", JoinArgs(h.Engine.Calls[3]) ==
                    JoinArgs(EngineCommands.LaunchAlt(h.ZapretDir, "general.bat")), JoinArgs(h.Engine.Calls[3]));
                EqInt("comb all fail probes", 4, h.Probe.Calls);
                Check("comb all fail verdict yellow", c.State.Verdict.Color == StatusColor.Yellow &&
                    c.State.IconKind == TrayIconKind.YoutubeWarning && c.State.ClaimedConfig == "general.bat",
                    c.State.Verdict.Color + "|" + c.State.IconKind + "|" + c.State.ClaimedConfig);
                Check("comb all fail not green", c.State.Verdict.Color != StatusColor.Green);
                ActiveRun run = h.Active.Load();
                Check("comb all fail active restored", run != null && run.Config == "general.bat" && run.Source == "auto" &&
                    run.Processes.Count == 1 && run.Processes[0].Pid == 303,
                    run == null ? "null" : run.Config + "|" + run.Processes[0].Pid);
                string log = AppLogText(h.LogDir);
                Check("comb all fail log", log.Contains("восстановлен ALT «general.bat»") &&
                    log.Contains("проверено: general.bat, general (ALT 2).bat, general (ALT 10).bat") &&
                    log.Contains("YouTube не работает ни на одном из 3 конфигов"), log);
                EqInt("comb all fail no extra event", 0, h.AutoProbeCount);
            }

            // --- Движок на -Config вернул код 2 -> следующий ALT без пробы; следующий подходит.
            {
                Harness h = new Harness(tmp, "comb-code2-next");
                h.SaveSettings("general.bat");
                ScriptedAuto auto = new ScriptedAuto(h);
                auto.AutoWinner = "general.bat";
                auto.ConfigExit["general (ALT 2).bat"] = 2;
                h.Engine.Handler = auto.Handle;
                Dictionary<string, ProbeResults> probes = new Dictionary<string, ProbeResults>(StringComparer.OrdinalIgnoreCase);
                probes["general.bat"] = ProbeFixtures.YoutubeFailed();
                probes["general (ALT 2).bat"] = ProbeFixtures.Ok();
                probes["general (ALT 10).bat"] = ProbeFixtures.Ok();
                ProbeByConfig(h, probes);
                AppController c = h.MakeController();
                Check("comb code2 op", h.RunOp(delegate { return c.TryAutoSelect(); }));
                Check("comb code2 winner", h.LastOutcome.IsSuccess && c.State.ClaimedConfig == "general (ALT 10).bat" &&
                    h.LastOutcome.Message.Contains("3 из 3"), h.LastOutcome.Title + "|" + h.LastOutcome.Message);
                Eq("comb code2 order", "general (ALT 2).bat|general (ALT 10).bat", string.Join("|", auto.ConfigOrder.ToArray()));
                EqInt("comb code2 engine calls", 3, h.Engine.Calls.Count);
                EqInt("comb code2 probes skip failed config", 2, h.Probe.Calls);
                string log = AppLogText(h.LogDir);
                Check("comb code2 log engine fail", log.Contains("движок не смог применить ALT «general (ALT 2).bat»: код 2"), log);
                ActiveRun run = h.Active.Load();
                Check("comb code2 active", run != null && run.Config == "general (ALT 10).bat" && run.Processes[0].Pid == 301,
                    run == null ? "null" : run.Config + "|" + run.Processes[0].Pid);
            }

            // --- Discord не OK уже на первом кандидате -> без перебора YouTube, как раньше.
            {
                Harness h = new Harness(tmp, "comb-first-discord-bad");
                h.SaveSettings("general.bat");
                ScriptedAuto auto = new ScriptedAuto(h);
                auto.AutoWinner = "general (ALT 2).bat";
                h.Engine.Handler = auto.Handle;
                Dictionary<string, ProbeResults> probes = new Dictionary<string, ProbeResults>(StringComparer.OrdinalIgnoreCase);
                probes["general (ALT 2).bat"] = ProbeFixtures.DiscordFailed();
                ProbeByConfig(h, probes);
                AppController c = h.MakeController();
                Check("comb first discord bad op", h.RunOp(delegate { return c.TryAutoSelect(); }));
                Check("comb first discord bad no loop", h.Engine.Calls.Count == 1 && h.Probe.Calls == 1 && auto.ConfigOrder.Count == 0,
                    h.Engine.Calls.Count + "/" + h.Probe.Calls + "/" + auto.ConfigOrder.Count);
                Check("comb first discord bad outcome", h.LastOutcome.IsSuccess && h.LastOutcome.Title == Strings.AutoSelectSuccessTitle &&
                    h.LastOutcome.Message.Contains("Discord-медиа не OK") && h.LastOutcome.Message.Contains("Перебор YouTube не запускался"),
                    h.LastOutcome.Title + "|" + h.LastOutcome.Message);
                Check("comb first discord bad claimed", c.State.ClaimedConfig == "general (ALT 2).bat" &&
                    c.State.Verdict.Color == StatusColor.Red && c.State.IconKind == TrayIconKind.DiscordFailed,
                    c.State.ClaimedConfig + "|" + c.State.Verdict.Color + "|" + c.State.IconKind);
            }

            // --- Отмена между конфигами: прерваться после ALT 2, вернуть первый Discord-OK, не зелёный.
            {
                Harness h = new Harness(tmp, "comb-cancel");
                h.SaveSettings("general.bat");
                ScriptedAuto auto = new ScriptedAuto(h);
                auto.AutoWinner = "general.bat";
                h.Engine.Handler = auto.Handle;
                AppController c = null;
                bool cancelRequested = false;
                bool cancelResult = false;
                Dictionary<string, ProbeResults> probes = new Dictionary<string, ProbeResults>(StringComparer.OrdinalIgnoreCase);
                probes["general.bat"] = ProbeFixtures.YoutubeFailed();
                probes["general (ALT 2).bat"] = ProbeFixtures.YoutubeFailed();
                probes["general (ALT 10).bat"] = ProbeFixtures.Ok();
                h.Probe.Handler = delegate
                {
                    string cfg = FlowsealConfigs.ReadLastChoice(h.LocalAppData);
                    if (cfg == "general (ALT 2).bat" && !cancelRequested)
                    {
                        cancelRequested = true;
                        cancelResult = c.TryCancelAutoSelect();
                    }
                    ProbeResults r;
                    if (probes.TryGetValue(cfg, out r)) return r;
                    return ProbeFixtures.YoutubeFailed();
                };
                c = h.MakeController();
                Check("comb cancel op", h.RunOp(delegate { return c.TryAutoSelect(); }));
                Check("comb cancel requested", cancelRequested && cancelResult);
                OperationOutcome o = h.LastOutcome;
                Check("comb cancel outcome", o.IsWarning && o.Title == Strings.AutoSelectCancelledTitle &&
                    o.Message.Contains("проверено 2 из 3") &&
                    o.Message.Contains("general.bat, general (ALT 2).bat") &&
                    o.Message.Contains("Оставлен рабочий Discord-конфиг ALT «general.bat»") &&
                    !o.Message.Contains("Не удалось подтвердить"),
                    o.Title + "|" + o.Message);
                Eq("comb cancel order", "general (ALT 2).bat|general.bat", string.Join("|", auto.ConfigOrder.ToArray()));
                EqInt("comb cancel engine calls", 3, h.Engine.Calls.Count);
                Check("comb cancel restore args", JoinArgs(h.Engine.Calls[2]) ==
                    JoinArgs(EngineCommands.LaunchAlt(h.ZapretDir, "general.bat")), JoinArgs(h.Engine.Calls[2]));
                EqInt("comb cancel probes", 3, h.Probe.Calls);
                Check("comb cancel not green", c.State.Verdict.Color != StatusColor.Green &&
                    c.State.ClaimedConfig == "general.bat" && c.State.Verdict.Color == StatusColor.Yellow,
                    c.State.Verdict.Color + "|" + c.State.ClaimedConfig);
                ActiveRun run = h.Active.Load();
                Check("comb cancel active", run != null && run.Config == "general.bat" && run.Source == "auto" &&
                    run.Processes[0].Pid == 302, run == null ? "null" : run.Config + "|" + run.Processes[0].Pid);
                Check("comb cancel after idle", !c.State.AutoSelectRunning && c.State.AutoSelectProgressText == "" &&
                    !c.State.CanCancelAutoSelect && c.State.CancelAutoSelectBlockedReason == Strings.AutoSelectCancelNotAvailable &&
                    !c.TryCancelAutoSelect(), c.State.CancelAutoSelectBlockedReason);
                string log = AppLogText(h.LogDir);
                Check("comb cancel log", log.Contains("Автоподбор: запрошена отмена") &&
                    log.Contains("отменён, проверено 2 из 3; оставлен ALT «general.bat»"), log);
            }

            // --- Прогресс и отмена в процессе: блокируем пробу ALT 2, проверяем состояние, отменяем, отпускаем.
            {
                Harness h = new Harness(tmp, "comb-cancel-pending");
                h.SaveSettings("general.bat");
                ScriptedAuto auto = new ScriptedAuto(h);
                auto.AutoWinner = "general.bat";
                h.Engine.Handler = auto.Handle;
                ManualResetEventSlim alt2Entered = new ManualResetEventSlim(false);
                ManualResetEventSlim alt2Gate = new ManualResetEventSlim(false);
                bool blocked = false;
                h.Probe.Handler = delegate
                {
                    string cfg = FlowsealConfigs.ReadLastChoice(h.LocalAppData);
                    if (cfg == "general (ALT 2).bat" && !blocked)
                    {
                        blocked = true;
                        alt2Entered.Set();
                        alt2Gate.Wait(5000);
                        return ProbeFixtures.YoutubeFailed();
                    }
                    if (cfg == "general (ALT 2).bat") return ProbeFixtures.YoutubeFailed();
                    if (cfg == "general.bat") return ProbeFixtures.YoutubeFailed();
                    return ProbeFixtures.Ok();
                };
                AppController c = h.MakeController();
                h.Completed.Reset();
                h.LastOutcome = null;
                Check("comb pending start", c.TryAutoSelect());
                Check("comb pending entered alt2", alt2Entered.Wait(4000));
                AppState s = c.State;
                string expectedProgress = string.Format(Strings.AutoSelectProgressFormat, 1, 3, "general (ALT 2).bat");
                Check("comb pending state", s.IsBusy && s.BusyKind == OperationKind.AutoSelect && s.AutoSelectRunning &&
                    s.AutoSelectProgressText.StartsWith(expectedProgress, StringComparison.Ordinal) &&
                    s.AutoSelectProgressText.Contains(" · "), s.AutoSelectProgressText);
                Check("comb pending can cancel", s.CanCancelAutoSelect && !s.AutoSelectCancelPending &&
                    s.CancelAutoSelectBlockedReason == "", s.CancelAutoSelectBlockedReason);
                Check("comb pending cancel request", c.TryCancelAutoSelect());
                Check("comb pending cancel second refused", !c.TryCancelAutoSelect());
                AppState pending = c.State;
                Check("comb pending pending state", pending.AutoSelectCancelPending && !pending.CanCancelAutoSelect &&
                    pending.CancelAutoSelectBlockedReason == Strings.AutoSelectCancelPending && pending.AutoSelectRunning &&
                    pending.AutoSelectProgressText.StartsWith(expectedProgress, StringComparison.Ordinal),
                    pending.CancelAutoSelectBlockedReason);
                alt2Gate.Set();
                Check("comb pending completed", h.Completed.Wait(7000));
                Check("comb pending idle", h.WaitIdle());
                Check("comb pending outcome cancelled", h.LastOutcome.IsWarning && h.LastOutcome.Title == Strings.AutoSelectCancelledTitle &&
                    h.LastOutcome.Message.Contains("проверено 2 из 3") && h.LastOutcome.Message.Contains("general.bat"),
                    h.LastOutcome.Title + "|" + h.LastOutcome.Message);
                Check("comb pending cleared", !c.State.AutoSelectRunning && c.State.AutoSelectProgressText == "" &&
                    !c.State.AutoSelectCancelPending && !c.State.CanCancelAutoSelect &&
                    c.State.CancelAutoSelectBlockedReason == Strings.AutoSelectCancelNotAvailable, c.State.CancelAutoSelectBlockedReason);
                Check("comb pending not green", c.State.Verdict.Color != StatusColor.Green);
            }

            // --- VPN (код 3 движка): без перебора, один вызов движка, без проб.
            {
                Harness h = new Harness(tmp, "comb-code3");
                h.SaveSettings("general.bat");
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                h.Network.Snapshot = new NetworkSnapshot();
                ScriptedAuto auto = new ScriptedAuto(h);
                auto.AutoExit = 3;
                auto.AutoLive = false;
                h.Engine.Handler = auto.Handle;
                AppController c = h.MakeController();
                Check("comb code3 op", h.RunOp(delegate { return c.TryAutoSelect(); }));
                Check("comb code3 outcome", h.LastOutcome.IsError && h.LastOutcome.Title == Strings.LaunchCode3Title &&
                    h.LastOutcome.Message.Contains("VPN"), h.LastOutcome.Title + "|" + h.LastOutcome.Message);
                Check("comb code3 no loop", h.Engine.Calls.Count == 1 && h.Probe.Calls == 0 && h.AutoProbeCount == 0 &&
                    auto.ConfigOrder.Count == 0, h.Engine.Calls.Count + "/" + h.Probe.Calls + "/" + auto.ConfigOrder.Count);
                Check("comb code3 yellow", c.State.Verdict.Color == StatusColor.Yellow && c.State.Verdict.Color != StatusColor.Green &&
                    c.State.IconKind == TrayIconKind.NotChecked, c.State.Verdict.Color + "/" + c.State.IconKind);
            }

            // --- Служба и конфликт не перебирают (предусловия как раньше).
            {
                Harness h = new Harness(tmp, "comb-service");
                h.SaveSettings("general.bat");
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                h.Services.SetProcessService("zapret", 100, "Running");
                AppController c = h.MakeController();
                Check("comb service blocked", !c.State.CanAutoSelect && c.State.AutoSelectBlockedReason.Contains("службой zapret") &&
                    !c.TryAutoSelect() && h.Engine.Calls.Count == 0 && h.Probe.Calls == 0,
                    c.State.AutoSelectBlockedReason + "|" + h.Engine.Calls.Count);
            }
            {
                Harness h = new Harness(tmp, "comb-conflict");
                h.SaveSettings("general.bat");
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws", 101));
                AppController c = h.MakeController();
                Check("comb conflict blocked", !c.State.CanAutoSelect && c.State.AutoSelectBlockedReason == Strings.ReasonConflict &&
                    !c.TryAutoSelect() && h.Engine.Calls.Count == 0 && h.Probe.Calls == 0,
                    c.State.AutoSelectBlockedReason + "|" + h.Engine.Calls.Count);
            }
        }

        // ================================================================ шаг 4: цепочка

        private static void TestCombinedChain(string tmp)
        {
            // --- Цепочка: кандидат general.bat без YouTube, ALT 2 с YouTube OK -> зелёный итог, перебор остановлен.
            {
                ChainCase c = NewChainCase(tmp, "comb-chain-second");
                File.WriteAllText(Path.Combine(c.ZapretDir, "general (ALT 10).bat"), "@echo off");
                c.Probe.Handler = delegate
                {
                    if (c.Probe.Calls == 1) return ProbeFixtures.DiscordFailed();
                    string cfg = FlowsealConfigs.ReadLastChoice(c.Local);
                    if (cfg == "general.bat") return ProbeFixtures.YoutubeFailed();
                    if (cfg == "general (ALT 2).bat") return ProbeFixtures.Ok();
                    return ProbeFixtures.YoutubeFailed();
                };
                c.Engine.Handler = delegate (IList<string> args, Action<string> line)
                {
                    string joined = JoinArgs(args);
                    if (joined == JoinArgs(EngineCommands.AutoSelect(c.ZapretDir)))
                    {
                        c.Processes.Processes.Clear();
                        c.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 800));
                        WriteLastChoice(c, "general.bat");
                        return FakeEngineHost.Result(0);
                    }
                    if (joined == JoinArgs(EngineCommands.LaunchAlt(c.ZapretDir, "general (ALT 2).bat")))
                    {
                        c.Processes.Processes.Clear();
                        c.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 801));
                        WriteLastChoice(c, "general (ALT 2).bat");
                        return FakeEngineHost.Result(0);
                    }
                    return FakeEngineHost.Result(7);
                };
                ChainResult r = RunChain(c);
                Check("comb chain second kind", r.Kind == ChainResultKind.Done && r.Warnings.Count == 0 && r.Errors.Count == 0,
                    r.Kind + "|" + string.Join(";", r.Warnings.ToArray()));
                Check("comb chain second auto", r.AutoSelect.Ran && r.AutoSelect.LeftLive && !r.AutoSelect.Cancelled &&
                    r.AutoSelect.Winner == "general (ALT 2).bat" && r.AutoSelect.YoutubeOk &&
                    r.AutoSelect.CheckedCount == 2 && r.AutoSelect.TotalConfigs == 2 + 1,
                    r.AutoSelect.Winner + "|" + r.AutoSelect.CheckedCount + "/" + r.AutoSelect.TotalConfigs);
                EqInt("comb chain second engine calls", 2, c.Engine.Calls.Count);
                Check("comb chain second alt args", JoinArgs(c.Engine.Calls[1]) ==
                    JoinArgs(EngineCommands.LaunchAlt(c.ZapretDir, "general (ALT 2).bat")), JoinArgs(c.Engine.Calls[1]));
                EqInt("comb chain second probes", 4, c.Probe.Calls);
                Eq("comb chain second alt part",
                    string.Format(Strings.ChainAutoSelectYoutubeOkFormat, "general (ALT 2).bat", 2, 3), r.AltPart);
                Eq("comb chain second selected", "general (ALT 2).bat", r.SelectedConfig);
                Eq("comb chain second discord", Strings.ChainDiscordOk, r.DiscordPart);
                Eq("comb chain second youtube", Strings.ChainYoutubeOk, r.YoutubePart);
                Check("comb chain second no launch step", !r.Launch.Ran && c.ConfirmLaunchCalls == 0);
                string log = AppLogText(c.LogDir);
                Check("comb chain second log", log.Contains("Автоподбор с YouTube: проверка ALT 1/3 — general (ALT 2).bat") &&
                    log.Contains("победитель general (ALT 2).bat (Discord + YouTube OK, проверено 2 из 3)"), log);
            }

            // --- Цепочка: YouTube не OK ни на одном из 3 конфигов -> восстановлен первый Discord-OK, жёлтый итог без перебора.
            {
                ChainCase c = NewChainCase(tmp, "comb-chain-all-fail");
                File.WriteAllText(Path.Combine(c.ZapretDir, "general (ALT 10).bat"), "@echo off");
                c.Probe.Handler = delegate
                {
                    if (c.Probe.Calls == 1) return ProbeFixtures.DiscordFailed();
                    string cfg = FlowsealConfigs.ReadLastChoice(c.Local);
                    if (cfg == "general (ALT 2).bat") return ProbeFixtures.YoutubeLimited();
                    return ProbeFixtures.YoutubeFailed();
                };
                int nextPid = 810;
                c.Engine.Handler = delegate (IList<string> args, Action<string> line)
                {
                    string joined = JoinArgs(args);
                    if (joined == JoinArgs(EngineCommands.AutoSelect(c.ZapretDir)))
                    {
                        c.Processes.Processes.Clear();
                        c.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", nextPid++));
                        WriteLastChoice(c, "general.bat");
                        return FakeEngineHost.Result(0);
                    }
                    string config = null;
                    for (int i = 0; i < args.Count - 1; i++)
                    {
                        if (args[i] == "-Config") config = args[i + 1];
                    }
                    if (config != null)
                    {
                        c.Processes.Processes.Clear();
                        c.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", nextPid++));
                        WriteLastChoice(c, config);
                        return FakeEngineHost.Result(0);
                    }
                    return FakeEngineHost.Result(7);
                };
                ChainResult r = RunChain(c);
                Check("comb chain all fail kind", r.Kind == ChainResultKind.DoneWithWarnings && r.Errors.Count == 0 &&
                    r.Warnings.Count == 1 &&
                    r.Warnings[0] == string.Format(Strings.AutoSelectFallbackNoteFormat, 3,
                        "general.bat, general (ALT 2).bat, general (ALT 10).bat"),
                    r.Kind + "|" + string.Join(";", r.Warnings.ToArray()));
                Check("comb chain all fail auto", r.AutoSelect.Ran && r.AutoSelect.LeftLive && r.AutoSelect.Winner == "general.bat" &&
                    !r.AutoSelect.YoutubeOk && r.AutoSelect.CheckedCount == 3 && r.AutoSelect.TotalConfigs == 3,
                    r.AutoSelect.Winner + "|" + r.AutoSelect.CheckedCount + "/" + r.AutoSelect.TotalConfigs);
                Eq("comb chain all fail alt part", string.Format(Strings.ChainAutoSelectYoutubeFailedFormat, "general.bat", 3), r.AltPart);
                Eq("comb chain all fail selected", "general.bat", r.SelectedConfig);
                Eq("comb chain all fail discord", Strings.ChainDiscordOk, r.DiscordPart);
                Check("comb chain all fail youtube", r.YoutubePart.StartsWith("не OK ("), r.YoutubePart);
                EqInt("comb chain all fail engine calls", 4, c.Engine.Calls.Count);
                EqInt("comb chain all fail probes", 6, c.Probe.Calls);
                Check("comb chain all fail restore last", JoinArgs(c.Engine.Calls[3]) ==
                    JoinArgs(EngineCommands.LaunchAlt(c.ZapretDir, "general.bat")), JoinArgs(c.Engine.Calls[3]));
                string log = AppLogText(c.LogDir);
                Check("comb chain all fail log", log.Contains("восстановлен ALT «general.bat»") &&
                    log.Contains("YouTube не работает ни на одном из 3 конфигов") &&
                    log.Contains("Discord OK"), log);
            }

            // --- Цепочка: Discord уже OK, конфиг известен, YouTube limited/failed -> ничего не меняем, жёлтая оговорка.
            string[] ytModes = new string[] { "limited", "failed" };
            for (int i = 0; i < ytModes.Length; i++)
            {
                string mode = ytModes[i];
                ChainCase c = NewChainCase(tmp, "comb-chain-known-" + mode);
                SettleChain(c);
                c.Probe.Handler = delegate
                {
                    return mode == "limited" ? ProbeFixtures.YoutubeLimited() : ProbeFixtures.YoutubeFailed();
                };
                ChainResult r = RunChain(c);
                ProbeResults probe = mode == "limited" ? ProbeFixtures.YoutubeLimited() : ProbeFixtures.YoutubeFailed();
                string expectedWarn = string.Format(Strings.ChainReasonYoutubeNotOkFormat, ChainCoordinator.YoutubeSummary(probe));
                Check("comb chain known " + mode + " kind", r.Kind == ChainResultKind.DoneWithWarnings &&
                    r.Warnings.Count == 1 && r.Warnings[0] == expectedWarn,
                    r.Kind + "|" + string.Join(";", r.Warnings.ToArray()));
                Check("comb chain known " + mode + " skipped", r.AutoSelect.SkippedKnown && !r.AutoSelect.Ran &&
                    r.SelectedConfig == "general.bat" && r.AltPart == Strings.ChainAltNotNeeded &&
                    c.Engine.Calls.Count == 0 && c.Probe.Calls == 1 && !r.Launch.Ran,
                    r.AltPart + "|eng=" + c.Engine.Calls.Count + "|probes=" + c.Probe.Calls);
                Check("comb chain known " + mode + " not green", r.Kind != ChainResultKind.Done);
                string log = AppLogText(c.LogDir);
                Check("comb chain known " + mode + " log", log.Contains(expectedWarn), log);
            }

            // --- Цепочка: известный конфиг, YouTube OK через DoH -> зелёный итог с пометкой DoH.
            {
                ChainCase c = NewChainCase(tmp, "comb-chain-known-doh");
                SettleChain(c);
                c.Probe.Handler = delegate { return DohOkProbe(); };
                ChainResult r = RunChain(c);
                Check("comb chain known doh kind", r.Kind == ChainResultKind.Done && r.Warnings.Count == 0,
                    r.Kind + "|" + string.Join(";", r.Warnings.ToArray()));
                Eq("comb chain known doh youtube", Strings.ChainYoutubeOkDoh, r.YoutubePart);
                Check("comb chain known doh summary", r.Summary.EndsWith(" · YouTube " + Strings.ChainYoutubeOkDoh, StringComparison.Ordinal), r.Summary);
                Check("comb chain known doh skipped", r.AutoSelect.SkippedKnown && c.Engine.Calls.Count == 0 && c.Probe.Calls == 1,
                    c.Engine.Calls.Count + "/" + c.Probe.Calls);
            }

            // --- Цепочка: отмена во время перебора -> Kind Cancelled, возврат первого Discord-OK, не зелёный.
            {
                ChainCase c = NewChainCase(tmp, "comb-chain-cancel");
                bool cancelled = false;
                c.Probe.Handler = delegate
                {
                    if (c.Probe.Calls == 1) return ProbeFixtures.DiscordFailed();
                    string cfg = FlowsealConfigs.ReadLastChoice(c.Local);
                    if (cfg == "general (ALT 2).bat")
                    {
                        cancelled = true;
                        return ProbeFixtures.YoutubeFailed();
                    }
                    return ProbeFixtures.YoutubeFailed();
                };
                int nextPid = 830;
                c.Engine.Handler = delegate (IList<string> args, Action<string> line)
                {
                    string joined = JoinArgs(args);
                    if (joined == JoinArgs(EngineCommands.AutoSelect(c.ZapretDir)))
                    {
                        c.Processes.Processes.Clear();
                        c.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", nextPid++));
                        WriteLastChoice(c, "general.bat");
                        return FakeEngineHost.Result(0);
                    }
                    string config = null;
                    for (int i = 0; i < args.Count - 1; i++)
                    {
                        if (args[i] == "-Config") config = args[i + 1];
                    }
                    if (config != null)
                    {
                        c.Processes.Processes.Clear();
                        c.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", nextPid++));
                        WriteLastChoice(c, config);
                        return FakeEngineHost.Result(0);
                    }
                    return FakeEngineHost.Result(7);
                };
                ChainResult r = RunChain(c, false, "general (ALT 2).bat", delegate { return cancelled; });
                string expectedWhere = string.Format(Strings.ChainAutoSelectCancelledFormat, 2, 2);
                Check("comb chain cancel kind", r.Kind == ChainResultKind.Cancelled && r.Errors.Count == 0,
                    r.Kind + "|" + r.Message);
                Check("comb chain cancel auto", r.AutoSelect.Cancelled && r.AutoSelect.Winner == "general.bat" &&
                    r.AutoSelect.LeftLive && r.AutoSelect.CheckedCount == 2 && r.AutoSelect.TotalConfigs == 2,
                    r.AutoSelect.Winner + "|" + r.AutoSelect.CheckedCount + "/" + r.AutoSelect.TotalConfigs);
                Eq("comb chain cancel selected", "general.bat", r.SelectedConfig);
                Eq("comb chain cancel error", expectedWhere, r.Error);
                Check("comb chain cancel message", r.Message.Contains("проверено 2 из 2") && r.Message.Contains("отменено"),
                    r.Message);
                EqInt("comb chain cancel engine calls", 3, c.Engine.Calls.Count);
                EqInt("comb chain cancel probes", 4, c.Probe.Calls);
                Check("comb chain cancel restore", JoinArgs(c.Engine.Calls[2]) ==
                    JoinArgs(EngineCommands.LaunchAlt(c.ZapretDir, "general.bat")), JoinArgs(c.Engine.Calls[2]));
            }
        }

        // ================================================================ шаг 4: UI и прокрутка

        private static AppState Ui4AutoState()
        {
            AppState s = UiState3();
            s.Updates = FakeUpdateCheckService.UpToDate();
            s.IsBusy = true;
            s.BusyKind = OperationKind.AutoSelect;
            s.BusyTitle = Strings.OpAutoSelect;
            s.BusyElapsed = TimeSpan.FromSeconds(12);
            s.CanAutoSelect = false;
            s.AutoSelectBlockedReason = Strings.ReasonBusy;
            s.AutoSelectRunning = true;
            s.AutoSelectProgressText = string.Format(Strings.AutoSelectProgressFormat, 2, 3, "general (ALT 2).bat") + " · 00:12";
            s.CanCancelAutoSelect = true;
            s.CancelAutoSelectBlockedReason = "";
            s.ChainRunning = false;
            s.CanCancelChain = false;
            s.CancelChainBlockedReason = Strings.ChainCancelNotAvailable;
            StatusEvaluator.Evaluate(s);
            return s;
        }

        private static AppState Ui4BusyTallState()
        {
            AppState s = Ui4AutoState();
            s.IsBusy = true;
            s.BusyKind = OperationKind.Chain;
            s.BusyTitle = string.Format(Strings.OpChainStepFormat, 2, 4, Strings.ChainStepChecks);
            s.BusyElapsed = TimeSpan.FromSeconds(42);
            s.ChainRunning = true;
            s.ChainStep = 3;
            s.ChainProgressText = string.Format(Strings.ChainProgressFormat, 3, 4, Strings.ChainStepAutoSelect);
            s.CanCancelChain = true;
            s.CancelChainBlockedReason = "";
            StatusEvaluator.Evaluate(s);
            return s;
        }

        private static void TestUiStep4(string tmp)
        {
            using (Icon appIcon = IconFactory.CreateAppIcon(32))
            {
                StatusForm form = new StatusForm(appIcon, 1.0f, 1.0f);
                try
                {
                    form.StartPosition = FormStartPosition.Manual;
                    form.Location = new Point(-32000, -32000);
                    form.ClientSize = new Size(720, 620);
                    form.Show();

                    // --- Ход автоподбора: прогресс, кнопка отмены, доступность, клик.
                    EqInt("ui4 tab cancel auto", 18, form.CancelAutoSelectButton.TabIndex);
                    Eq("ui4 cancel auto text", Strings.ButtonCancelAutoSelect, form.CancelAutoSelectButton.Text);
                    Check("ui4 initial hidden auto widgets", !form.AutoSelectProgressVisible && form.AutoSelectProgressText == "" &&
                        !form.CancelAutoSelectButton.Visible);

                    int cancelClicks = 0;
                    form.CancelAutoSelectRequested += delegate { cancelClicks++; };
                    AppState auto = Ui4AutoState();
                    form.Bind(auto);
                    Check("ui youtube checkbox accessible", form.AutoSelectYoutubeCheck.Visible &&
                        form.AutoSelectYoutubeCheck.Checked && form.AutoSelectYoutubeCheck.WrapText &&
                        form.AutoSelectYoutubeCheck.AccessibleName == Strings.AutoSelectYoutubeCheck &&
                        form.AutoSelectYoutubeCheck.Height > 0 && !form.AutoSelectYoutubeCheck.Enabled);
                    Check("ui4 auto progress visible", form.AutoSelectProgressVisible &&
                        form.AutoSelectProgressText == auto.AutoSelectProgressText, form.AutoSelectProgressText);
                    Check("ui4 auto cancel visible enabled", form.CancelAutoSelectButton.Visible && form.CancelAutoSelectButton.Enabled &&
                        form.CancelAutoSelectButton.Hint == "" && form.CancelAutoSelectButton.AccessibleName == Strings.ButtonCancelAutoSelect,
                        form.CancelAutoSelectButton.Hint);
                    Check("ui4 all buttons accessible", AllButtonsHaveAccessibleName(form));
                    ClickFlatButton(form.CancelAutoSelectButton);
                    EqInt("ui4 cancel click event", 1, cancelClicks);

                    auto.CanCancelAutoSelect = false;
                    auto.AutoSelectCancelPending = true;
                    auto.CancelAutoSelectBlockedReason = Strings.AutoSelectCancelPending;
                    StatusEvaluator.Evaluate(auto);
                    form.Bind(auto);
                    Check("ui4 auto cancel pending", form.CancelAutoSelectButton.Visible && !form.CancelAutoSelectButton.Enabled &&
                        form.CancelAutoSelectButton.Hint == Strings.AutoSelectCancelPending && form.AutoSelectProgressVisible,
                        form.CancelAutoSelectButton.Hint);

                    AppState idle = UiState3();
                    idle.Updates = FakeUpdateCheckService.UpToDate();
                    StatusEvaluator.Evaluate(idle);
                    form.Bind(idle);
                    Check("ui4 auto widgets hidden when idle", !form.AutoSelectProgressVisible && form.AutoSelectProgressText == "" &&
                        !form.CancelAutoSelectButton.Visible);
                    form.Close();

                    // --- Прокрутка: сохраняется при Bind/Refresh, не прыгает при появлении «Операция»/«Ход цепочки».
                    form = new StatusForm(appIcon, 1.0f, 1.0f);
                    form.StartPosition = FormStartPosition.Manual;
                    form.Location = new Point(-32000, -32000);
                    form.ClientSize = new Size(720, 620);
                    form.Show();
                    AppState tall = UiState3();
                    tall.Updates = FakeUpdateCheckService.UpToDate();
                    StatusEvaluator.Evaluate(tall);
                    form.Bind(tall);
                    Application.DoEvents();
                    int viewport = form.ViewportHeight;
                    int tallHeight = form.ContentHeight;
                    int max = form.MaxScrollY;
                    Check("scroll content taller", viewport > 300 && max > 100 && tallHeight == max + viewport,
                        "viewport=" + viewport + " content=" + tallHeight + " max=" + max);
                    FieldInfo scrollField = typeof(StatusForm).GetField("_scroll", BindingFlags.Instance | BindingFlags.NonPublic);
                    Panel scroll = (Panel)scrollField.GetValue(form);
                    Check("scroll autoscroll scrollbar", scroll.AutoScroll && scroll.VerticalScroll.Visible);

                    form.ScrollY = 180;
                    Application.DoEvents();
                    EqInt("scroll set position", 180, form.ScrollY);
                    form.Bind(tall);
                    Application.DoEvents();
                    EqInt("scroll kept on rebind", 180, form.ScrollY);
                    EqInt("scroll viewport unchanged", viewport, form.ViewportHeight);
                    EqInt("scroll content unchanged", tallHeight, form.ContentHeight);

                    // Колесо мыши (реальный OnMouseWheel) меняет позицию.
                    int beforeWheel = form.ScrollY;
                    MethodInfo onWheel = typeof(Control).GetMethod("OnMouseWheel", BindingFlags.Instance | BindingFlags.NonPublic);
                    onWheel.Invoke(scroll, new object[] { new MouseEventArgs(MouseButtons.None, 0, 10, 10, -120) });
                    Application.DoEvents();
                    Check("scroll wheel scrolls down", form.ScrollY > beforeWheel && form.ScrollY <= form.MaxScrollY,
                        beforeWheel + " -> " + form.ScrollY + " max=" + form.MaxScrollY);
                    form.ScrollY = 180;
                    Application.DoEvents();

                    AppState busyTall = Ui4BusyTallState();
                    form.Bind(busyTall);
                    Application.DoEvents();
                    Check("scroll grew on busy rows", form.ContentHeight > tallHeight &&
                        form.VerticalScroll != null, tallHeight + " -> " + form.ContentHeight);
                    EqInt("scroll kept on busy rows", 180, form.ScrollY);
                    EqInt("scroll viewport kept on busy rows", viewport, form.ViewportHeight);
                    Check("scroll busy texts visible", form.ChainProgressVisible && form.AutoSelectProgressVisible);

                    // Долистать до низа: позиция на максимуме, футер «Закрыть» виден и не уезжает.
                    int oldMax = form.MaxScrollY;
                    form.ScrollY = oldMax + 500;
                    Application.DoEvents();
                    EqInt("scroll clamp bottom", oldMax, form.ScrollY);
                    form.Bind(busyTall);
                    Application.DoEvents();
                    EqInt("scroll bottom kept on rebind", oldMax, form.ScrollY);
                    Control footer = form.CloseButton.Parent;
                    Rectangle closeRect = form.RectangleToClient(footer.RectangleToScreen(form.CloseButton.Bounds));
                    Check("scroll footer close visible", form.CloseButton.Visible && form.CloseButton.Enabled &&
                        closeRect.Top >= 0 && closeRect.Bottom <= form.ClientSize.Height &&
                        closeRect.Left >= 0 && closeRect.Right <= form.ClientSize.Width,
                        closeRect.ToString() + " client=" + form.ClientSize);
                    Check("scroll viewport ends above footer", form.ViewportHeight + footer.Height == form.ClientSize.Height,
                        form.ViewportHeight + "+" + footer.Height + " vs " + form.ClientSize.Height);

                    // Уменьшение контента (строки операции/цепочки исчезли): позиция ограничивается новым низом, не 0.
                    form.Bind(tall);
                    Application.DoEvents();
                    Check("scroll clamp on shrink", form.MaxScrollY < oldMax && form.ScrollY == form.MaxScrollY && form.ScrollY > 0,
                        "y=" + form.ScrollY + " max=" + form.MaxScrollY + " oldMax=" + oldMax);
                    form.ScrollY = 0;
                    Application.DoEvents();
                    EqInt("scroll back to top", 0, form.ScrollY);

                    // --- Guard-проверки исходников: без пустого MouseWheel, меню трея без Clear при Opening.
                    Eq("version release122", "1.2.2", AppInfo.Version);
                    string appDir = Path.Combine(Path.Combine(_root, "src"), "ZapretTray");
                    string manifestSource = File.ReadAllText(Path.Combine(appDir, "app.manifest"), Encoding.UTF8);
                    string programSource = File.ReadAllText(Path.Combine(appDir, "Program.cs"), Encoding.UTF8);
                    Check("version manifest 122", manifestSource.Contains("version=\"1.2.2.0\""));
                    Check("version program 122", programSource.Contains("AssemblyVersion(\"1.2.2.0\")") &&
                        programSource.Contains("AssemblyFileVersion(\"1.2.2.0\")") &&
                        programSource.Contains("AssemblyInformationalVersion(\"1.2.2\")"), programSource);
                    string statusSource = File.ReadAllText(Path.Combine(appDir, "UI", "StatusForm.cs"), Encoding.UTF8);
                    Check("scroll dock order without bring to front", statusSource.Contains("Controls.Add(_scroll);") &&
                        statusSource.Contains("Controls.Add(_footer);") &&
                        statusSource.IndexOf("_footer.BringToFront()", StringComparison.Ordinal) < 0 &&
                        statusSource.IndexOf("_scroll.SendToBack()", StringComparison.Ordinal) < 0);
                    Check("scroll content scrolled coords", statusSource.Contains("_content.SetBounds(-targetX, -targetY, newW, newH);"));
                    Check("scroll no empty mousewheel handler",
                        statusSource.IndexOf("MouseWheel += delegate { }", StringComparison.Ordinal) < 0);
                    Check("scroll layout saves position", statusSource.Contains("Point savedScroll = _scroll.AutoScrollPosition;") &&
                        statusSource.Contains("_scroll.AutoScrollPosition = new Point(targetX, targetY);"));

                    // --- Релизный SHA256SUMS.txt: build.ps1 пишет, парсер self-update читает свой файл.
                    string distDir = Path.Combine(_root, "dist");
                    string sumsPath = Path.Combine(distDir, "SHA256SUMS.txt");
                    string exePath = Path.Combine(distDir, "ZapretTray.exe");
                    bool releaseSumsPresent = File.Exists(sumsPath);
                    bool releaseExePresent = File.Exists(exePath);
                    Check("release sums exists", releaseSumsPresent && releaseExePresent, sumsPath);
                    string releaseExeHash = releaseExePresent ? UpdateFiles.Sha256File(exePath) : "";
                    string releaseSumsText = "";
                    bool releaseSumsOk = false;
                    if (releaseSumsPresent && releaseExePresent)
                    {
                        byte[] sumsBytes = File.ReadAllBytes(sumsPath);
                        bool sumsNoBom = !(sumsBytes.Length >= 3 && sumsBytes[0] == 0xEF && sumsBytes[1] == 0xBB && sumsBytes[2] == 0xBF);
                        bool sumsAscii = true;
                        for (int bi = 0; bi < sumsBytes.Length; bi++) if (sumsBytes[bi] > 127) { sumsAscii = false; break; }
                        releaseSumsText = Encoding.ASCII.GetString(sumsBytes);
                        releaseSumsOk = sumsNoBom && sumsAscii &&
                            releaseSumsText == releaseExeHash + "  ZapretTray.exe\n";
                    }
                    Check("release sums ascii no bom", releaseSumsOk,
                        releaseSumsPresent ? releaseSumsText : "missing");
                    Eq("release sums parse own exe", releaseExeHash,
                        SelfUpdateService.ParseExpectedSha256(releaseSumsText, "ZapretTray.exe"));
                    string buildSource = File.ReadAllText(Path.Combine(_root, "build.ps1"), Encoding.UTF8);
                    Check("release build writes sums", buildSource.Contains("SHA256SUMS.txt") &&
                        buildSource.Contains("ZapretTray.exe' + \"`n\"") && buildSource.Contains("ASCIIEncoding"));

                    // --- TLS 1.2 для реальных HTTPS-запросов (exe без app.config по умолчанию Ssl3|Tls).
                    string httpDownloaderSource = File.ReadAllText(Path.Combine(Path.Combine(appDir, "Core"), "HttpDownloader.cs"), Encoding.UTF8);
                    string updateCheckSource = File.ReadAllText(Path.Combine(Path.Combine(appDir, "Core"), "UpdateCheckService.cs"), Encoding.UTF8);
                    new HttpDownloader();
                    new WebRequestHttpClient();
                    Check("tls12 configured", (System.Net.ServicePointManager.SecurityProtocol & System.Net.SecurityProtocolType.Tls12) != 0 &&
                        httpDownloaderSource.Contains("ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;") &&
                        updateCheckSource.Contains("ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;"),
                        System.Net.ServicePointManager.SecurityProtocol.ToString());

                    string traySource = File.ReadAllText(Path.Combine(Path.Combine(Path.Combine(_root, "src"), "ZapretTray"), "UI", "TrayIcon.cs"), Encoding.UTF8);
                    Check("menu initialized once", traySource.Contains("InitializeMenu();"));
                    Check("menu no clear on opening", traySource.IndexOf("_menu.Items.Clear()", StringComparison.Ordinal) < 0 &&
                        traySource.IndexOf("private void BuildMenu()", StringComparison.Ordinal) < 0);
                    Check("menu suspend resume layout", traySource.Contains("_menu.SuspendLayout();") && traySource.Contains("_menu.ResumeLayout();"));
                    int openIdx = traySource.IndexOf("_menu.Opening += delegate", StringComparison.Ordinal);
                    string openBlock = openIdx >= 0 ? traySource.Substring(openIdx, Math.Min(320, traySource.Length - openIdx)) : "";
                    Check("menu opening updates in place", openBlock.Contains("UpdateMenu(_controller.State)") &&
                        !openBlock.Contains("BuildMenu") && !openBlock.Contains("Clear("), openBlock);
                    Check("menu config signature cached", traySource.Contains("_configMenuSignature") &&
                        traySource.Contains("if (string.Equals(sig, _configMenuSignature, StringComparison.Ordinal)) return;"));
                    Check("menu cancel auto wired", traySource.Contains("_menuCancelAutoSelect") &&
                        traySource.Contains("TryCancelAutoSelect") && traySource.Contains("_statusForm.CancelAutoSelectRequested"));
                    Check("menu auto hint text", traySource.Contains("Strings.HintAutoSelect"));
                }
                finally
                {
                    try { form.Close(); } catch (Exception) { }
                    form.Dispose();
                }
            }
        }
    }
}
