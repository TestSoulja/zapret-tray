using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace ZapretTray.Core
{
    /// <summary>Константы проверок Discord-медиа и YouTube (шаг 2, §5 плана).</summary>
    public static class ProbeConstants
    {
        public const string DiscordMediaHost = "media.discordapp.net";
        public const string DiscordMediaIp = "162.159.141.232";
        public const string DiscordCdnHost = "cdn.discordapp.com";
        public const string DiscordCdnIp = "162.159.131.233";
        public const string DiscordProbePath = "/attachments/0/0/probe.png";
        public const int DiscordMaxTimeSec = 6;
        public const string YoutubeUrl = "https://www.youtube.com/";
        public const int YoutubeMaxTimeSec = 8;
        public const int OverallLimitMs = 30000;

        // Шаг 4: DoH-fallback для YouTube при отказе системного DNS (curl exit 6).
        public const string DohGoogleUrl = "https://dns.google/dns-query";
        public const string DohGoogleHost = "dns.google";
        public const string DohGoogleIp = "8.8.8.8";
        public const string DohCloudflareUrl = "https://cloudflare-dns.com/dns-query";
        public const string DohCloudflareHost = "cloudflare-dns.com";
        public const string DohCloudflareIp = "1.1.1.1";
        public const int DohMaxTimeSec = 8;

        public const string StateOk = "ok";
        public const string StatePartial = "partial";
        public const string StateFailed = "failed";
        public const string StateError = "error";
        public const string StateLimited = "limited";

        public const string ReasonOk = "ok";
        public const string ReasonTimeout = "timeout";
        public const string ReasonTls = "tls";
        public const string ReasonDns = "dns";
        public const string ReasonDnsBoth = "dns_system_and_doh";
        public const string ReasonRefused = "refused";
        public const string ReasonHttp403 = "http_403";
        public const string ReasonHttp421 = "http_421";
        public const string ReasonHttp429 = "http_429";
        public const string ReasonHttp4xx = "http_4xx";
        public const string ReasonHttp5xx = "http_5xx";
        public const string ReasonNoHttpCode = "no_http_code";
        public const string ReasonNoCurl = "nocurl";
        public const string ReasonOverallTimeout = "overall_timeout";
        public const string ReasonStartFailed = "start_failed";
        public const string ReasonInternal = "internal_error";
        public const string ReasonBusy = "busy";
        public const string ReasonCurlPrefix = "curl_";

        public static string DiscordMediaUrl
        {
            get { return "https://" + DiscordMediaHost + DiscordProbePath; }
        }

        public static string DiscordCdnUrl
        {
            get { return "https://" + DiscordCdnHost + DiscordProbePath; }
        }
    }

    public static class ProbeText
    {
        /// <summary>Человекочитаемая причина отказа/ошибки проверки.</summary>
        public static string DescribeReason(string reason)
        {
            if (string.IsNullOrEmpty(reason)) return "неизвестная причина";
            switch (reason)
            {
                case ProbeConstants.ReasonOk: return "ok";
                case ProbeConstants.ReasonTimeout: return "таймаут";
                case ProbeConstants.ReasonTls: return "TLS-ошибка";
                case ProbeConstants.ReasonDns: return "DNS не разрешился";
                case ProbeConstants.ReasonDnsBoth: return "DNS не разрешился (системный DNS и DoH)";
                case ProbeConstants.ReasonRefused: return "соединение отклонено";
                case ProbeConstants.ReasonHttp403: return "HTTP 403";
                case ProbeConstants.ReasonHttp421: return "HTTP 421";
                case ProbeConstants.ReasonHttp429: return "HTTP 429";
                case ProbeConstants.ReasonHttp4xx: return "HTTP 4xx";
                case ProbeConstants.ReasonHttp5xx: return "HTTP 5xx";
                case ProbeConstants.ReasonNoHttpCode: return "неожиданный ответ без HTTP-кода";
                case ProbeConstants.ReasonNoCurl: return "не найден curl.exe";
                case ProbeConstants.ReasonOverallTimeout: return "общий лимит 30 с";
                case ProbeConstants.ReasonStartFailed: return "не удалось запустить curl.exe";
                case ProbeConstants.ReasonInternal: return "внутренняя ошибка проверки";
                case ProbeConstants.ReasonBusy: return "проверка уже выполняется";
            }
            if (reason.StartsWith(ProbeConstants.ReasonCurlPrefix, StringComparison.Ordinal))
                return "curl, код " + reason.Substring(ProbeConstants.ReasonCurlPrefix.Length);
            return reason;
        }
    }

    public sealed class HostProbeResult
    {
        public string Host { get; set; }
        public string ResolveIp { get; set; }
        public string Url { get; set; }
        public bool Served { get; set; }
        /// <summary>Проверку не удалось выполнить (нет curl, общий лимит, ошибка запуска).</summary>
        public bool ErrorResult { get; set; }
        public string HttpCode { get; set; }
        public int ExitCode { get; set; }
        public string Reason { get; set; }
        public long ElapsedMs { get; set; }

        public HostProbeResult()
        {
            Host = "";
            ResolveIp = "";
            Url = "";
            HttpCode = "";
            ExitCode = -1;
            Reason = "";
        }
    }

    public sealed class DiscordProbeStatus
    {
        public string State { get; set; }
        public string Reason { get; set; }
        public List<HostProbeResult> Hosts { get; set; }
        public long ElapsedMs { get; set; }

        public DiscordProbeStatus()
        {
            State = ProbeConstants.StateError;
            Reason = ProbeConstants.ReasonInternal;
            Hosts = new List<HostProbeResult>();
        }

        public HostProbeResult Media
        {
            get { return Hosts.Count > 0 ? Hosts[0] : null; }
        }

        public HostProbeResult Cdn
        {
            get { return Hosts.Count > 1 ? Hosts[1] : null; }
        }

        /// <summary>Коды ответа в виде «200/200» (или «—» для отсутствующего кода).</summary>
        public string HttpSummary
        {
            get
            {
                string a = Media == null || string.IsNullOrEmpty(Media.HttpCode) ? "—" : Media.HttpCode;
                string b = Cdn == null || string.IsNullOrEmpty(Cdn.HttpCode) ? "—" : Cdn.HttpCode;
                return a + "/" + b;
            }
        }
    }

    /// <summary>Одна попытка проверки YouTube: системный DNS или DoH (с --resolve или без).</summary>
    public sealed class YoutubeProbeAttempt
    {
        public string Path { get; set; }
        public string Server { get; set; }
        public bool ResolveUsed { get; set; }
        public string ResolveIp { get; set; }
        public string Arguments { get; set; }
        public int ExitCode { get; set; }
        public string HttpCode { get; set; }
        public string State { get; set; }
        public string Reason { get; set; }
        public long ElapsedMs { get; set; }

        public YoutubeProbeAttempt()
        {
            Path = "";
            Server = "";
            ResolveIp = "";
            Arguments = "";
            ExitCode = -1;
            HttpCode = "";
            State = "";
            Reason = "";
        }
    }

    public sealed class YoutubeProbeStatus
    {
        public string State { get; set; }
        public string Reason { get; set; }
        public string HttpCode { get; set; }
        public int ExitCode { get; set; }
        public long ElapsedMs { get; set; }
        /// <summary>Ответ получен через DoH (системный DNS не разрешил хост).</summary>
        public bool ViaDoh { get; set; }
        /// <summary>DoH-сервер, через который получен ответ: dns.google / cloudflare-dns.com.</summary>
        public string DohServer { get; set; }
        /// <summary>Для DoH-хоста дополнительно использован --resolve с IP.</summary>
        public bool DohResolveUsed { get; set; }
        /// <summary>И системный DNS, и все DoH-попытки завершились DNS-ошибкой.</summary>
        public bool DnsBothFailed { get; set; }
        public List<YoutubeProbeAttempt> Attempts { get; set; }

        public YoutubeProbeStatus()
        {
            State = ProbeConstants.StateError;
            Reason = ProbeConstants.ReasonInternal;
            HttpCode = "";
            ExitCode = -1;
            DohServer = "";
            Attempts = new List<YoutubeProbeAttempt>();
        }

        /// <summary>Короткое описание пути для лога: system / doh:сервер(+resolve) / dns_system_and_doh.</summary>
        public string PathLabel
        {
            get
            {
                if (ViaDoh) return "doh:" + (string.IsNullOrEmpty(DohServer) ? "?" : DohServer) + (DohResolveUsed ? "+resolve" : "");
                if (DnsBothFailed) return "dns_system_and_doh";
                if (Attempts != null && Attempts.Count > 1) return "system+doh_failed";
                return "system";
            }
        }
    }

    public sealed class ProbeResults
    {
        public bool Completed { get; set; }
        public bool Stale { get; set; }
        public bool SkippedBusy { get; set; }
        public DateTime CheckedAtUtc { get; set; }
        public DiscordProbeStatus Discord { get; set; }
        public YoutubeProbeStatus Youtube { get; set; }
        public long DurationMs { get; set; }
        public string OverallError { get; set; }

        public ProbeResults()
        {
            Discord = new DiscordProbeStatus();
            Youtube = new YoutubeProbeStatus();
            OverallError = "";
        }

        public static ProbeResults BusySkipped()
        {
            ProbeResults r = new ProbeResults();
            r.SkippedBusy = true;
            r.OverallError = ProbeConstants.ReasonBusy;
            r.Discord.State = ProbeConstants.StateError;
            r.Discord.Reason = ProbeConstants.ReasonBusy;
            r.Youtube.State = ProbeConstants.StateError;
            r.Youtube.Reason = ProbeConstants.ReasonBusy;
            return r;
        }

        public static ProbeResults InternalError(string message)
        {
            ProbeResults r = new ProbeResults();
            r.Completed = true;
            r.OverallError = message ?? "";
            r.Discord.State = ProbeConstants.StateError;
            r.Discord.Reason = ProbeConstants.ReasonInternal;
            r.Youtube.State = ProbeConstants.StateError;
            r.Youtube.Reason = ProbeConstants.ReasonInternal;
            return r;
        }
    }

    public sealed class ProbeProcessResult
    {
        public bool Started { get; set; }
        public bool TimedOut { get; set; }
        public int ExitCode { get; set; }
        public string StandardOutput { get; set; }
        public string StandardError { get; set; }
        public long ElapsedMs { get; set; }
        public string StartError { get; set; }

        public ProbeProcessResult()
        {
            ExitCode = -1;
            StandardOutput = "";
            StandardError = "";
            StartError = "";
        }
    }

    public interface IProbeProcessRunner
    {
        bool FileExists(string fileName);
        /// <summary>Запускает процесс без shell и убивает его по истечении timeoutMs.</summary>
        ProbeProcessResult Run(string fileName, string arguments, int timeoutMs);
    }

    /// <summary>Продакшн-раннер: прямой запуск curl.exe без shell, скрыто, с убийством по таймауту.</summary>
    public sealed class CurlProcessRunner : IProbeProcessRunner
    {
        public bool FileExists(string fileName)
        {
            try { return File.Exists(fileName); }
            catch (Exception) { return false; }
        }

        public ProbeProcessResult Run(string fileName, string arguments, int timeoutMs)
        {
            ProbeProcessResult result = new ProbeProcessResult();
            Stopwatch watch = Stopwatch.StartNew();
            if (timeoutMs < 1) timeoutMs = 1;
            try
            {
                ProcessStartInfo info = new ProcessStartInfo();
                info.FileName = fileName;
                info.Arguments = arguments;
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                info.RedirectStandardOutput = true;
                info.RedirectStandardError = true;
                info.StandardOutputEncoding = new UTF8Encoding(false);
                info.StandardErrorEncoding = new UTF8Encoding(false);

                using (Process process = new Process())
                {
                    process.StartInfo = info;
                    if (!process.Start())
                    {
                        result.StartError = "процесс не стартовал";
                        return result;
                    }
                    result.Started = true;
                    System.Threading.Tasks.Task<string> outTask = process.StandardOutput.ReadToEndAsync();
                    System.Threading.Tasks.Task<string> errTask = process.StandardError.ReadToEndAsync();
                    bool exited = process.WaitForExit(timeoutMs);
                    if (!exited)
                    {
                        result.TimedOut = true;
                        try { process.Kill(); }
                        catch (Exception) { }
                        try { process.WaitForExit(2000); }
                        catch (Exception) { }
                    }
                    else
                    {
                        try { process.WaitForExit(); }
                        catch (Exception) { }
                    }
                    result.StandardOutput = WaitTask(outTask);
                    result.StandardError = WaitTask(errTask);
                    if (exited && !result.TimedOut)
                    {
                        try { result.ExitCode = process.ExitCode; }
                        catch (Exception) { result.ExitCode = -1; }
                    }
                }
            }
            catch (Exception ex)
            {
                if (!result.Started) result.StartError = ex.Message ?? "";
                else result.StartError = ex.Message ?? "";
            }
            finally
            {
                watch.Stop();
                result.ElapsedMs = watch.ElapsedMilliseconds;
            }
            return result;
        }

        private static string WaitTask(System.Threading.Tasks.Task<string> task)
        {
            try
            {
                if (task.Wait(1500)) return task.Result ?? "";
            }
            catch (Exception) { }
            return "";
        }
    }

    public interface IProbeService
    {
        /// <summary>Выполняет проверки последовательно. Второй одновременный вызов возвращает SkippedBusy.</summary>
        ProbeResults Run();
    }

    /// <summary>
    /// Проверки Discord-медиа (два хоста) и YouTube (сайт) через curl.exe (§5 плана).
    /// Один запуск за раз, общий лимит 30 с, зависший curl убивается.
    /// </summary>
    public sealed class ProbeService : IProbeService
    {
        private static readonly int[] TlsExitCodes = new int[] { 35, 51, 53, 54, 56, 58, 59, 60, 64, 66, 77, 80, 82, 83, 90, 91 };
        private static readonly Regex HttpCodeRegex = new Regex("^[1-5][0-9][0-9]$", RegexOptions.Compiled);

        private readonly string _logDirectory;
        private readonly IProbeProcessRunner _runner;
        private readonly string _curlPath;
        private readonly int _overallLimitMs;
        private readonly Func<DateTime> _utcNow;
        private int _running;

        public string CurlPath { get { return _curlPath; } }
        public int OverallLimitMs { get { return _overallLimitMs; } }
        public bool IsRunning { get { return Volatile.Read(ref _running) != 0; } }

        public ProbeService(string logDirectory, IProbeProcessRunner runner = null, string curlPath = null,
            int overallLimitMs = ProbeConstants.OverallLimitMs, Func<DateTime> utcNow = null)
        {
            _logDirectory = logDirectory ?? "";
            _runner = runner ?? new CurlProcessRunner();
            _curlPath = string.IsNullOrEmpty(curlPath) ? DefaultCurlPath() : curlPath;
            _overallLimitMs = overallLimitMs > 0 ? overallLimitMs : ProbeConstants.OverallLimitMs;
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
        }

        public static string DefaultCurlPath()
        {
            string root = Environment.GetEnvironmentVariable("SystemRoot");
            if (string.IsNullOrEmpty(root)) root = @"C:\Windows";
            return Path.Combine(root, @"System32\curl.exe");
        }

        /// <summary>
        /// Точные аргументы curl: GET без -L/-k/--parallel; --resolve только для Discord-хостов.
        /// </summary>
        public static string BuildCurlArguments(string url, int maxTimeSec, string resolveHost, string resolveIp)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("-s -o NUL -m ");
            sb.Append(maxTimeSec.ToString(CultureInfo.InvariantCulture));
            sb.Append(" -w \"%{http_code}\"");
            if (!string.IsNullOrEmpty(resolveHost) && !string.IsNullOrEmpty(resolveIp))
            {
                sb.Append(" --resolve ");
                sb.Append(resolveHost).Append(":443:").Append(resolveIp);
            }
            sb.Append(' ');
            sb.Append(url);
            return sb.ToString();
        }

        public static string DiscordMediaArguments()
        {
            return BuildCurlArguments(ProbeConstants.DiscordMediaUrl, ProbeConstants.DiscordMaxTimeSec,
                ProbeConstants.DiscordMediaHost, ProbeConstants.DiscordMediaIp);
        }

        public static string DiscordCdnArguments()
        {
            return BuildCurlArguments(ProbeConstants.DiscordCdnUrl, ProbeConstants.DiscordMaxTimeSec,
                ProbeConstants.DiscordCdnHost, ProbeConstants.DiscordCdnIp);
        }

        public static string YoutubeArguments()
        {
            return BuildCurlArguments(ProbeConstants.YoutubeUrl, ProbeConstants.YoutubeMaxTimeSec, null, null);
        }

        public ProbeResults Run()
        {
            if (Interlocked.CompareExchange(ref _running, 1, 0) != 0)
            {
                ProbeResults skipped = ProbeResults.BusySkipped();
                skipped.CheckedAtUtc = _utcNow();
                LogFiles.AppendAppLog(_logDirectory, Strings.ProbeSkippedBusyLog);
                return skipped;
            }
            try
            {
                Stopwatch overall = Stopwatch.StartNew();
                ProbeResults results = new ProbeResults();
                bool hasCurl = false;
                try { hasCurl = _runner.FileExists(_curlPath); }
                catch (Exception) { hasCurl = false; }

                results.Discord = ProbeDiscord(overall, hasCurl);
                results.Youtube = ProbeYoutube(overall, hasCurl);
                overall.Stop();
                results.DurationMs = overall.ElapsedMilliseconds;
                results.Completed = true;
                results.CheckedAtUtc = _utcNow();

                LogFiles.AppendAppLog(_logDirectory, string.Format(Strings.ProbeLogFormat,
                    results.Discord.State + "/" + results.Discord.Reason + " (" + results.Discord.HttpSummary + ")",
                    YoutubeLogSummary(results.Youtube),
                    results.DurationMs, results.OverallError));
                return results;
            }
            finally
            {
                Interlocked.Exchange(ref _running, 0);
            }
        }

        private DiscordProbeStatus ProbeDiscord(Stopwatch overall, bool hasCurl)
        {
            DiscordProbeStatus status = new DiscordProbeStatus();
            HostProbeResult media = ProbeHost(overall, hasCurl, ProbeConstants.DiscordMediaHost,
                ProbeConstants.DiscordMediaIp, ProbeConstants.DiscordMediaUrl, ProbeConstants.DiscordMaxTimeSec);
            HostProbeResult cdn = ProbeHost(overall, hasCurl, ProbeConstants.DiscordCdnHost,
                ProbeConstants.DiscordCdnIp, ProbeConstants.DiscordCdnUrl, ProbeConstants.DiscordMaxTimeSec);
            status.Hosts.Add(media);
            status.Hosts.Add(cdn);
            status.ElapsedMs = media.ElapsedMs + cdn.ElapsedMs;

            HostProbeResult firstError = media.ErrorResult ? media : (cdn.ErrorResult ? cdn : null);
            if (firstError != null)
            {
                status.State = ProbeConstants.StateError;
                status.Reason = firstError.Reason;
                return status;
            }

            int served = (media.Served ? 1 : 0) + (cdn.Served ? 1 : 0);
            if (served == 2)
            {
                status.State = ProbeConstants.StateOk;
                status.Reason = ProbeConstants.ReasonOk;
            }
            else if (served == 1)
            {
                status.State = ProbeConstants.StatePartial;
                status.Reason = media.Served ? cdn.Reason : media.Reason;
            }
            else
            {
                status.State = ProbeConstants.StateFailed;
                status.Reason = media.Reason;
            }
            return status;
        }

        private HostProbeResult ProbeHost(Stopwatch overall, bool hasCurl, string host, string ip, string url, int maxTimeSec)
        {
            HostProbeResult r = new HostProbeResult();
            r.Host = host;
            r.ResolveIp = ip;
            r.Url = url;
            if (!hasCurl)
            {
                r.ErrorResult = true;
                r.Reason = ProbeConstants.ReasonNoCurl;
                return r;
            }
            int remaining = _overallLimitMs - (int)overall.ElapsedMilliseconds;
            if (remaining <= 0)
            {
                r.ErrorResult = true;
                r.Reason = ProbeConstants.ReasonOverallTimeout;
                return r;
            }

            ProbeProcessResult pr;
            try
            {
                pr = _runner.Run(_curlPath, BuildCurlArguments(url, maxTimeSec, host, ip), remaining);
            }
            catch (Exception)
            {
                r.ErrorResult = true;
                r.Reason = ProbeConstants.ReasonStartFailed;
                return r;
            }
            if (pr == null)
            {
                r.ErrorResult = true;
                r.Reason = ProbeConstants.ReasonStartFailed;
                return r;
            }
            r.ElapsedMs = pr.ElapsedMs;
            r.ExitCode = pr.ExitCode;
            if (pr.TimedOut)
            {
                // Убит по общему лимиту ProbeService — это ошибка проверки, а не таймаут хоста.
                r.ErrorResult = true;
                r.Reason = ProbeConstants.ReasonOverallTimeout;
                return r;
            }
            if (!pr.Started)
            {
                r.ErrorResult = true;
                r.Reason = ProbeConstants.ReasonStartFailed;
                return r;
            }
            r.HttpCode = ExtractHttpCode(pr.StandardOutput);
            if (pr.ExitCode == 0)
            {
                int code;
                if (r.HttpCode.Length == 0 || !int.TryParse(r.HttpCode, NumberStyles.None, CultureInfo.InvariantCulture, out code))
                {
                    r.Reason = ProbeConstants.ReasonNoHttpCode;
                    return r;
                }
                if (code == 403) { r.Reason = ProbeConstants.ReasonHttp403; return r; }
                if (code == 421) { r.Reason = ProbeConstants.ReasonHttp421; return r; }
                if (code >= 500 && code <= 599) { r.Reason = ProbeConstants.ReasonHttp5xx; return r; }
                if (code >= 200 && code <= 499)
                {
                    r.Served = true;
                    r.Reason = ProbeConstants.ReasonOk;
                    return r;
                }
                r.Reason = ProbeConstants.ReasonNoHttpCode;
                return r;
            }
            r.Reason = ClassifyFailure(pr.ExitCode);
            return r;
        }

        /// <summary>Аргументы curl для YouTube через DoH; при DNS-отказе DoH-хоста добавляется --resolve.</summary>
        public static string YoutubeDohArguments(string dohUrl, string resolveHost, string resolveIp)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("-s -o NUL -m ");
            sb.Append(ProbeConstants.DohMaxTimeSec.ToString(CultureInfo.InvariantCulture));
            sb.Append(" -w \"%{http_code}\" --doh-url ");
            sb.Append(dohUrl);
            if (!string.IsNullOrEmpty(resolveHost) && !string.IsNullOrEmpty(resolveIp))
            {
                sb.Append(" --resolve ");
                sb.Append(resolveHost).Append(":443:").Append(resolveIp);
            }
            sb.Append(' ');
            sb.Append(ProbeConstants.YoutubeUrl);
            return sb.ToString();
        }

        private YoutubeProbeStatus ProbeYoutube(Stopwatch overall, bool hasCurl)
        {
            YoutubeProbeStatus status = new YoutubeProbeStatus();
            if (!hasCurl)
            {
                status.State = ProbeConstants.StateError;
                status.Reason = ProbeConstants.ReasonNoCurl;
                return status;
            }

            // 1. Системный DNS — как раньше. DoH вызывается только при DNS-ошибке (curl exit 6).
            YoutubeProbeAttempt system;
            string error;
            if (!RunYoutubeAttempt(overall, YoutubeArguments(), "system", "", "", false, out system, out error))
            {
                status.State = ProbeConstants.StateError;
                status.Reason = error;
                return status;
            }
            status.Attempts.Add(system);
            ApplyYoutubeAttempt(status, system, false);
            if (!(system.State == ProbeConstants.StateFailed && system.ExitCode == 6)) return status;

            // 2. DoH-fallback: dns.google, затем cloudflare-dns.com.
            //    Если сам DoH-хост не резолвится (exit 6 уже на DoH) — повтор с --resolve на IP.
            string[] dohUrls = new string[] { ProbeConstants.DohGoogleUrl, ProbeConstants.DohCloudflareUrl };
            string[] dohHosts = new string[] { ProbeConstants.DohGoogleHost, ProbeConstants.DohCloudflareHost };
            string[] dohIps = new string[] { ProbeConstants.DohGoogleIp, ProbeConstants.DohCloudflareIp };
            for (int i = 0; i < dohUrls.Length; i++)
            {
                YoutubeProbeAttempt plain;
                string plainArgs = YoutubeDohArguments(dohUrls[i], null, null);
                if (!RunYoutubeAttempt(overall, plainArgs, "doh", dohHosts[i], "", false, out plain, out error))
                {
                    status.Attempts.Add(plain);
                    status.State = ProbeConstants.StateError;
                    status.Reason = error;
                    return status;
                }
                status.Attempts.Add(plain);
                if (plain.State != ProbeConstants.StateFailed)
                {
                    ApplyYoutubeAttempt(status, plain, true);
                    status.DohServer = dohHosts[i];
                    status.DohResolveUsed = false;
                    return status;
                }
                if (plain.ExitCode != 6) continue;

                YoutubeProbeAttempt resolved;
                string resolveArgs = YoutubeDohArguments(dohUrls[i], dohHosts[i], dohIps[i]);
                if (!RunYoutubeAttempt(overall, resolveArgs, "doh-resolve", dohHosts[i], dohIps[i], true, out resolved, out error))
                {
                    status.Attempts.Add(resolved);
                    status.State = ProbeConstants.StateError;
                    status.Reason = error;
                    return status;
                }
                status.Attempts.Add(resolved);
                if (resolved.State != ProbeConstants.StateFailed)
                {
                    ApplyYoutubeAttempt(status, resolved, true);
                    status.DohServer = dohHosts[i];
                    status.DohResolveUsed = true;
                    return status;
                }
            }

            // 3. И системный DNS, и DoH не дали результата — честная причина.
            YoutubeProbeAttempt last = status.Attempts[status.Attempts.Count - 1];
            status.State = ProbeConstants.StateFailed;
            status.Reason = ProbeConstants.ReasonDnsBoth;
            status.DnsBothFailed = true;
            status.HttpCode = "";
            status.ExitCode = last.ExitCode;
            status.ElapsedMs = last.ElapsedMs;
            return status;
        }

        private bool RunYoutubeAttempt(Stopwatch overall, string arguments, string path, string server, string resolveIp,
            bool resolveUsed, out YoutubeProbeAttempt attempt, out string errorReason)
        {
            attempt = new YoutubeProbeAttempt();
            attempt.Path = path;
            attempt.Server = server ?? "";
            attempt.ResolveIp = resolveIp ?? "";
            attempt.ResolveUsed = resolveUsed;
            attempt.Arguments = arguments ?? "";
            errorReason = "";

            int remaining = _overallLimitMs - (int)overall.ElapsedMilliseconds;
            if (remaining <= 0)
            {
                errorReason = ProbeConstants.ReasonOverallTimeout;
                return false;
            }

            ProbeProcessResult pr;
            try
            {
                pr = _runner.Run(_curlPath, arguments, remaining);
            }
            catch (Exception)
            {
                errorReason = ProbeConstants.ReasonStartFailed;
                return false;
            }
            if (pr == null)
            {
                errorReason = ProbeConstants.ReasonStartFailed;
                return false;
            }
            attempt.ElapsedMs = pr.ElapsedMs;
            attempt.ExitCode = pr.ExitCode;
            if (pr.TimedOut)
            {
                errorReason = ProbeConstants.ReasonOverallTimeout;
                return false;
            }
            if (!pr.Started)
            {
                errorReason = ProbeConstants.ReasonStartFailed;
                return false;
            }

            attempt.HttpCode = ExtractHttpCode(pr.StandardOutput);
            if (pr.ExitCode == 0)
            {
                int code;
                if (attempt.HttpCode.Length == 0 || !int.TryParse(attempt.HttpCode, NumberStyles.None, CultureInfo.InvariantCulture, out code))
                {
                    attempt.State = ProbeConstants.StateFailed;
                    attempt.Reason = ProbeConstants.ReasonNoHttpCode;
                    return true;
                }
                if (code >= 200 && code <= 399)
                {
                    attempt.State = ProbeConstants.StateOk;
                    attempt.Reason = ProbeConstants.ReasonOk;
                    return true;
                }
                if (code == 429)
                {
                    attempt.State = ProbeConstants.StateLimited;
                    attempt.Reason = ProbeConstants.ReasonHttp429;
                    return true;
                }
                if (code >= 400 && code <= 499)
                {
                    attempt.State = ProbeConstants.StateLimited;
                    attempt.Reason = ProbeConstants.ReasonHttp4xx;
                    return true;
                }
                if (code >= 500 && code <= 599)
                {
                    attempt.State = ProbeConstants.StateLimited;
                    attempt.Reason = ProbeConstants.ReasonHttp5xx;
                    return true;
                }
                // 1xx и прочее — не считаем успехом.
                attempt.State = ProbeConstants.StateFailed;
                attempt.Reason = ProbeConstants.ReasonNoHttpCode;
                return true;
            }

            attempt.State = ProbeConstants.StateFailed;
            attempt.Reason = ClassifyFailure(pr.ExitCode);
            return true;
        }

        private static void ApplyYoutubeAttempt(YoutubeProbeStatus status, YoutubeProbeAttempt attempt, bool viaDoh)
        {
            status.State = attempt.State;
            status.Reason = attempt.Reason;
            status.HttpCode = attempt.HttpCode;
            status.ExitCode = attempt.ExitCode;
            status.ElapsedMs = attempt.ElapsedMs;
            status.ViaDoh = viaDoh && attempt.State != ProbeConstants.StateError;
        }

        /// <summary>Строка YouTube для лога проверок: путь (system/DoH) и число попыток.</summary>
        public static string YoutubeLogSummary(YoutubeProbeStatus y)
        {
            if (y == null) return "";
            string s = (y.State ?? "") + "/" + (y.Reason ?? "") +
                (string.IsNullOrEmpty(y.HttpCode) ? "" : " (" + y.HttpCode + ")") +
                " [путь=" + y.PathLabel + ", попыток=" + (y.Attempts == null ? 0 : y.Attempts.Count) + "]";
            return s;
        }

        public static string ClassifyFailure(int exitCode)
        {
            if (exitCode == 28) return ProbeConstants.ReasonTimeout;
            if (TlsExitCodes.Contains(exitCode)) return ProbeConstants.ReasonTls;
            if (exitCode == 5 || exitCode == 6) return ProbeConstants.ReasonDns;
            if (exitCode == 7) return ProbeConstants.ReasonRefused;
            return ProbeConstants.ReasonCurlPrefix + exitCode.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>HTTP-код из stdout curl: последняя непустая строка, ровно три цифры.</summary>
        public static string ExtractHttpCode(string stdout)
        {
            if (string.IsNullOrEmpty(stdout)) return "";
            string[] lines = stdout.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = lines.Length - 1; i >= 0; i--)
            {
                string line = lines[i].Trim();
                if (line.Length == 0) continue;
                return HttpCodeRegex.IsMatch(line) ? line : "";
            }
            return "";
        }
    }
}
