using System;
using System.Net;

namespace ZapretTray.Core
{
    public enum HostsFreshnessState
    {
        Unknown,
        Fresh,
        Stale
    }

    /// <summary>1.2.0: результат проверки свежести IP из блока discord-media-pin (только чтение).</summary>
    public sealed class HostsFreshnessResult
    {
        public HostsFreshnessState State { get; set; }
        public string TestedIp { get; set; }
        public string Host { get; set; }
        public string Detail { get; set; }

        public bool IsStale { get { return State == HostsFreshnessState.Stale; } }
        public bool Checked { get { return State != HostsFreshnessState.Unknown; } }

        public HostsFreshnessResult()
        {
            State = HostsFreshnessState.Unknown;
            TestedIp = "";
            Host = HostsFreshnessProbe.TestHost;
            Detail = "";
        }
    }

    public interface IHostsFreshnessProbe
    {
        HostsFreshnessResult Check(HostsBlockStatus hosts, bool hasNetwork);
    }

    /// <summary>
    /// 1.2.0: read-only проверка IP из блока discord-media-pin через HTTPS/TCP 443 к media.discordapp.net.
    /// Без сети и без curl — молча Unknown (без предупреждения и без записи в лог). Hosts не меняет.
    /// </summary>
    public sealed class HostsFreshnessProbe : IHostsFreshnessProbe
    {
        public const string TestHost = "media.discordapp.net";
        public const int MaxTimeSec = 5;
        public const int TimeoutMs = 6000;

        private readonly IProbeProcessRunner _runner;
        private readonly string _curlPath;

        public HostsFreshnessProbe(IProbeProcessRunner runner, string curlPath = null)
        {
            if (runner == null) throw new ArgumentNullException("runner");
            _runner = runner;
            _curlPath = string.IsNullOrEmpty(curlPath) ? ProbeService.DefaultCurlPath() : curlPath;
        }

        public static string BuildCurlArguments(string ip)
        {
            string address = (ip ?? "").Trim();
            IPAddress parsed;
            if (IPAddress.TryParse(address, out parsed) && parsed.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
                address = "[" + address + "]";
            return "-s -o NUL -m " + MaxTimeSec + " --connect-timeout " + MaxTimeSec +
                " -w \"%{http_code}\" --resolve " + TestHost + ":443:" + address + " https://" + TestHost + "/";
        }

        public static string DescribeFailure(int exitCode)
        {
            switch (exitCode)
            {
                case 28: return "таймаут";
                case 7: return "нет соединения (код 7)";
                case 35: return "ошибка TLS (код 35)";
                case 52: return "пустой ответ (код 52)";
                case 56: return "обрыв приёма (код 56)";
                default: return "код curl " + exitCode;
            }
        }

        public HostsFreshnessResult Check(HostsBlockStatus hosts, bool hasNetwork)
        {
            HostsFreshnessResult result = new HostsFreshnessResult();
            if (!hasNetwork) return result;
            if (hosts == null || !hosts.Available || !hosts.HasBlock) return result;
            if (hosts.Addresses == null || hosts.Addresses.Count == 0) return result;
            string ip = (hosts.Addresses[0] ?? "").Trim();
            if (ip.Length == 0) return result;
            result.TestedIp = ip;

            bool hasCurl;
            try { hasCurl = _runner.FileExists(_curlPath); }
            catch (Exception) { hasCurl = false; }
            if (!hasCurl) return result;

            ProbeProcessResult run;
            try { run = _runner.Run(_curlPath, BuildCurlArguments(ip), TimeoutMs); }
            catch (Exception) { return result; }
            if (run == null || !run.Started) return result;

            if (run.TimedOut)
            {
                result.State = HostsFreshnessState.Stale;
                result.Detail = "таймаут";
                return result;
            }
            if (run.ExitCode == 0)
            {
                result.State = HostsFreshnessState.Fresh;
                string code = (run.StandardOutput ?? "").Trim();
                result.Detail = "HTTP " + (code.Length == 0 ? "?" : code);
                return result;
            }
            // 6 — DNS не разрешился (при --resolve быть не должно): молчим, это не доказательство устаревания.
            if (run.ExitCode == 6 || run.ExitCode == 5) return result;
            result.State = HostsFreshnessState.Stale;
            result.Detail = DescribeFailure(run.ExitCode);
            return result;
        }
    }
}
