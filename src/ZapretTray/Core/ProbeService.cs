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

        public const string StateOk = "ok";
        public const string StatePartial = "partial";
        public const string StateFailed = "failed";
        public const string StateError = "error";
        public const string StateLimited = "limited";

        public const string ReasonOk = "ok";
        public const string ReasonTimeout = "timeout";
        public const string ReasonTls = "tls";
        public const string ReasonDns = "dns";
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

    public sealed class YoutubeProbeStatus
    {
        public string State { get; set; }
        public string Reason { get; set; }
        public string HttpCode { get; set; }
        public int ExitCode { get; set; }
        public long ElapsedMs { get; set; }

        public YoutubeProbeStatus()
        {
            State = ProbeConstants.StateError;
            Reason = ProbeConstants.ReasonInternal;
            HttpCode = "";
            ExitCode = -1;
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
                    results.Youtube.State + "/" + results.Youtube.Reason +
                        (string.IsNullOrEmpty(results.Youtube.HttpCode) ? "" : " (" + results.Youtube.HttpCode + ")"),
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

        private YoutubeProbeStatus ProbeYoutube(Stopwatch overall, bool hasCurl)
        {
            YoutubeProbeStatus status = new YoutubeProbeStatus();
            if (!hasCurl)
            {
                status.State = ProbeConstants.StateError;
                status.Reason = ProbeConstants.ReasonNoCurl;
                return status;
            }
            int remaining = _overallLimitMs - (int)overall.ElapsedMilliseconds;
            if (remaining <= 0)
            {
                status.State = ProbeConstants.StateError;
                status.Reason = ProbeConstants.ReasonOverallTimeout;
                return status;
            }

            ProbeProcessResult pr;
            try
            {
                pr = _runner.Run(_curlPath, YoutubeArguments(), remaining);
            }
            catch (Exception)
            {
                status.State = ProbeConstants.StateError;
                status.Reason = ProbeConstants.ReasonStartFailed;
                return status;
            }
            if (pr == null)
            {
                status.State = ProbeConstants.StateError;
                status.Reason = ProbeConstants.ReasonStartFailed;
                return status;
            }
            status.ElapsedMs = pr.ElapsedMs;
            status.ExitCode = pr.ExitCode;
            if (pr.TimedOut)
            {
                status.State = ProbeConstants.StateError;
                status.Reason = ProbeConstants.ReasonOverallTimeout;
                return status;
            }
            if (!pr.Started)
            {
                status.State = ProbeConstants.StateError;
                status.Reason = ProbeConstants.ReasonStartFailed;
                return status;
            }

            status.HttpCode = ExtractHttpCode(pr.StandardOutput);
            if (pr.ExitCode == 0)
            {
                int code;
                if (status.HttpCode.Length == 0 || !int.TryParse(status.HttpCode, NumberStyles.None, CultureInfo.InvariantCulture, out code))
                {
                    status.State = ProbeConstants.StateFailed;
                    status.Reason = ProbeConstants.ReasonNoHttpCode;
                    return status;
                }
                if (code >= 200 && code <= 399)
                {
                    status.State = ProbeConstants.StateOk;
                    status.Reason = ProbeConstants.ReasonOk;
                    return status;
                }
                if (code == 429)
                {
                    status.State = ProbeConstants.StateLimited;
                    status.Reason = ProbeConstants.ReasonHttp429;
                    return status;
                }
                if (code >= 400 && code <= 499)
                {
                    status.State = ProbeConstants.StateLimited;
                    status.Reason = ProbeConstants.ReasonHttp4xx;
                    return status;
                }
                if (code >= 500 && code <= 599)
                {
                    status.State = ProbeConstants.StateLimited;
                    status.Reason = ProbeConstants.ReasonHttp5xx;
                    return status;
                }
                // 1xx и прочее — не считаем успехом.
                status.State = ProbeConstants.StateFailed;
                status.Reason = ProbeConstants.ReasonNoHttpCode;
                return status;
            }

            status.State = ProbeConstants.StateFailed;
            status.Reason = ClassifyFailure(pr.ExitCode);
            return status;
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
