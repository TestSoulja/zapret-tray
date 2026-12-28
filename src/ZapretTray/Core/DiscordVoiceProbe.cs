using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ZapretTray.Core
{
    /// <summary>Результат TCP-проверки одного порта голоса Discord.</summary>
    public sealed class DiscordVoicePortResult
    {
        public int Port { get; set; }
        public bool Ok { get; set; }
        /// <summary>ok / timeout / refused / error.</summary>
        public string State { get; set; }
        public string Reason { get; set; }
        public long ElapsedMs { get; set; }

        public DiscordVoicePortResult()
        {
            State = "";
            Reason = "";
        }
    }

    /// <summary>
    /// 1.1.0: диагностика голоса Discord — только DNS discord.media и TCP-connect на порты
    /// 2053, 2083, 2087, 2096, 8443 (набор сверен с ALT4). UDP не проверяется и это явно указано.
    /// Не является критерием автоподбора и не влияет на вердикт Discord-медиа.
    /// </summary>
    public sealed class DiscordVoiceStatus
    {
        public string Host { get; set; }
        /// <summary>ok / partial / fail; пустая строка — диагностика ещё не выполнялась.</summary>
        public string State { get; set; }
        public string Reason { get; set; }
        public bool DnsResolved { get; set; }
        public string DnsError { get; set; }
        public List<string> Addresses { get; set; }
        public List<DiscordVoicePortResult> Ports { get; set; }
        public long ElapsedMs { get; set; }
        /// <summary>UDP-порты голоса в 1.1.0 не проверяются (всегда false).</summary>
        public bool UdpChecked { get; set; }

        public DiscordVoiceStatus()
        {
            Host = ProbeConstants.DiscordVoiceHost;
            State = "";
            Reason = "";
            DnsError = "";
            Addresses = new List<string>();
            Ports = new List<DiscordVoicePortResult>();
            UdpChecked = false;
        }

        public int OkCount
        {
            get
            {
                int count = 0;
                if (Ports != null)
                {
                    foreach (DiscordVoicePortResult p in Ports)
                        if (p != null && p.Ok) count++;
                }
                return count;
            }
        }

        public int TotalCount
        {
            get { return Ports == null ? 0 : Ports.Count; }
        }

        public string DnsSummary
        {
            get
            {
                int count = Addresses == null ? 0 : Addresses.Count;
                if (DnsResolved) return "DNS " + Host + " OK (" + count + ")";
                if (State == "") return "DNS " + Host + " не проверялся";
                string why = ProbeText.DescribeReason(string.IsNullOrEmpty(Reason) ? DnsError : Reason);
                return "DNS " + Host + ": " + why;
            }
        }

        public string TcpSummary
        {
            get
            {
                if (Ports == null || Ports.Count == 0) return "TCP не проверялся";
                return "TCP " + OkCount + "/" + Ports.Count;
            }
        }

        public string OpenPortsText
        {
            get
            {
                List<string> list = new List<string>();
                if (Ports != null)
                {
                    foreach (DiscordVoicePortResult p in Ports)
                        if (p != null && p.Ok) list.Add(p.Port.ToString());
                }
                return string.Join(", ", list.ToArray());
            }
        }

        /// <summary>Список неоткрытых портов с причиной: «2053 timeout, 8443 refused».</summary>
        public string FailedPortsText
        {
            get
            {
                List<string> list = new List<string>();
                if (Ports != null)
                {
                    foreach (DiscordVoicePortResult p in Ports)
                    {
                        if (p == null || p.Ok) continue;
                        string why = string.IsNullOrEmpty(p.Reason) ? p.State : p.Reason;
                        list.Add(p.Port + " " + why);
                    }
                }
                return string.Join(", ", list.ToArray());
            }
        }

        /// <summary>Короткое описание проблемы для watchdog/лога.</summary>
        public string ProblemText
        {
            get
            {
                if (string.IsNullOrEmpty(State)) return "не проверялся";
                if (State == ProbeConstants.StateOk) return "ok";
                if (State == ProbeConstants.StateError)
                    return "ошибка проверки (" + ProbeText.DescribeReason(Reason) + ")";
                if (State == ProbeConstants.StatePartial)
                {
                    return "частично (" + TcpSummary + (FailedPortsText.Length > 0 ? ": " + FailedPortsText : "") + ")";
                }
                if (!DnsResolved) return "DNS " + Host + ": " + ProbeText.DescribeReason(Reason);
                if (FailedPortsText.Length > 0)
                    return "не отвечает (" + FailedPortsText + ")";
                return "не отвечает (" + ProbeText.DescribeReason(Reason) + ")";
            }
        }

        /// <summary>Строка для лога проверок: ok/ok (DNS discord.media OK, TCP 5/5, UDP не проверяется).</summary>
        public string LogSummary
        {
            get
            {
                if (string.IsNullOrEmpty(State)) return "not_checked/not_checked (UDP не проверяется)";
                string state = State ?? "";
                string reason = string.IsNullOrEmpty(Reason) ? state : Reason;
                StringBuilder sb = new StringBuilder();
                sb.Append(state).Append('/').Append(reason).Append(" (");
                sb.Append(DnsSummary);
                sb.Append(", ").Append(TcpSummary);
                if (State != ProbeConstants.StateOk && FailedPortsText.Length > 0)
                    sb.Append(" [").Append(FailedPortsText).Append("]");
                sb.Append(", UDP не проверяется)");
                return sb.ToString();
            }
        }
    }

    public interface IDiscordVoiceProbe
    {
        /// <summary>Выполняет DNS discord.media и TCP-проверку пяти портов в пределах timeoutMs.</summary>
        DiscordVoiceStatus Probe(int timeoutMs);
    }

    /// <summary>Классификация результата голосовой диагностики (вынесена для тестов без сети).</summary>
    public static class DiscordVoiceClassifier
    {
        public static DiscordVoiceStatus Classify(bool dnsResolved, string dnsReason, List<string> addresses,
            List<DiscordVoicePortResult> ports, long elapsedMs, string error)
        {
            DiscordVoiceStatus status = new DiscordVoiceStatus();
            status.DnsResolved = dnsResolved;
            status.DnsError = dnsResolved ? "" : (dnsReason ?? "");
            status.Addresses = addresses == null ? new List<string>() : new List<string>(addresses);
            status.Ports = ports == null ? new List<DiscordVoicePortResult>() : new List<DiscordVoicePortResult>(ports);
            status.ElapsedMs = elapsedMs;
            status.UdpChecked = false;

            if (!dnsResolved)
            {
                status.State = ProbeConstants.StateFailed;
                status.Reason = string.IsNullOrEmpty(dnsReason) ? ProbeConstants.ReasonDns : dnsReason;
                return status;
            }
            if (!string.IsNullOrEmpty(error))
            {
                status.State = ProbeConstants.StateError;
                status.Reason = ProbeConstants.ReasonInternal;
                return status;
            }
            int total = status.Ports.Count;
            int ok = status.OkCount;
            if (total > 0 && ok == total)
            {
                status.State = ProbeConstants.StateOk;
                status.Reason = ProbeConstants.ReasonOk;
                return status;
            }
            string failReason = FirstFailureReason(status.Ports);
            if (ok > 0)
            {
                status.State = ProbeConstants.StatePartial;
                status.Reason = string.IsNullOrEmpty(failReason) ? ProbeConstants.ReasonPartial : failReason;
                return status;
            }
            status.State = ProbeConstants.StateFailed;
            status.Reason = string.IsNullOrEmpty(failReason) ? ProbeConstants.ReasonInternal : failReason;
            return status;
        }

        private static string FirstFailureReason(List<DiscordVoicePortResult> ports)
        {
            if (ports == null) return "";
            // Таймаут информативнее отказа, если он есть хотя бы на одном порту.
            foreach (DiscordVoicePortResult p in ports)
                if (p != null && !p.Ok && p.Reason == ProbeConstants.ReasonTimeout) return ProbeConstants.ReasonTimeout;
            foreach (DiscordVoicePortResult p in ports)
                if (p != null && !p.Ok && !string.IsNullOrEmpty(p.Reason)) return p.Reason;
            return "";
        }
    }

    /// <summary>
    /// Продакшн-диагностика голоса Discord: DNS discord.media + TCP-connect на 5 портов.
    /// Без shell и без внешних зависимостей; общий бюджет ограничен timeoutMs (не более 5 с).
    /// </summary>
    public sealed class SystemDiscordVoiceProbe : IDiscordVoiceProbe
    {
        public DiscordVoiceStatus Probe(int timeoutMs)
        {
            Stopwatch watch = Stopwatch.StartNew();
            int budget = timeoutMs > 0 ? timeoutMs : ProbeConstants.DiscordVoiceMaxTimeMs;
            if (budget > ProbeConstants.DiscordVoiceMaxTimeMs) budget = ProbeConstants.DiscordVoiceMaxTimeMs;

            string host = ProbeConstants.DiscordVoiceHost;
            List<string> addresses = new List<string>();
            bool dnsResolved = false;
            string dnsReason = "";

            int dnsBudget = Math.Min(budget, ProbeConstants.DiscordVoiceDnsTimeoutMs);
            if (dnsBudget < 1) dnsBudget = 1;
            try
            {
                IAsyncResult ar = Dns.BeginGetHostAddresses(host, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(dnsBudget))
                {
                    dnsReason = ProbeConstants.ReasonDnsTimeout;
                }
                else
                {
                    IPAddress[] ips = Dns.EndGetHostAddresses(ar);
                    if (ips != null)
                    {
                        foreach (IPAddress ip in ips)
                        {
                            if (ip != null) addresses.Add(ip.ToString());
                        }
                    }
                    if (addresses.Count > 0)
                    {
                        dnsResolved = true;
                    }
                    else
                    {
                        dnsReason = ProbeConstants.ReasonDns;
                    }
                }
            }
            catch (Exception)
            {
                dnsReason = ProbeConstants.ReasonDns;
            }

            if (!dnsResolved)
            {
                List<DiscordVoicePortResult> skipped = new List<DiscordVoicePortResult>();
                watch.Stop();
                return DiscordVoiceClassifier.Classify(false, dnsReason, addresses, skipped, watch.ElapsedMilliseconds, "");
            }

            string connectHost = PickConnectAddress(addresses, host);
            List<DiscordVoicePortResult> ports = new List<DiscordVoicePortResult>();
            foreach (int port in ProbeConstants.DiscordVoicePorts)
            {
                DiscordVoicePortResult result = new DiscordVoicePortResult();
                result.Port = port;
                int remaining = budget - (int)watch.ElapsedMilliseconds;
                if (remaining <= 0)
                {
                    result.State = "timeout";
                    result.Reason = ProbeConstants.ReasonTimeout;
                    ports.Add(result);
                    continue;
                }
                int perPort = Math.Min(remaining, ProbeConstants.DiscordVoicePortTimeoutMs);
                TcpProbe(connectHost, port, perPort, result);
                ports.Add(result);
            }
            watch.Stop();
            return DiscordVoiceClassifier.Classify(true, "", addresses, ports, watch.ElapsedMilliseconds, "");
        }

        private static string PickConnectAddress(List<string> addresses, string fallback)
        {
            if (addresses != null)
            {
                foreach (string a in addresses)
                {
                    IPAddress parsed;
                    if (IPAddress.TryParse(a, out parsed) && parsed.AddressFamily == AddressFamily.InterNetwork)
                        return a;
                }
                if (addresses.Count > 0) return addresses[0];
            }
            return fallback;
        }

        private static void TcpProbe(string host, int port, int timeoutMs, DiscordVoicePortResult result)
        {
            Stopwatch watch = Stopwatch.StartNew();
            TcpClient client = null;
            try
            {
                IPAddress ip;
                if (IPAddress.TryParse(host, out ip))
                {
                    client = new TcpClient(ip.AddressFamily);
                    IAsyncResult ar = client.BeginConnect(ip, port, null, null);
                    if (ar.AsyncWaitHandle.WaitOne(timeoutMs))
                    {
                        client.EndConnect(ar);
                        result.Ok = true;
                        result.State = "ok";
                        result.Reason = ProbeConstants.ReasonOk;
                    }
                    else
                    {
                        result.State = "timeout";
                        result.Reason = ProbeConstants.ReasonTimeout;
                    }
                }
                else
                {
                    client = new TcpClient();
                    IAsyncResult ar = client.BeginConnect(host, port, null, null);
                    if (ar.AsyncWaitHandle.WaitOne(timeoutMs))
                    {
                        client.EndConnect(ar);
                        result.Ok = true;
                        result.State = "ok";
                        result.Reason = ProbeConstants.ReasonOk;
                    }
                    else
                    {
                        result.State = "timeout";
                        result.Reason = ProbeConstants.ReasonTimeout;
                    }
                }
            }
            catch (SocketException ex)
            {
                result.State = "fail";
                if (ex.SocketErrorCode == SocketError.ConnectionRefused)
                {
                    result.State = "refused";
                    result.Reason = ProbeConstants.ReasonRefused;
                }
                else if (ex.SocketErrorCode == SocketError.TimedOut)
                {
                    result.State = "timeout";
                    result.Reason = ProbeConstants.ReasonTimeout;
                }
                else
                {
                    result.State = "error";
                    result.Reason = "socket_" + ex.SocketErrorCode.ToString();
                }
            }
            catch (Exception)
            {
                result.State = "error";
                result.Reason = ProbeConstants.ReasonInternal;
            }
            finally
            {
                if (client != null)
                {
                    try { client.Close(); } catch (Exception) { }
                }
                watch.Stop();
                result.ElapsedMs = watch.ElapsedMilliseconds;
            }
        }
    }
}
