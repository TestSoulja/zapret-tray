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
    internal sealed class FakeProbeRunner : IProbeProcessRunner
    {
        public bool Exists = true;
        public List<string> Arguments = new List<string>();
        public List<string> Files = new List<string>();
        public List<int> Timeouts = new List<int>();
        public Func<string, int, ProbeProcessResult> Handler;

        public bool FileExists(string fileName) { return Exists; }

        public ProbeProcessResult Run(string fileName, string arguments, int timeoutMs)
        {
            Files.Add(fileName);
            Arguments.Add(arguments);
            Timeouts.Add(timeoutMs);
            ProbeProcessResult r = Handler != null ? Handler(arguments, timeoutMs) : FakeProbeRunner.Result(0, "200");
            // 1.1.0: превью YouTube измеряет размер тела (-w "%{http_code} %{size_download}").
            // Фейковый «200» без размера считаем нормальным непустым ответом; пустой ответ — явный "200 0".
            if (r != null && arguments != null && arguments.Contains("size_download") &&
                r.StandardOutput != null && r.StandardOutput.Trim() == "200")
                r.StandardOutput = "200 2888";
            return r;
        }

        public static ProbeProcessResult Result(int exitCode, string stdout, bool started = true, bool timedOut = false, long elapsed = 40)
        {
            ProbeProcessResult r = new ProbeProcessResult();
            r.Started = started;
            r.ExitCode = exitCode;
            r.StandardOutput = stdout ?? "";
            r.TimedOut = timedOut;
            r.ElapsedMs = elapsed;
            r.StartError = started ? "" : "start failed";
            return r;
        }
    }

    internal sealed class FakeHttpClient : IHttpClient
    {
        public List<string> Urls = new List<string>();
        public List<int> Timeouts = new List<int>();
        public Func<string, HttpResponse> Handler;

        public HttpResponse Get(string url, int timeoutMs)
        {
            Urls.Add(url);
            Timeouts.Add(timeoutMs);
            if (Handler != null) return Handler(url);
            return new HttpResponse { StatusCode = 404, Body = "" };
        }

        public static HttpResponse Json(int status, string body)
        {
            return new HttpResponse { StatusCode = status, Body = body ?? "" };
        }

        public static HttpResponse NoNetwork(string error)
        {
            return new HttpResponse { StatusCode = 0, Body = "", Error = error ?? "" };
        }
    }

    internal static partial class TestMain
    {
        // ================================================================ probe

        private static bool IsYoutubeProbe(string args)
        {
            return args != null && (args.Contains("youtube.com") || args.Contains("i.ytimg.com") || args.Contains("redirector.googlevideo.com"));
        }

        private static ProbeResults RunProbeCase(string tmp, string name, Func<string, ProbeProcessResult> handler,
            int overallLimitMs = 30000, bool curlExists = true, bool runnerExists = true)
        {
            string logDir = Path.Combine(tmp, "logs-" + name);
            FakeProbeRunner runner = new FakeProbeRunner();
            runner.Exists = runnerExists;
            if (handler != null) runner.Handler = delegate (string a, int t) { return handler(a); };
            FakeDiscordVoiceProbe voice = new FakeDiscordVoiceProbe();
            ProbeService svc = new ProbeService(logDir, runner, "C:\\fake\\curl.exe", overallLimitMs, delegate { return ProbeFixtures.CheckedAt; }, voice);
            return svc.Run();
        }

        private static void TestProbe(string tmp)
        {
            // Exact curl arguments: no -L, no -k, --resolve only for the two Discord hosts.
            Eq("probe media args",
                "-s -o NUL -m 6 -w \"%{http_code}\" --resolve media.discordapp.net:443:162.159.141.232 https://media.discordapp.net/attachments/0/0/probe.png",
                ProbeService.DiscordMediaArguments());
            Eq("probe cdn args",
                "-s -o NUL -m 6 -w \"%{http_code}\" --resolve cdn.discordapp.com:443:162.159.131.233 https://cdn.discordapp.com/attachments/0/0/probe.png",
                ProbeService.DiscordCdnArguments());
            Eq("probe youtube args", "-s -o NUL -m 8 -w \"%{http_code}\" https://www.youtube.com/", ProbeService.YoutubeArguments());
            Check("probe youtube no resolve", ProbeService.YoutubeArguments().IndexOf("--resolve", StringComparison.Ordinal) < 0);
            Check("probe no follow redirects", ProbeService.DiscordMediaArguments().IndexOf(" -L", StringComparison.Ordinal) < 0 &&
                ProbeService.YoutubeArguments().IndexOf(" -L", StringComparison.Ordinal) < 0);
            Check("probe no insecure", ProbeService.DiscordMediaArguments().IndexOf(" -k", StringComparison.Ordinal) < 0 &&
                ProbeService.YoutubeArguments().IndexOf(" -k", StringComparison.Ordinal) < 0);
            Check("probe discord limit 6", ProbeService.DiscordMediaArguments().Contains("-m 6") && ProbeService.DiscordCdnArguments().Contains("-m 6"));
            Check("probe youtube limit 8", ProbeService.YoutubeArguments().Contains("-m 8"));
            Check("probe default curl path", ProbeService.DefaultCurlPath().EndsWith(@"System32\curl.exe", StringComparison.OrdinalIgnoreCase), ProbeService.DefaultCurlPath());
            Eq("probe constants", "162.159.141.232|162.159.131.233|6|8|30000",
                ProbeConstants.DiscordMediaIp + "|" + ProbeConstants.DiscordCdnIp + "|" + ProbeConstants.DiscordMaxTimeSec + "|" +
                ProbeConstants.YoutubeMaxTimeSec + "|" + ProbeConstants.OverallLimitMs);

            // ClassifyFailure / ExtractHttpCode / DescribeReason.
            Eq("probe classify 28", "timeout", ProbeService.ClassifyFailure(28));
            Eq("probe classify 35", "tls", ProbeService.ClassifyFailure(35));
            Eq("probe classify 51", "tls", ProbeService.ClassifyFailure(51));
            Eq("probe classify 60", "tls", ProbeService.ClassifyFailure(60));
            Eq("probe classify 5", "dns", ProbeService.ClassifyFailure(5));
            Eq("probe classify 6", "dns", ProbeService.ClassifyFailure(6));
            Eq("probe classify 7", "refused", ProbeService.ClassifyFailure(7));
            Eq("probe classify 22", "curl_22", ProbeService.ClassifyFailure(22));
            Eq("probe extract 200", "200", ProbeService.ExtractHttpCode("200"));
            Eq("probe extract trimmed", "404", ProbeService.ExtractHttpCode(" 404 \r\n"));
            Eq("probe extract last line", "200", ProbeService.ExtractHttpCode("000\n200\n"));
            Eq("probe extract garbage", "", ProbeService.ExtractHttpCode("abc"));
            Eq("probe extract empty", "", ProbeService.ExtractHttpCode(""));
            Eq("probe extract null", "", ProbeService.ExtractHttpCode(null));
            Eq("probe extract 5 digits", "", ProbeService.ExtractHttpCode("12345"));
            Eq("probe reason timeout", "таймаут", ProbeText.DescribeReason("timeout"));
            Eq("probe reason tls", "TLS-ошибка", ProbeText.DescribeReason("tls"));
            Eq("probe reason dns", "DNS не разрешился", ProbeText.DescribeReason("dns"));
            Eq("probe reason refused", "соединение отклонено", ProbeText.DescribeReason("refused"));
            Eq("probe reason 403", "HTTP 403", ProbeText.DescribeReason("http_403"));
            Eq("probe reason curl 22", "curl, код 22", ProbeText.DescribeReason("curl_22"));
            Eq("probe reason null", "неизвестная причина", ProbeText.DescribeReason(null));
            Eq("probe reason unknown", "weird", ProbeText.DescribeReason("weird"));

            // All OK: order media, cdn, youtube; timestamps, log, elapsed.
            {
                string logDir = Path.Combine(tmp, "logs-ok");
                FakeProbeRunner runner = new FakeProbeRunner();
                runner.Handler = delegate (string a, int t)
                {
                    if (a.Contains("media.discordapp.net")) return FakeProbeRunner.Result(0, "200", true, false, 120);
                    if (a.Contains("cdn.discordapp.com")) return FakeProbeRunner.Result(0, "302", true, false, 110);
                    return FakeProbeRunner.Result(0, "200", true, false, 210);
                };
                FakeDiscordVoiceProbe voice = new FakeDiscordVoiceProbe();
                ProbeService svc = new ProbeService(logDir, runner, "C:\\fake\\curl.exe", 30000, delegate { return ProbeFixtures.CheckedAt; }, voice);
                ProbeResults r = svc.Run();
                Check("probe ok completed", r.Completed && !r.SkippedBusy && !r.Stale);
                Check("probe ok checked at", r.CheckedAtUtc == ProbeFixtures.CheckedAt, r.CheckedAtUtc.ToString("o"));
                Eq("probe ok discord state", "ok", r.Discord.State);
                Eq("probe ok discord reason", "ok", r.Discord.Reason);
                Eq("probe ok discord summary", "200/302", r.Discord.HttpSummary);
                Check("probe ok discord hosts", r.Discord.Hosts.Count == 2 && r.Discord.Media.Served && r.Discord.Cdn.Served &&
                    r.Discord.Media.ResolveIp == "162.159.141.232" && r.Discord.Cdn.ResolveIp == "162.159.131.233");
                Eq("probe ok discord elapsed", "230", r.Discord.ElapsedMs.ToString());
                Eq("probe ok youtube state", "ok", r.Youtube.State);
                Eq("probe ok youtube code", "200", r.Youtube.HttpCode);
                Eq("probe ok youtube elapsed", "630", r.Youtube.ElapsedMs.ToString());
                Check("probe ok youtube subprobes", r.Youtube.SubProbes.Count == 3 &&
                    r.Youtube.Site != null && r.Youtube.Site.State == "ok" && r.Youtube.Site.HttpCode == "200" &&
                    r.Youtube.Preview != null && r.Youtube.Preview.State == "ok" && r.Youtube.Preview.HttpCode == "200" && r.Youtube.Preview.BodyBytes == 2888 &&
                    r.Youtube.Video != null && r.Youtube.Video.State == "ok" && r.Youtube.Video.HttpCode == "200",
                    r.Youtube.ShortText);
                EqInt("probe ok calls", 5, runner.Arguments.Count);
                Check("probe ok call order", runner.Arguments[0].Contains("media.discordapp.net") &&
                    runner.Arguments[1].Contains("cdn.discordapp.com") &&
                    runner.Arguments[2].Contains("https://www.youtube.com/") &&
                    runner.Arguments[3].Contains("https://i.ytimg.com/vi/dQw4w9WgXcQ/default.jpg") &&
                    runner.Arguments[4].Contains("https://redirector.googlevideo.com/generate_204"),
                    string.Join(" | ", runner.Arguments.ToArray()));
                Check("probe ok youtube preview args", runner.Arguments[3].Contains("-m 6") && runner.Arguments[3].Contains("-w \"%{http_code} %{size_download}\"") &&
                    runner.Arguments[4].Contains("-m 6") && runner.Arguments[4].Contains("-w \"%{http_code}\""), runner.Arguments[3] + " | " + runner.Arguments[4]);
                Check("probe ok uses curl path", runner.Files.All(f => f == "C:\\fake\\curl.exe"));
                Check("probe ok overall timeout passed", runner.Timeouts.Count == 5 && runner.Timeouts.All(t => t > 0 && t <= 30000));
                Check("probe ok voice", r.Voice != null && r.Voice.State == "ok" && r.Voice.OkCount == 5 && r.Voice.TotalCount == 5 &&
                    r.Voice.Addresses.Count == 1 && !r.Voice.UdpChecked && voice.Calls == 1 &&
                    voice.Timeouts.Count == 1 && voice.Timeouts[0] > 0 && voice.Timeouts[0] <= 5000,
                    r.Voice == null ? "null" : r.Voice.LogSummary);
                string log = File.ReadAllText(Path.Combine(logDir, "app.log"), Encoding.UTF8);
                Check("probe ok log", log.Contains("Проверки: Discord=ok/ok (200/302)") &&
                    log.Contains("YouTube=ok/ok (сайт 200, превью 200, видео 200) [путь=system, попыток=3]") &&
                    log.Contains("голос=ok/ok (DNS discord.media OK (1), TCP 5/5, UDP не проверяется)"), log);
                Check("probe ok log duration", log.Contains("длительность=") && log.Contains(" мс"));
            }

            // Discord: 404 and 302 still count as served media; 403/421/5xx do not.
            {
                ProbeResults r = RunProbeCase(tmp, "media404", delegate (string a)
                {
                    if (a.Contains("media.discordapp.net")) return FakeProbeRunner.Result(0, "404");
                    if (a.Contains("cdn.discordapp.com")) return FakeProbeRunner.Result(0, "200");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe discord 404 served", r.Discord.State == "ok" && r.Discord.Media.Served && r.Discord.Reason == "ok", r.Discord.State + "/" + r.Discord.Reason);
            }
            {
                ProbeResults r = RunProbeCase(tmp, "media403", delegate (string a)
                {
                    if (a.Contains("media.discordapp.net")) return FakeProbeRunner.Result(0, "403");
                    if (a.Contains("cdn.discordapp.com")) return FakeProbeRunner.Result(0, "200");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe discord 403 partial", r.Discord.State == "partial" && !r.Discord.Media.Served && r.Discord.Cdn.Served, r.Discord.State + "/" + r.Discord.Reason);
                Eq("probe discord 403 reason", "http_403", r.Discord.Reason);
                Eq("probe discord 403 media reason", "http_403", r.Discord.Media.Reason);
            }
            {
                ProbeResults r = RunProbeCase(tmp, "cdn421", delegate (string a)
                {
                    if (a.Contains("media.discordapp.net")) return FakeProbeRunner.Result(0, "200");
                    if (a.Contains("cdn.discordapp.com")) return FakeProbeRunner.Result(0, "421");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe discord cdn 421 partial", r.Discord.State == "partial" && r.Discord.Media.Served && !r.Discord.Cdn.Served, r.Discord.State + "/" + r.Discord.Reason);
                Eq("probe discord cdn 421 reason", "http_421", r.Discord.Reason);
                Eq("probe discord cdn 421 summary", "200/421", r.Discord.HttpSummary);
            }
            {
                ProbeResults r = RunProbeCase(tmp, "media500", delegate (string a)
                {
                    if (a.Contains("media.discordapp.net")) return FakeProbeRunner.Result(0, "503");
                    if (a.Contains("cdn.discordapp.com")) return FakeProbeRunner.Result(0, "500");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe discord 5xx failed", r.Discord.State == "failed" && r.Discord.Reason == "http_5xx", r.Discord.State + "/" + r.Discord.Reason);
            }
            {
                ProbeResults r = RunProbeCase(tmp, "nocode", delegate (string a)
                {
                    if (a.Contains("media.discordapp.net")) return FakeProbeRunner.Result(0, "");
                    if (a.Contains("cdn.discordapp.com")) return FakeProbeRunner.Result(0, "abc");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe discord no code failed", r.Discord.State == "failed" && r.Discord.Reason == "no_http_code", r.Discord.Reason);
            }
            {
                ProbeResults r = RunProbeCase(tmp, "discordtimeout", delegate (string a)
                {
                    if (a.Contains("media.discordapp.net")) return FakeProbeRunner.Result(28, "000");
                    if (a.Contains("cdn.discordapp.com")) return FakeProbeRunner.Result(7, "000");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe discord both failed", r.Discord.State == "failed" && r.Discord.Reason == "timeout", r.Discord.State + "/" + r.Discord.Reason);
                Eq("probe discord media reason", "timeout", r.Discord.Media.Reason);
                Eq("probe discord cdn reason", "refused", r.Discord.Cdn.Reason);
            }
            {
                ProbeResults r = RunProbeCase(tmp, "media403cdnok", delegate (string a)
                {
                    if (a.Contains("media.discordapp.net")) return FakeProbeRunner.Result(0, "403");
                    if (a.Contains("cdn.discordapp.com")) return FakeProbeRunner.Result(0, "404");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe discord partial reason from media", r.Discord.State == "partial" && r.Discord.Reason == "http_403", r.Discord.State + "/" + r.Discord.Reason);
            }
            {
                ProbeResults r = RunProbeCase(tmp, "discordtls", delegate (string a)
                {
                    if (a.Contains("media.discordapp.net")) return FakeProbeRunner.Result(35, "000");
                    if (a.Contains("cdn.discordapp.com")) return FakeProbeRunner.Result(6, "000");
                    return FakeProbeRunner.Result(0, "200");
                });
                Eq("probe discord tls", "tls", r.Discord.Reason);
                Eq("probe discord cdn dns", "dns", r.Discord.Cdn.Reason);
            }
            {
                ProbeResults r = RunProbeCase(tmp, "discordcurl22", delegate (string a)
                {
                    if (a.Contains("media.discordapp.net")) return FakeProbeRunner.Result(22, "000");
                    if (a.Contains("cdn.discordapp.com")) return FakeProbeRunner.Result(28, "000");
                    return FakeProbeRunner.Result(0, "200");
                });
                Eq("probe discord curl code", "curl_22", r.Discord.Reason);
            }

            // YouTube classification: три обязательные подпробы (сайт, превью, видео-хост).
            {
                ProbeResults r = RunProbeCase(tmp, "yt404", delegate (string a)
                {
                    if (a.Contains("redirector.googlevideo.com")) return FakeProbeRunner.Result(28, "000");
                    if (a.Contains("youtube.com") || a.Contains("i.ytimg.com")) return FakeProbeRunner.Result(0, "404");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe youtube 404 limited", r.Youtube.State == "limited" && r.Youtube.Reason == "http_4xx" && r.Youtube.HttpCode == "404", r.Youtube.State + "/" + r.Youtube.Reason);
            }
            {
                ProbeResults r = RunProbeCase(tmp, "yt429", delegate (string a)
                {
                    if (a.Contains("redirector.googlevideo.com")) return FakeProbeRunner.Result(28, "000");
                    if (a.Contains("youtube.com") || a.Contains("i.ytimg.com")) return FakeProbeRunner.Result(0, "429");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe youtube 429 limited", r.Youtube.State == "limited" && r.Youtube.Reason == "http_429", r.Youtube.State + "/" + r.Youtube.Reason);
            }
            {
                ProbeResults r = RunProbeCase(tmp, "yt503", delegate (string a)
                {
                    if (a.Contains("redirector.googlevideo.com")) return FakeProbeRunner.Result(28, "000");
                    if (a.Contains("youtube.com") || a.Contains("i.ytimg.com")) return FakeProbeRunner.Result(0, "503");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe youtube 503 limited", r.Youtube.State == "limited" && r.Youtube.Reason == "http_5xx", r.Youtube.State + "/" + r.Youtube.Reason);
            }
            {
                ProbeResults r = RunProbeCase(tmp, "yt301", delegate (string a)
                {
                    if (a.Contains("youtube.com") || a.Contains("redirector.googlevideo.com")) return FakeProbeRunner.Result(0, "301");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe youtube 301 ok", r.Youtube.State == "ok" && r.Youtube.HttpCode == "301", r.Youtube.State + "/" + r.Youtube.Reason);
            }
            {
                ProbeResults r = RunProbeCase(tmp, "yttimeout", delegate (string a)
                {
                    if (IsYoutubeProbe(a)) return FakeProbeRunner.Result(28, "000");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe youtube timeout failed", r.Youtube.State == "failed" && r.Youtube.Reason == "timeout", r.Youtube.State + "/" + r.Youtube.Reason);
            }
            {
                ProbeResults r = RunProbeCase(tmp, "ytdns", delegate (string a)
                {
                    if (IsYoutubeProbe(a)) return FakeProbeRunner.Result(5, "000");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe youtube dns failed", r.Youtube.State == "failed" && r.Youtube.Reason == "dns", r.Youtube.State + "/" + r.Youtube.Reason);
            }
            {
                ProbeResults r = RunProbeCase(tmp, "ytnocode", delegate (string a)
                {
                    if (IsYoutubeProbe(a)) return FakeProbeRunner.Result(0, "nope");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe youtube no code failed", r.Youtube.State == "failed" && r.Youtube.Reason == "no_http_code", r.Youtube.State + "/" + r.Youtube.Reason);
            }
            {
                ProbeResults r = RunProbeCase(tmp, "yt1xx", delegate (string a)
                {
                    if (a.Contains("redirector.googlevideo.com")) return FakeProbeRunner.Result(28, "000");
                    if (a.Contains("youtube.com") || a.Contains("i.ytimg.com")) return FakeProbeRunner.Result(0, "101");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe youtube 1xx failed", r.Youtube.State == "failed" && r.Youtube.Reason == "no_http_code", r.Youtube.State + "/" + r.Youtube.Reason);
            }
            // 1.1.0: сайт OK + превью FAIL (пустое тело / не 200) -> не OK, честный partial с хостом и причиной.
            {
                ProbeResults r = RunProbeCase(tmp, "ytpreviewempty", delegate (string a)
                {
                    if (a.Contains("i.ytimg.com")) return FakeProbeRunner.Result(0, "200 0");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe youtube preview empty partial", r.Youtube.State == "partial" && r.Youtube.Reason == "empty_body" &&
                    r.Youtube.Site.State == "ok" && r.Youtube.Preview.State == "failed" && r.Youtube.Preview.BodyBytes == 0 && r.Youtube.Video.State == "ok",
                    r.Youtube.State + "/" + r.Youtube.Reason + " " + r.Youtube.ShortText);
                Check("probe youtube preview empty text", r.Youtube.ShortText == "сайт 200, превью: i.ytimg.com empty_body (200), видео 200", r.Youtube.ShortText);
            }
            {
                ProbeResults r = RunProbeCase(tmp, "ytpreview302", delegate (string a)
                {
                    if (a.Contains("i.ytimg.com")) return FakeProbeRunner.Result(0, "302 0");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe youtube preview 302 partial", r.Youtube.State == "partial" && r.Youtube.Reason == "http_not_200" &&
                    r.Youtube.Preview.HttpCode == "302" && r.Youtube.Preview.State == "failed",
                    r.Youtube.State + "/" + r.Youtube.Reason + " " + r.Youtube.ShortText);
            }
            {
                ProbeResults r = RunProbeCase(tmp, "ytpreview404", delegate (string a)
                {
                    if (a.Contains("i.ytimg.com")) return FakeProbeRunner.Result(0, "404 0");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe youtube preview 404 partial", r.Youtube.State == "partial" && r.Youtube.Reason == "http_4xx" &&
                    r.Youtube.Preview.State == "limited" && r.Youtube.Preview.HttpCode == "404",
                    r.Youtube.State + "/" + r.Youtube.Reason + " " + r.Youtube.ShortText);
            }
            {
                ProbeResults r = RunProbeCase(tmp, "ytvideofail", delegate (string a)
                {
                    if (a.Contains("redirector.googlevideo.com")) return FakeProbeRunner.Result(0, "500");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe youtube video any http ok", r.Youtube.State == "ok" && r.Youtube.Video.State == "ok" &&
                    r.Youtube.Video.HttpCode == "500", r.Youtube.State + "/" + r.Youtube.Video.HttpCode);
            }
            {
                ProbeResults r = RunProbeCase(tmp, "ytvideotimeout", delegate (string a)
                {
                    if (a.Contains("redirector.googlevideo.com")) return FakeProbeRunner.Result(28, "000");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe youtube video timeout partial", r.Youtube.State == "partial" && r.Youtube.Reason == "timeout" &&
                    r.Youtube.Video.State == "failed", r.Youtube.State + "/" + r.Youtube.Reason + " " + r.Youtube.ShortText);
            }
            {
                ProbeResults r = RunProbeCase(tmp, "ytsitefail", delegate (string a)
                {
                    if (a.Contains("https://www.youtube.com/")) return FakeProbeRunner.Result(35, "000");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe youtube site tls partial", r.Youtube.State == "partial" && r.Youtube.Reason == "tls" &&
                    r.Youtube.Site.State == "failed" && r.Youtube.Preview.State == "ok" && r.Youtube.Video.State == "ok",
                    r.Youtube.State + "/" + r.Youtube.Reason + " " + r.Youtube.ShortText);
            }

            // Error states: missing curl, not started, runner throw, killed by overall limit.
            {
                string logDir = Path.Combine(tmp, "logs-nocurl");
                FakeProbeRunner runner = new FakeProbeRunner();
                runner.Exists = false;
                ProbeService svc = new ProbeService(logDir, runner, "C:\\fake\\curl.exe", 30000, delegate { return ProbeFixtures.CheckedAt; }, new FakeDiscordVoiceProbe());
                ProbeResults r = svc.Run();
                Check("probe nocurl discord error", r.Discord.State == "error" && r.Discord.Reason == "nocurl" && r.Discord.Media.ErrorResult, r.Discord.State + "/" + r.Discord.Reason);
                Check("probe nocurl youtube error", r.Youtube.State == "error" && r.Youtube.Reason == "nocurl", r.Youtube.State + "/" + r.Youtube.Reason);
                EqInt("probe nocurl no process", 0, runner.Arguments.Count);
                Check("probe nocurl completed", r.Completed && r.CheckedAtUtc == ProbeFixtures.CheckedAt);
                string log = File.ReadAllText(Path.Combine(logDir, "app.log"), Encoding.UTF8);
                Check("probe nocurl logged", log.Contains("Discord=error/nocurl") && log.Contains("YouTube=error/nocurl"));
            }
            {
                ProbeResults r = RunProbeCase(tmp, "notstarted", delegate (string a)
                {
                    if (a.Contains("media.discordapp.net")) return FakeProbeRunner.Result(-1, "", false);
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe not started discord error", r.Discord.State == "error" && r.Discord.Reason == "start_failed", r.Discord.State + "/" + r.Discord.Reason);
                Check("probe not started youtube untouched", r.Youtube.State == "ok");
            }
            {
                ProbeResults r = RunProbeCase(tmp, "ytnotstarted", delegate (string a)
                {
                    if (a.Contains("youtube.com")) return FakeProbeRunner.Result(-1, "", false);
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe youtube not started error", r.Youtube.State == "error" && r.Youtube.Reason == "start_failed", r.Youtube.State + "/" + r.Youtube.Reason);
            }
            {
                ProbeResults r = RunProbeCase(tmp, "runnerthrow", delegate (string a)
                {
                    if (a.Contains("youtube.com")) throw new InvalidOperationException("runner boom");
                    if (a.Contains("media.discordapp.net")) throw new InvalidOperationException("runner boom");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe runner throw discord", r.Discord.State == "error" && r.Discord.Reason == "start_failed", r.Discord.State + "/" + r.Discord.Reason);
                Check("probe runner throw youtube", r.Youtube.State == "error" && r.Youtube.Reason == "start_failed", r.Youtube.State + "/" + r.Youtube.Reason);
            }
            {
                ProbeResults r = RunProbeCase(tmp, "hosttimeout", delegate (string a)
                {
                    if (a.Contains("media.discordapp.net")) return FakeProbeRunner.Result(-1, "", true, true, 6000);
                    if (a.Contains("cdn.discordapp.com")) return FakeProbeRunner.Result(0, "200");
                    if (a.Contains("youtube.com")) return FakeProbeRunner.Result(-1, "", true, true, 8000);
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("probe host timeout discord error", r.Discord.State == "error" && r.Discord.Reason == "overall_timeout", r.Discord.State + "/" + r.Discord.Reason);
                Check("probe host timeout youtube error", r.Youtube.State == "error" && r.Youtube.Reason == "overall_timeout", r.Youtube.State + "/" + r.Youtube.Reason);
            }

            // Overall limit: slow first call leaves no time for the rest; remaining calls are not spawned.
            {
                string logDir = Path.Combine(tmp, "logs-overall");
                FakeProbeRunner runner = new FakeProbeRunner();
                runner.Handler = delegate (string a, int t)
                {
                    Thread.Sleep(40);
                    return FakeProbeRunner.Result(0, "200");
                };
                ProbeService svc = new ProbeService(logDir, runner, "C:\\fake\\curl.exe", 5, delegate { return ProbeFixtures.CheckedAt; }, new FakeDiscordVoiceProbe());
                ProbeResults r = svc.Run();
                EqInt("probe overall spawns only first", 1, runner.Arguments.Count);
                Check("probe overall discord error", r.Discord.State == "error" && r.Discord.Reason == "overall_timeout", r.Discord.State + "/" + r.Discord.Reason);
                Check("probe overall cdn overall_timeout", r.Discord.Cdn.ErrorResult && r.Discord.Cdn.Reason == "overall_timeout", r.Discord.Cdn.Reason);
                Check("probe overall youtube error", r.Youtube.State == "error" && r.Youtube.Reason == "overall_timeout", r.Youtube.State + "/" + r.Youtube.Reason);
                Check("probe overall completed", r.Completed);
            }

            // Only one run at a time: a concurrent call returns SkippedBusy.
            {
                string logDir = Path.Combine(tmp, "logs-busy");
                FakeProbeRunner runner = new FakeProbeRunner();
                ManualResetEventSlim entered = new ManualResetEventSlim(false);
                ManualResetEventSlim release = new ManualResetEventSlim(false);
                runner.Handler = delegate (string a, int t)
                {
                    entered.Set();
                    release.Wait(5000);
                    return FakeProbeRunner.Result(0, "200");
                };
                ProbeService svc = new ProbeService(logDir, runner, "C:\\fake\\curl.exe", 30000, delegate { return ProbeFixtures.CheckedAt; }, new FakeDiscordVoiceProbe());
                ProbeResults first = null;
                Thread thread = new Thread(delegate () { first = svc.Run(); });
                thread.Start();
                Check("probe busy first entered", entered.Wait(3000));
                Check("probe busy flag set", svc.IsRunning);
                ProbeResults second = svc.Run();
                Check("probe busy skipped", second.SkippedBusy && !second.Completed && second.Discord.Reason == "busy" && second.Youtube.Reason == "busy" && second.OverallError == "busy");
                Check("probe busy skipped not fresh", !StatusEvaluator.IsProbeFresh(second, false));
                release.Set();
                Check("probe busy first joined", thread.Join(5000));
                Check("probe busy first result", first != null && first.Completed && !first.SkippedBusy && first.Discord.State == "ok" && first.Youtube.State == "ok");
                Check("probe busy flag cleared", !svc.IsRunning);
                string log = File.ReadAllText(Path.Combine(logDir, "app.log"), Encoding.UTF8);
                Check("probe busy logged skip", log.Contains("Проверка пропущена"));
                // After completion the service can run again.
                release.Set();
                ProbeResults third = svc.Run();
                Check("probe busy reusable", third.Completed && !third.SkippedBusy && third.Discord.State == "ok");
            }

            // BusySkipped / InternalError factories.
            {
                ProbeResults busy = ProbeResults.BusySkipped();
                Check("probe factory busy", busy.SkippedBusy && !busy.Completed && busy.Discord.State == "error" && busy.Youtube.Reason == "busy");
                ProbeResults err = ProbeResults.InternalError("boom");
                Check("probe factory internal", err.Completed && err.OverallError == "boom" && err.Discord.Reason == "internal_error" && err.Youtube.State == "error");
            }

            // Real CurlProcessRunner against the test exe (stub process): normal exit and kill on timeout.
            {
                string exe = Process.GetCurrentProcess().MainModule.FileName;
                CurlProcessRunner real = new CurlProcessRunner();
                Check("probe runner file exists", real.FileExists(exe) && !real.FileExists(Path.Combine(tmp, "no-such-curl.exe")));
                ProbeProcessResult quick = real.Run(exe, "--sleep 20", 5000);
                Check("probe runner quick exit", quick.Started && !quick.TimedOut && quick.ExitCode == 0 && quick.ElapsedMs < 5000,
                    "started=" + quick.Started + " timedOut=" + quick.TimedOut + " code=" + quick.ExitCode + " err=" + quick.StartError);
                ProbeProcessResult hung = real.Run(exe, "--sleep 6000", 200);
                Check("probe runner kills hung process", hung.Started && hung.TimedOut && hung.ElapsedMs < 4000,
                    "started=" + hung.Started + " timedOut=" + hung.TimedOut + " elapsed=" + hung.ElapsedMs);
                ProbeProcessResult missing = real.Run(Path.Combine(tmp, "no-such-curl.exe"), "--version", 1000);
                Check("probe runner missing file not started", !missing.Started && !string.IsNullOrEmpty(missing.StartError));
            }
        }

        // ================================================================ updates

        private static string WriteServiceBat(string dir, string content)
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "service.bat"), content, Encoding.Default);
            return dir;
        }

        private static UpdateCheckService MakeUpdateService(string logDir, FakeHttpClient http, string trayVersion = "0.2.0")
        {
            return new UpdateCheckService(logDir, trayVersion, http, 1000, delegate { return ProbeFixtures.CheckedAt; });
        }

        private static HttpResponse ReleaseJson(string tag)
        {
            return FakeHttpClient.Json(200, "{\"tag_name\":\"" + tag + "\",\"name\":\"Release " + tag + "\"}");
        }

        private static void TestUpdates(string tmp)
        {
            // Version parsing and comparison.
            Eq("upd parse v2.1.0", "2.1.0", UpdateCheckService.FormatVersion(UpdateCheckService.ParseVersion("v2.1.0")));
            Eq("upd parse V2.1", "2.1.0", UpdateCheckService.FormatVersion(UpdateCheckService.ParseVersion("V2.1")));
            Eq("upd parse suffix", "2.1.0", UpdateCheckService.FormatVersion(UpdateCheckService.ParseVersion("2.1.0-beta")));
            Eq("upd parse 4 parts", "2.1.0", UpdateCheckService.FormatVersion(UpdateCheckService.ParseVersion("2.1.0.4")));
            Check("upd parse non-version", UpdateCheckService.ParseVersion("release-2.1.0") == null);
            Check("upd parse empty", UpdateCheckService.ParseVersion("") == null && UpdateCheckService.ParseVersion(null) == null);
            EqInt("upd compare newer", 1, UpdateCheckService.CompareVersions(UpdateCheckService.ParseVersion("v2.1.0"), UpdateCheckService.ParseVersion("2.0.0")));
            EqInt("upd compare equal", 0, UpdateCheckService.CompareVersions(UpdateCheckService.ParseVersion("2.0"), UpdateCheckService.ParseVersion("2.0.0")));
            EqInt("upd compare older", -1, UpdateCheckService.CompareVersions(UpdateCheckService.ParseVersion("1.9.9"), UpdateCheckService.ParseVersion("2.0.0")));
            EqInt("upd compare null a", -1, UpdateCheckService.CompareVersions(null, UpdateCheckService.ParseVersion("1.0.0")));
            EqInt("upd compare null b", 1, UpdateCheckService.CompareVersions(UpdateCheckService.ParseVersion("1.0.0"), null));
            Eq("upd format null", "", UpdateCheckService.FormatVersion(null));
            Eq("upd format 2 parts", "2.1.0", UpdateCheckService.FormatVersion(new Version(2, 1)));
            Eq("upd latest url", "https://api.github.com/repos/Flowseal/zapret-discord-youtube/releases/latest", UpdateCheckService.ReleaseLatestUrl(UpdateCheckService.FlowsealRepo));
            Eq("upd tags url", "https://api.github.com/repos/TestSoulja/zapret-tray/tags", UpdateCheckService.TagsUrl(UpdateCheckService.TrayRepo));

            // JSON parsing.
            Eq("upd release json tag", "v2.1.0", UpdateCheckService.ParseLatestReleaseJson("{\"tag_name\":\"v2.1.0\"}"));
            Eq("upd release json name fallback", "2.1.0", UpdateCheckService.ParseLatestReleaseJson("{\"tag_name\":\"\",\"name\":\"2.1.0\"}"));
            Eq("upd release json broken", "", UpdateCheckService.ParseLatestReleaseJson("{not json"));
            Eq("upd release json null", "", UpdateCheckService.ParseLatestReleaseJson(null));
            Eq("upd release json array", "", UpdateCheckService.ParseLatestReleaseJson("[1,2]"));
            Eq("upd tags json first", "v2.0.0", UpdateCheckService.ParseFirstTagJson("[{\"name\":\"v2.0.0\"},{\"name\":\"v2.1.0\"}]"));
            Eq("upd tags json skips unparseable", "v2.1.0", UpdateCheckService.ParseFirstTagJson("[{\"name\":\"nightly\"},{\"name\":\"v2.1.0\"}]"));
            Eq("upd tags json empty", "", UpdateCheckService.ParseFirstTagJson("[]"));
            Eq("upd tags json broken", "", UpdateCheckService.ParseFirstTagJson("{\"x\":1}"));

            // LOCAL_VERSION from service.bat.
            {
                string d1 = WriteServiceBat(Path.Combine(tmp, "bat1"), "@echo off\r\nset \"LOCAL_VERSION=2.0.0\"\r\n");
                Eq("upd local version quoted", "2.0.0", UpdateCheckService.ReadFlowsealVersion(d1));
                string d2 = WriteServiceBat(Path.Combine(tmp, "bat2"), "@echo off\r\nset LOCAL_VERSION=1.9\r\n");
                Eq("upd local version plain", "1.9", UpdateCheckService.ReadFlowsealVersion(d2));
                string d3 = WriteServiceBat(Path.Combine(tmp, "bat3"), "@echo off\r\nrem LOCAL_VERSION=9.9.9\r\necho hi\r\n");
                Eq("upd local version commented", "", UpdateCheckService.ReadFlowsealVersion(d3));
                string d4 = WriteServiceBat(Path.Combine(tmp, "bat4"), "@echo off\r\nset LOCAL_VERSION=abc\r\n");
                Eq("upd local version bad", "", UpdateCheckService.ReadFlowsealVersion(d4));
                string d5 = WriteServiceBat(Path.Combine(tmp, "bat5"), "@echo off\r\nSET \"local_version=2.10.1\"\r\n");
                Eq("upd local version case", "2.10.1", UpdateCheckService.ReadFlowsealVersion(d5));
                Eq("upd local version missing dir", "", UpdateCheckService.ReadFlowsealVersion(Path.Combine(tmp, "no-such")));
                Eq("upd local version null dir", "", UpdateCheckService.ReadFlowsealVersion(null));
            }

            // Scenario: both up to date.
            {
                string dir = WriteServiceBat(Path.Combine(tmp, "fs-uptodate"), "set \"LOCAL_VERSION=2.0.0\"\r\n");
                string logDir = Path.Combine(tmp, "logs-uptodate");
                FakeHttpClient http = new FakeHttpClient();
                http.Handler = delegate (string url)
                {
                    if (url.Contains("Flowseal/")) return ReleaseJson("v2.0.0");
                    return ReleaseJson("v0.2.0");
                };
                UpdateCheckService svc = MakeUpdateService(logDir, http);
                UpdateCheckResult r = svc.Check(dir);
                Check("upd uptodate flowseal", r.Flowseal.State == UpdateState.UpToDate && r.Flowseal.Installed == "2.0.0" && r.Flowseal.Latest == "2.0.0" && !r.Flowseal.InstallInNextStep,
                    r.Flowseal.State + "/" + r.Flowseal.Installed + "/" + r.Flowseal.Latest);
                Eq("upd uptodate flowseal message", "Flowseal: 2.0.0 — актуально", r.Flowseal.Message);
                Check("upd uptodate tray", r.ZapretTray.State == UpdateState.UpToDate && r.ZapretTray.Installed == "0.2.0" && r.ZapretTray.Latest == "0.2.0");
                Eq("upd uptodate tray message", "Zapret Tray: 0.2.0 — актуально", r.ZapretTray.Message);
                Check("upd uptodate flags", !r.AnyUpdate && !r.HadError && !r.AllFailed && r.CheckedAtUtc == ProbeFixtures.CheckedAt);
                Check("upd uptodate summary", r.Summary.Contains("Flowseal: 2.0.0 — актуально") && r.Summary.Contains("Zapret Tray: 0.2.0 — актуально") && !r.Summary.Contains("следующем шаге"));
                EqInt("upd uptodate two requests", 2, http.Urls.Count);
                Check("upd uptodate urls", http.Urls[0] == "https://api.github.com/repos/Flowseal/zapret-discord-youtube/releases/latest" &&
                    http.Urls[1] == "https://api.github.com/repos/TestSoulja/zapret-tray/releases/latest", string.Join(" | ", http.Urls.ToArray()));
                Check("upd uptodate timeout", http.Timeouts.Count == 2 && http.Timeouts[0] == 1000 && http.Timeouts[1] == 1000);
                string log = File.ReadAllText(Path.Combine(logDir, "app.log"), Encoding.UTF8);
                Check("upd uptodate log", log.Contains("Обновления:") && log.Contains("Flowseal: 2.0.0 — актуально"));
            }

            // Scenario: Flowseal update available.
            {
                string dir = WriteServiceBat(Path.Combine(tmp, "fs-update"), "set \"LOCAL_VERSION=2.0.0\"\r\n");
                FakeHttpClient http = new FakeHttpClient();
                http.Handler = delegate (string url)
                {
                    if (url.Contains("Flowseal/")) return ReleaseJson("v2.1.0");
                    return ReleaseJson("v0.2.0");
                };
                UpdateCheckService svc = MakeUpdateService(Path.Combine(tmp, "logs-update"), http);
                UpdateCheckResult r = svc.Check(dir);
                Check("upd available flowseal", r.Flowseal.State == UpdateState.UpdateAvailable && r.Flowseal.Installed == "2.0.0" && r.Flowseal.Latest == "2.1.0" && r.Flowseal.InstallInNextStep,
                    r.Flowseal.State + "/" + r.Flowseal.Message);
                Eq("upd available flowseal message", "Flowseal: 2.0.0 → доступна 2.1.0", r.Flowseal.Message);
                Check("upd available tray unchanged", r.ZapretTray.State == UpdateState.UpToDate && !r.ZapretTray.InstallInNextStep);
                Check("upd available flags", r.AnyUpdate && !r.HadError && !r.AllFailed);
                Check("upd available hint", r.Summary.Contains("Установка — в следующем шаге") && r.Summary.Contains("Flowseal: 2.0.0 → доступна 2.1.0"));
            }

            // Scenario: tray update available, Flowseal installed is newer than latest.
            {
                string dir = WriteServiceBat(Path.Combine(tmp, "fs-older-release"), "set \"LOCAL_VERSION=2.0.0\"\r\n");
                FakeHttpClient http = new FakeHttpClient();
                http.Handler = delegate (string url)
                {
                    if (url.Contains("Flowseal/")) return ReleaseJson("v1.9.0");
                    return ReleaseJson("v0.3.0");
                };
                UpdateCheckResult r = MakeUpdateService(Path.Combine(tmp, "logs-tray-update"), http).Check(dir);
                Check("upd tray available", r.ZapretTray.State == UpdateState.UpdateAvailable && r.ZapretTray.Installed == "0.2.0" && r.ZapretTray.Latest == "0.3.0" && r.ZapretTray.InstallInNextStep);
                Eq("upd tray available message", "Zapret Tray: 0.2.0 → доступна 0.3.0", r.ZapretTray.Message);
                Check("upd flowseal newer installed stays up to date", r.Flowseal.State == UpdateState.UpToDate && !r.Flowseal.InstallInNextStep, r.Flowseal.State + "/" + r.Flowseal.Message);
                Eq("upd flowseal newer installed message", "Flowseal: 2.0.0 — актуально", r.Flowseal.Message);
                Check("upd tray update any", r.AnyUpdate);
            }

            // 404 on releases/latest falls back to /tags.
            {
                string dir = WriteServiceBat(Path.Combine(tmp, "fs-tags"), "set \"LOCAL_VERSION=2.0.0\"\r\n");
                string logDir = Path.Combine(tmp, "logs-tags");
                FakeHttpClient http = new FakeHttpClient();
                http.Handler = delegate (string url)
                {
                    if (url.EndsWith("/releases/latest", StringComparison.Ordinal)) return FakeHttpClient.Json(404, "{\"message\":\"Not Found\"}");
                    if (url.Contains("Flowseal/") && url.EndsWith("/tags", StringComparison.Ordinal))
                        return FakeHttpClient.Json(200, "[{\"name\":\"nightly\"},{\"name\":\"v2.2.0\"}]");
                    if (url.EndsWith("/tags", StringComparison.Ordinal)) return FakeHttpClient.Json(200, "[{\"name\":\"v0.2.0\"}]");
                    return FakeHttpClient.Json(404, "");
                };
                UpdateCheckResult r = MakeUpdateService(logDir, http).Check(dir);
                Check("upd tags fallback flowseal", r.Flowseal.State == UpdateState.UpdateAvailable && r.Flowseal.Latest == "2.2.0", r.Flowseal.State + "/" + r.Flowseal.Message);
                Eq("upd tags fallback flowseal message", "Flowseal: 2.0.0 → доступна 2.2.0", r.Flowseal.Message);
                Check("upd tags fallback tray", r.ZapretTray.State == UpdateState.UpToDate && r.ZapretTray.Latest == "0.2.0");
                Check("upd tags fallback requests", http.Urls.Count == 4 && http.Urls[1] == "https://api.github.com/repos/Flowseal/zapret-discord-youtube/tags" &&
                    http.Urls[3] == "https://api.github.com/repos/TestSoulja/zapret-tray/tags", string.Join(" | ", http.Urls.ToArray()));
            }

            // No releases at all (404 + 404 or empty tags).
            {
                string dir = WriteServiceBat(Path.Combine(tmp, "fs-norel"), "set \"LOCAL_VERSION=2.0.0\"\r\n");
                FakeHttpClient http = new FakeHttpClient();
                http.Handler = delegate (string url) { return FakeHttpClient.Json(404, ""); };
                UpdateCheckResult r = MakeUpdateService(Path.Combine(tmp, "logs-norel"), http).Check(dir);
                Check("upd no releases flowseal", r.Flowseal.State == UpdateState.NoReleases && !r.Flowseal.InstallInNextStep, r.Flowseal.State.ToString());
                Eq("upd no releases flowseal message", "Flowseal: релизов пока нет", r.Flowseal.Message);
                Eq("upd no releases tray message", "Zapret Tray: релизов пока нет", r.ZapretTray.Message);
                Check("upd no releases flags", !r.AnyUpdate && !r.HadError && !r.AllFailed);
                Check("upd no releases summary", !r.Summary.Contains("следующем шаге"));
            }
            {
                string dir = WriteServiceBat(Path.Combine(tmp, "fs-emptytags"), "set \"LOCAL_VERSION=2.0.0\"\r\n");
                FakeHttpClient http = new FakeHttpClient();
                http.Handler = delegate (string url)
                {
                    if (url.EndsWith("/releases/latest", StringComparison.Ordinal)) return FakeHttpClient.Json(404, "");
                    return FakeHttpClient.Json(200, "[]");
                };
                UpdateCheckResult r = MakeUpdateService(Path.Combine(tmp, "logs-emptytags"), http).Check(dir);
                Check("upd empty tags no releases", r.Flowseal.State == UpdateState.NoReleases && r.ZapretTray.State == UpdateState.NoReleases, r.Flowseal.State + "/" + r.ZapretTray.State);
            }

            // HTTP errors and network failures are reported clearly and do not change anything.
            {
                string dir = WriteServiceBat(Path.Combine(tmp, "fs-http"), "set \"LOCAL_VERSION=2.0.0\"\r\n");
                string batBefore = File.ReadAllText(Path.Combine(dir, "service.bat"));
                FakeHttpClient http = new FakeHttpClient();
                http.Handler = delegate (string url)
                {
                    if (url.Contains("Flowseal/")) return FakeHttpClient.Json(403, "{\"message\":\"rate limit\"}");
                    return ReleaseJson("v0.2.0");
                };
                string logDir = Path.Combine(tmp, "logs-http");
                UpdateCheckResult r = MakeUpdateService(logDir, http).Check(dir);
                Check("upd http 403 error", r.Flowseal.State == UpdateState.Error && r.Flowseal.InstallInNextStep == false && r.Flowseal.Latest == "", r.Flowseal.State + "/" + r.Flowseal.Message);
                Eq("upd http 403 message", "Flowseal: не удалось проверить — GitHub ответил HTTP 403", r.Flowseal.Message);
                Check("upd http 403 partial failure", r.HadError && !r.AllFailed && !r.AnyUpdate && r.ZapretTray.State == UpdateState.UpToDate);
                Check("upd http 403 summary", r.Summary.Contains("GitHub ответил HTTP 403") && r.Summary.Contains("Zapret Tray: 0.2.0 — актуально") && !r.Summary.Contains("следующем шаге"));
                EqInt("upd http 403 no extra requests", 2, http.Urls.Count);
                Check("upd http 403 did not touch files", File.ReadAllText(Path.Combine(dir, "service.bat")) == batBefore && Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Length == 1);
                string log = File.ReadAllText(Path.Combine(logDir, "app.log"), Encoding.UTF8);
                Check("upd http 403 log", log.Contains("Обновления:") && log.Contains("HTTP 403"));
            }
            {
                string dir = WriteServiceBat(Path.Combine(tmp, "fs-tag500"), "set \"LOCAL_VERSION=2.0.0\"\r\n");
                FakeHttpClient http = new FakeHttpClient();
                http.Handler = delegate (string url)
                {
                    if (url.EndsWith("/releases/latest", StringComparison.Ordinal)) return FakeHttpClient.Json(404, "");
                    if (url.Contains("Flowseal/")) return FakeHttpClient.Json(500, "oops");
                    return ReleaseJson("v0.2.0");
                };
                UpdateCheckResult r = MakeUpdateService(Path.Combine(tmp, "logs-tag500"), http).Check(dir);
                Eq("upd tags 500 message", "Flowseal: не удалось проверить — GitHub ответил HTTP 500", r.Flowseal.Message);
                Check("upd tags 500 error", r.Flowseal.State == UpdateState.Error && r.HadError && !r.AllFailed);
            }
            {
                string dir = WriteServiceBat(Path.Combine(tmp, "fs-net"), "set \"LOCAL_VERSION=2.0.0\"\r\n");
                FakeHttpClient http = new FakeHttpClient();
                http.Handler = delegate (string url)
                {
                    if (url.Contains("Flowseal/")) return FakeHttpClient.NoNetwork("нет соединения");
                    return FakeHttpClient.NoNetwork("таймаут");
                };
                UpdateCheckResult r = MakeUpdateService(Path.Combine(tmp, "logs-net"), http).Check(dir);
                Eq("upd network flowseal message", "Flowseal: не удалось проверить — GitHub недоступен: нет соединения", r.Flowseal.Message);
                Eq("upd network tray message", "Zapret Tray: не удалось проверить — GitHub недоступен: таймаут", r.ZapretTray.Message);
                Check("upd network both failed", r.Flowseal.State == UpdateState.Error && r.ZapretTray.State == UpdateState.Error && r.AllFailed && r.HadError && !r.AnyUpdate);
                Check("upd network no hint", !r.Summary.Contains("следующем шаге") && r.Summary.Contains("GitHub недоступен: нет соединения") && r.Summary.Contains("GitHub недоступен: таймаут"));
            }
            {
                string dir = WriteServiceBat(Path.Combine(tmp, "fs-null"), "set \"LOCAL_VERSION=2.0.0\"\r\n");
                FakeHttpClient http = new FakeHttpClient();
                http.Handler = delegate (string url)
                {
                    if (url.Contains("Flowseal/")) return null;
                    return FakeHttpClient.NoNetwork("");
                };
                UpdateCheckResult r = MakeUpdateService(Path.Combine(tmp, "logs-null"), http).Check(dir);
                Eq("upd null response message", "Flowseal: не удалось проверить — GitHub недоступен: нет ответа", r.Flowseal.Message);
                Eq("upd empty network message", "Zapret Tray: не удалось проверить — GitHub недоступен: сеть недоступна", r.ZapretTray.Message);
            }

            // Broken JSON and unparseable tags.
            {
                string dir = WriteServiceBat(Path.Combine(tmp, "fs-badjson"), "set \"LOCAL_VERSION=2.0.0\"\r\n");
                FakeHttpClient http = new FakeHttpClient();
                http.Handler = delegate (string url)
                {
                    if (url.Contains("Flowseal/")) return FakeHttpClient.Json(200, "{not json");
                    return FakeHttpClient.Json(200, "{\"tag_name\":\"nightly\"}");
                };
                UpdateCheckResult r = MakeUpdateService(Path.Combine(tmp, "logs-badjson"), http).Check(dir);
                Eq("upd bad json message", "Flowseal: не удалось проверить — не удалось разобрать ответ GitHub", r.Flowseal.Message);
                Eq("upd bad version message", "Zapret Tray: не удалось проверить — не удалось разобрать версию релиза", r.ZapretTray.Message);
                Check("upd bad json failed", r.AllFailed && r.Flowseal.State == UpdateState.Error && r.ZapretTray.State == UpdateState.Error);
            }

            // Installed Flowseal version unknown (service.bat missing or without LOCAL_VERSION).
            {
                string dir = Path.Combine(tmp, "fs-unknown");
                Directory.CreateDirectory(dir);
                FakeHttpClient http = new FakeHttpClient();
                http.Handler = delegate (string url)
                {
                    if (url.Contains("Flowseal/")) return ReleaseJson("v2.0.0");
                    return ReleaseJson("v0.2.0");
                };
                UpdateCheckResult r = MakeUpdateService(Path.Combine(tmp, "logs-unknown"), http).Check(dir);
                Check("upd installed unknown", r.Flowseal.State == UpdateState.InstalledUnknown && r.Flowseal.Latest == "2.0.0" && r.Flowseal.Installed == "" && !r.Flowseal.InstallInNextStep,
                    r.Flowseal.State + "/" + r.Flowseal.Message);
                Eq("upd installed unknown message", "Flowseal: установленная версия не определена, последняя — 2.0.0", r.Flowseal.Message);
                Check("upd installed unknown flags", !r.AnyUpdate && !r.HadError && r.ZapretTray.State == UpdateState.UpToDate);
            }

            // ErrorResult factory and BuildUpdates outcomes.
            {
                UpdateCheckResult er = UpdateCheckService.ErrorResult("сломалось", ProbeFixtures.CheckedAt);
                Check("upd error result", er.AllFailed && er.HadError && !er.AnyUpdate && er.CheckedAtUtc == ProbeFixtures.CheckedAt);
                Eq("upd error result flowseal", "Flowseal: не удалось проверить — сломалось", er.Flowseal.Message);
                Eq("upd error result tray", "Zapret Tray: не удалось проверить — сломалось", er.ZapretTray.Message);
                Eq("upd error result message empty", "неизвестная ошибка", UpdateCheckService.ErrorResult("", ProbeFixtures.CheckedAt).Flowseal.Error);

                OperationOutcome okOut = OutcomeBuilder.BuildUpdates(FakeUpdateCheckService.UpToDate());
                Check("upd outcome ok", okOut.Kind == OperationKind.CheckUpdates && okOut.IsSuccess && okOut.Title == Strings.UpdateDoneTitle && okOut.Message.Contains("Flowseal: 2.0.0 — актуально"),
                    okOut.Title + "|" + okOut.Message);
                OperationOutcome updOut = OutcomeBuilder.BuildUpdates(FakeUpdateCheckService.WithUpdate());
                Check("upd outcome update", updOut.IsSuccess && updOut.Title == Strings.UpdateDoneTitle && updOut.Message.Contains("доступна 2.1.0") && updOut.Message.Contains("Установка — в следующем шаге"));
                OperationOutcome failOut = OutcomeBuilder.BuildUpdates(UpdateCheckService.ErrorResult("нет сети", ProbeFixtures.CheckedAt));
                Check("upd outcome fail", failOut.IsError && !failOut.IsWarning && failOut.Title == Strings.UpdateErrorTitle && failOut.Message.Contains("не удалось проверить — нет сети"),
                    failOut.IsError + "|" + failOut.IsWarning + "|" + failOut.Title + "|" + failOut.Message);
                UpdateCheckResult partialResult = FakeUpdateCheckService.UpToDate();
                partialResult.Flowseal.State = UpdateState.Error;
                partialResult.Flowseal.Message = "Flowseal: не удалось проверить — GitHub ответил HTTP 403";
                partialResult.HadError = true;
                OperationOutcome partialOut = OutcomeBuilder.BuildUpdates(partialResult);
                Check("upd outcome partial", partialOut.IsWarning && !partialOut.IsError && partialOut.Title == Strings.UpdateErrorTitle, partialOut.Title);
                OperationOutcome nullOut = OutcomeBuilder.BuildUpdates(null);
                Check("upd outcome null", nullOut.IsError && nullOut.Title == Strings.UpdateErrorTitle && nullOut.Message == Strings.UpdateBadJson);
            }

            // Prompt must not perform network or read files at construction; only Check does HTTP.
            {
                FakeHttpClient http = new FakeHttpClient();
                UpdateCheckService svc = MakeUpdateService(Path.Combine(tmp, "logs-lazy"), http);
                EqInt("upd lazy no requests", 0, http.Urls.Count);
            }
        }

        // ================================================================ verdict

        private static AppState VerdictBase()
        {
            AppState s = new AppState();
            s.Configured = true;
            s.ZapretDir = "C:\\zapret";
            s.Configs.Add("general (ALT 2).bat");
            s.SelectedConfig = "general (ALT 2).bat";
            s.Processes.Add(FakeProcessApi.Proc("winws2", 100));
            s.BypassKind = BypassKind.RunningManual;
            s.ConfigKnown = true;
            s.ClaimedConfig = "general (ALT 2).bat";
            s.ClaimedSource = "manual";
            s.Network = new NetworkStatus { Kind = NetworkStatusKind.Normal };
            s.Hosts = new HostsBlockStatus { HasBlock = false };
            LastEngineInfo l = LaunchInfo(0);
            s.LastEngine = l;
            s.LastLaunch = l;
            s.Probe = ProbeFixtures.Ok();
            s.EvaluatedAtLocal = new DateTime(2026, 12, 21, 12, 34, 56);
            return s;
        }

        private static StatusVerdict VerdictOf(AppState s)
        {
            StatusEvaluator.Evaluate(s);
            return s.Verdict;
        }

        private static string CheckById(StatusVerdict v, string id)
        {
            foreach (CheckRow r in v.Checks)
                if (r.Id == id) return r.Title + "|" + r.MarkText + "|" + r.Status + "|" + r.Time;
            return "";
        }

        private static CheckRow CheckRowById(StatusVerdict v, string id)
        {
            foreach (CheckRow r in v.Checks)
                if (r.Id == id) return r;
            return new CheckRow();
        }

        private static void TestVerdict(string tmp)
        {
            // 11. Everything clean -> green.
            {
                AppState s = VerdictBase();
                StatusVerdict v = VerdictOf(s);
                Check("verdict green color", v.Color == StatusColor.Green && s.IconKind == TrayIconKind.Running, v.Color + "/" + s.IconKind);
                Eq("verdict green title", "Всё работает", v.Title);
                Eq("verdict green description", "Bypass запущен из трея · ALT 2 · Discord-медиа OK · YouTube OK", v.Description);
                Eq("verdict green tooltip", "Zapret: работает · ALT 2 · Discord OK · YouTube OK", v.Tooltip);
                Eq("verdict green state mirror", "Всё работает", s.StatusTitle);
                Check("verdict green mirror desctiption", s.StatusDescription == v.Description && s.Tooltip == v.Tooltip);
                EqInt("verdict checks count", 8, v.Checks.Count);
                string[] titles = new string[] { "Обход", "Конфиг", "VPN/TUN", "Служба zapret", "Пины hosts", "Discord-медиа", "YouTube (сайт, превью, видео)", "Discord-голос" };
                string[] ids = new string[] { "bypass", "config", "vpn", "service", "hosts", "discord", "youtube", "discordVoice" };
                for (int i = 0; i < 8; i++)
                {
                    Check("verdict check title " + ids[i], v.Checks[i].Id == ids[i] && v.Checks[i].Title == titles[i], v.Checks[i].Id + "|" + v.Checks[i].Title);
                    Check("verdict check ok " + ids[i], v.Checks[i].Mark == CheckMark.Ok && v.Checks[i].MarkText == "✓", v.Checks[i].Mark + "|" + v.Checks[i].MarkText);
                    Check("verdict check time " + ids[i], v.Checks[i].Time.Length > 0, v.Checks[i].Time);
                }
                Eq("verdict check bypass", "winws2, PID 100", v.Checks[0].Status);
                Eq("verdict check config", "ALT 2 · запущен из трея", v.Checks[1].Status);
                Eq("verdict check vpn", "не обнаружен", v.Checks[2].Status);
                Eq("verdict check service", "не установлена", v.Checks[3].Status);
                Eq("verdict check hosts", "блок не найден", v.Checks[4].Status);
                Eq("verdict check discord", "OK · HTTP 200/200 · 0.2 с", v.Checks[5].Status);
                Eq("verdict check youtube", "OK · HTTP 200 · 0.2 с", v.Checks[6].Status);
                Eq("verdict check discord voice", "OK · DNS discord.media OK (1) · TCP 5/5 · UDP не проверяется · 0.1 с", v.Checks[7].Status);
                Check("verdict check discord voice hint", v.Checks[7].Hint.Contains("UDP не проверяется") && v.Checks[7].Hint.Contains("не влияет"), v.Checks[7].Hint);
                Eq("verdict checks local time", "12:34:56", v.Checks[0].Time);
                string probeTime = "проверено " + ProbeFixtures.CheckedAt.ToLocalTime().ToString("HH:mm:ss");
                Eq("verdict checks probe time", probeTime, v.Checks[5].Time);
            }

            // 1. Busy wins over everything.
            {
                AppState s = VerdictBase();
                s.IsBusy = true;
                s.BusyKind = OperationKind.LaunchAlt;
                s.BusyTitle = "Запуск: general.bat";
                s.BusyElapsed = TimeSpan.FromSeconds(42);
                StatusVerdict v = VerdictOf(s);
                Check("verdict busy color", v.Color == StatusColor.Blue && s.IconKind == TrayIconKind.Busy, v.Color + "/" + s.IconKind);
                Eq("verdict busy title", "Выполняется… 00:42", v.Title);
                Check("verdict busy description", v.Description.Contains("Запуск: general.bat") && v.Description.Contains("заблокированы"), v.Description);
                Eq("verdict busy tooltip", "Zapret: выполняется… 00:42", v.Tooltip);
                EqInt("verdict busy checks still 8", 8, v.Checks.Count);
                s.Configured = false;
                Eq("verdict busy beats gray", "Blue", VerdictOf(s).Color.ToString());
                s.BusyElapsed = TimeSpan.FromSeconds(-3);
                Eq("verdict busy negative elapsed", "Выполняется… 00:00", VerdictOf(s).Title);
            }

            // 2. Not configured -> gray.
            {
                AppState s = VerdictBase();
                s.Configured = false;
                s.Processes.Clear();
                s.BypassKind = BypassKind.NotRunning;
                s.ConfigKnown = false;
                s.Probe = null;
                StatusVerdict v = VerdictOf(s);
                Check("verdict gray color", v.Color == StatusColor.Gray && s.IconKind == TrayIconKind.NotConfigured);
                Eq("verdict gray title", "Не настроено", v.Title);
                Eq("verdict gray description", "Папка Flowseal 2.0.0 не выбрана или не найдена.", v.Description);
                Eq("verdict gray tooltip", "Zapret: не настроено", v.Tooltip);
                Eq("verdict gray bypass row", "Обход|—|не настроено|12:34:56", CheckById(v, "bypass"));
                Check("verdict gray outranks conflict", true);
                s.Processes.Add(FakeProcessApi.Proc("winws2", 100));
                s.Processes.Add(FakeProcessApi.Proc("winws2", 101));
                s.BypassKind = BypassKind.Conflict;
                Eq("verdict gray beats conflict", "Gray", VerdictOf(s).Color.ToString());
            }

            // 3. Conflicts -> red.
            {
                AppState s = VerdictBase();
                s.Processes.Add(FakeProcessApi.Proc("winws", 101));
                s.BypassKind = BypassKind.Conflict;
                s.ConfigKnown = false;
                StatusVerdict v = VerdictOf(s);
                Check("verdict conflict color", v.Color == StatusColor.Red && s.IconKind == TrayIconKind.Conflict);
                Eq("verdict conflict title", "Не работает", v.Title);
                Eq("verdict conflict description", "Конфликт: запущено несколько процессов winws/winws2 (процессов: 2). Остановите лишние вручную.", v.Description);
                Eq("verdict conflict tooltip", "Zapret: конфликт процессов winws", v.Tooltip);
                Eq("verdict conflict bypass row", "Обход|✕|конфликт: процессов 2|12:34:56", CheckById(v, "bypass"));
                Check("verdict conflict remark", v.Remarks.Contains("конфликт процессов winws/winws2"));
            }
            {
                AppState s = VerdictBase();
                s.Processes.Add(FakeProcessApi.Proc("winws", 101));
                s.BypassKind = BypassKind.Conflict;
                s.AnyServiceOwned = true;
                s.RunningServiceName = "zapret";
                StatusVerdict v = VerdictOf(s);
                Eq("verdict conflict service description", "Конфликт: служба zapret и ручной процесс winws/winws2 работают одновременно.", v.Description);
                Eq("verdict conflict service bypass row", "Обход|✕|конфликт: процессов 2, есть процесс службы zapret|12:34:56", CheckById(v, "bypass"));
            }
            {
                // Two manual processes without Conflict kind is still bad.
                AppState s = VerdictBase();
                s.Processes.Add(FakeProcessApi.Proc("winws", 101));
                s.BypassKind = BypassKind.RunningManual;
                StatusVerdict v = VerdictOf(s);
                Check("verdict multi process red", v.Color == StatusColor.Red && s.IconKind == TrayIconKind.Conflict, v.Color + "/" + s.IconKind);
            }
            {
                // Conflict outranks off (zero cannot conflict) and VPN.
                AppState s = VerdictBase();
                s.Processes.Add(FakeProcessApi.Proc("winws", 101));
                s.BypassKind = BypassKind.Conflict;
                s.Network = new NetworkStatus { Kind = NetworkStatusKind.VpnDefault, AdapterNames = "TUN" };
                Eq("verdict conflict beats vpn", "Red", VerdictOf(s).Color.ToString());
            }

            // 4. Bypass off -> red.
            {
                AppState s = VerdictBase();
                s.Processes.Clear();
                s.BypassKind = BypassKind.NotRunning;
                s.ConfigKnown = false;
                StatusVerdict v = VerdictOf(s);
                Check("verdict off color", v.Color == StatusColor.Red && s.IconKind == TrayIconKind.Off);
                Eq("verdict off title", "Не работает", v.Title);
                Eq("verdict off description", "Обход выключен: процессы winws/winws2 не найдены.", v.Description);
                Eq("verdict off tooltip", "Zapret: выключен", v.Tooltip);
                Eq("verdict off bypass row", "Обход|✕|не запущен|12:34:56", CheckById(v, "bypass"));
                Eq("verdict off config row", "Конфиг|—|выбран: ALT 2|12:34:56", CheckById(v, "config"));
                Check("verdict off remark", v.Remarks.Contains("обход выключен"));
                s.Network = new NetworkStatus { Kind = NetworkStatusKind.VpnDefault, AdapterNames = "TUN" };
                s.Probe = ProbeFixtures.DiscordFailed();
                Eq("verdict off beats vpn and probe", "Red", VerdictOf(s).Color.ToString());
                Eq("verdict off beats vpn icon", "Off", VerdictOf(s).IconKind.ToString());
            }

            // 5. VPN default (0.6.1): только предупреждение «!», не отдельный баннер.
            {
                // Обход работает и проверки Discord/YouTube OK -> баннер зелёный, VPN — строка «!».
                AppState s = VerdictBase();
                s.Network = new NetworkStatus { Kind = NetworkStatusKind.VpnDefault, AdapterNames = "TUN" };
                StatusVerdict v = VerdictOf(s);
                Check("verdict vpn ok stays green", v.Color == StatusColor.Green && s.IconKind == TrayIconKind.Running,
                    v.Color + "/" + s.IconKind);
                Eq("verdict vpn ok title", "Всё работает", v.Title);
                Eq("verdict vpn ok description", "Bypass запущен из трея · ALT 2 · Discord-медиа OK · YouTube OK", v.Description);
                Eq("verdict vpn ok tooltip", "Zapret: работает · ALT 2 · Discord OK · YouTube OK", v.Tooltip);
                Eq("verdict vpn row", "VPN/TUN|!|TUN — несёт маршрут по умолчанию|12:34:56", CheckById(v, "vpn"));
                CheckRow vpnRow = CheckRowById(v, "vpn");
                string expectedHint = string.Format(Strings.VpnWarningHintFormat, "TUN");
                Eq("verdict vpn hint", expectedHint, vpnRow.Hint);
                Check("verdict vpn hint neutral",
                    vpnRow.Hint.StartsWith("! VPN/TUN: TUN — несёт маршрут по умолчанию.") &&
                    vpnRow.Hint.Contains("обходу это не мешает") &&
                    vpnRow.Hint.Contains("выключите VPN или добавьте Discord/YouTube в исключения VPN-клиента"), vpnRow.Hint);
                Check("verdict vpn not in green remarks", !v.Remarks.Contains(expectedHint), v.Description);

                // Реальная проблема (YouTube не OK) -> жёлтый баннер с предупреждением про VPN.
                s.Probe = ProbeFixtures.YoutubeLimited();
                v = VerdictOf(s);
                Check("verdict vpn youtube warn", v.Color == StatusColor.Yellow && s.IconKind == TrayIconKind.YoutubeWarning,
                    v.Color + "/" + s.IconKind);
                Eq("verdict vpn youtube title", "Работает, но не всё", v.Title);
                Check("verdict vpn youtube description", v.Description.Contains(string.Format(Strings.RemarkVpnFormat, "TUN")) &&
                    v.Description.Contains("YouTube"), v.Description);
                Eq("verdict vpn youtube tooltip", "Zapret: Discord OK, YouTube требует внимания", v.Tooltip);
                Eq("verdict vpn youtube row", "VPN/TUN|!|TUN — несёт маршрут по умолчанию|12:34:56", CheckById(v, "vpn"));

                // Нет проверок -> как раньше: жёлтый «не проверено» + предупреждение VPN.
                AppState sn = VerdictBase();
                sn.Network = new NetworkStatus { Kind = NetworkStatusKind.VpnDefault, AdapterNames = "TUN" };
                sn.Probe = null;
                v = VerdictOf(sn);
                Check("verdict vpn noprobe yellow", v.Color == StatusColor.Yellow && sn.IconKind == TrayIconKind.NotChecked,
                    v.Color + "/" + sn.IconKind);
                Check("verdict vpn noprobe description", v.Description.Contains("проверки не выполнялись") &&
                    v.Description.Contains(string.Format(Strings.RemarkVpnFormat, "TUN")), v.Description);

                // Устаревшие проверки -> жёлтый + предупреждение VPN.
                AppState st = VerdictBase();
                st.Network = new NetworkStatus { Kind = NetworkStatusKind.VpnDefault, AdapterNames = "TUN" };
                st.ProbeStale = true;
                v = VerdictOf(st);
                Check("verdict vpn stale yellow", v.Color == StatusColor.Yellow && st.IconKind == TrayIconKind.NotChecked,
                    v.Color + "/" + st.IconKind);
                Check("verdict vpn stale description", v.Description.Contains("результаты проверок устарели") &&
                    v.Description.Contains(string.Format(Strings.RemarkVpnFormat, "TUN")), v.Description);

                // Discord не отвечает -> красный (VPN больше не перекрывает реальную ошибку).
                AppState sd = VerdictBase();
                sd.Network = new NetworkStatus { Kind = NetworkStatusKind.VpnDefault, AdapterNames = "TUN" };
                sd.Probe = ProbeFixtures.DiscordFailed();
                v = VerdictOf(sd);
                Check("verdict vpn discord failed red", v.Color == StatusColor.Red && sd.IconKind == TrayIconKind.DiscordFailed,
                    v.Color + "/" + sd.IconKind);
                Check("verdict vpn discord remark kept", v.Remarks.Contains(string.Format(Strings.RemarkVpnFormat, "TUN")));
            }
            {
                AppState s = VerdictBase();
                s.Network = new NetworkStatus { Kind = NetworkStatusKind.VpnIdle, AdapterNames = "wintun" };
                StatusVerdict v = VerdictOf(s);
                Check("verdict vpn idle green", v.Color == StatusColor.Green && s.IconKind == TrayIconKind.Running, v.Color + "/" + s.IconKind);
                Eq("verdict vpn idle row", "VPN/TUN|✓|wintun — без маршрута по умолчанию|12:34:56", CheckById(v, "vpn"));
                s.Network = new NetworkStatus { Kind = NetworkStatusKind.Unknown };
                v = VerdictOf(s);
                Eq("verdict vpn unknown row", "VPN/TUN|—|неизвестно (WMI недоступен)|12:34:56", CheckById(v, "vpn"));
                Check("verdict vpn unknown green", v.Color == StatusColor.Green, v.Color.ToString());
            }

            // 6. Service managed -> yellow.
            {
                AppState s = VerdictBase();
                s.BypassKind = BypassKind.ServiceManaged;
                s.AnyServiceOwned = true;
                s.RunningServiceName = "zapret";
                s.InstalledZapretService = true;
                StatusVerdict v = VerdictOf(s);
                Check("verdict service managed color", v.Color == StatusColor.Yellow && s.IconKind == TrayIconKind.ServiceManaged);
                Eq("verdict service managed description", "управляется службой zapret", v.Description);
                Eq("verdict service managed tooltip", "Zapret: управляется службой zapret", v.Tooltip);
                Eq("verdict service managed bypass row", "Обход|!|winws2, PID 100 · служба zapret|12:34:56", CheckById(v, "bypass"));
                Eq("verdict service managed service row", "Служба zapret|!|управляет обходом (PID 0)|12:34:56", CheckById(v, "service"));
                s.Network = new NetworkStatus { Kind = NetworkStatusKind.VpnDefault, AdapterNames = "TUN" };
                StatusVerdict vs = VerdictOf(s);
                Check("verdict service wins over vpn", vs.IconKind == TrayIconKind.ServiceManaged &&
                    vs.Description.Contains(string.Format(Strings.RemarkVpnFormat, "TUN")), vs.IconKind + "|" + vs.Description);
                s.Network = new NetworkStatus { Kind = NetworkStatusKind.Normal };
                s.Probe = ProbeFixtures.DiscordFailed();
                Eq("verdict service beats discord failed", TrayIconKind.ServiceManaged, VerdictOf(s).IconKind);
            }

            // 7. Discord media failed -> red.
            {
                AppState s = VerdictBase();
                s.Probe = ProbeFixtures.DiscordFailed();
                StatusVerdict v = VerdictOf(s);
                Check("verdict discord failed color", v.Color == StatusColor.Red && s.IconKind == TrayIconKind.DiscordFailed);
                Eq("verdict discord failed title", "Не работает", v.Title);
                Eq("verdict discord failed description", "Discord-медиа не отвечает: таймаут.", v.Description);
                Eq("verdict discord failed tooltip", "Zapret: Discord медиа не отвечает", v.Tooltip);
                Eq("verdict discord failed row", "Discord-медиа|✕|не отвечает (таймаут) · HTTP —/— · 12.0 с", "Discord-медиа|✕|" + CheckRowById(v, "discord").Status);
                Check("verdict discord failed remark", v.Remarks.Contains("Discord-медиа не отвечает: таймаут"));
                Eq("verdict discord failed youtube row", "YouTube (сайт, превью, видео)|✓|OK · HTTP 200 · 0.2 с|проверено " + ProbeFixtures.CheckedAt.ToLocalTime().ToString("HH:mm:ss"), CheckById(v, "youtube"));
            }
            {
                AppState s = VerdictBase();
                s.Probe = ProbeFixtures.DiscordFailed("tls");
                Eq("verdict discord failed tls description", "Discord-медиа не отвечает: TLS-ошибка.", VerdictOf(s).Description);
            }

            // 7b. Engine errors -> red (only LaunchAlt / AutoSelect launches).
            {
                AppState s = VerdictBase();
                s.LastLaunch = LaunchInfo(1);
                StatusVerdict v = VerdictOf(s);
                Check("verdict engine code1 red", v.Color == StatusColor.Red && s.IconKind == TrayIconKind.EngineError);
                Eq("verdict engine code1 description", "Ошибка движка: код 1. Откройте лог.", v.Description);
                Eq("verdict engine code1 tooltip", "Zapret: ошибка движка (код 1)", v.Tooltip);
                Eq("verdict engine code1 title", "Не работает", v.Title);
                s.LastLaunch = LaunchInfo(1, true, OperationKind.AutoSelect);
                Eq("verdict engine autoselect code1 red", TrayIconKind.EngineError, VerdictOf(s).IconKind);
            }
            {
                AppState s = VerdictBase();
                s.LastLaunch = LaunchInfo(null, false, OperationKind.LaunchAlt);
                StatusVerdict v = VerdictOf(s);
                Check("verdict engine not started red", v.Color == StatusColor.Red && s.IconKind == TrayIconKind.EngineError);
                Eq("verdict engine not started description", "Ошибка движка: процесс не стартовал. Откройте лог.", v.Description);
                Eq("verdict engine not started tooltip", "Zapret: запуск движка не удался", v.Tooltip);
                s.LastLaunch = LaunchInfo(null, false, OperationKind.AutoSelect);
                Eq("verdict engine autoselect not started", TrayIconKind.EngineError, VerdictOf(s).IconKind);
            }
            {
                AppState s = VerdictBase();
                s.LastLaunch = LaunchInfo(7);
                Check("verdict engine code7 red", VerdictOf(s).Color == StatusColor.Red && s.IconKind == TrayIconKind.EngineError);
                Eq("verdict engine code7 tooltip", "Zapret: ошибка движка (код 7)", s.Tooltip);
                s.LastLaunch = LaunchInfo(4);
                Eq("verdict engine code4 red", TrayIconKind.EngineError, VerdictOf(s).IconKind);
            }
            {
                // Discord failed has priority over engine error; code 2/3 are remarks, not errors.
                AppState s = VerdictBase();
                s.LastLaunch = LaunchInfo(5);
                s.Probe = ProbeFixtures.DiscordFailed();
                Eq("verdict discord failed beats engine error", TrayIconKind.DiscordFailed, VerdictOf(s).IconKind);
                s.Probe = ProbeFixtures.Ok();
                s.LastLaunch = LaunchInfo(2);
                Check("verdict code2 not engine error", VerdictOf(s).IconKind != TrayIconKind.EngineError);
                s.LastLaunch = LaunchInfo(3);
                Check("verdict code3 not engine error", VerdictOf(s).IconKind != TrayIconKind.EngineError);
            }

            // 8. No fresh probe / probe error / unknown state -> yellow "not checked".
            {
                AppState s = VerdictBase();
                s.Probe = null;
                StatusVerdict v = VerdictOf(s);
                Check("verdict noprobe color", v.Color == StatusColor.Yellow && s.IconKind == TrayIconKind.NotChecked, v.Color + "/" + s.IconKind);
                Eq("verdict noprobe title", "Работает, но не всё", v.Title);
                Eq("verdict noprobe description", "проверки не выполнялись", v.Description);
                Eq("verdict noprobe tooltip", "Zapret: работает, не проверено", v.Tooltip);
                Eq("verdict noprobe discord row", "Discord-медиа|—|не проверялось|—", CheckById(v, "discord"));
                Eq("verdict noprobe youtube row", "YouTube (сайт, превью, видео)|—|не проверялось|—", CheckById(v, "youtube"));
                s.Probe = ProbeResults.BusySkipped();
                Eq("verdict busy skipped not probe", TrayIconKind.NotChecked, VerdictOf(s).IconKind);
                s.Probe = new ProbeResults { Completed = true, Discord = ProbeFixtures.Ok().Discord, Youtube = ProbeFixtures.Ok().Youtube };
                Eq("verdict probe without checked time not fresh", TrayIconKind.NotChecked, VerdictOf(s).IconKind);
                s.Probe = ProbeFixtures.Ok();
                s.Probe.Stale = true;
                Eq("verdict probe self stale", TrayIconKind.NotChecked, VerdictOf(s).IconKind);
            }
            {
                AppState s = VerdictBase();
                s.ProbeStale = true;
                StatusVerdict v = VerdictOf(s);
                Check("verdict stale yellow", v.Color == StatusColor.Yellow && s.IconKind == TrayIconKind.NotChecked);
                Eq("verdict stale description", "результаты проверок устарели", v.Description);
                Eq("verdict stale tooltip", "Zapret: работает, не проверено", v.Tooltip);
                string t = "устарело · " + ProbeFixtures.CheckedAt.ToLocalTime().ToString("HH:mm:ss");
                Eq("verdict stale discord row", "Discord-медиа|—|устарело · было: OK|" + t, CheckById(v, "discord"));
                Eq("verdict stale youtube row", "YouTube (сайт, превью, видео)|—|устарело · было: OK|" + t, CheckById(v, "youtube"));
                // Stale hides previous failures: it is just "stale", not "discord failed".
                s.Probe = ProbeFixtures.DiscordFailed();
                s.ProbeStale = true;
                v = VerdictOf(s);
                Check("verdict stale hides old failure", v.Color == StatusColor.Yellow && s.IconKind == TrayIconKind.NotChecked, v.Color + "/" + s.IconKind);
                Eq("verdict stale discord row old failure", "Discord-медиа|—|устарело · было: не отвечает|" + t, CheckById(v, "discord"));
            }
            {
                AppState s = VerdictBase();
                s.Probe = ProbeFixtures.DiscordError();
                StatusVerdict v = VerdictOf(s);
                Check("verdict discord error yellow", v.Color == StatusColor.Yellow && s.IconKind == TrayIconKind.NotChecked, v.Color + "/" + s.IconKind);
                Check("verdict discord error remark", v.Description.Contains("проверка Discord не удалась: не найден curl.exe"), v.Description);
                Eq("verdict discord error tooltip", "Zapret: работает, не проверено", v.Tooltip);
                Eq("verdict discord error row", "Discord-медиа|✕|ошибка: не найден curl.exe|проверено " + ProbeFixtures.CheckedAt.ToLocalTime().ToString("HH:mm:ss"), CheckById(v, "discord"));
            }
            {
                AppState s = VerdictBase();
                s.Probe = ProbeFixtures.YoutubeError();
                StatusVerdict v = VerdictOf(s);
                Check("verdict youtube error yellow", v.Color == StatusColor.Yellow && s.IconKind == TrayIconKind.YoutubeWarning, v.Color + "/" + s.IconKind);
                Eq("verdict youtube error description", "YouTube: проверка не удалась — не найден curl.exe", v.Description);
                Eq("verdict youtube error tooltip", "Zapret: Discord OK, YouTube требует внимания", v.Tooltip);
            }
            {
                AppState s = VerdictBase();
                s.Probe.Discord.State = "weird";
                StatusVerdict v = VerdictOf(s);
                Check("verdict unknown discord state yellow", v.Color == StatusColor.Yellow && s.IconKind == TrayIconKind.NotChecked, v.Color + "/" + s.IconKind);
            }
            {
                AppState s = VerdictBase();
                s.Probe.Youtube.State = "weird";
                s.Probe.Youtube.Reason = "ok";
                StatusVerdict v = VerdictOf(s);
                Check("verdict unknown youtube state yellow", v.Color == StatusColor.Yellow, v.Color.ToString());
                Eq("verdict unknown youtube icon", TrayIconKind.NotChecked, s.IconKind);
            }

            // 9. YouTube attention / partial Discord -> yellow.
            {
                AppState s = VerdictBase();
                s.Probe = ProbeFixtures.YoutubeLimited();
                StatusVerdict v = VerdictOf(s);
                Check("verdict youtube limited yellow", v.Color == StatusColor.Yellow && s.IconKind == TrayIconKind.YoutubeWarning, v.Color + "/" + s.IconKind);
                Eq("verdict youtube limited title", "Работает, но не всё", v.Title);
                Eq("verdict youtube limited description", "YouTube: ограничен — HTTP 429", v.Description);
                Eq("verdict youtube limited tooltip", "Zapret: Discord OK, YouTube требует внимания", v.Tooltip);
                Eq("verdict youtube limited row", "YouTube (сайт, превью, видео)|!|ограничен · HTTP 429 · 0.3 с|проверено " + ProbeFixtures.CheckedAt.ToLocalTime().ToString("HH:mm:ss"), CheckById(v, "youtube"));
            }
            {
                AppState s = VerdictBase();
                s.Probe = ProbeFixtures.YoutubeFailed();
                StatusVerdict v = VerdictOf(s);
                Check("verdict youtube failed yellow", v.Color == StatusColor.Yellow && s.IconKind == TrayIconKind.YoutubeWarning);
                Eq("verdict youtube failed description", "YouTube: не отвечает — таймаут", v.Description);
                Eq("verdict youtube failed row", "YouTube (сайт, превью, видео)|✕|не отвечает (таймаут) · 8.0 с|проверено " + ProbeFixtures.CheckedAt.ToLocalTime().ToString("HH:mm:ss"), CheckById(v, "youtube"));
            }
            {
                AppState s = VerdictBase();
                s.Probe = ProbeFixtures.DiscordPartial();
                StatusVerdict v = VerdictOf(s);
                Check("verdict discord partial yellow", v.Color == StatusColor.Yellow && s.IconKind == TrayIconKind.KnownWarning, v.Color + "/" + s.IconKind);
                Eq("verdict discord partial description", "Discord-медиа: не отвечает cdn.discordapp.com (HTTP 421)", v.Description);
                Eq("verdict discord partial tooltip", "Zapret: Discord медиа отвечает частично", v.Tooltip);
                Eq("verdict discord partial row", "Discord-медиа|!|частично · HTTP 200/421 · 0.2 с|проверено " + ProbeFixtures.CheckedAt.ToLocalTime().ToString("HH:mm:ss"), CheckById(v, "discord"));
                s.Probe.Youtube = new YoutubeProbeStatus { State = "limited", Reason = "http_429", HttpCode = "429", ExitCode = 0, ElapsedMs = 310 };
                StatusVerdict both = VerdictOf(s);
                Check("verdict youtube+partial icon youtube", s.IconKind == TrayIconKind.YoutubeWarning && both.Description.Contains("YouTube: ограничен") && both.Description.Contains("Discord-медиа: не отвечает"),
                    both.Description);
            }

            // 10. Unknown config -> yellow.
            {
                AppState s = VerdictBase();
                s.ConfigKnown = false;
                s.ClaimedConfig = "";
                StatusVerdict v = VerdictOf(s);
                Check("verdict unknown config yellow", v.Color == StatusColor.Yellow && s.IconKind == TrayIconKind.UnknownConfig, v.Color + "/" + s.IconKind);
                Eq("verdict unknown config description", "конфиг неизвестен", v.Description);
                Eq("verdict unknown config tooltip", "Zapret: работает, конфиг неизвестен", v.Tooltip);
                Eq("verdict unknown config row", "Конфиг|!|неизвестен (внешний запуск)|12:34:56", CheckById(v, "config"));
                Check("verdict youtube limited beats unknown config", true);
                s.Probe = ProbeFixtures.YoutubeLimited();
                Eq("verdict youtube beats unknown config", TrayIconKind.YoutubeWarning, VerdictOf(s).IconKind);
            }

            // 10b. Engine remarks / installed service -> yellow.
            {
                AppState s = VerdictBase();
                s.LastLaunch = LaunchInfo(2);
                StatusVerdict v = VerdictOf(s);
                Check("verdict code2 yellow", v.Color == StatusColor.Yellow && s.IconKind == TrayIconKind.KnownWarning);
                Eq("verdict code2 description", "движок: код 2 (медиа не подтверждено)", v.Description);
                Eq("verdict code2 tooltip", "Zapret: работает, ALT 2, медиа не подтверждено", v.Tooltip);
                s.LastLaunch = LaunchInfo(3);
                v = VerdictOf(s);
                Eq("verdict code3 description", "движок: код 3 (VPN)", v.Description);
                Eq("verdict code3 tooltip", "Zapret: работает, ALT 2, движок: код 3", v.Tooltip);
                s.LastLaunch = null;
                v = VerdictOf(s);
                Check("verdict no launch data yellow", v.Color == StatusColor.Yellow && s.IconKind == TrayIconKind.KnownWarning);
                Eq("verdict no launch data description", "запуск движка в этой сессии не подтверждён", v.Description);
                Eq("verdict no launch data tooltip", "Zapret: работает, ALT 2, нет данных о запуске", v.Tooltip);
                s.LastLaunch = LaunchInfo(0, true, OperationKind.RestartDiscord);
                Eq("verdict non-launch kind no launch data", "запуск движка в этой сессии не подтверждён", VerdictOf(s).Description);
            }
            {
                AppState s = VerdictBase();
                s.InstalledZapretService = true;
                s.ZapretServiceState = "Stopped";
                StatusVerdict v = VerdictOf(s);
                Check("verdict service installed yellow", v.Color == StatusColor.Yellow && s.IconKind == TrayIconKind.ServiceInstalledWarning);
                Eq("verdict service installed description", "служба zapret установлена", v.Description);
                Eq("verdict service installed tooltip", "Zapret: работает, служба zapret установлена", v.Tooltip);
                Eq("verdict service installed row", "Служба zapret|!|установлена, остановлена|12:34:56", CheckById(v, "service"));
                s.ZapretServiceState = "Running";
                s.ZapretServiceProcessId = 777;
                Eq("verdict service running row", "Служба zapret|!|установлена, запущена (PID 777)|12:34:56", CheckById(VerdictOf(s), "service"));
                Eq("verdict service installed tooltip still", "Zapret: работает, служба zapret установлена", VerdictOf(s).Tooltip);
            }
            {
                // Engine remark and installed service are both listed.
                AppState s = VerdictBase();
                s.LastLaunch = LaunchInfo(2);
                s.InstalledZapretService = true;
                StatusVerdict v = VerdictOf(s);
                Eq("verdict code2 with installed service", "движок: код 2 (медиа не подтверждено) · служба zapret установлена", v.Description);
                Eq("verdict code2 with installed service tooltip", "Zapret: работает, ALT 2, медиа не подтверждено", v.Tooltip);
            }
            {
                // Multiple remarks are listed together with separator.
                AppState s = VerdictBase();
                s.LastLaunch = LaunchInfo(2);
                s.Network = new NetworkStatus { Kind = NetworkStatusKind.Normal };
                s.InstalledZapretService = true;
                StatusVerdict v = VerdictOf(s);
                Check("verdict remarks joined", v.Description.Contains("движок: код 2") && v.Description.Contains("служба zapret установлена") && v.Description.Contains(" · "), v.Description);
            }

            // Hosts rows.
            {
                AppState s = VerdictBase();
                s.Hosts = new HostsBlockStatus { HasBlock = true, HostLineCount = 2, BlockCount = 1, Addresses = new List<string> { "162.159.141.232", "162.159.131.233" } };
                StatusVerdict v = VerdictOf(s);
                Eq("verdict hosts found row", "Пины hosts|i|блок найден: строк 2, адресов 2 — можно удалить кнопкой „Удалить пины из hosts“|12:34:56", CheckById(v, "hosts"));
                Check("verdict hosts found still green", v.Color == StatusColor.Green, v.Color.ToString());
                s.Hosts = new HostsBlockStatus { HasBlock = true, HostLineCount = 3, BlockCount = 2, Addresses = new List<string> { "1.1.1.1" } };
                Eq("verdict hosts multiple row", "Пины hosts|i|блок найден: блоков 2, строк 3, адресов 1 — можно удалить кнопкой „Удалить пины из hosts“|12:34:56", CheckById(VerdictOf(s), "hosts"));
                s.Hosts = new HostsBlockStatus { Available = false, Error = "нет доступа" };
                Eq("verdict hosts unavailable row", "Пины hosts|✕|не удалось прочитать: нет доступа|12:34:56", CheckById(VerdictOf(s), "hosts"));
                Check("verdict hosts unavailable still green", VerdictOf(s).Color == StatusColor.Green);
            }

            // Auto-selected config label.
            {
                AppState s = VerdictBase();
                s.ClaimedSource = "auto";
                s.ClaimedConfig = "general (ALT 10).bat";
                StatusVerdict v = VerdictOf(s);
                Eq("verdict auto description", "Bypass подобран автоматически · ALT 10 · Discord-медиа OK · YouTube OK", v.Description);
                Eq("verdict auto config row", "Конфиг|✓|ALT 10 · подобран автоматически|12:34:56", CheckById(v, "config"));
                Eq("verdict auto tooltip", "Zapret: работает · ALT 10 · Discord OK · YouTube OK", v.Tooltip);
            }

            // Tooltip length stays within 63 for every state.
            {
                List<AppState> states = new List<AppState>();
                AppState a = VerdictBase(); a.IsBusy = true; a.BusyTitle = "Автоподбор конфига"; a.BusyElapsed = TimeSpan.FromSeconds(125); states.Add(a);
                AppState b = VerdictBase(); b.Configured = false; states.Add(b);
                AppState c = VerdictBase(); c.Processes.Add(FakeProcessApi.Proc("winws", 101)); c.BypassKind = BypassKind.Conflict; states.Add(c);
                AppState d = VerdictBase(); d.Processes.Clear(); d.BypassKind = BypassKind.NotRunning; states.Add(d);
                AppState e = VerdictBase(); e.Network = new NetworkStatus { Kind = NetworkStatusKind.VpnDefault, AdapterNames = "Очень длинное имя VPN-адаптера для проверки обрезки" }; states.Add(e);
                AppState f = VerdictBase(); f.ClaimedConfig = "general (ALT 1234567890123456789012345678901234567890).bat"; f.Probe = ProbeFixtures.YoutubeLimited(); states.Add(f);
                AppState g = VerdictBase(); g.Probe = ProbeFixtures.DiscordFailed(); states.Add(g);
                AppState h = VerdictBase(); h.LastLaunch = LaunchInfo(null, false); states.Add(h);
                bool allClamped = true;
                foreach (AppState st in states)
                {
                    StatusVerdict v = VerdictOf(st);
                    if (string.IsNullOrEmpty(v.Tooltip) || v.Tooltip.Length > StatusEvaluator.TooltipMaxLength) allClamped = false;
                    if (st.Tooltip.Length > StatusEvaluator.TooltipMaxLength) allClamped = false;
                }
                Check("verdict tooltips clamped", allClamped);
                Eq("verdict busy 125s title", "Выполняется… 02:05", VerdictOf(states[0]).Title);
            }

            // Everything green requires all conditions: flip each one and verify it is no longer green.
            {
                Check("verdict green baseline", VerdictOf(VerdictBase()).Color == StatusColor.Green);
                AppState a = VerdictBase(); a.Processes.Clear(); a.BypassKind = BypassKind.NotRunning; Check("verdict green needs bypass", VerdictOf(a).Color != StatusColor.Green);
                AppState b = VerdictBase(); b.ConfigKnown = false; Check("verdict green needs config", VerdictOf(b).Color != StatusColor.Green);
                AppState c = VerdictBase(); c.Processes.Add(FakeProcessApi.Proc("winws", 101)); Check("verdict green needs single process", VerdictOf(c).Color != StatusColor.Green);
                AppState d = VerdictBase(); d.InstalledZapretService = true; Check("verdict green needs no service", VerdictOf(d).Color != StatusColor.Green);
                AppState e = VerdictBase(); e.Network = new NetworkStatus { Kind = NetworkStatusKind.VpnDefault, AdapterNames = "TUN" }; Check("verdict green allows vpn warning", VerdictOf(e).Color == StatusColor.Green && CheckById(VerdictOf(e), "vpn").Contains("|!|"));
                AppState f = VerdictBase(); f.LastLaunch = LaunchInfo(1); Check("verdict green needs code 0", VerdictOf(f).Color != StatusColor.Green);
                AppState g = VerdictBase(); g.Probe = ProbeFixtures.DiscordFailed(); Check("verdict green needs discord ok", VerdictOf(g).Color != StatusColor.Green);
                AppState h = VerdictBase(); h.Probe = ProbeFixtures.YoutubeLimited(); Check("verdict green needs youtube ok", VerdictOf(h).Color != StatusColor.Green);
                AppState i = VerdictBase(); i.ProbeStale = true; Check("verdict green needs fresh probe", VerdictOf(i).Color != StatusColor.Green);
                AppState j = VerdictBase(); j.ClaimedSource = "auto"; Check("verdict green allows auto source", VerdictOf(j).Color == StatusColor.Green);
                AppState k = VerdictBase(); k.Network = new NetworkStatus { Kind = NetworkStatusKind.VpnIdle, AdapterNames = "wintun" }; Check("verdict green allows vpn idle", VerdictOf(k).Color == StatusColor.Green);
            }
        }
    }
}
