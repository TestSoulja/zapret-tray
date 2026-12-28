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
        private static void TestRelease110(string tmp)
        {
            TestV110Youtube(tmp);
            TestV110Voice(tmp);
            TestV110Watchdog(tmp);
            TestV110Settings(tmp);
            TestV110Controller(tmp);
            TestV110Hosts(tmp);
            TestV110WatchdogOffline(tmp);
            TestV110Ui(tmp);
        }

        // ================================================================ 1.1.0: YouTube (сайт + превью + видео-хост)

        private static void TestV110Youtube(string tmp)
        {
            // Аргументы curl и константы.
            EqInt("110 yt site max time", 8, ProbeConstants.YoutubeMaxTimeSec);
            EqInt("110 yt preview max time", 6, ProbeConstants.YoutubePreviewMaxTimeSec);
            EqInt("110 yt video max time", 6, ProbeConstants.YoutubeVideoMaxTimeSec);
            Eq("110 yt preview url", "https://i.ytimg.com/vi/dQw4w9WgXcQ/default.jpg", ProbeConstants.YoutubePreviewUrl);
            Eq("110 yt video url", "https://redirector.googlevideo.com/generate_204", ProbeConstants.YoutubeVideoUrl);
            Eq("110 yt preview args", "-s -o NUL -m 6 -w \"%{http_code} %{size_download}\" https://i.ytimg.com/vi/dQw4w9WgXcQ/default.jpg",
                ProbeService.YoutubePreviewArguments());
            Eq("110 yt video args", "-s -o NUL -m 6 -w \"%{http_code}\" https://redirector.googlevideo.com/generate_204",
                ProbeService.YoutubeVideoArguments());
            Eq("110 build yt args default format", "-s -o NUL -m 5 -w \"%{http_code}\" https://example.test/x",
                ProbeService.BuildYoutubeArguments("https://example.test/x", 5, null));
            Eq("110 build yt args custom format", "-s -o NUL -m 4 -w \"%{http_code} %{size_download}\" https://example.test/y",
                ProbeService.BuildYoutubeArguments("https://example.test/y", 4, "%{http_code} %{size_download}"));
            Eq("110 yt args equals build", ProbeService.YoutubeArguments(),
                ProbeService.BuildYoutubeArguments(ProbeConstants.YoutubeUrl, ProbeConstants.YoutubeMaxTimeSec, ProbeConstants.YoutubeWriteFormatHttpCode));
            Check("110 yt preview no resolve and no follow", ProbeService.YoutubePreviewArguments().IndexOf("--resolve", StringComparison.Ordinal) < 0 &&
                ProbeService.YoutubePreviewArguments().IndexOf(" -L", StringComparison.Ordinal) < 0 &&
                ProbeService.YoutubePreviewArguments().IndexOf(" -k", StringComparison.Ordinal) < 0);
            Check("110 yt video no resolve and no follow", ProbeService.YoutubeVideoArguments().IndexOf("--resolve", StringComparison.Ordinal) < 0 &&
                ProbeService.YoutubeVideoArguments().IndexOf(" -L", StringComparison.Ordinal) < 0 &&
                ProbeService.YoutubeVideoArguments().IndexOf(" -k", StringComparison.Ordinal) < 0);
            Eq("110 doh preview args",
                "-s -o NUL -m 8 -w \"%{http_code} %{size_download}\" --doh-url https://dns.google/dns-query https://i.ytimg.com/vi/dQw4w9WgXcQ/default.jpg",
                ProbeService.YoutubeDohArguments(ProbeConstants.DohGoogleUrl, null, null,
                    ProbeConstants.YoutubePreviewUrl, ProbeConstants.YoutubePreviewWriteFormat));
            Eq("110 doh video args",
                "-s -o NUL -m 8 -w \"%{http_code}\" --doh-url https://cloudflare-dns.com/dns-query --resolve cloudflare-dns.com:443:1.1.1.1 https://redirector.googlevideo.com/generate_204",
                ProbeService.YoutubeDohArguments(ProbeConstants.DohCloudflareUrl, ProbeConstants.DohCloudflareHost, ProbeConstants.DohCloudflareIp,
                    ProbeConstants.YoutubeVideoUrl, ""));

            // Причины и их человекочитаемые тексты.
            Eq("110 reason empty body text", "пустой ответ", ProbeText.DescribeReason(ProbeConstants.ReasonEmptyBody));
            Eq("110 reason http not 200 text", "ответ не HTTP 200", ProbeText.DescribeReason(ProbeConstants.ReasonHttpNot200));
            Eq("110 reason dns timeout text", "таймаут DNS", ProbeText.DescribeReason(ProbeConstants.ReasonDnsTimeout));
            Eq("110 reason partial text", "частично", ProbeText.DescribeReason(ProbeConstants.ReasonPartial));

            // Парсер %{http_code} %{size_download}.
            string code;
            long bytes;
            ProbeService.ParseHttpCodeAndSize("200 2888", out code, out bytes);
            Check("110 parse code and size", code == "200" && bytes == 2888, code + "/" + bytes);
            ProbeService.ParseHttpCodeAndSize("  \r\nnope\r\n200 0  \r\n", out code, out bytes);
            Check("110 parse code and zero size last line", code == "200" && bytes == 0, code + "/" + bytes);
            ProbeService.ParseHttpCodeAndSize("  \r\nnope\r\n200 123\r\n", out code, out bytes);
            Check("110 parse skips garbage lines", code == "200" && bytes == 123, code + "/" + bytes);
            ProbeService.ParseHttpCodeAndSize("200", out code, out bytes);
            Check("110 parse code without size", code == "200" && bytes == -1, code + "/" + bytes);
            ProbeService.ParseHttpCodeAndSize("404 0", out code, out bytes);
            Check("110 parse 404 zero size", code == "404" && bytes == 0, code + "/" + bytes);
            ProbeService.ParseHttpCodeAndSize("", out code, out bytes);
            Check("110 parse empty", code == "" && bytes == -1, "[" + code + "]/" + bytes);
            ProbeService.ParseHttpCodeAndSize("nope 12", out code, out bytes);
            Check("110 parse garbage", code == "" && bytes == -1, "[" + code + "]/" + bytes);
            ProbeService.ParseHttpCodeAndSize("200 abc", out code, out bytes);
            Check("110 parse bad size", code == "200" && bytes == -1, code + "/" + bytes);

            // Все три подпробы OK: сайт 200, превью 200 + непустое тело, видео 204.
            {
                string logDir = Path.Combine(tmp, "yt-all-ok");
                FakeProbeRunner runner = new FakeProbeRunner();
                runner.Handler = delegate (string a, int t)
                {
                    if (a.Contains("media.discordapp.net") || a.Contains("cdn.discordapp.com")) return FakeProbeRunner.Result(0, "200");
                    if (a.Contains("redirector.googlevideo.com")) return FakeProbeRunner.Result(0, "204", true, false, 150);
                    if (a.Contains("i.ytimg.com")) return FakeProbeRunner.Result(0, "200 2888", true, false, 190);
                    return FakeProbeRunner.Result(0, "200", true, false, 200);
                };
                FakeDiscordVoiceProbe voice = new FakeDiscordVoiceProbe();
                ProbeService svc = new ProbeService(logDir, runner, "C:\\fake\\curl.exe", 30000,
                    delegate { return ProbeFixtures.CheckedAt; }, voice);
                ProbeResults r = svc.Run();
                Check("110 yt all ok state", r.Youtube.State == "ok" && r.Youtube.Reason == "ok" &&
                    r.Youtube.Site.State == "ok" && r.Youtube.Preview.State == "ok" && r.Youtube.Video.State == "ok",
                    r.Youtube.State + "/" + r.Youtube.Reason);
                Check("110 yt all ok short text", r.Youtube.ShortText == "сайт 200, превью 200, видео 204", r.Youtube.ShortText);
                Check("110 yt all ok detail text", r.Youtube.DetailText == "сайт 200, превью 200, видео 204", r.Youtube.DetailText);
                Check("110 yt all ok preview bytes", r.Youtube.Preview.BodyBytes == 2888 && r.Youtube.Site.BodyBytes == -1 && r.Youtube.Video.BodyBytes == -1,
                    r.Youtube.Preview.BodyBytes + "/" + r.Youtube.Site.BodyBytes + "/" + r.Youtube.Video.BodyBytes);
                Check("110 yt all ok subprobe hosts", r.Youtube.Site.Host == "www.youtube.com" &&
                    r.Youtube.Preview.Host == "i.ytimg.com" && r.Youtube.Video.Host == "redirector.googlevideo.com",
                    r.Youtube.Site.Host + "|" + r.Youtube.Preview.Host + "|" + r.Youtube.Video.Host);
                Check("110 yt all ok log", File.ReadAllText(Path.Combine(logDir, "app.log"), Encoding.UTF8).Contains(
                    "YouTube=ok/ok (сайт 200, превью 200, видео 204) [путь=system, попыток=3]"));
                EqInt("110 yt all ok curl calls", 5, runner.Arguments.Count);
                Check("110 yt all ok per-probe limits", runner.Arguments[2].Contains("-m 8") &&
                    runner.Arguments[3].Contains("-m 6") && runner.Arguments[4].Contains("-m 6") &&
                    runner.Timeouts.Count == 5 && runner.Timeouts.All(t => t > 0 && t <= 30000),
                    string.Join(" | ", runner.Arguments.ToArray()));
            }

            // Сайт OK + превью FAIL (пустое тело) -> не OK: partial, баннер жёлтый, замечание с хостом.
            {
                ProbeResults r = RunProbeCase(tmp, "110-preview-empty", delegate (string a)
                {
                    if (a.Contains("i.ytimg.com")) return FakeProbeRunner.Result(0, "200 0", true, false, 1200);
                    if (a.Contains("redirector.googlevideo.com")) return FakeProbeRunner.Result(0, "204");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("110 yt preview fail not ok", r.Youtube.State == "partial" && r.Youtube.Reason == "empty_body" &&
                    r.Youtube.Site.State == "ok" && r.Youtube.Preview.State == "failed" && r.Youtube.Video.State == "ok",
                    r.Youtube.State + "/" + r.Youtube.Reason);
                Check("110 yt preview fail short text", r.Youtube.ShortText == "сайт 200, превью: i.ytimg.com empty_body (200), видео 204", r.Youtube.ShortText);
                AppState s = VerdictBase();
                s.Probe = r;
                StatusVerdict v = VerdictOf(s);
                Check("110 yt preview fail verdict yellow", v.Color == StatusColor.Yellow && s.IconKind == TrayIconKind.YoutubeWarning, v.Color + "/" + s.IconKind);
                Check("110 yt preview fail description remark", v.Description.Contains("YouTube: частично — сайт 200, превью: i.ytimg.com — пустой ответ (200), видео 204"), v.Description);
                CheckRow row = CheckRowById(v, "youtube");
                Check("110 yt preview fail row warn", row.Mark == CheckMark.Warn && row.Status.Contains("частично") && row.Status.Contains("пустой ответ"),
                    row.Mark + "|" + row.Status);
                Check("110 yt preview fail row title", row.Title == "YouTube (сайт, превью, видео)", row.Title);
            }

            // Превью 2xx, но не 200 (204/302) -> http_not_200; 4xx/5xx -> limited.
            {
                ProbeResults r = RunProbeCase(tmp, "110-preview-204", delegate (string a)
                {
                    if (a.Contains("i.ytimg.com")) return FakeProbeRunner.Result(0, "204 0");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("110 yt preview 204 partial", r.Youtube.State == "partial" && r.Youtube.Reason == "http_not_200" &&
                    r.Youtube.Preview.State == "failed" && r.Youtube.Preview.HttpCode == "204", r.Youtube.State + "/" + r.Youtube.Reason);
            }
            {
                ProbeResults r = RunProbeCase(tmp, "110-preview-500", delegate (string a)
                {
                    if (a.Contains("i.ytimg.com")) return FakeProbeRunner.Result(0, "500 0");
                    return FakeProbeRunner.Result(0, "200");
                });
                Check("110 yt preview 500 partial limited", r.Youtube.State == "partial" && r.Youtube.Reason == "http_5xx" &&
                    r.Youtube.Preview.State == "limited" && r.Youtube.Preview.HttpCode == "500", r.Youtube.State + "/" + r.Youtube.Reason);
            }

            // Голос: ошибка пробника не ломает проверки и пишется в лог как error/internal_error.
            {
                string logDir = Path.Combine(tmp, "110-voice-throws");
                FakeProbeRunner runner = new FakeProbeRunner();
                FakeDiscordVoiceProbe voice = new FakeDiscordVoiceProbe();
                voice.Handler = delegate (int t) { throw new InvalidOperationException("voice boom"); };
                ProbeService svc = new ProbeService(logDir, runner, "C:\\fake\\curl.exe", 30000,
                    delegate { return ProbeFixtures.CheckedAt; }, voice);
                ProbeResults r = svc.Run();
                Check("110 voice throws -> error", r.Voice != null && r.Voice.State == "error" && r.Voice.Reason == "internal_error" &&
                    !r.Voice.UdpChecked, r.Voice == null ? "null" : r.Voice.State + "/" + r.Voice.Reason);
                Check("110 voice throws probe unaffected", r.Completed && r.Discord.State == "ok" && r.Youtube.State == "ok",
                    r.Discord.State + "/" + r.Youtube.State);
                string log = File.ReadAllText(Path.Combine(logDir, "app.log"), Encoding.UTF8);
                Check("110 voice throws log", log.Contains("голос=error/internal_error (") && log.Contains("UDP не проверяется)"), log);
                Check("110 voice budget bounded", voice.Calls == 1 && voice.Timeouts[0] > 0 && voice.Timeouts[0] <= 5000,
                    string.Join("/", voice.Timeouts.ConvertAll(x => x.ToString()).ToArray()));
            }

            // Голос partial пишется в лог с причиной и не влияет на состояние Discord/YouTube.
            {
                string logDir = Path.Combine(tmp, "110-voice-partial-log");
                FakeProbeRunner runner = new FakeProbeRunner();
                FakeDiscordVoiceProbe voice = new FakeDiscordVoiceProbe();
                voice.Handler = delegate (int t) { return ProbeFixtures.VoicePartial(); };
                ProbeService svc = new ProbeService(logDir, runner, "C:\\fake\\curl.exe", 30000,
                    delegate { return ProbeFixtures.CheckedAt; }, voice);
                ProbeResults r = svc.Run();
                Check("110 voice partial log", File.ReadAllText(Path.Combine(logDir, "app.log"), Encoding.UTF8).Contains(
                    "голос=partial/timeout (DNS discord.media OK (1), TCP 4/5 [2083 timeout], UDP не проверяется)"));
                Check("110 voice partial does not change probe states", r.Discord.State == "ok" && r.Youtube.State == "ok" && r.Voice.State == "partial",
                    r.Discord.State + "/" + r.Youtube.State + "/" + r.Voice.State);
                AppState s = VerdictBase();
                s.Probe = r;
                StatusVerdict v = VerdictOf(s);
                Check("110 voice partial verdict stays green", v.Color == StatusColor.Green && s.IconKind == TrayIconKind.Running, v.Color + "/" + s.IconKind);
                Check("110 voice partial verdict description unchanged", v.Description == "Bypass запущен из трея · ALT 2 · Discord-медиа OK · YouTube OK", v.Description);
            }

            // BusySkipped / InternalError заполняют голос.
            {
                ProbeResults b = ProbeResults.BusySkipped();
                Check("110 busy voice error busy", b.Voice != null && b.Voice.State == "error" && b.Voice.Reason == "busy" && b.OverallError == "busy");
                ProbeResults e = ProbeResults.InternalError("boom");
                Check("110 internal voice error", e.Voice != null && e.Voice.State == "error" && e.Voice.Reason == "internal_error" &&
                    e.OverallError == "boom" && e.Completed, e.OverallError);
            }
        }

        // ================================================================ 1.1.0: голос Discord

        private static void TestV110Voice(string tmp)
        {
            // Константы и состав портов (сверено с ALT4).
            Eq("110 voice host", "discord.media", ProbeConstants.DiscordVoiceHost);
            Eq("110 voice ports", "2053,2083,2087,2096,8443", string.Join(",", ProbeConstants.DiscordVoicePorts.Select(p => p.ToString()).ToArray()));
            EqInt("110 voice max time", 5000, ProbeConstants.DiscordVoiceMaxTimeMs);
            EqInt("110 voice dns timeout", 1500, ProbeConstants.DiscordVoiceDnsTimeoutMs);
            EqInt("110 voice port timeout", 1000, ProbeConstants.DiscordVoicePortTimeoutMs);
            EqInt("110 watchdog probe limit", 20000, ProbeConstants.WatchdogProbeLimitMs);

            // OK: все 5 портов.
            DiscordVoiceStatus ok = ProbeFixtures.VoiceOk();
            Check("110 voice ok state", ok.State == "ok" && ok.Reason == "ok" && ok.DnsResolved && ok.OkCount == 5 && ok.TotalCount == 5 &&
                !ok.UdpChecked && ok.FailedPortsText == "", ok.State + "/" + ok.Reason + " " + ok.OkCount + "/" + ok.TotalCount);
            Eq("110 voice ok dns summary", "DNS discord.media OK (1)", ok.DnsSummary);
            Eq("110 voice ok tcp summary", "TCP 5/5", ok.TcpSummary);
            Eq("110 voice ok open ports", "2053, 2083, 2087, 2096, 8443", ok.OpenPortsText);
            Eq("110 voice ok problem", "ok", ok.ProblemText);
            Eq("110 voice ok log", "ok/ok (DNS discord.media OK (1), TCP 5/5, UDP не проверяется)", ok.LogSummary);

            // Partial: 4 из 5, таймаут 2083.
            DiscordVoiceStatus part = ProbeFixtures.VoicePartial();
            Check("110 voice partial state", part.State == "partial" && part.Reason == "timeout" && part.OkCount == 4 && part.TotalCount == 5 &&
                !part.UdpChecked, part.State + "/" + part.Reason + " " + part.OkCount);
            Eq("110 voice partial failed ports", "2083 timeout", part.FailedPortsText);
            Eq("110 voice partial problem", "частично (TCP 4/5: 2083 timeout)", part.ProblemText);
            Check("110 voice partial log", part.LogSummary.Contains("partial/timeout") && part.LogSummary.Contains("TCP 4/5 [2083 timeout]") &&
                part.LogSummary.Contains("UDP не проверяется"), part.LogSummary);

            // Failed: все порты refused.
            DiscordVoiceStatus refused = ProbeFixtures.VoiceFailed(ProbeConstants.ReasonRefused);
            Check("110 voice refused state", refused.State == "failed" && refused.Reason == "refused" && refused.OkCount == 0 && refused.DnsResolved,
                refused.State + "/" + refused.Reason);
            Check("110 voice refused problem", refused.ProblemText.StartsWith("не отвечает (") && refused.ProblemText.Contains("2053 refused"), refused.ProblemText);
            Check("110 voice refused log", refused.LogSummary.StartsWith("failed/refused (") && refused.LogSummary.Contains("TCP 0/5 [2053 refused"), refused.LogSummary);

            // Приоритет причины: timeout важнее refused.
            List<DiscordVoicePortResult> mixedPorts = new List<DiscordVoicePortResult>();
            foreach (int port in new int[] { 2053, 2083, 2087, 2096, 8443 })
            {
                string reason = port == 8443 ? ProbeConstants.ReasonRefused : (port == 2053 ? ProbeConstants.ReasonTimeout : ProbeConstants.ReasonOk);
                mixedPorts.Add(new DiscordVoicePortResult { Port = port, Ok = reason == ProbeConstants.ReasonOk, State = reason == ProbeConstants.ReasonOk ? "ok" : reason, Reason = reason, ElapsedMs = 10 });
            }
            DiscordVoiceStatus mixed = DiscordVoiceClassifier.Classify(true, "", new List<string> { "1.2.3.4" }, mixedPorts, 100, "");
            Check("110 voice partial timeout priority", mixed.State == "partial" && mixed.Reason == "timeout" &&
                mixed.FailedPortsText == "2053 timeout, 8443 refused", mixed.State + "/" + mixed.Reason + " " + mixed.FailedPortsText);

            // DNS не разрешился.
            DiscordVoiceStatus dnsFail = ProbeFixtures.VoiceFailedDns();
            Check("110 voice dns fail state", dnsFail.State == "failed" && dnsFail.Reason == "dns" && !dnsFail.DnsResolved &&
                dnsFail.OkCount == 0 && !dnsFail.UdpChecked, dnsFail.State + "/" + dnsFail.Reason);
            Eq("110 voice dns fail dns summary", "DNS discord.media: DNS не разрешился", dnsFail.DnsSummary);
            Eq("110 voice dns fail problem", "DNS discord.media: DNS не разрешился", dnsFail.ProblemText);
            Check("110 voice dns fail log", dnsFail.LogSummary == "failed/dns (DNS discord.media: DNS не разрешился, TCP не проверялся, UDP не проверяется)", dnsFail.LogSummary);

            // DNS timeout и внутренняя ошибка.
            DiscordVoiceStatus dnsTimeout = ProbeFixtures.VoiceFailedDns(ProbeConstants.ReasonDnsTimeout);
            Check("110 voice dns timeout", dnsTimeout.State == "failed" && dnsTimeout.Reason == "dns_timeout" &&
                dnsTimeout.DnsSummary.Contains("таймаут DNS"), dnsTimeout.DnsSummary);
            DiscordVoiceStatus err = DiscordVoiceClassifier.Classify(true, "", new List<string> { "1.2.3.4" }, mixedPorts, 50, "boom");
            Check("110 voice internal error", err.State == "error" && err.Reason == "internal_error" && err.ProblemText.Contains("ошибка проверки"), err.State + "/" + err.Reason + " " + err.ProblemText);
            DiscordVoiceStatus empty = DiscordVoiceClassifier.Classify(true, "", new List<string>(), new List<DiscordVoicePortResult>(), 10, "");
            Check("110 voice no ports failed", empty.State == "failed" && empty.Reason == "internal_error" && empty.TotalCount == 0, empty.State + "/" + empty.Reason);

            // Not checked summary.
            DiscordVoiceStatus none = new DiscordVoiceStatus();
            Check("110 voice not checked", none.State == "" && !none.UdpChecked && none.DnsSummary == "DNS discord.media не проверялся" &&
                none.TcpSummary == "TCP не проверялся" && none.LogSummary.Contains("not_checked/not_checked") &&
                none.LogSummary.Contains("UDP не проверяется"), none.LogSummary);

            // Строка статуса «Discord-голос» для всех состояний + hint + вердикт не меняется.
            {
                AppState s = VerdictBase();
                s.Probe.Voice = ok;
                StatusVerdict v = VerdictOf(s);
                CheckRow row = CheckRowById(v, "discordVoice");
                Eq("110 voice row title", "Discord-голос", row.Title);
                Eq("110 voice row ok", "OK · DNS discord.media OK (1) · TCP 5/5 · UDP не проверяется · 0.1 с", row.Status);
                Check("110 voice row ok mark", row.Mark == CheckMark.Ok);
                Check("110 voice row hint", row.Hint.Contains("UDP не проверяется") && row.Hint.Contains("2053, 2083, 2087, 2096, 8443") &&
                    row.Hint.Contains("не влияет"), row.Hint);
            }
            {
                AppState s = VerdictBase();
                s.Probe.Voice = part;
                StatusVerdict v = VerdictOf(s);
                CheckRow row = CheckRowById(v, "discordVoice");
                Eq("110 voice row partial", "частично · TCP 4/5: 2083 timeout · UDP не проверяется · 1.1 с", row.Status);
                Check("110 voice row partial warn", row.Mark == CheckMark.Warn);
                Check("110 voice partial verdict still green", v.Color == StatusColor.Green && s.IconKind == TrayIconKind.Running &&
                    v.Description == "Bypass запущен из трея · ALT 2 · Discord-медиа OK · YouTube OK", v.Color + "/" + v.Description);
            }
            {
                AppState s = VerdictBase();
                s.Probe.Voice = ProbeFixtures.VoiceFailed();
                StatusVerdict v = VerdictOf(s);
                CheckRow row = CheckRowById(v, "discordVoice");
                Eq("110 voice row failed tcp", "не отвечает: TCP 0/5 (2053 timeout, 2083 timeout, 2087 timeout, 2096 timeout, 8443 timeout) · UDP не проверяется · 5.0 с", row.Status);
                Check("110 voice row failed tcp mark", row.Mark == CheckMark.Fail);
                Check("110 voice failed tcp verdict still green", v.Color == StatusColor.Green && s.IconKind == TrayIconKind.Running, v.Color + "/" + s.IconKind);
            }
            {
                AppState s = VerdictBase();
                s.Probe.Voice = dnsFail;
                StatusVerdict v = VerdictOf(s);
                CheckRow row = CheckRowById(v, "discordVoice");
                Eq("110 voice row failed dns", "не отвечает: DNS discord.media — DNS не разрешился · UDP не проверяется · 0.0 с", row.Status);
                Check("110 voice row failed dns mark", row.Mark == CheckMark.Fail);
                Check("110 voice failed dns verdict still green", v.Color == StatusColor.Green, v.Color.ToString());
            }
            {
                AppState s = VerdictBase();
                s.Probe.Voice = err;
                StatusVerdict v = VerdictOf(s);
                CheckRow row = CheckRowById(v, "discordVoice");
                Eq("110 voice row error", "ошибка: внутренняя ошибка проверки · UDP не проверяется", row.Status);
                Check("110 voice row error mark", row.Mark == CheckMark.Fail);
                Check("110 voice error verdict still green", v.Color == StatusColor.Green, v.Color.ToString());
            }
            {
                // Голос не проверялся — строка есть, но вердикт зелёный.
                AppState s = VerdictBase();
                s.Probe.Voice = null;
                StatusVerdict v = VerdictOf(s);
                Check("110 voice null row fail mark", CheckRowById(v, "discordVoice").Mark == CheckMark.Fail &&
                    CheckRowById(v, "discordVoice").Status.Contains("UDP не проверяется"), CheckRowById(v, "discordVoice").Status);
                Check("110 voice null verdict stays green", v.Color == StatusColor.Green, v.Color.ToString());
            }
        }

        // ================================================================ 1.1.0: watchdog (машина состояний, Discord-медиа + голос)

        private static void TestV110Watchdog(string tmp)
        {
            DateTime t0 = new DateTime(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);

            // Константы и значения по умолчанию.
            Eq("110 wd default interval", TimeSpan.FromMinutes(7), DiscordWatchdog.DefaultInterval);
            Eq("110 wd network gap", TimeSpan.FromSeconds(30), DiscordWatchdog.NetworkChangeMinGap);
            Eq("110 wd alert cooldown", TimeSpan.FromMinutes(30), DiscordWatchdog.AlertCooldown);
            DiscordWatchdog wd = new DiscordWatchdog();
            Check("110 wd default off", !wd.Enabled && wd.Interval == DiscordWatchdog.DefaultInterval && wd.LastCheckUtc == null &&
                wd.LastAlertUtc == null && wd.LastNetworkSignature == "" && wd.Decide(t0, "net1", true) == DiscordWatchdogDue.None);
            Eq("110 wd custom interval", TimeSpan.FromMinutes(1), new DiscordWatchdog(TimeSpan.FromMinutes(1)).Interval);
            Eq("110 wd bad interval fallback", DiscordWatchdog.DefaultInterval, new DiscordWatchdog(TimeSpan.Zero).Interval);

            // Disabled: ничего не решает.
            wd.Configure(false, t0, "net1");
            Check("110 wd disabled configure", !wd.Enabled && wd.Decide(t0.AddHours(1), "net1", true) == DiscordWatchdogDue.None);

            // Включение: только запоминает точку отсчёта, первая проверка через 7 минут.
            wd.Configure(true, t0, "net1");
            Check("110 wd enable primes", wd.Enabled && wd.LastCheckUtc == t0 && wd.LastNetworkSignature == "net1" && wd.LastAlertUtc == null);
            Check("110 wd before interval none", wd.Decide(t0.AddMinutes(6).AddSeconds(59), "net1", true) == DiscordWatchdogDue.None);
            Check("110 wd bypass not live none", wd.Decide(t0.AddMinutes(7), "net1", false) == DiscordWatchdogDue.None);
            Check("110 wd timer at 7 min", wd.Decide(t0.AddMinutes(7), "net1", true) == DiscordWatchdogDue.Timer);
            wd.RecordCheck(t0.AddMinutes(7), "net1");
            Check("110 wd after record check none", wd.Decide(t0.AddMinutes(13), "net1", true) == DiscordWatchdogDue.None &&
                wd.Decide(t0.AddMinutes(14), "net1", true) == DiscordWatchdogDue.Timer);

            // Смена сети: не чаще раза в 30 с; иначе ждём таймер.
            wd.RecordCheck(t0, "net1");
            Check("110 wd network change gap blocks", wd.Decide(t0.AddSeconds(29), "net2", true) == DiscordWatchdogDue.None);
            Check("110 wd network change at 30s", wd.Decide(t0.AddSeconds(30), "net2", true) == DiscordWatchdogDue.NetworkChanged);
            wd.RecordCheck(t0.AddSeconds(30), "net2");
            Check("110 wd network change recorded", wd.LastNetworkSignature == "net2" && wd.LastCheckUtc == t0.AddSeconds(30));
            Check("110 wd same network after record none", wd.Decide(t0.AddSeconds(60), "net2", true) == DiscordWatchdogDue.None);
            Check("110 wd empty previous signature no network event", new DiscordWatchdog().Let(delegate (DiscordWatchdog w)
            {
                w.Configure(true, t0, "");
                w.RecordCheck(t0, "");
                return w.Decide(t0.AddSeconds(40), "net3", true) == DiscordWatchdogDue.None;
            }));
            Check("110 wd empty new signature no network event", wd.Decide(t0.AddSeconds(40), "", true) == DiscordWatchdogDue.None);

            // Уведомления: не чаще раза в 30 минут.
            Check("110 wd notify first", wd.ShouldNotify(t0));
            wd.RecordAlert(t0);
            Check("110 wd notify cooldown", !wd.ShouldNotify(t0.AddMinutes(29).AddSeconds(59)));
            Check("110 wd notify after cooldown", wd.ShouldNotify(t0.AddMinutes(30)));
            wd.RecordAlert(t0.AddMinutes(30));
            Check("110 wd notify cooldown restarts", !wd.ShouldNotify(t0.AddMinutes(59)) && wd.ShouldNotify(t0.AddMinutes(60)));

            // Выключение сбрасывает состояние; повторное включение — новая точка отсчёта и сброс cooldown.
            wd.Configure(false, t0.AddHours(1), "net9");
            Check("110 wd disable resets", !wd.Enabled && wd.LastNetworkSignature == "" && wd.Decide(t0.AddHours(2), "net9", true) == DiscordWatchdogDue.None);
            wd.Configure(true, t0.AddHours(2), "net9");
            Check("110 wd re-enable resets alert and time", wd.Enabled && wd.LastAlertUtc == null && wd.LastCheckUtc == t0.AddHours(2) &&
                wd.LastNetworkSignature == "net9" && wd.Decide(t0.AddHours(2).AddMinutes(6), "net9", true) == DiscordWatchdogDue.None &&
                wd.Decide(t0.AddHours(2).AddMinutes(7), "net9", true) == DiscordWatchdogDue.Timer);

            // Результат проверки: unhealthy, причины и строка для уведомления.
            DiscordWatchdogResult healthy = FakeDiscordWatchdogProbe.Healthy();
            Check("110 wd result healthy", healthy.IsHealthy && healthy.ReasonSummary == "ok", healthy.ReasonSummary);
            DiscordWatchdogResult mediaDown = FakeDiscordWatchdogProbe.MediaDown();
            Check("110 wd result media down", !mediaDown.IsHealthy && mediaDown.ReasonSummary.Contains("Discord-медиа failed (таймаут)") &&
                !mediaDown.ReasonSummary.Contains("Discord-голос"), mediaDown.ReasonSummary);
            DiscordWatchdogResult voiceDown = FakeDiscordWatchdogProbe.VoiceDown();
            Check("110 wd result voice down", !voiceDown.IsHealthy && voiceDown.ReasonSummary.Contains("Discord-голос не отвечает"),
                voiceDown.ReasonSummary);
            ProbeResults discordPartial = ProbeFixtures.DiscordPartial();
            DiscordWatchdogResult partial = DiscordWatchdogResult.Create(discordPartial.Discord, ProbeFixtures.VoiceOk());
            Check("110 wd result partial media", !partial.IsHealthy && partial.ReasonSummary.Contains("Discord-медиа частично") &&
                partial.ReasonSummary.Contains("HTTP 421"), partial.ReasonSummary);
            DiscordWatchdogResult both = DiscordWatchdogResult.Create(discordPartial.Discord, ProbeFixtures.VoiceFailed());
            Check("110 wd result both problems", !both.IsHealthy && both.ReasonSummary.Contains("Discord-медиа частично") &&
                both.ReasonSummary.Contains("Discord-голос не отвечает"), both.ReasonSummary);
            DiscordWatchdogResult voiceDns = DiscordWatchdogResult.Create(ProbeFixtures.Discord("200", "200"), ProbeFixtures.VoiceFailedDns());
            Check("110 wd result voice dns", !voiceDns.IsHealthy && voiceDns.ReasonSummary.Contains("Discord-голос DNS discord.media"), voiceDns.ReasonSummary);
            DiscordWatchdogResult nulls = DiscordWatchdogResult.Create(null, null);
            Check("110 wd result nulls unhealthy", !nulls.IsHealthy && nulls.ReasonSummary.Length > 0, nulls.ReasonSummary);

            // Лёгкая проверка RunDiscordOnly: только Discord-медиа (2 curl) + голос, без YouTube и без строки «Проверки:».
            {
                string logDir = Path.Combine(tmp, "wd-discord-only");
                FakeProbeRunner runner = new FakeProbeRunner();
                FakeDiscordVoiceProbe voice = new FakeDiscordVoiceProbe();
                ProbeService svc = new ProbeService(logDir, runner, "C:\\fake\\curl.exe", 30000,
                    delegate { return ProbeFixtures.CheckedAt; }, voice);
                DiscordWatchdogResult r = svc.RunDiscordOnly();
                Check("110 wd discord only healthy", r.IsHealthy && r.Discord.State == "ok" && r.Voice.State == "ok" && r.ReasonSummary == "ok",
                    r.ReasonSummary);
                EqInt("110 wd discord only curl calls", 2, runner.Arguments.Count);
                Check("110 wd discord only hosts", runner.Arguments[0].Contains("media.discordapp.net") && runner.Arguments[1].Contains("cdn.discordapp.com") &&
                    runner.Arguments.All(a => a.IndexOf("youtube", StringComparison.OrdinalIgnoreCase) < 0 &&
                        a.IndexOf("ytimg", StringComparison.OrdinalIgnoreCase) < 0 && a.IndexOf("googlevideo", StringComparison.OrdinalIgnoreCase) < 0),
                    string.Join(" | ", runner.Arguments.ToArray()));
                Check("110 wd discord only voice budget", voice.Calls == 1 && voice.Timeouts[0] > 0 && voice.Timeouts[0] <= 5000);
                string log = Path.Combine(logDir, "app.log");
                Check("110 wd discord only no probe log", !File.Exists(log) || !File.ReadAllText(log, Encoding.UTF8).Contains("Проверки:"),
                    File.Exists(log) ? File.ReadAllText(log, Encoding.UTF8) : "");
            }
            {
                // Медиа частично + голос не отвечает -> unhealthy с причинами.
                string logDir = Path.Combine(tmp, "wd-discord-only-bad");
                FakeProbeRunner runner = new FakeProbeRunner();
                runner.Handler = delegate (string a, int t)
                {
                    if (a.Contains("media.discordapp.net")) return FakeProbeRunner.Result(28, "000");
                    return FakeProbeRunner.Result(0, "200");
                };
                FakeDiscordVoiceProbe voice = new FakeDiscordVoiceProbe();
                voice.Handler = delegate (int t) { return ProbeFixtures.VoicePartial(); };
                ProbeService svc = new ProbeService(logDir, runner, "C:\\fake\\curl.exe", 30000,
                    delegate { return ProbeFixtures.CheckedAt; }, voice);
                DiscordWatchdogResult r = svc.RunDiscordOnly();
                Check("110 wd discord only bad", !r.IsHealthy && r.Discord.State == "partial" && r.Voice.State == "partial" &&
                    r.ReasonSummary.Contains("Discord-медиа частично") && r.ReasonSummary.Contains("Discord-голос частично"),
                    r.ReasonSummary);
            }
            {
                // SystemDiscordWatchdogProbe: свой бюджет, только Discord + голос, без строки «Проверки:».
                string logDir = Path.Combine(tmp, "wd-system-probe");
                FakeProbeRunner runner = new FakeProbeRunner();
                FakeDiscordVoiceProbe voice = new FakeDiscordVoiceProbe();
                SystemDiscordWatchdogProbe probe = new SystemDiscordWatchdogProbe(logDir, runner, "C:\\fake\\curl.exe", voice,
                    delegate { return ProbeFixtures.CheckedAt; });
                DiscordWatchdogResult r = probe.Check();
                Check("110 wd system probe healthy", r.IsHealthy && runner.Arguments.Count == 2 && voice.Calls == 1 &&
                    voice.Timeouts[0] <= 5000 && voice.Timeouts[0] > 0, r.ReasonSummary + " calls=" + runner.Arguments.Count);
                string log = Path.Combine(logDir, "app.log");
                Check("110 wd system probe no probe log", !File.Exists(log) || !File.ReadAllText(log, Encoding.UTF8).Contains("Проверки:"));
            }
        }

        // ================================================================ 1.1.0: settings.json (discordWatchdogEnabled)

        private static void TestV110Settings(string tmp)
        {
            // Default off + запись.
            string root = Path.Combine(tmp, "set-default");
            SettingsStore store = new SettingsStore(root);
            AppSettings def = new AppSettings();
            Check("110 settings default off", !def.DiscordWatchdogEnabled && !def.HadMissingLaunchSettings && def.AutostartWithWindows && def.AutoConnectOnStart);
            def.ZapretDir = "C:\\zapret";
            def.SelectedConfig = "general (ALT 2).bat";
            store.Save(def);
            string json = File.ReadAllText(store.FilePath, Encoding.UTF8);
            Check("110 settings save default writes false", json.Contains("\"discordWatchdogEnabled\":false"), json);
            bool corrupt;
            AppSettings loaded = store.Load(out corrupt);
            Check("110 settings load default off", !corrupt && loaded != null && !loaded.DiscordWatchdogEnabled &&
                !loaded.HadMissingLaunchSettings && loaded.ZapretDir == "C:\\zapret" && loaded.SelectedConfig == "general (ALT 2).bat");
            Check("110 settings key not in extras", !loaded.ExtraFields.ContainsKey("discordWatchdogEnabled"), string.Join(",", loaded.ExtraFields.Keys.ToArray()));

            // Включено + неизвестное поле сохраняется.
            loaded.DiscordWatchdogEnabled = true;
            loaded.ExtraFields["customFlag"] = "keep-me";
            store.Save(loaded);
            json = File.ReadAllText(store.FilePath, Encoding.UTF8);
            Check("110 settings save true and extra", json.Contains("\"discordWatchdogEnabled\":true") && json.Contains("customFlag") && json.Contains("keep-me"), json);
            AppSettings enabled = store.Load(out corrupt);
            Check("110 settings load true and extra", !corrupt && enabled.DiscordWatchdogEnabled && enabled.ExtraFields.ContainsKey("customFlag") &&
                Convert.ToString(enabled.ExtraFields["customFlag"]) == "keep-me", corrupt.ToString());

            // Старый файл без watchdog и без полей запуска: false, миграция запуска отмечена, чужие поля сохранены.
            string oldRoot = Path.Combine(tmp, "set-old");
            SettingsStore oldStore = new SettingsStore(oldRoot);
            Directory.CreateDirectory(Path.GetDirectoryName(oldStore.FilePath));
            File.WriteAllText(oldStore.FilePath,
                "{\"schema\":1,\"zapretDir\":\"C:\\\\zapret\",\"selectedConfig\":\"general.bat\",\"pinnedConfig\":\"\",\"mystery\":{\"a\":1}}",
                new UTF8Encoding(false));
            AppSettings old = oldStore.Load(out corrupt);
            Check("110 settings old file reads", !corrupt && old != null && !old.DiscordWatchdogEnabled && old.HadMissingLaunchSettings &&
                old.AutostartWithWindows && old.AutoConnectOnStart && old.ZapretDir == "C:\\zapret", corrupt.ToString());
            Check("110 settings old file keeps unknown", old.ExtraFields.ContainsKey("mystery") && !old.ExtraFields.ContainsKey("discordWatchdogEnabled"));
            oldStore.Save(old);
            string oldSaved = File.ReadAllText(oldStore.FilePath, Encoding.UTF8);
            Check("110 settings old file saved with watchdog false and mystery", oldSaved.Contains("\"discordWatchdogEnabled\":false") &&
                oldSaved.Contains("\"mystery\"") && oldSaved.Contains("\"autostartWithWindows\":true"), oldSaved);
            AppSettings oldAgain = oldStore.Load(out corrupt);
            Check("110 settings old file roundtrip", !corrupt && !oldAgain.DiscordWatchdogEnabled && !oldAgain.HadMissingLaunchSettings &&
                oldAgain.ExtraFields.ContainsKey("mystery"));

            // Старый файл с полями запуска, но без watchdog: false, миграция не нужна.
            string launchRoot = Path.Combine(tmp, "set-old-launch");
            SettingsStore launchStore = new SettingsStore(launchRoot);
            Directory.CreateDirectory(Path.GetDirectoryName(launchStore.FilePath));
            File.WriteAllText(launchStore.FilePath,
                "{\"schema\":1,\"zapretDir\":\"C:\\\\zapret\",\"selectedConfig\":\"general.bat\",\"pinnedConfig\":\"\",\"autostartWithWindows\":true,\"autoConnectOnStart\":false,\"keepMe\":\"x\"}",
                new UTF8Encoding(false));
            AppSettings launch = launchStore.Load(out corrupt);
            Check("110 settings old launch no migration", !corrupt && launch != null && !launch.DiscordWatchdogEnabled &&
                !launch.HadMissingLaunchSettings && launch.AutostartWithWindows && !launch.AutoConnectOnStart &&
                launch.ExtraFields.ContainsKey("keepMe"), corrupt.ToString());

            // Watchdog не влияет на HadMissingLaunchSettings.
            string wdRoot = Path.Combine(tmp, "set-wd-old");
            SettingsStore wdStore = new SettingsStore(wdRoot);
            Directory.CreateDirectory(Path.GetDirectoryName(wdStore.FilePath));
            File.WriteAllText(wdStore.FilePath,
                "{\"schema\":1,\"zapretDir\":\"C:\\\\zapret\",\"selectedConfig\":\"general.bat\",\"discordWatchdogEnabled\":true}",
                new UTF8Encoding(false));
            AppSettings wdOld = wdStore.Load(out corrupt);
            Check("110 settings watchdog true on old file", !corrupt && wdOld != null && wdOld.DiscordWatchdogEnabled && wdOld.HadMissingLaunchSettings,
                corrupt + "/" + (wdOld == null ? "null" : wdOld.HadMissingLaunchSettings.ToString()));

            // Неверный тип ключа -> файл повреждён и отложен в .bad.
            string badRoot = Path.Combine(tmp, "set-bad");
            SettingsStore badStore = new SettingsStore(badRoot);
            Directory.CreateDirectory(Path.GetDirectoryName(badStore.FilePath));
            File.WriteAllText(badStore.FilePath,
                "{\"schema\":1,\"zapretDir\":\"C:\\\\zapret\",\"selectedConfig\":\"general.bat\",\"discordWatchdogEnabled\":\"yes\"}",
                new UTF8Encoding(false));
            AppSettings bad = badStore.Load(out corrupt);
            Check("110 settings bad watchdog type corrupt", corrupt && bad == null && File.Exists(badStore.BadFilePath));
        }

        // ================================================================ 1.1.0: контроллер — opt-in watchdog

        private static DateTime MakeLiveManual(Harness h, DateTime start)
        {
            h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 500, start));
            ActiveRun run = new ActiveRun();
            run.Config = "general (ALT 2).bat";
            run.Source = "manual";
            run.StartedAtUtc = start;
            ActiveProcessInfo pi = new ActiveProcessInfo();
            pi.Name = "winws2.exe";
            pi.Pid = 500;
            pi.StartTimeUtc = start;
            run.Processes.Add(pi);
            h.Active.Save(run);
            return start;
        }

        private static bool WaitWatchdogDone(AppController c, int timeoutMs = 5000)
        {
            Stopwatch sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                if (!c.IsDiscordWatchdogChecking) return true;
                Thread.Sleep(5);
            }
            return !c.IsDiscordWatchdogChecking;
        }

        private static void TestV110Controller(string tmp)
        {
            DateTime startUtc = new DateTime(2026, 12, 21, 9, 30, 0, DateTimeKind.Utc);

            // 1. По умолчанию выключен: тик ничего не делает, фоновых проверок и GitHub нет.
            {
                DateTime now = new DateTime(2026, 12, 21, 10, 0, 0, DateTimeKind.Utc);
                Harness h = new Harness(tmp, "wd-off");
                h.SaveSettings("general (ALT 2).bat");
                MakeLiveManual(h, startUtc);
                h.AutoRunProbe = false;
                h.Clock = delegate { return now; };
                AppController c = h.MakeController();
                c.RefreshNow();
                Check("110 ctrl wd default off", !c.State.DiscordWatchdogEnabled && !c.Watchdog.Enabled && c.State.CanToggleDiscordWatchdog,
                    c.State.DiscordWatchdogEnabled + "/" + c.State.CanToggleDiscordWatchdog);
                now = now.AddMinutes(30);
                Check("110 ctrl wd off tick none", c.TickDiscordWatchdog() == DiscordWatchdogDue.None && h.Watchdog.Calls == 0 &&
                    h.Updates.Calls == 0 && h.Probe.Calls == 0 && h.Engine.Calls.Count == 0,
                    "wd=" + h.Watchdog.Calls + " upd=" + h.Updates.Calls + " probe=" + h.Probe.Calls);
                string settingsText = File.Exists(h.Settings.FilePath) ? File.ReadAllText(h.Settings.FilePath, Encoding.UTF8) : "";
                Check("110 ctrl wd default settings false", settingsText.Contains("\"discordWatchdogEnabled\":false"), settingsText);
            }

            // 2. Включение, таймер 7 минут, healthy -> без уведомления, лог с причиной/временем/действием.
            {
                DateTime now = new DateTime(2026, 12, 21, 10, 0, 0, DateTimeKind.Utc);
                Harness h = new Harness(tmp, "wd-timer");
                h.SaveSettings("general (ALT 2).bat");
                MakeLiveManual(h, startUtc);
                h.AutoRunProbe = false;
                h.Clock = delegate { return now; };
                AppController c = h.MakeController();
                c.RefreshNow();
                Check("110 ctrl live manual before enable", c.State.BypassKind == BypassKind.RunningManual,
                    c.State.BypassKind.ToString());
                int alerts = 0;
                DiscordWatchdogAlertEventArgs lastArgs = null;
                c.DiscordWatchdogAlert += delegate (object s, DiscordWatchdogAlertEventArgs e) { alerts++; lastArgs = e; };

                Check("110 ctrl enable watchdog", c.TrySetDiscordWatchdog(true) && c.State.DiscordWatchdogEnabled && c.Watchdog.Enabled);
                string settingsText = File.ReadAllText(h.Settings.FilePath, Encoding.UTF8);
                Check("110 ctrl enable persists", settingsText.Contains("\"discordWatchdogEnabled\":true"), settingsText);
                string log = ReadAppLog(h.LogDir);
                Check("110 ctrl enable log", log.Contains("Watchdog Discord: включён") && log.Contains("автоперезапуска нет"), log);

                // Сразу после включения и до 7 минут — тишина.
                now = now.AddMinutes(6).AddSeconds(59);
                Check("110 ctrl wd before 7 min none", c.TickDiscordWatchdog() == DiscordWatchdogDue.None && h.Watchdog.Calls == 0 && alerts == 0);

                // Ровно 7 минут — фоновая проверка Discord-медиа и голоса.
                now = now.AddSeconds(1);
                DiscordWatchdogDue due = c.TickDiscordWatchdog();
                Check("110 ctrl wd timer fires", due == DiscordWatchdogDue.Timer, due.ToString());
                Check("110 ctrl wd finishes", WaitWatchdogDone(c));
                Check("110 ctrl wd healthy check", h.Watchdog.Calls == 1 && alerts == 0 && h.Updates.Calls == 0 && h.Probe.Calls == 0 &&
                    h.Engine.Calls.Count == 0, "wd=" + h.Watchdog.Calls + " alerts=" + alerts + " upd=" + h.Updates.Calls +
                    " probe=" + h.Probe.Calls + " eng=" + h.Engine.Calls.Count);
                log = ReadAppLog(h.LogDir);
                string expectedTime = now.ToLocalTime().ToString("HH:mm:ss");
                Check("110 ctrl wd healthy log", log.Contains("Watchdog Discord: время=" + expectedTime + "; повод=таймер 7 мин; результат=ok; причина=ok; действие=не требуется"),
                    log);
                Check("110 ctrl wd healthy state untouched", c.State.BypassKind == BypassKind.RunningManual && c.State.SelectedConfig == "general (ALT 2).bat");
            }

            // 3. Проблема -> уведомление, cooldown 30 минут, повтор; автоперезапуска и смены ALT нет.
            {
                DateTime now = new DateTime(2026, 12, 21, 11, 0, 0, DateTimeKind.Utc);
                Harness h = new Harness(tmp, "wd-alert");
                h.SaveSettings("general (ALT 2).bat");
                MakeLiveManual(h, startUtc);
                h.AutoRunProbe = false;
                h.Clock = delegate { return now; };
                h.Watchdog.Handler = delegate { return FakeDiscordWatchdogProbe.MediaDown(); };
                AppController c = h.MakeController();
                c.RefreshNow();
                int alerts = 0;
                DiscordWatchdogAlertEventArgs lastArgs = null;
                c.DiscordWatchdogAlert += delegate (object s, DiscordWatchdogAlertEventArgs e) { alerts++; lastArgs = e; };
                Check("110 ctrl alert enable", c.TrySetDiscordWatchdog(true));
                now = now.AddMinutes(7);
                Check("110 ctrl alert tick", c.TickDiscordWatchdog() == DiscordWatchdogDue.Timer);
                Check("110 ctrl alert wait", WaitWatchdogDone(c));
                Check("110 ctrl alert fired", alerts == 1 && lastArgs != null &&
                    lastArgs.Reason.Contains("Discord-медиа failed (таймаут)") &&
                    lastArgs.ActionText == Strings.DiscordWatchdogActionAlert && lastArgs.DueReason == Strings.DiscordWatchdogDueTimer,
                    alerts + "|" + (lastArgs == null ? "null" : lastArgs.Reason + "|" + lastArgs.ActionText + "|" + lastArgs.DueReason));
                Check("110 ctrl alert no auto restart", h.Engine.Calls.Count == 0 && c.State.SelectedConfig == "general (ALT 2).bat" &&
                    c.State.BypassKind == BypassKind.RunningManual && h.Watchdog.Calls == 1,
                    "eng=" + h.Engine.Calls.Count + " calls=" + h.Watchdog.Calls);
                string log = ReadAppLog(h.LogDir);
                Check("110 ctrl alert log", log.Contains("результат=проблема") && log.Contains("причина=Discord-медиа failed (таймаут)") &&
                    log.Contains("действие=уведомление в трее: предложено вручную запустить автоподбор или перезапустить обход; автоматических действий нет") &&
                    log.Contains("повод=таймер 7 мин"), log);
                DateTime alertAt = now;

                // Через 7 минут снова проблема -> проверка идёт, но уведомление подавлено cooldown'ом.
                now = alertAt.AddMinutes(7);
                Check("110 ctrl cooldown tick", c.TickDiscordWatchdog() == DiscordWatchdogDue.Timer && WaitWatchdogDone(c) &&
                    h.Watchdog.Calls == 2 && alerts == 1, "calls=" + h.Watchdog.Calls + " alerts=" + alerts);
                Check("110 ctrl cooldown log", ReadAppLog(h.LogDir).Contains("действие=уведомление подавлено (повтор не чаще раза в 30 минут)"));

                // Ровно через 30 минут после первого уведомления -> снова уведомление.
                now = alertAt.AddMinutes(30);
                Check("110 ctrl second alert tick", c.TickDiscordWatchdog() == DiscordWatchdogDue.Timer && WaitWatchdogDone(c) &&
                    h.Watchdog.Calls == 3 && alerts == 2, "calls=" + h.Watchdog.Calls + " alerts=" + alerts);
                Check("110 ctrl still no auto restart", h.Engine.Calls.Count == 0);
            }

            // 4. Закреплённый ALT: уведомление с «закреплённый ALT не меняется», ALT и настройки не тронуты.
            {
                DateTime now = new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);
                Harness h = new Harness(tmp, "wd-pinned");
                AppSettings s = new AppSettings();
                s.ZapretDir = h.ZapretDir;
                s.SelectedConfig = "general (ALT 2).bat";
                s.PinnedConfig = "general (ALT 2).bat";
                h.Settings.Save(s);
                MakeLiveManual(h, startUtc);
                h.AutoRunProbe = false;
                h.Clock = delegate { return now; };
                h.Watchdog.Handler = delegate { return FakeDiscordWatchdogProbe.VoiceDown(); };
                AppController c = h.MakeController();
                c.RefreshNow();
                DiscordWatchdogAlertEventArgs lastArgs = null;
                int alerts = 0;
                c.DiscordWatchdogAlert += delegate (object st, DiscordWatchdogAlertEventArgs e) { alerts++; lastArgs = e; };
                Check("110 ctrl pinned enable", c.TrySetDiscordWatchdog(true));
                now = now.AddMinutes(7);
                Check("110 ctrl pinned tick", c.TickDiscordWatchdog() == DiscordWatchdogDue.Timer && WaitWatchdogDone(c));
                Check("110 ctrl pinned alert", alerts == 1 && lastArgs != null &&
                    lastArgs.ActionText == Strings.DiscordWatchdogActionAlertPinned &&
                    lastArgs.Reason.Contains("Discord-голос не отвечает"), alerts + "|" + (lastArgs == null ? "null" : lastArgs.ActionText));
                bool wasCorrupt;
                AppSettings after = h.Settings.Load(out wasCorrupt);
                Check("110 ctrl pinned preserved", !wasCorrupt && after != null && after.PinnedConfig == "general (ALT 2).bat" &&
                    after.SelectedConfig == "general (ALT 2).bat" && after.DiscordWatchdogEnabled && h.Engine.Calls.Count == 0,
                    after == null ? "null" : after.PinnedConfig + "|" + after.SelectedConfig + "|" + after.DiscordWatchdogEnabled);
                Check("110 ctrl pinned log", ReadAppLog(h.LogDir).Contains(Strings.DiscordWatchdogActionAlertPinned));
            }

            // 5. Обход не запущен -> проверка не идёт и таймер не расходуется.
            {
                DateTime now = new DateTime(2026, 12, 21, 13, 0, 0, DateTimeKind.Utc);
                Harness h = new Harness(tmp, "wd-notlive");
                h.SaveSettings("general (ALT 2).bat");
                DateTime start = MakeLiveManual(h, startUtc);
                h.AutoRunProbe = false;
                h.Clock = delegate { return now; };
                AppController c = h.MakeController();
                c.RefreshNow();
                Check("110 ctrl notlive enable", c.TrySetDiscordWatchdog(true) && c.State.BypassKind == BypassKind.RunningManual);
                now = now.AddMinutes(7);
                h.Processes.Processes.Clear();
                c.RefreshNow();
                Check("110 ctrl notlive state off", c.State.BypassKind == BypassKind.NotRunning, c.State.BypassKind.ToString());
                Check("110 ctrl notlive skip", c.TickDiscordWatchdog() == DiscordWatchdogDue.None && h.Watchdog.Calls == 0 && !c.IsDiscordWatchdogChecking);
                h.Processes.Processes.Add(FakeProcessApi.Proc("winws2", 500, start));
                c.RefreshNow();
                Check("110 ctrl live again fires timer", c.State.BypassKind == BypassKind.RunningManual &&
                    c.TickDiscordWatchdog() == DiscordWatchdogDue.Timer && WaitWatchdogDone(c) && h.Watchdog.Calls == 1,
                    c.State.BypassKind + " calls=" + h.Watchdog.Calls);
            }

            // 6. Смена сети: не чаще раза в 30 секунд, иначе ждём таймер.
            {
                DateTime now = new DateTime(2026, 12, 21, 14, 0, 0, DateTimeKind.Utc);
                Harness h = new Harness(tmp, "wd-net");
                h.SaveSettings("general (ALT 2).bat");
                MakeLiveManual(h, startUtc);
                h.AutoRunProbe = false;
                h.Clock = delegate { return now; };
                AppController c = h.MakeController();
                c.RefreshNow();
                Check("110 ctrl net enable", c.TrySetDiscordWatchdog(true));
                now = now.AddSeconds(20);
                AdapterSnapshot vpn = new AdapterSnapshot();
                vpn.Name = "VPN Test";
                vpn.InterfaceIndex = 7;
                vpn.IsUp = true;
                h.Network.Snapshot.Adapters.Add(vpn);
                c.RefreshNow();
                Check("110 ctrl net vpn state", c.State.Network != null && c.State.Network.Kind == NetworkStatusKind.VpnIdle,
                    c.State.Network == null ? "null" : c.State.Network.Kind.ToString());
                Check("110 ctrl net gap blocks", c.TickDiscordWatchdog() == DiscordWatchdogDue.None && h.Watchdog.Calls == 0);
                now = now.AddSeconds(10);
                Check("110 ctrl net changed fires", c.TickDiscordWatchdog() == DiscordWatchdogDue.NetworkChanged && WaitWatchdogDone(c) &&
                    h.Watchdog.Calls == 1, "calls=" + h.Watchdog.Calls);
                Check("110 ctrl net changed log", ReadAppLog(h.LogDir).Contains("повод=смена сети"));
            }

            // 7. Занятость: во время операции переключатель заблокирован, тик молчит; после — снова можно.
            {
                DateTime now = new DateTime(2026, 12, 21, 15, 0, 0, DateTimeKind.Utc);
                Harness h = new Harness(tmp, "wd-busy");
                h.SaveSettings("general (ALT 2).bat");
                MakeLiveManual(h, startUtc);
                h.AutoRunProbe = false;
                h.Clock = delegate { return now; };
                AppController c = h.MakeController();
                c.RefreshNow();
                Check("110 ctrl busy enable", c.TrySetDiscordWatchdog(true));
                now = now.AddMinutes(7);
                h.Probe.Block = true;
                h.Probe.Gate.Reset();
                h.Probe.Entered.Reset();
                Check("110 ctrl busy probe starts", c.TryProbe());
                Check("110 ctrl busy probe entered", h.Probe.Entered.Wait(5000));
                Check("110 ctrl busy blocks toggle", !c.State.CanToggleDiscordWatchdog && !c.TrySetDiscordWatchdog(false) &&
                    c.State.DiscordWatchdogEnabled && c.State.DiscordWatchdogBlockedReason == Strings.ReasonDiscordWatchdogBusy,
                    c.State.CanToggleDiscordWatchdog + "|" + c.State.DiscordWatchdogBlockedReason);
                Check("110 ctrl busy tick none", c.TickDiscordWatchdog() == DiscordWatchdogDue.None && h.Watchdog.Calls == 0 && !c.IsDiscordWatchdogChecking);
                h.Probe.Gate.Set();
                Check("110 ctrl busy probe idle", h.WaitIdle(7000));
                Check("110 ctrl after busy toggle allowed", c.State.CanToggleDiscordWatchdog && c.TickDiscordWatchdog() == DiscordWatchdogDue.Timer &&
                    WaitWatchdogDone(c) && h.Watchdog.Calls == 1, "calls=" + h.Watchdog.Calls);
                Check("110 ctrl disable after busy", c.TrySetDiscordWatchdog(false) && !c.State.DiscordWatchdogEnabled && !c.Watchdog.Enabled);
                bool corrupt;
                AppSettings saved = h.Settings.Load(out corrupt);
                Check("110 ctrl disable persisted", !corrupt && saved != null && !saved.DiscordWatchdogEnabled && ReadAppLog(h.LogDir).Contains("Watchdog Discord: выключен"));
            }

            // 8. Исключение/пустой результат фоновой проверки не роняет трей и уведомляет как проблема.
            {
                DateTime now = new DateTime(2026, 12, 21, 16, 0, 0, DateTimeKind.Utc);
                Harness h = new Harness(tmp, "wd-throws");
                h.SaveSettings("general (ALT 2).bat");
                MakeLiveManual(h, startUtc);
                h.AutoRunProbe = false;
                h.Clock = delegate { return now; };
                h.Watchdog.Handler = delegate { throw new InvalidOperationException("probe boom"); };
                AppController c = h.MakeController();
                c.RefreshNow();
                int alerts = 0;
                DiscordWatchdogAlertEventArgs lastArgs = null;
                c.DiscordWatchdogAlert += delegate (object s, DiscordWatchdogAlertEventArgs e) { alerts++; lastArgs = e; };
                Check("110 ctrl throws enable", c.TrySetDiscordWatchdog(true));
                now = now.AddMinutes(7);
                Check("110 ctrl throws tick", c.TickDiscordWatchdog() == DiscordWatchdogDue.Timer && WaitWatchdogDone(c));
                Check("110 ctrl throws alert", alerts == 1 && lastArgs != null && lastArgs.Reason.Contains("probe boom") &&
                    h.Watchdog.Calls == 1, alerts + "|" + (lastArgs == null ? "null" : lastArgs.Reason));
                Check("110 ctrl throws log", ReadAppLog(h.LogDir).Contains("результат=проблема"));
            }
        }

        // ================================================================ 1.1.0: hosts — диагностика, починка, откат, напоминание

        private static void TestV110Hosts(string tmp)
        {
            const string blockStart = "# >>> discord-media-pin (auto) >>>";
            const string blockEnd = "# <<< discord-media-pin (auto) <<<";

            // 1. Сканер (только чтение): raw.githubusercontent.com, пины ytimg/ggpht вне блока движка.
            string mixed = "127.0.0.1 localhost\r\n" +
                "185.199.108.133 raw.githubusercontent.com\r\n" +
                "142.250.0.1 i.ytimg.com\r\n" +
                "142.250.0.2 yt3.ggpht.com # pin\r\n" +
                "# 1.2.3.4 raw.githubusercontent.com (comment)\r\n" +
                "1.2.3.4 notytimg.com safe.test\r\n" +
                blockStart + "\r\n" +
                "1.2.3.4 i.ytimg.com discord.com\r\n" +
                blockEnd + "\r\n";
            HostsBlockStatus scan = HostsInspector.InspectText(mixed);
            Check("110 hosts scan counts", scan.Available && scan.HasProblems && scan.ProblemCount == 3 &&
                scan.RawGithubCount == 1 && scan.YtimgPinCount == 2,
                scan.ProblemCount + "/" + scan.RawGithubCount + "/" + scan.YtimgPinCount);
            Check("110 hosts scan kinds and lines", scan.Problems[0].LineNumber == 2 && scan.Problems[0].Kind == HostsInspector.ProblemRawGithub &&
                scan.Problems[0].Hosts == "raw.githubusercontent.com" &&
                scan.Problems[1].LineNumber == 3 && scan.Problems[1].Kind == HostsInspector.ProblemYtimgPin && scan.Problems[1].Hosts == "i.ytimg.com" &&
                scan.Problems[2].LineNumber == 4 && scan.Problems[2].Kind == HostsInspector.ProblemYtimgPin && scan.Problems[2].Hosts == "yt3.ggpht.com",
                scan.Problems[0].Kind + "|" + scan.Problems[1].Kind + "|" + scan.Problems[2].Kind);
            Check("110 hosts scan inside block untouched", scan.HasBlock && scan.BlockCount == 1 && scan.HostLineCount == 1 &&
                scan.HostNames.Contains("i.ytimg.com") && scan.HostNames.Contains("discord.com"));
            Check("110 hosts scan comments safe", scan.Problems.All(p => !p.Text.StartsWith("#", StringComparison.Ordinal)));
            HostsBlockStatus clean = HostsInspector.InspectText("127.0.0.1 localhost\r\n# raw.githubusercontent.com\r\n");
            Check("110 hosts scan clean", clean.Available && !clean.HasProblems && clean.RawGithubCount == 0 && clean.YtimgPinCount == 0);
            HostsBlockStatus mixedLine = HostsInspector.InspectText("1.2.3.4 raw.githubusercontent.com i.ytimg.com\r\n");
            Check("110 hosts scan mixed line", mixedLine.ProblemCount == 1 && mixedLine.RawGithubCount == 1 && mixedLine.YtimgPinCount == 1 &&
                mixedLine.Problems[0].Kind == HostsInspector.ProblemRawGithub && mixedLine.Problems[0].Hosts.Contains("i.ytimg.com"),
                mixedLine.Problems[0].Hosts);

            // 2. Починка temp-hosts: бэкап рядом, удаляются только проблемные строки, блок движка цел.
            string fixDir = Path.Combine(tmp, "hosts-fix-dir");
            Directory.CreateDirectory(fixDir);
            string fixPath = Path.Combine(fixDir, "hosts");
            string original = "127.0.0.1 localhost\r\n" +
                "185.199.108.133 raw.githubusercontent.com\r\n" +
                "142.250.0.1 i.ytimg.com\r\n" +
                blockStart + "\r\n" +
                "1.2.3.4 i.ytimg.com discord.com\r\n" +
                blockEnd + "\r\n" +
                "# my comment raw.githubusercontent.com\r\n";
            File.WriteAllText(fixPath, original, new UTF8Encoding(false));
            DateTime when = new DateTime(2026, 12, 21, 19, 55, 1);
            HostsFixResult fixedResult = HostsRepair.Fix(fixPath, when);
            string expectedBackup = Path.Combine(fixDir, "hosts.bak-20261221-195501");
            Check("110 hosts fix ok", fixedResult.Ok && fixedResult.RemovedCount == 2 && fixedResult.BackupPath == expectedBackup &&
                File.Exists(expectedBackup), fixedResult.Ok + "/" + fixedResult.RemovedCount + "/" + fixedResult.BackupPath + "/" + fixedResult.Error);
            Check("110 hosts fix backup is original", File.ReadAllText(expectedBackup, Encoding.UTF8) == original);
            string fixedText = File.ReadAllText(fixPath, Encoding.UTF8);
            Check("110 hosts fix removed only problems", !fixedText.Contains("185.199.108.133") && !fixedText.Contains("142.250.0.1") &&
                fixedText.Contains("1.2.3.4 i.ytimg.com discord.com") && fixedText.Contains(blockStart) && fixedText.Contains(blockEnd) &&
                fixedText.Contains("127.0.0.1 localhost") && fixedText.Contains("# my comment raw.githubusercontent.com"), fixedText);
            HostsBlockStatus fixedScan = HostsInspector.InspectFile(fixPath);
            Check("110 hosts fix rescan clean", fixedScan.Available && !fixedScan.HasProblems && fixedScan.HasBlock && fixedScan.HostLineCount == 1,
                fixedScan.ProblemCount + "/" + fixedScan.HasBlock);
            HostsFixResult cleanAgain = HostsRepair.Fix(fixPath, when.AddMinutes(1));
            Check("110 hosts fix clean is no-op", !cleanAgain.Ok && !string.IsNullOrEmpty(cleanAgain.Error) &&
                Directory.GetFiles(fixDir, "hosts.bak-*").Length == 1);
            Check("110 hosts backup path latest", HostsRepair.LatestBackupPath(fixPath) == expectedBackup);
            Check("110 hosts backup name", HostsRepair.BackupName(new DateTime(2026, 1, 2, 3, 4, 5)) == "hosts.bak-20260102-030405");

            // 3. Откат: возвращается содержимое последней копии, созданной треем/движком.
            File.AppendAllText(fixPath, "10.0.0.5 raw.githubusercontent.com\r\n", new UTF8Encoding(false));
            HostsFixResult restore = HostsRepair.RestoreLatest(fixPath);
            Check("110 hosts restore ok", restore.Ok && restore.RestoredFrom == expectedBackup &&
                File.ReadAllText(fixPath, Encoding.UTF8) == original, restore.Ok + "/" + restore.RestoredFrom + "/" + restore.Error);
            string latestDir = Path.Combine(tmp, "hosts-latest-dir");
            Directory.CreateDirectory(latestDir);
            string latestHosts = Path.Combine(latestDir, "hosts");
            File.WriteAllText(latestHosts, "current\r\n", new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(latestDir, "hosts.bak-20261221-100000"), "old\r\n", new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(latestDir, "hosts.bak-20261221-120000"), "new\r\n", new UTF8Encoding(false));
            Check("110 hosts latest backup chosen", HostsRepair.LatestBackupPath(latestHosts) == Path.Combine(latestDir, "hosts.bak-20261221-120000"));
            HostsFixResult latestRestore = HostsRepair.RestoreLatest(latestHosts);
            Check("110 hosts latest restored", latestRestore.Ok && File.ReadAllText(latestHosts, Encoding.UTF8) == "new\r\n");
            string noBackupPath = Path.Combine(tmp, "hosts-no-backup-dir", "hosts");
            Check("110 hosts restore no backup", HostsRepair.LatestBackupPath(noBackupPath) == null && !HostsRepair.RestoreLatest(noBackupPath).Ok);

            // 4. Контроллер: «Нет» ничего не меняет; следующая проверка снова напоминает; «Да» чинит с бэкапом;
            //    откат возвращает исходный hosts; «Обновить hosts Flowseal» вызывает движок штатными флагами.
            DateTime now = new DateTime(2026, 12, 21, 10, 0, 0, DateTimeKind.Utc);
            Harness h = new Harness(tmp, "hosts-ctl");
            string ctlOriginal = "127.0.0.1 localhost\r\n" +
                "185.199.108.133 raw.githubusercontent.com\r\n" +
                "142.250.0.1 i.ytimg.com\r\n" +
                blockStart + "\r\n" +
                "1.2.3.4 cdn.discordapp.com\r\n" +
                blockEnd + "\r\n";
            File.WriteAllText(h.HostsPath, ctlOriginal, new UTF8Encoding(false));
            h.SaveSettings("general (ALT 2).bat");
            h.AutoRunProbe = false;
            h.Clock = delegate { return now; };
            AppController c = h.MakeController();
            c.RefreshNow();
            Check("110 hosts ctl pending at check", c.IsHostsPromptPending && c.State.Hosts.HasProblems &&
                c.State.Hosts.RawGithubCount == 1 && c.State.Hosts.YtimgPinCount == 1 &&
                c.State.CanFixHosts && !c.State.CanRestoreHosts && c.State.CanUpdateHostsFlowseal &&
                c.State.HostsProblemsText.Contains("raw.githubusercontent.com — 1"), c.State.HostsProblemsText);
            int fixedRows = h.StateChangedCount;
            c.AnswerHostsPrompt(false, false);
            Check("110 hosts ctl no leaves hosts", File.ReadAllText(h.HostsPath, Encoding.UTF8) == ctlOriginal &&
                Directory.GetFiles(h.Root, "hosts.bak-*").Length == 0 && !c.IsHostsPromptPending && h.StateChangedCount > fixedRows);
            bool corrupt;
            AppSettings afterNo = h.Settings.Load(out corrupt);
            Check("110 hosts ctl no keeps settings", !corrupt && afterNo != null && !afterNo.HostsReminderDisabled &&
                ReadAppLog(h.LogDir).Contains("напоминание — выбран ответ «Нет»"));
            c.RefreshNow();
            Check("110 hosts ctl next check reminds again", c.IsHostsPromptPending);
            c.AnswerHostsPrompt(true, false);
            Check("110 hosts ctl fix op runs", h.RunOp(delegate { return c.TryFixHosts(); }));
            Check("110 hosts ctl fix success outcome", h.LastOutcome != null && h.LastOutcome.IsSuccess &&
                h.LastOutcome.Title == Strings.HostsFixSuccessTitle && h.LastOutcome.Kind == OperationKind.FixHosts,
                h.LastOutcome == null ? "null" : h.LastOutcome.Title);
            string[] backups = Directory.GetFiles(h.Root, "hosts.bak-*");
            Check("110 hosts ctl fix backup exists", backups.Length == 1 && File.ReadAllText(backups[0], Encoding.UTF8) == ctlOriginal);
            string ctlFixed = File.ReadAllText(h.HostsPath, Encoding.UTF8);
            Check("110 hosts ctl fixed state", !c.State.Hosts.HasProblems && !c.State.CanFixHosts && c.State.CanRestoreHosts &&
                c.State.HostsBackupName == Path.GetFileName(backups[0]) && ctlFixed.Contains("1.2.3.4 cdn.discordapp.com") &&
                !ctlFixed.Contains("raw.githubusercontent.com") && !ctlFixed.Contains("i.ytimg.com"), ctlFixed);
            string log = ReadAppLog(h.LogDir);
            Check("110 hosts ctl fix log what and where", log.Contains("Hosts: удалено проблемных строк — 2 (raw.githubusercontent.com: 1, пины ytimg/ggpht: 1); резервная копия — " + backups[0]) &&
                log.Contains("185.199.108.133 raw.githubusercontent.com"), log);

            // Откат из копии (сначала меняем hosts, чтобы откат был заметен).
            File.AppendAllText(h.HostsPath, "10.0.0.9 changed.example\r\n", new UTF8Encoding(false));
            c.RefreshNow();
            Check("110 hosts ctl restore op runs", h.RunOp(delegate { return c.TryRestoreHostsBackup(); }));
            Check("110 hosts ctl restore success", h.LastOutcome != null && h.LastOutcome.IsSuccess &&
                h.LastOutcome.Title == Strings.HostsRestoreSuccessTitle && File.ReadAllText(h.HostsPath, Encoding.UTF8) == ctlOriginal &&
                ReadAppLog(h.LogDir).Contains("Hosts: восстановлен из резервной копии — " + backups[0]),
                h.LastOutcome == null ? "null" : h.LastOutcome.Title);

            // Обновить hosts Flowseal — штатный движок, только hosts.
            Check("110 hosts ctl update op runs", h.RunOp(delegate { return c.TryRefreshFlowsealHosts(); }));
            Check("110 hosts ctl update engine args", h.Engine.Calls.Count == 1 &&
                string.Join(" ", h.Engine.Calls[0].ToArray()) == "-NoLaunch -NoRestartDiscord -NoPrompt",
                h.Engine.Calls.Count == 0 ? "no calls" : string.Join(" ", h.Engine.Calls[0].ToArray()));
            Check("110 hosts ctl update outcome", h.LastOutcome != null && h.LastOutcome.IsSuccess &&
                h.LastOutcome.Title == Strings.HostsUpdateSuccessTitle && h.LastOutcome.Kind == OperationKind.UpdateHostsFlowseal &&
                ReadAppLog(h.LogDir).Contains("Hosts: обновление штатным движком Flowseal"), h.LastOutcome == null ? "null" : h.LastOutcome.Title);

            // 5. «Больше не напоминать о hosts»: сохраняется, не влияет на файл hosts; следующий запуск молчит.
            Harness h2 = new Harness(tmp, "hosts-mute");
            File.WriteAllText(h2.HostsPath, ctlOriginal, new UTF8Encoding(false));
            h2.SaveSettings("general (ALT 2).bat");
            h2.AutoRunProbe = false;
            AppController c2 = h2.MakeController();
            c2.RefreshNow();
            Check("110 hosts mute initially pending", c2.IsHostsPromptPending);
            c2.AnswerHostsPrompt(false, true);
            AppSettings muted = h2.Settings.Load(out corrupt);
            string mutedJson = File.ReadAllText(h2.Settings.FilePath, Encoding.UTF8);
            Check("110 hosts mute persisted", !corrupt && muted != null && muted.HostsReminderDisabled &&
                mutedJson.Contains("\"hostsReminderDisabled\":true") && !muted.ExtraFields.ContainsKey("hostsReminderDisabled"),
                mutedJson);
            Check("110 hosts mute leaves hosts", File.ReadAllText(h2.HostsPath, Encoding.UTF8) == ctlOriginal);
            c2.RefreshNow();
            Check("110 hosts mute no remind after refresh", !c2.IsHostsPromptPending && c2.State.Hosts.HasProblems &&
                c2.State.HostsReminderDisabled && c2.State.CanToggleHostsReminder, "pending=" + c2.IsHostsPromptPending);
            Check("110 hosts unmute setting", c2.TrySetHostsReminderDisabled(false) && !c2.State.HostsReminderDisabled &&
                !h2.Settings.Load(out corrupt).HostsReminderDisabled);
            c2.RefreshNow();
            Check("110 hosts unmute pending after check", c2.IsHostsPromptPending);
            Check("110 hosts remute setting", c2.TrySetHostsReminderDisabled(true) && c2.State.HostsReminderDisabled &&
                h2.Settings.Load(out corrupt).HostsReminderDisabled);
            c2.RefreshNow();
            Check("110 hosts remute silent", !c2.IsHostsPromptPending);
            AppController c3 = h2.MakeController(); // новый запуск читает настройку
            c3.RefreshNow();
            Check("110 hosts muted next launch silent", c3.State.Hosts.HasProblems && c3.State.HostsReminderDisabled && !c3.IsHostsPromptPending);

            // 6. settings.json: default false, schema 1, ExtraFields, старые файлы, неверный тип, миграция запуска.
            string setRoot = Path.Combine(tmp, "hosts-settings");
            SettingsStore store = new SettingsStore(setRoot);
            AppSettings def = new AppSettings();
            Check("110 hosts settings default", !def.HostsReminderDisabled && def.Schema == 1);
            def.ZapretDir = "C:\\zapret";
            def.SelectedConfig = "general.bat";
            store.Save(def);
            string json = File.ReadAllText(store.FilePath, Encoding.UTF8);
            Check("110 hosts settings save false", json.Contains("\"hostsReminderDisabled\":false"), json);
            AppSettings loaded = store.Load(out corrupt);
            Check("110 hosts settings load false", !corrupt && loaded != null && !loaded.HostsReminderDisabled &&
                !loaded.ExtraFields.ContainsKey("hostsReminderDisabled"));
            loaded.HostsReminderDisabled = true;
            loaded.ExtraFields["customHosts"] = "keep";
            store.Save(loaded);
            AppSettings loaded2 = store.Load(out corrupt);
            Check("110 hosts settings roundtrip extra", !corrupt && loaded2.HostsReminderDisabled &&
                Convert.ToString(loaded2.ExtraFields["customHosts"]) == "keep");

            string oldRoot = Path.Combine(tmp, "hosts-settings-old");
            SettingsStore oldStore = new SettingsStore(oldRoot);
            Directory.CreateDirectory(Path.GetDirectoryName(oldStore.FilePath));
            File.WriteAllText(oldStore.FilePath,
                "{\"schema\":1,\"zapretDir\":\"C:\\\\zapret\",\"selectedConfig\":\"general.bat\",\"pinnedConfig\":\"\",\"autostartWithWindows\":true,\"autoConnectOnStart\":true,\"keepMe\":\"x\"}",
                new UTF8Encoding(false));
            AppSettings old = oldStore.Load(out corrupt);
            Check("110 hosts settings old file", !corrupt && old != null && !old.HostsReminderDisabled &&
                !old.HadMissingLaunchSettings && old.ExtraFields.ContainsKey("keepMe") &&
                !old.ExtraFields.ContainsKey("hostsReminderDisabled"));
            string noLaunchRoot = Path.Combine(tmp, "hosts-settings-nolaunch");
            SettingsStore nlStore = new SettingsStore(noLaunchRoot);
            Directory.CreateDirectory(Path.GetDirectoryName(nlStore.FilePath));
            File.WriteAllText(nlStore.FilePath,
                "{\"schema\":1,\"zapretDir\":\"C:\\\\zapret\",\"selectedConfig\":\"general.bat\",\"hostsReminderDisabled\":true}",
                new UTF8Encoding(false));
            AppSettings nl = nlStore.Load(out corrupt);
            Check("110 hosts settings launch migration unaffected", !corrupt && nl != null && nl.HostsReminderDisabled &&
                nl.HadMissingLaunchSettings && nl.AutostartWithWindows && nl.AutoConnectOnStart);
            string badRoot = Path.Combine(tmp, "hosts-settings-bad");
            SettingsStore badStore = new SettingsStore(badRoot);
            Directory.CreateDirectory(Path.GetDirectoryName(badStore.FilePath));
            File.WriteAllText(badStore.FilePath,
                "{\"schema\":1,\"zapretDir\":\"C:\\\\zapret\",\"selectedConfig\":\"general.bat\",\"hostsReminderDisabled\":\"yes\"}",
                new UTF8Encoding(false));
            AppSettings bad = badStore.Load(out corrupt);
            Check("110 hosts settings bad type corrupt", corrupt && bad == null && File.Exists(badStore.BadFilePath));

            // 7. UI: чекбокс в настройках, кнопки, предупреждение в строке hosts, события, диалог с галочкой.
            using (Icon appIcon = IconFactory.CreateAppIcon(32))
            {
                StatusForm form = new StatusForm(appIcon, 1.0f, 1.0f);
                try
                {
                    Check("110 hosts ui reminder check", form.HostsReminderCheck != null && form.HostsReminderCheckBox == form.HostsReminderCheck &&
                        form.HostsReminderCheck.Text == Strings.HostsReminderCheckBox &&
                        form.HostsReminderCheck.AccessibleName == Strings.AccessibleHostsReminderCheck &&
                        form.HostsReminderCheck.TabIndex == 21);
                    Check("110 hosts ui buttons", form.FixHostsButton.Text == Strings.ButtonFixHosts && form.FixHostsButton.TabIndex == 22 &&
                        form.RestoreHostsButton.Text == Strings.ButtonRestoreHosts && form.RestoreHostsButton.TabIndex == 23 &&
                        form.UpdateHostsButton.Text == Strings.ButtonUpdateHostsFlowseal && form.UpdateHostsButton.TabIndex == 24);
                    AppState s = KnownState();
                    HostsBlockStatus hs = new HostsBlockStatus();
                    hs.Available = true;
                    hs.HasBlock = true;
                    hs.BlockCount = 1;
                    hs.HostLineCount = 1;
                    hs.Addresses.Add("1.2.3.4");
                    hs.HostNames.Add("cdn.discordapp.com");
                    hs.RawGithubCount = 1;
                    hs.YtimgPinCount = 2;
                    HostsProblemLine pl = new HostsProblemLine();
                    pl.LineNumber = 2;
                    pl.Kind = HostsInspector.ProblemRawGithub;
                    pl.Hosts = "raw.githubusercontent.com";
                    hs.Problems.Add(pl);
                    s.Hosts = hs;
                    s.HostsReminderDisabled = true;
                    s.CanToggleHostsReminder = true;
                    s.CanFixHosts = true;
                    s.CanRestoreHosts = true;
                    s.HostsBackupName = "hosts.bak-20261221-195501";
                    s.CanUpdateHostsFlowseal = true;
                    StatusEvaluator.Evaluate(s);
                    form.Bind(s);
                    Check("110 hosts ui reminder bound", form.HostsReminderCheck.Checked && form.HostsReminderCheck.Enabled);
                    Check("110 hosts ui buttons enabled", form.FixHostsButton.Enabled && form.RestoreHostsButton.Enabled && form.UpdateHostsButton.Enabled);
                    string detail = form.DetailValue("hosts");
                    Check("110 hosts ui detail warning", detail.Contains("raw.githubusercontent.com — 1") && detail.Contains("пины ytimg/ggpht — 2") &&
                        detail.Contains("cdn.discordapp.com"), detail);
                    int hostsIndex = -1;
                    for (int i = 0; i < form.VisibleCheckRowCount; i++)
                        if (form.CheckTitleAt(i) == Strings.CheckHosts) hostsIndex = i;
                    Check("110 hosts ui check row warn", hostsIndex >= 0 && form.CheckMarkAt(hostsIndex) == Strings.MarkWarn &&
                        form.CheckStatusAt(hostsIndex).Contains("raw.githubusercontent.com — 1") &&
                        form.CheckStatusAt(hostsIndex).Contains("пины ytimg/ggpht — 2"), hostsIndex + "|" + (hostsIndex >= 0 ? form.CheckStatusAt(hostsIndex) : ""));
                    CheckRow row = CheckRowById(VerdictOf(s), "hosts");
                    Check("110 hosts verdict warn row", row.Mark == CheckMark.Warn && row.Hint == Strings.HostsProblemsHint &&
                        row.Status.Contains("raw.githubusercontent.com — 1"));

                    int fixClicks = 0, restoreClicks = 0, updateClicks = 0, toggles = 0;
                    bool lastToggle = true;
                    form.FixHostsRequested += delegate { fixClicks++; };
                    form.RestoreHostsRequested += delegate { restoreClicks++; };
                    form.UpdateHostsRequested += delegate { updateClicks++; };
                    form.HostsReminderToggleRequested += delegate (bool v) { toggles++; lastToggle = v; };
                    ClickFlatButton(form.FixHostsButton);
                    ClickFlatButton(form.RestoreHostsButton);
                    ClickFlatButton(form.UpdateHostsButton);
                    form.HostsReminderCheck.Checked = false;
                    Check("110 hosts ui events", fixClicks == 1 && restoreClicks == 1 && updateClicks == 1 &&
                        toggles == 1 && !lastToggle, fixClicks + "/" + restoreClicks + "/" + updateClicks + "/" + toggles + "/" + lastToggle);
                }
                finally
                {
                    form.Dispose();
                }

                using (HostsFixDialog dlg = new HostsFixDialog(Strings.HostsFixDialogHeading,
                    string.Format(Strings.HostsFixDialogMessageFormat, 1, 2), false, 1.0f))
                {
                    Check("110 hosts dialog controls", dlg.ReminderCheck != null && dlg.ReminderCheck.Text == Strings.HostsReminderCheckBox &&
                        dlg.ReminderCheck.Enabled && !dlg.DisableReminders && dlg.YesButton.Text == Strings.DialogButtonYes &&
                        dlg.NoButton.Text == Strings.DialogButtonNo && dlg.MessageText.Contains("Исправить? Резервная копия будет сохранена"),
                        dlg.MessageText);
                    dlg.ReminderCheck.Checked = true;
                    Check("110 hosts dialog mute checked", dlg.DisableReminders);
                }
                using (HostsFixDialog dlg2 = new HostsFixDialog(Strings.HostsFixDialogHeading,
                    string.Format(Strings.HostsFixDialogMessageFormat, 1, 2), true, 1.0f))
                {
                    Check("110 hosts dialog already muted", dlg2.ReminderCheck.Checked && !dlg2.ReminderCheck.Enabled && dlg2.DisableReminders);
                }
            }

            // 8. Проводка трея (исходники): напоминание, диалог Да/Нет, откат и обновление hosts.
            string tray = File.ReadAllText(RepoPath("src/ZapretTray/UI/TrayIcon.cs"), Encoding.UTF8);
            Check("110 tray hosts prompt wired", tray.Contains("_startupHostsTimer") && tray.Contains("PromptHostsIfNeeded();") &&
                tray.Contains("_controller.IsHostsPromptPending") && tray.Contains("new HostsFixDialog(") &&
                tray.Contains("_controller.AnswerHostsPrompt(fix, mute)") && tray.Contains("_controller.TryFixHosts()"));
            Check("110 tray hosts actions wired", tray.Contains("ConfirmAndRestoreHosts") && tray.Contains("_controller.TryRestoreHostsBackup()") &&
                tray.Contains("ConfirmAndUpdateHosts") && tray.Contains("_controller.TryRefreshFlowsealHosts()") &&
                tray.Contains("ToggleHostsReminder") && tray.Contains("_controller.TrySetHostsReminderDisabled(disabled)"));
            string hostsInspectorSource = File.ReadAllText(RepoPath("src/ZapretTray/Core/HostsRepair.cs"), Encoding.UTF8);
            Check("110 hosts repair backup before write", hostsInspectorSource.IndexOf("CreateBackup(", StringComparison.Ordinal) >= 0 &&
                hostsInspectorSource.IndexOf("WriteAtomic(", StringComparison.Ordinal) > hostsInspectorSource.IndexOf("CreateBackup(", StringComparison.Ordinal));
        }

        // ================================================================ 1.1.0: watchdog при отсутствии сети

        private static void TestV110WatchdogOffline(string tmp)
        {
            DateTime startUtc = new DateTime(2026, 12, 21, 9, 30, 0, DateTimeKind.Utc);
            DateTime now = new DateTime(2026, 12, 21, 10, 0, 0, DateTimeKind.Utc);
            Harness h = new Harness(tmp, "wd-offline");
            h.SaveSettings("general (ALT 2).bat");
            MakeLiveManual(h, startUtc);
            h.AutoRunProbe = false;
            h.Clock = delegate { return now; };
            h.Network.Snapshot = new NetworkSnapshot(); // нет адаптеров и маршрута по умолчанию -> сети нет
            AppController c = h.MakeController();
            c.RefreshNow();
            Check("110 wd offline network state", c.State.Network != null && !c.State.Network.HasNetwork &&
                c.State.Network.Kind != NetworkStatusKind.Unknown, c.State.Network == null ? "null" : c.State.Network.Kind + "/" + c.State.Network.HasNetwork);
            int alerts = 0;
            c.DiscordWatchdogAlert += delegate { alerts++; };
            Check("110 wd offline enable", c.TrySetDiscordWatchdog(true));
            DateTime enabledAt = now;
            now = now.AddMinutes(7);
            Check("110 wd offline no probe", c.TickDiscordWatchdog() == DiscordWatchdogDue.None && h.Watchdog.Calls == 0 &&
                !c.IsDiscordWatchdogChecking, "calls=" + h.Watchdog.Calls);
            Check("110 wd offline timer not consumed", c.Watchdog.LastCheckUtc == enabledAt && c.Watchdog.LastNetworkSignature == "0|" &&
                alerts == 0 && h.Engine.Calls.Count == 0 && h.Probe.Calls == 0,
                c.Watchdog.LastCheckUtc == null ? "null" : c.Watchdog.LastCheckUtc.Value.ToString("HH:mm:ss") + "|" + c.Watchdog.LastNetworkSignature);
            Check("110 wd offline no log line", !ReadAppLog(h.LogDir).Contains("Watchdog Discord: время="));

            // WMI Unknown -> тоже не запускаем, таймер не расходуем, баллуна нет.
            h.Network.Snapshot = new NetworkSnapshot { Available = false, Error = "wmi down" };
            c.RefreshNow();
            Check("110 wd unknown network state", c.State.Network.Kind == NetworkStatusKind.Unknown && !c.State.Network.HasNetwork);
            now = now.AddMinutes(7);
            Check("110 wd unknown no probe", c.TickDiscordWatchdog() == DiscordWatchdogDue.None && h.Watchdog.Calls == 0 &&
                c.Watchdog.LastCheckUtc == enabledAt && alerts == 0);

            // Сеть вернулась: сеть пропала уже во время проверки — баллун не показываем, cooldown не расходуем.
            h.Network.Snapshot = FakeNetworkProvider.MakeNormalSnapshot();
            h.Watchdog.Handler = delegate { return FakeDiscordWatchdogProbe.MediaDown(); };
            h.Watchdog.Block = true;
            h.Watchdog.Gate.Reset();
            h.Watchdog.Entered.Reset();
            c.RefreshNow();
            Check("110 wd online after offline fires", c.TickDiscordWatchdog() == DiscordWatchdogDue.Timer && h.Watchdog.Entered.Wait(5000));
            h.Network.Snapshot = new NetworkSnapshot();
            c.RefreshNow();
            h.Watchdog.Gate.Set();
            Check("110 wd inflight finishes", WaitWatchdogDone(c));
            string offlineLog = ReadAppLog(h.LogDir);
            Check("110 wd inflight offline suppresses alert", alerts == 0 && c.Watchdog.LastAlertUtc == null && h.Engine.Calls.Count == 0 &&
                offlineLog.Contains("действие=" + Strings.DiscordWatchdogActionOffline) && offlineLog.Contains("результат=проблема"), offlineLog);
            Check("110 wd offline does not add youtube or auto alt", offlineLog.IndexOf("youtube", StringComparison.OrdinalIgnoreCase) < 0 &&
                h.Engine.Calls.Count == 0 && h.Probe.Calls == 0);

            // Снова сеть и здоровый Discord: следующий тик по таймеру, баллуна нет.
            h.Network.Snapshot = FakeNetworkProvider.MakeNormalSnapshot();
            h.Watchdog.Block = false;
            h.Watchdog.Handler = null;
            c.RefreshNow();
            now = now.AddMinutes(7);
            Check("110 wd recovered timer fires healthy", c.TickDiscordWatchdog() == DiscordWatchdogDue.Timer && WaitWatchdogDone(c) &&
                h.Watchdog.Calls == 2 && alerts == 0, "calls=" + h.Watchdog.Calls + " alerts=" + alerts);
        }

        // ================================================================ 1.1.0: UI и проводка трея

        private static void TestV110Ui(string tmp)
        {
            // Чекбокс watchdog в StatusForm: текст, доступность, Tab, состояние, busy-подсказка, событие.
            using (Icon appIcon = IconFactory.CreateAppIcon(32))
            {
                StatusForm form = new StatusForm(appIcon, 1.0f, 1.0f);
                try
                {
                    Check("110 ui wd check exists", form.DiscordWatchdogCheck != null && form.DiscordWatchdogCheckBox == form.DiscordWatchdogCheck);
                    Check("110 ui wd check text", form.DiscordWatchdogCheck.Text == Strings.DiscordWatchdogCheckBox &&
                        form.DiscordWatchdogCheck.Text.Contains("раз в 7 минут") && form.DiscordWatchdogCheck.Text.Contains("смене сети") &&
                        form.DiscordWatchdogCheck.Text.Contains("без автоперезапуска"), form.DiscordWatchdogCheck.Text);
                    Check("110 ui wd check accessible", form.DiscordWatchdogCheck.AccessibleName == Strings.AccessibleDiscordWatchdogCheck &&
                        form.DiscordWatchdogCheck.AccessibleName.Contains("UDP") == false &&
                        form.DiscordWatchdogCheck.AccessibleName.Contains("только уведомление"), form.DiscordWatchdogCheck.AccessibleName);
                    EqInt("110 ui wd check tab", 20, form.DiscordWatchdogCheck.TabIndex);

                    AppState off = KnownState();
                    off.DiscordWatchdogEnabled = false;
                    off.CanToggleDiscordWatchdog = true;
                    off.DiscordWatchdogBlockedReason = "";
                    StatusEvaluator.Evaluate(off);
                    form.Bind(off);
                    Check("110 ui wd off bound", !form.DiscordWatchdogCheck.Checked && form.DiscordWatchdogCheck.Enabled &&
                        form.DiscordWatchdogCheck.Hint == "", form.DiscordWatchdogCheck.Checked + "/" + form.DiscordWatchdogCheck.Enabled + "/" + form.DiscordWatchdogCheck.Hint);

                    AppState on = KnownState();
                    on.DiscordWatchdogEnabled = true;
                    on.CanToggleDiscordWatchdog = true;
                    StatusEvaluator.Evaluate(on);
                    form.Bind(on);
                    Check("110 ui wd on bound", form.DiscordWatchdogCheck.Checked && form.DiscordWatchdogCheck.Enabled);

                    AppState busy = KnownState();
                    busy.DiscordWatchdogEnabled = true;
                    busy.CanToggleDiscordWatchdog = false;
                    busy.DiscordWatchdogBlockedReason = Strings.ReasonDiscordWatchdogBusy;
                    StatusEvaluator.Evaluate(busy);
                    form.Bind(busy);
                    Check("110 ui wd busy disabled with hint", form.DiscordWatchdogCheck.Checked && !form.DiscordWatchdogCheck.Enabled &&
                        form.DiscordWatchdogCheck.Hint == Strings.ReasonDiscordWatchdogBusy, form.DiscordWatchdogCheck.Enabled + "/" + form.DiscordWatchdogCheck.Hint);

                    int toggles = 0;
                    bool last = false;
                    form.DiscordWatchdogToggleRequested += delegate (bool v) { toggles++; last = v; };
                    AppState off2 = KnownState();
                    off2.DiscordWatchdogEnabled = false;
                    off2.CanToggleDiscordWatchdog = true;
                    StatusEvaluator.Evaluate(off2);
                    form.Bind(off2);
                    toggles = 0;
                    form.DiscordWatchdogCheck.Checked = true;
                    Check("110 ui wd toggle event", toggles == 1 && last, toggles + "/" + last);
                }
                finally
                {
                    form.Dispose();
                }
            }

            // Проводка трея (исходники): тик в таймере, balloon, без молчаливого перезапуска.
            string tray = File.ReadAllText(RepoPath("src/ZapretTray/UI/TrayIcon.cs"), Encoding.UTF8);
            Check("110 tray wd tick in poll timer", tray.Contains("_controller.TickDiscordWatchdog();"));
            Check("110 tray wd alert wired", tray.Contains("_controller.DiscordWatchdogAlert += OnDiscordWatchdogAlert;") &&
                tray.Contains("_controller.DiscordWatchdogAlert -= OnDiscordWatchdogAlert;"));
            Check("110 tray wd balloon", tray.Contains("_notifyIcon.ShowBalloonTip(BalloonTimeoutMs, Strings.DiscordWatchdogAlertTitle,") &&
                tray.Contains("Strings.DiscordWatchdogAlertTextFormat") && tray.Contains("ToolTipIcon.Warning"));
            Check("110 tray wd toggle wired", tray.Contains("_statusForm.DiscordWatchdogToggleRequested += delegate (bool enabled) { ToggleDiscordWatchdog(enabled); };") &&
                tray.Contains("_controller.TrySetDiscordWatchdog(enabled)"));
            int alertStart = tray.IndexOf("private void OnDiscordWatchdogAlert", StringComparison.Ordinal);
            int alertEnd = alertStart >= 0 ? tray.IndexOf("private void CheckFlowseal", alertStart, StringComparison.Ordinal) : -1;
            string alertBody = alertStart >= 0 && alertEnd > alertStart ? tray.Substring(alertStart, alertEnd - alertStart) : "";
            Check("110 tray wd alert no auto action", alertBody.Length > 0 && alertBody.Contains("ShowBalloonTip") &&
                !alertBody.Contains("TryAutoSelect") && !alertBody.Contains("TryStart") && !alertBody.Contains("TryRunChain") &&
                !alertBody.Contains("TrySetDiscordWatchdog"), alertBody);

            string controller = File.ReadAllText(RepoPath("src/ZapretTray/Core/AppController.cs"), Encoding.UTF8);
            int completeStart = controller.IndexOf("private void CompleteDiscordWatchdog", StringComparison.Ordinal);
            int completeEnd = completeStart >= 0 ? controller.IndexOf("DiscordWatchdogAlertEventArgs args", completeStart, StringComparison.Ordinal) : -1;
            string completeBody = completeStart >= 0 && completeEnd > completeStart ? controller.Substring(completeStart, completeEnd - completeStart) : "";
            Check("110 ctrl complete no silent restart", completeBody.Length > 0 && !completeBody.Contains("_engineHost") &&
                !completeBody.Contains("TryAutoSelect") && !completeBody.Contains("TryStart") && !completeBody.Contains("TryRunChain") &&
                !completeBody.Contains("LaunchAlt"), completeBody);
            Check("110 ctrl complete no github or updates", completeBody.Length > 0 && !completeBody.Contains("_updateCheck") &&
                !completeBody.Contains("_flowsealUpdate") && !completeBody.Contains("_selfUpdate"), completeBody);
        }
    }

    internal static class TestExt110
    {
        public static bool Let<T>(this T value, Func<T, bool> action)
        {
            return action(value);
        }
    }
}
