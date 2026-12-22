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
        public const string YoutubeHost = "www.youtube.com";
        public const string YoutubeUrl = "https://www.youtube.com/";
        public const int YoutubeMaxTimeSec = 8;
        // 1.1.0: расширенная YouTube-проба — сайт + превью + видео-хост (все обязательны).
        public const string YoutubePreviewHost = "i.ytimg.com";
        public const string YoutubePreviewUrl = "https://i.ytimg.com/vi/dQw4w9WgXcQ/default.jpg";
        public const int YoutubePreviewMaxTimeSec = 6;
        public const string YoutubeWriteFormatHttpCode = "%{http_code}";
        public const string YoutubePreviewWriteFormat = "%{http_code} %{size_download}";
        // Корень redirector.googlevideo.com может отдавать TLS-ошибку (curl exit 35), а
        // /generate_204 без подписи стабильно отвечает HTTP 204 — выбран как видео-хост.
        public const string YoutubeVideoHost = "redirector.googlevideo.com";
        public const string YoutubeVideoUrl = "https://redirector.googlevideo.com/generate_204";
        public const int YoutubeVideoMaxTimeSec = 6;
        public const int OverallLimitMs = 30000;

        // 1.1.0: диагностика голоса Discord (только DNS + TCP; UDP не проверяется).
        public const string DiscordVoiceHost = "discord.media";
        public static readonly int[] DiscordVoicePorts = new int[] { 2053, 2083, 2087, 2096, 8443 };
        public const int DiscordVoiceMaxTimeMs = 5000;
        public const int DiscordVoiceDnsTimeoutMs = 1500;
        public const int DiscordVoicePortTimeoutMs = 1000;
        public const int WatchdogProbeLimitMs = 20000;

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
        public const string ReasonPartial = "partial";
        public const string ReasonEmptyBody = "empty_body";
        public const string ReasonHttpNot200 = "http_not_200";
        public const string ReasonDnsTimeout = "dns_timeout";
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
                case ProbeConstants.ReasonPartial: return "частично";
                case ProbeConstants.ReasonEmptyBody: return "пустой ответ";
                case ProbeConstants.ReasonHttpNot200: return "ответ не HTTP 200";
                case ProbeConstants.ReasonDnsTimeout: return "таймаут DNS";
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
        /// <summary>1.1.0: к какой подпробе относится попытка: site / preview / video.</summary>
        public string SubProbe { get; set; }
        public string Path { get; set; }
        public string Server { get; set; }
        public bool ResolveUsed { get; set; }
        public string ResolveIp { get; set; }
        public string Arguments { get; set; }
        public int ExitCode { get; set; }
        public string HttpCode { get; set; }
        public long BodyBytes { get; set; }
        public string State { get; set; }
        public string Reason { get; set; }
        public long ElapsedMs { get; set; }

        public YoutubeProbeAttempt()
        {
            BodyBytes = -1;
            SubProbe = "";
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

    /// <summary>1.1.0: результат одной обязательной подпробы YouTube (сайт / превью / видео-хост).</summary>
    public sealed class YoutubeSubProbeStatus
    {
        public string Key { get; set; }
        public string Label { get; set; }
        public string Host { get; set; }
        public string Url { get; set; }
        public string State { get; set; }
        public string Reason { get; set; }
        public string HttpCode { get; set; }
        public int ExitCode { get; set; }
        /// <summary>Размер тела ответа в байтах; -1 — не измерялся (нужен только превью).</summary>
        public long BodyBytes { get; set; }
        public long ElapsedMs { get; set; }
        public bool ViaDoh { get; set; }
        public string DohServer { get; set; }
        public bool DohResolveUsed { get; set; }
        public bool DnsBothFailed { get; set; }
        public List<YoutubeProbeAttempt> Attempts { get; set; }

        public YoutubeSubProbeStatus()
        {
            Key = "";
            Label = "";
            Host = "";
            Url = "";
            State = ProbeConstants.StateError;
            Reason = ProbeConstants.ReasonInternal;
            HttpCode = "";
            ExitCode = -1;
            BodyBytes = -1;
            DohServer = "";
            Attempts = new List<YoutubeProbeAttempt>();
        }

        public string PathLabel
        {
            get
            {
                if (ViaDoh) return "doh:" + (string.IsNullOrEmpty(DohServer) ? "?" : DohServer) + (DohResolveUsed ? "+resolve" : "");
                if (DnsBothFailed) return "dns_system_and_doh";
                if (YoutubeProbeStatus.HasDohAttempt(Attempts)) return "system+doh_failed";
                return "system";
            }
        }

        /// <summary>Короткая запись для лога: «сайт 200» или «превью: i.ytimg.com timeout (000)».</summary>
        public string ShortText
        {
            get
            {
                if (State == ProbeConstants.StateOk)
                {
                    string code = string.IsNullOrEmpty(HttpCode) ? "ok" : HttpCode;
                    return Label + " " + code;
                }
                string why = string.IsNullOrEmpty(Reason) ? (State ?? "") : Reason;
                string suffix = string.IsNullOrEmpty(HttpCode) ? "" : " (" + HttpCode + ")";
                return Label + ": " + Host + " " + why + suffix;
            }
        }

        /// <summary>Запись для окна/замечаний: понятная причина вместо кода.</summary>
        public string DisplayText
        {
            get
            {
                if (State == ProbeConstants.StateOk)
                {
                    string code = string.IsNullOrEmpty(HttpCode) ? "ok" : HttpCode;
                    return Label + " " + code;
                }
                string why = ProbeText.DescribeReason(Reason);
                string suffix = string.IsNullOrEmpty(HttpCode) ? "" : " (" + HttpCode + ")";
                return Label + ": " + Host + " — " + why + suffix;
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
        /// <summary>Ответ получен через DoH (системный DNS не разрешил хост).</summary>
        public bool ViaDoh { get; set; }
        /// <summary>DoH-сервер, через который получен ответ: dns.google / cloudflare-dns.com.</summary>
        public string DohServer { get; set; }
        /// <summary>Для DoH-хоста дополнительно использован --resolve с IP.</summary>
        public bool DohResolveUsed { get; set; }
        /// <summary>И системный DNS, и все DoH-попытки завершились DNS-ошибкой.</summary>
        public bool DnsBothFailed { get; set; }
        /// <summary>1.1.0: обязательные подпробы: site, preview, video (в этом порядке).</summary>
        public List<YoutubeSubProbeStatus> SubProbes { get; set; }
        public List<YoutubeProbeAttempt> Attempts { get; set; }

        public YoutubeProbeStatus()
        {
            State = ProbeConstants.StateError;
            Reason = ProbeConstants.ReasonInternal;
            HttpCode = "";
            ExitCode = -1;
            DohServer = "";
            SubProbes = new List<YoutubeSubProbeStatus>();
            Attempts = new List<YoutubeProbeAttempt>();
        }

        public YoutubeSubProbeStatus FindSubProbe(string key)
        {
            if (SubProbes == null) return null;
            foreach (YoutubeSubProbeStatus sub in SubProbes)
                if (sub != null && string.Equals(sub.Key, key, StringComparison.Ordinal)) return sub;
            return null;
        }

        public YoutubeSubProbeStatus Site { get { return FindSubProbe("site"); } }
        public YoutubeSubProbeStatus Preview { get { return FindSubProbe("preview"); } }
        public YoutubeSubProbeStatus Video { get { return FindSubProbe("video"); } }

        /// <summary>Короткое описание подпроб для лога: «сайт 200, превью 200, видео 204».</summary>
        public string ShortText
        {
            get
            {
                if (SubProbes != null && SubProbes.Count > 0)
                {
                    List<string> parts = new List<string>();
                    foreach (YoutubeSubProbeStatus sub in SubProbes)
                        if (sub != null) parts.Add(sub.ShortText);
                    return string.Join(", ", parts.ToArray());
                }
                if (!string.IsNullOrEmpty(HttpCode)) return HttpCode;
                return State ?? "";
            }
        }

        /// <summary>Понятное описание подпроб для окна/замечаний.</summary>
        public string DetailText
        {
            get
            {
                if (SubProbes != null && SubProbes.Count > 0)
                {
                    List<string> parts = new List<string>();
                    foreach (YoutubeSubProbeStatus sub in SubProbes)
                        if (sub != null) parts.Add(sub.DisplayText);
                    return string.Join(", ", parts.ToArray());
                }
                return ShortText;
            }
        }

        /// <summary>Есть ли хотя бы одна не-OK подпроба (для partial/limited/failed).</summary>
        public bool HasFailedSubProbe
        {
            get
            {
                if (SubProbes == null) return false;
                foreach (YoutubeSubProbeStatus sub in SubProbes)
                    if (sub != null && sub.State != ProbeConstants.StateOk) return true;
                return false;
            }
        }

        /// <summary>Короткое описание пути для лога: system / doh:сервер(+resolve) / dns_system_and_doh.</summary>
        public string PathLabel
        {
            get
            {
                if (ViaDoh) return "doh:" + (string.IsNullOrEmpty(DohServer) ? "?" : DohServer) + (DohResolveUsed ? "+resolve" : "");
                if (DnsBothFailed) return "dns_system_and_doh";
                if (HasDohAttempt(Attempts)) return "system+doh_failed";
                return "system";
            }
        }

        internal static bool HasDohAttempt(List<YoutubeProbeAttempt> attempts)
        {
            if (attempts == null) return false;
            foreach (YoutubeProbeAttempt a in attempts)
            {
                if (a != null && a.Path != null && a.Path.StartsWith("doh", StringComparison.Ordinal)) return true;
            }
            return false;
        }
    }

    public sealed class ProbeResults
    {
        public bool YoutubeSkipped { get; set; }
        public bool Completed { get; set; }
        public bool Stale { get; set; }
        public bool SkippedBusy { get; set; }
        public DateTime CheckedAtUtc { get; set; }
        public DiscordProbeStatus Discord { get; set; }
        public YoutubeProbeStatus Youtube { get; set; }
        /// <summary>1.1.0: диагностика голоса Discord (DNS + TCP; UDP не проверяется). Не влияет на вердикт/автоподбор.</summary>
        public DiscordVoiceStatus Voice { get; set; }
        public long DurationMs { get; set; }
        public string OverallError { get; set; }

        public ProbeResults()
        {
            Discord = new DiscordProbeStatus();
            Youtube = new YoutubeProbeStatus();
            Voice = new DiscordVoiceStatus();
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
            r.Voice.State = ProbeConstants.StateError;
            r.Voice.Reason = ProbeConstants.ReasonBusy;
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
            r.Voice.State = ProbeConstants.StateError;
            r.Voice.Reason = ProbeConstants.ReasonInternal;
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
        ProbeResults Run(bool includeYoutube = true);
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
        private readonly IDiscordVoiceProbe _voiceProbe;
        private int _running;

        public string CurlPath { get { return _curlPath; } }
        public int OverallLimitMs { get { return _overallLimitMs; } }
        public bool IsRunning { get { return Volatile.Read(ref _running) != 0; } }

        public ProbeService(string logDirectory, IProbeProcessRunner runner = null, string curlPath = null,
            int overallLimitMs = ProbeConstants.OverallLimitMs, Func<DateTime> utcNow = null, IDiscordVoiceProbe voiceProbe = null)
        {
            _logDirectory = logDirectory ?? "";
            _runner = runner ?? new CurlProcessRunner();
            _curlPath = string.IsNullOrEmpty(curlPath) ? DefaultCurlPath() : curlPath;
            _overallLimitMs = overallLimitMs > 0 ? overallLimitMs : ProbeConstants.OverallLimitMs;
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            _voiceProbe = voiceProbe ?? new SystemDiscordVoiceProbe();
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

        /// <summary>1.1.0: аргументы curl для подпробы YouTube с произвольным URL и форматом -w.</summary>
        public static string BuildYoutubeArguments(string url, int maxTimeSec, string writeFormat)
        {
            string format = string.IsNullOrEmpty(writeFormat) ? "%{http_code}" : writeFormat;
            StringBuilder sb = new StringBuilder();
            sb.Append("-s -o NUL -m ");
            sb.Append(maxTimeSec.ToString(CultureInfo.InvariantCulture));
            sb.Append(" -w \"");
            sb.Append(format);
            sb.Append("\" ");
            sb.Append(url);
            return sb.ToString();
        }

        public static string YoutubePreviewArguments()
        {
            return BuildYoutubeArguments(ProbeConstants.YoutubePreviewUrl, ProbeConstants.YoutubePreviewMaxTimeSec,
                ProbeConstants.YoutubePreviewWriteFormat);
        }

        public static string YoutubeVideoArguments()
        {
            return BuildYoutubeArguments(ProbeConstants.YoutubeVideoUrl, ProbeConstants.YoutubeVideoMaxTimeSec,
                ProbeConstants.YoutubeWriteFormatHttpCode);
        }

        public ProbeResults Run(bool includeYoutube = true)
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
                results.YoutubeSkipped = !includeYoutube;
                if (includeYoutube) results.Youtube = ProbeYoutube(overall, hasCurl);
                // 1.1.0: голос Discord — отдельная диагностика, не влияет на Discord-медиа и вердикт.
                // Свой бюджет не больше 5 с; при исчерпанном общем лимите даём минимум 0.5 с.
                int remaining = _overallLimitMs - (int)overall.ElapsedMilliseconds;
                if (remaining < 500) remaining = 500;
                if (remaining > ProbeConstants.DiscordVoiceMaxTimeMs) remaining = ProbeConstants.DiscordVoiceMaxTimeMs;
                results.Voice = ProbeVoiceSafe(remaining);
                overall.Stop();
                results.DurationMs = overall.ElapsedMilliseconds;
                results.Completed = true;
                results.CheckedAtUtc = _utcNow();

                LogFiles.AppendAppLog(_logDirectory, string.Format(Strings.ProbeLogFormat,
                    results.Discord.State + "/" + results.Discord.Reason + " (" + results.Discord.HttpSummary + ")",
                    includeYoutube ? YoutubeLogSummary(results.Youtube) : Strings.YoutubeIgnored,
                    results.Voice == null ? "" : results.Voice.LogSummary,
                    results.DurationMs, results.OverallError));
                return results;
            }
            finally
            {
                Interlocked.Exchange(ref _running, 0);
            }
        }

        /// <summary>
        /// 1.1.0: лёгкая проверка только Discord-медиа и голоса (для watchdog).
        /// YouTube, GitHub и остальные проверки не выполняются; лог «Проверки: …» не пишется.
        /// </summary>
        public DiscordWatchdogResult RunDiscordOnly()
        {
            Stopwatch overall = Stopwatch.StartNew();
            bool hasCurl = false;
            try { hasCurl = _runner.FileExists(_curlPath); }
            catch (Exception) { hasCurl = false; }
            DiscordProbeStatus discord = ProbeDiscord(overall, hasCurl);
            int remaining = ProbeConstants.WatchdogProbeLimitMs - (int)overall.ElapsedMilliseconds;
            if (remaining < 500) remaining = 500;
            if (remaining > ProbeConstants.DiscordVoiceMaxTimeMs) remaining = ProbeConstants.DiscordVoiceMaxTimeMs;
            DiscordVoiceStatus voice = ProbeVoiceSafe(remaining);
            overall.Stop();
            return DiscordWatchdogResult.Create(discord, voice);
        }

        private DiscordVoiceStatus ProbeVoiceSafe(int timeoutMs)
        {
            if (timeoutMs > ProbeConstants.DiscordVoiceMaxTimeMs) timeoutMs = ProbeConstants.DiscordVoiceMaxTimeMs;
            if (timeoutMs < 1) timeoutMs = 1;
            try
            {
                DiscordVoiceStatus status = _voiceProbe == null ? null : _voiceProbe.Probe(timeoutMs);
                if (status != null) return status;
                return InternalVoiceError();
            }
            catch (Exception)
            {
                return InternalVoiceError();
            }
        }

        private static DiscordVoiceStatus InternalVoiceError()
        {
            DiscordVoiceStatus status = new DiscordVoiceStatus();
            status.State = ProbeConstants.StateError;
            status.Reason = ProbeConstants.ReasonInternal;
            status.UdpChecked = false;
            return status;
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

        /// <summary>Аргументы curl для сайта YouTube через DoH; при DNS-отказе DoH-хоста добавляется --resolve.</summary>
        public static string YoutubeDohArguments(string dohUrl, string resolveHost, string resolveIp)
        {
            return YoutubeDohArguments(dohUrl, resolveHost, resolveIp, ProbeConstants.YoutubeUrl,
                ProbeConstants.YoutubeWriteFormatHttpCode);
        }

        /// <summary>1.1.0: DoH-аргументы для произвольной подпробы (URL и формат -w).</summary>
        public static string YoutubeDohArguments(string dohUrl, string resolveHost, string resolveIp, string url, string writeFormat)
        {
            string format = string.IsNullOrEmpty(writeFormat) ? ProbeConstants.YoutubeWriteFormatHttpCode : writeFormat;
            string target = string.IsNullOrEmpty(url) ? ProbeConstants.YoutubeUrl : url;
            StringBuilder sb = new StringBuilder();
            sb.Append("-s -o NUL -m ");
            sb.Append(ProbeConstants.DohMaxTimeSec.ToString(CultureInfo.InvariantCulture));
            sb.Append(" -w \"");
            sb.Append(format);
            sb.Append("\" --doh-url ");
            sb.Append(dohUrl);
            if (!string.IsNullOrEmpty(resolveHost) && !string.IsNullOrEmpty(resolveIp))
            {
                sb.Append(" --resolve ");
                sb.Append(resolveHost).Append(":443:").Append(resolveIp);
            }
            sb.Append(' ');
            sb.Append(target);
            return sb.ToString();
        }

        private sealed class YoutubeProbeSpec
        {
            public string Key;
            public string Label;
            public string Host;
            public string Url;
            public int MaxTimeSec;
            public string WriteFormat;
            public bool PreviewStrict;
            public bool VideoAnyHttp;
        }

        private static YoutubeProbeSpec[] BuildYoutubeSpecs()
        {
            YoutubeProbeSpec site = new YoutubeProbeSpec();
            site.Key = "site";
            site.Label = "сайт";
            site.Host = ProbeConstants.YoutubeHost;
            site.Url = ProbeConstants.YoutubeUrl;
            site.MaxTimeSec = ProbeConstants.YoutubeMaxTimeSec;
            site.WriteFormat = ProbeConstants.YoutubeWriteFormatHttpCode;

            YoutubeProbeSpec preview = new YoutubeProbeSpec();
            preview.Key = "preview";
            preview.Label = "превью";
            preview.Host = ProbeConstants.YoutubePreviewHost;
            preview.Url = ProbeConstants.YoutubePreviewUrl;
            preview.MaxTimeSec = ProbeConstants.YoutubePreviewMaxTimeSec;
            preview.WriteFormat = ProbeConstants.YoutubePreviewWriteFormat;
            preview.PreviewStrict = true;

            YoutubeProbeSpec video = new YoutubeProbeSpec();
            video.Key = "video";
            video.Label = "видео";
            video.Host = ProbeConstants.YoutubeVideoHost;
            video.Url = ProbeConstants.YoutubeVideoUrl;
            video.MaxTimeSec = ProbeConstants.YoutubeVideoMaxTimeSec;
            video.WriteFormat = ProbeConstants.YoutubeWriteFormatHttpCode;
            video.VideoAnyHttp = true;

            return new YoutubeProbeSpec[] { site, preview, video };
        }

        /// <summary>
        /// 1.1.0: YouTube = три обязательные подпробы (сайт, превью, видео-хост).
        /// Каждая подпроба при DNS-ошибке (curl exit 6) отдельно уходит в DoH-fallback.
        /// </summary>
        private YoutubeProbeStatus ProbeYoutube(Stopwatch overall, bool hasCurl)
        {
            YoutubeProbeStatus status = new YoutubeProbeStatus();
            YoutubeProbeSpec[] specs = BuildYoutubeSpecs();
            if (!hasCurl)
            {
                status.State = ProbeConstants.StateError;
                status.Reason = ProbeConstants.ReasonNoCurl;
                foreach (YoutubeProbeSpec spec in specs)
                {
                    YoutubeSubProbeStatus sub = new YoutubeSubProbeStatus();
                    sub.Key = spec.Key;
                    sub.Label = spec.Label;
                    sub.Host = spec.Host;
                    sub.Url = spec.Url;
                    sub.State = ProbeConstants.StateError;
                    sub.Reason = ProbeConstants.ReasonNoCurl;
                    status.SubProbes.Add(sub);
                }
                return status;
            }

            foreach (YoutubeProbeSpec spec in specs)
            {
                YoutubeSubProbeStatus sub = ProbeYoutubeSub(overall, spec);
                status.SubProbes.Add(sub);
                if (sub.Attempts != null)
                {
                    foreach (YoutubeProbeAttempt a in sub.Attempts)
                    {
                        if (a != null) a.SubProbe = spec.Key;
                        status.Attempts.Add(a);
                    }
                }
                // Таймаут/ошибка запуска на подпробе: общий итог error, остальные подпробы не запускаем.
                if (sub.State == ProbeConstants.StateError) break;
            }
            ApplyYoutubeAggregate(status);
            return status;
        }

        private YoutubeSubProbeStatus ProbeYoutubeSub(Stopwatch overall, YoutubeProbeSpec spec)
        {
            YoutubeSubProbeStatus status = new YoutubeSubProbeStatus();
            status.Key = spec.Key;
            status.Label = spec.Label;
            status.Host = spec.Host;
            status.Url = spec.Url;
            status.BodyBytes = -1;

            // 1. Системный DNS. DoH вызывается только при DNS-ошибке (curl exit 6).
            string systemArgs = BuildYoutubeArguments(spec.Url, spec.MaxTimeSec, spec.WriteFormat);
            YoutubeProbeAttempt system;
            string error;
            if (!RunYoutubeAttempt(overall, systemArgs, "system", "", "", false, spec, out system, out error))
            {
                system.State = ProbeConstants.StateError;
                system.Reason = error;
                status.Attempts.Add(system);
                status.State = ProbeConstants.StateError;
                status.Reason = error;
                return status;
            }
            status.Attempts.Add(system);
            ApplySubAttempt(status, system, false);
            if (!(system.State == ProbeConstants.StateFailed && system.ExitCode == 6))
            {
                status.BodyBytes = system.BodyBytes;
                return status;
            }

            // 2. DoH-fallback: dns.google, затем cloudflare-dns.com.
            //    Если сам DoH-хост не резолвится (exit 6 уже на DoH) — повтор с --resolve на IP.
            string[] dohUrls = new string[] { ProbeConstants.DohGoogleUrl, ProbeConstants.DohCloudflareUrl };
            string[] dohHosts = new string[] { ProbeConstants.DohGoogleHost, ProbeConstants.DohCloudflareHost };
            string[] dohIps = new string[] { ProbeConstants.DohGoogleIp, ProbeConstants.DohCloudflareIp };
            for (int i = 0; i < dohUrls.Length; i++)
            {
                YoutubeProbeAttempt plain;
                string plainArgs = YoutubeDohArguments(dohUrls[i], null, null, spec.Url, spec.WriteFormat);
                if (!RunYoutubeAttempt(overall, plainArgs, "doh", dohHosts[i], "", false, spec, out plain, out error))
                {
                    plain.State = ProbeConstants.StateError;
                    plain.Reason = error;
                    status.Attempts.Add(plain);
                    status.State = ProbeConstants.StateError;
                    status.Reason = error;
                    return status;
                }
                status.Attempts.Add(plain);
                // HTTP-уровневый отказ (exit 0: пустое тело, не 200) — окончательный итог подпробы,
                // а не повод перебирать другие DoH-серверы. Транспортный отказ — следующая попытка.
                if (plain.State != ProbeConstants.StateFailed || plain.ExitCode == 0)
                {
                    ApplySubAttempt(status, plain, true);
                    status.DohServer = dohHosts[i];
                    status.DohResolveUsed = false;
                    return status;
                }
                if (plain.ExitCode != 6) continue;

                YoutubeProbeAttempt resolved;
                string resolveArgs = YoutubeDohArguments(dohUrls[i], dohHosts[i], dohIps[i], spec.Url, spec.WriteFormat);
                if (!RunYoutubeAttempt(overall, resolveArgs, "doh-resolve", dohHosts[i], dohIps[i], true, spec, out resolved, out error))
                {
                    resolved.State = ProbeConstants.StateError;
                    resolved.Reason = error;
                    status.Attempts.Add(resolved);
                    status.State = ProbeConstants.StateError;
                    status.Reason = error;
                    return status;
                }
                status.Attempts.Add(resolved);
                if (resolved.State != ProbeConstants.StateFailed || resolved.ExitCode == 0)
                {
                    ApplySubAttempt(status, resolved, true);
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

        private static void ApplySubAttempt(YoutubeSubProbeStatus status, YoutubeProbeAttempt attempt, bool viaDoh)
        {
            status.State = attempt.State;
            status.Reason = attempt.Reason;
            status.HttpCode = attempt.HttpCode;
            status.ExitCode = attempt.ExitCode;
            status.ElapsedMs = attempt.ElapsedMs;
            status.BodyBytes = attempt.BodyBytes;
            status.ViaDoh = viaDoh && attempt.State != ProbeConstants.StateError;
        }

        private static void ApplyYoutubeAggregate(YoutubeProbeStatus status)
        {
            List<YoutubeSubProbeStatus> subs = status.SubProbes;
            if (subs == null || subs.Count == 0) return;
            int okCount = 0;
            int limitedCount = 0;
            int failedCount = 0;
            bool allDnsBoth = true;
            bool anyViaDoh = false;
            string dohServer = "";
            bool dohResolveUsed = false;
            long elapsed = 0;
            YoutubeSubProbeStatus firstOk = null;
            YoutubeSubProbeStatus firstLimited = null;
            YoutubeSubProbeStatus firstFailed = null;
            YoutubeSubProbeStatus firstError = null;
            YoutubeSubProbeStatus firstNonOk = null;
            foreach (YoutubeSubProbeStatus sub in subs)
            {
                if (sub == null) continue;
                elapsed += sub.ElapsedMs;
                if (sub.State == ProbeConstants.StateOk)
                {
                    okCount++;
                    if (firstOk == null) firstOk = sub;
                }
                else
                {
                    if (firstNonOk == null) firstNonOk = sub;
                    if (sub.State == ProbeConstants.StateLimited)
                    {
                        limitedCount++;
                        if (firstLimited == null) firstLimited = sub;
                    }
                    else if (sub.State == ProbeConstants.StateFailed)
                    {
                        failedCount++;
                        if (firstFailed == null) firstFailed = sub;
                    }
                    else
                    {
                        if (firstError == null) firstError = sub;
                    }
                }
                if (sub.ViaDoh && !anyViaDoh)
                {
                    anyViaDoh = true;
                    dohServer = sub.DohServer;
                    dohResolveUsed = sub.DohResolveUsed;
                }
                if (!sub.DnsBothFailed) allDnsBoth = false;
            }
            status.ElapsedMs = elapsed;
            status.ViaDoh = anyViaDoh;
            if (anyViaDoh)
            {
                status.DohServer = dohServer;
                status.DohResolveUsed = dohResolveUsed;
            }
            status.DnsBothFailed = allDnsBoth && subs.Count > 0;

            // Ошибка выполнения подпробы (нет curl, не запустился curl, общий лимит) важнее
            // частичного успеха: проверка не завершена, поэтому итог — error.
            if (firstError != null)
            {
                status.State = ProbeConstants.StateError;
                status.Reason = string.IsNullOrEmpty(firstError.Reason) ? ProbeConstants.ReasonInternal : firstError.Reason;
                status.HttpCode = "";
                status.ExitCode = firstError.ExitCode;
                return;
            }
            if (okCount == subs.Count)
            {
                status.State = ProbeConstants.StateOk;
                status.Reason = ProbeConstants.ReasonOk;
                status.HttpCode = firstOk == null ? "" : firstOk.HttpCode;
                status.ExitCode = firstOk == null ? 0 : firstOk.ExitCode;
                return;
            }
            if (okCount > 0)
            {
                status.State = ProbeConstants.StatePartial;
                status.Reason = firstNonOk == null ? ProbeConstants.ReasonPartial : firstNonOk.Reason;
                status.HttpCode = firstNonOk == null ? "" : firstNonOk.HttpCode;
                status.ExitCode = firstNonOk == null ? 0 : firstNonOk.ExitCode;
                return;
            }
            if (limitedCount > 0)
            {
                status.State = ProbeConstants.StateLimited;
                status.Reason = firstLimited == null ? ProbeConstants.ReasonHttp4xx : firstLimited.Reason;
                status.HttpCode = firstLimited == null ? "" : firstLimited.HttpCode;
                status.ExitCode = firstLimited == null ? 0 : firstLimited.ExitCode;
                return;
            }
            if (failedCount > 0)
            {
                status.State = ProbeConstants.StateFailed;
                if (allDnsBoth)
                {
                    status.Reason = ProbeConstants.ReasonDnsBoth;
                    status.HttpCode = "";
                    YoutubeSubProbeStatus last = subs[subs.Count - 1];
                    status.ExitCode = last == null ? -1 : last.ExitCode;
                }
                else
                {
                    status.Reason = firstFailed == null ? ProbeConstants.ReasonDns : firstFailed.Reason;
                    status.HttpCode = firstFailed == null ? "" : firstFailed.HttpCode;
                    status.ExitCode = firstFailed == null ? -1 : firstFailed.ExitCode;
                }
                return;
            }
            status.State = ProbeConstants.StateError;
            status.Reason = ProbeConstants.ReasonInternal;
            status.HttpCode = "";
            status.ExitCode = -1;
        }

        private bool RunYoutubeAttempt(Stopwatch overall, string arguments, string path, string server, string resolveIp,
            bool resolveUsed, YoutubeProbeSpec spec, out YoutubeProbeAttempt attempt, out string errorReason)
        {
            attempt = new YoutubeProbeAttempt();
            attempt.Path = path;
            attempt.Server = server ?? "";
            attempt.ResolveIp = resolveIp ?? "";
            attempt.ResolveUsed = resolveUsed;
            attempt.Arguments = arguments ?? "";
            attempt.BodyBytes = -1;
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

            string httpCode;
            long bodyBytes;
            ParseHttpCodeAndSize(pr.StandardOutput, out httpCode, out bodyBytes);
            attempt.HttpCode = httpCode;
            attempt.BodyBytes = bodyBytes;
            if (pr.ExitCode == 0)
            {
                int code;
                if (attempt.HttpCode.Length == 0 || !int.TryParse(attempt.HttpCode, NumberStyles.None, CultureInfo.InvariantCulture, out code))
                {
                    attempt.State = ProbeConstants.StateFailed;
                    attempt.Reason = ProbeConstants.ReasonNoHttpCode;
                    return true;
                }
                if (spec != null && spec.VideoAnyHttp)
                {
                    // Видео-хост: годится любой HTTP-ответ (не таймаут/не TLS).
                    if (code >= 100 && code <= 599)
                    {
                        attempt.State = ProbeConstants.StateOk;
                        attempt.Reason = ProbeConstants.ReasonOk;
                    }
                    else
                    {
                        attempt.State = ProbeConstants.StateFailed;
                        attempt.Reason = ProbeConstants.ReasonNoHttpCode;
                    }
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
                if (spec != null && spec.PreviewStrict)
                {
                    // Превью обязательно HTTP 200 и непустое тело.
                    if (code == 200)
                    {
                        if (bodyBytes <= 0)
                        {
                            attempt.State = ProbeConstants.StateFailed;
                            attempt.Reason = ProbeConstants.ReasonEmptyBody;
                            return true;
                        }
                        attempt.State = ProbeConstants.StateOk;
                        attempt.Reason = ProbeConstants.ReasonOk;
                        return true;
                    }
                    if (code >= 100 && code <= 399)
                    {
                        attempt.State = ProbeConstants.StateFailed;
                        attempt.Reason = ProbeConstants.ReasonHttpNot200;
                        return true;
                    }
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
                // 1xx и прочее — не считаем успехом.
                attempt.State = ProbeConstants.StateFailed;
                attempt.Reason = ProbeConstants.ReasonNoHttpCode;
                return true;
            }

            attempt.State = ProbeConstants.StateFailed;
            attempt.Reason = ClassifyFailure(pr.ExitCode);
            return true;
        }

        /// <summary>Строка YouTube для лога проверок: подпробы, путь (system/DoH) и число попыток.</summary>
        public static string YoutubeLogSummary(YoutubeProbeStatus y)
        {
            if (y == null) return "";
            string s = (y.State ?? "") + "/" + (y.Reason ?? "") +
                " (" + (y.ShortText ?? "") + ")" +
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

        /// <summary>
        /// 1.1.0: разбор stdout curl для -w "%{http_code} %{size_download}".
        /// Последняя непустая строка: код (3 цифры) и, если есть, размер тела в байтах (-1 — не указан).
        /// </summary>
        public static void ParseHttpCodeAndSize(string stdout, out string httpCode, out long bodyBytes)
        {
            httpCode = "";
            bodyBytes = -1;
            if (string.IsNullOrEmpty(stdout)) return;
            string[] lines = stdout.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = lines.Length - 1; i >= 0; i--)
            {
                string line = lines[i].Trim();
                if (line.Length == 0) continue;
                string[] parts = line.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0 || !HttpCodeRegex.IsMatch(parts[0])) return;
                httpCode = parts[0];
                if (parts.Length > 1)
                {
                    long parsed;
                    if (long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out parsed)) bodyBytes = parsed;
                }
                return;
            }
        }
    }
}
