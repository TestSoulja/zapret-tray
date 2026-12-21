using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;

namespace ZapretTray.Core
{
    public sealed class BypassProcessInfo
    {
        public string Name { get; set; }
        public int Pid { get; set; }
        public DateTime StartTimeUtc { get; set; }
        // 1.2.0: процесс отвечает на запросы (по умолчанию true; BypassProcessApi.List ставит process.Responding).
        public bool Responding { get; set; }

        public BypassProcessInfo()
        {
            Responding = true;
        }
    }

    public enum BypassKind
    {
        NotRunning,
        RunningManual,
        ServiceManaged,
        Conflict
    }

    public sealed class ServiceEntry
    {
        public string Name { get; set; }
        public int ProcessId { get; set; }
        public string State { get; set; }
    }

    public sealed class ServiceSnapshot
    {
        public bool Available { get; set; }
        public string Error { get; set; }
        public List<ServiceEntry> Services { get; set; }

        public ServiceSnapshot()
        {
            Available = true;
            Error = "";
            Services = new List<ServiceEntry>();
        }
    }

    public interface IServiceProbe
    {
        ServiceSnapshot Query();
    }

    public sealed class WmiServiceProbe : IServiceProbe
    {
        public ServiceSnapshot Query()
        {
            ServiceSnapshot snapshot = new ServiceSnapshot();
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT Name, ProcessId, State FROM Win32_Service"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject item in results)
                    {
                        using (item)
                        {
                            ServiceEntry entry = new ServiceEntry();
                            entry.Name = Convert.ToString(item["Name"]) ?? "";
                            entry.ProcessId = item["ProcessId"] == null ? 0 : Convert.ToInt32(item["ProcessId"]);
                            entry.State = Convert.ToString(item["State"]) ?? "";
                            if (entry.Name.Length > 0) snapshot.Services.Add(entry);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                snapshot.Available = false;
                snapshot.Error = ex.Message;
            }
            return snapshot;
        }
    }

    public interface IBypassProcessApi
    {
        List<BypassProcessInfo> List();
        bool Kill(int pid);
    }

    public sealed class BypassProcessApi : IBypassProcessApi
    {
        public static readonly string[] ProcessNames = new[] { "winws2", "winws" };

        public List<BypassProcessInfo> List()
        {
            List<BypassProcessInfo> result = new List<BypassProcessInfo>();
            foreach (string name in ProcessNames)
            {
                Process[] processes;
                try { processes = Process.GetProcessesByName(name); }
                catch (Exception) { continue; }
                foreach (Process process in processes)
                {
                    using (process)
                    {
                        try
                        {
                            BypassProcessInfo info = new BypassProcessInfo();
                            info.Name = process.ProcessName;
                            info.Pid = process.Id;
                            info.StartTimeUtc = process.StartTime.ToUniversalTime();
                            try { info.Responding = process.Responding; }
                            catch (Exception) { info.Responding = true; }
                            result.Add(info);
                        }
                        catch (Exception)
                        {
                            // Процесс завершился между опросом и чтением свойств.
                        }
                    }
                }
            }
            result.Sort(delegate (BypassProcessInfo a, BypassProcessInfo b) { return a.Pid.CompareTo(b.Pid); });
            return result;
        }

        public bool Kill(int pid)
        {
            try
            {
                using (Process process = Process.GetProcessById(pid))
                {
                    process.Kill();
                    return true;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    public sealed class AdapterSnapshot
    {
        public string Name { get; set; }
        public string Description { get; set; }
        public int InterfaceIndex { get; set; }
        public bool IsUp { get; set; }
    }

    public sealed class RouteSnapshot
    {
        public string Destination { get; set; }
        public string Mask { get; set; }
        public int InterfaceIndex { get; set; }
        public int Metric1 { get; set; }
    }

    public sealed class NetworkSnapshot
    {
        public bool Available { get; set; }
        public string Error { get; set; }
        public List<AdapterSnapshot> Adapters { get; set; }
        public List<RouteSnapshot> Routes { get; set; }

        public NetworkSnapshot()
        {
            Available = true;
            Error = "";
            Adapters = new List<AdapterSnapshot>();
            Routes = new List<RouteSnapshot>();
        }
    }

    public interface INetworkSnapshotProvider
    {
        NetworkSnapshot GetSnapshot();
    }

    public sealed class WmiNetworkSnapshotProvider : INetworkSnapshotProvider
    {
        public NetworkSnapshot GetSnapshot()
        {
            NetworkSnapshot snapshot = new NetworkSnapshot();
            try
            {
                using (ManagementObjectSearcher adapterSearcher = new ManagementObjectSearcher(
                    "SELECT Name, Description, InterfaceIndex, NetConnectionStatus, NetEnabled FROM Win32_NetworkAdapter"))
                using (ManagementObjectCollection adapters = adapterSearcher.Get())
                {
                    foreach (ManagementObject item in adapters)
                    {
                        using (item)
                        {
                            AdapterSnapshot adapter = new AdapterSnapshot();
                            adapter.Name = Convert.ToString(item["Name"]) ?? "";
                            adapter.Description = Convert.ToString(item["Description"]) ?? "";
                            adapter.InterfaceIndex = item["InterfaceIndex"] == null ? 0 : Convert.ToInt32(item["InterfaceIndex"]);
                            bool enabled = true;
                            try
                            {
                                if (item["NetEnabled"] != null) enabled = Convert.ToBoolean(item["NetEnabled"]);
                            }
                            catch (Exception) { }
                            int status = 0;
                            try
                            {
                                if (item["NetConnectionStatus"] != null) status = Convert.ToInt32(item["NetConnectionStatus"]);
                            }
                            catch (Exception) { }
                            adapter.IsUp = enabled && status == 2;
                            snapshot.Adapters.Add(adapter);
                        }
                    }
                }

                using (ManagementObjectSearcher routeSearcher = new ManagementObjectSearcher(
                    "SELECT Destination, Mask, InterfaceIndex, Metric1 FROM Win32_IP4RouteTable"))
                using (ManagementObjectCollection routes = routeSearcher.Get())
                {
                    foreach (ManagementObject item in routes)
                    {
                        using (item)
                        {
                            RouteSnapshot route = new RouteSnapshot();
                            route.Destination = Convert.ToString(item["Destination"]) ?? "";
                            route.Mask = Convert.ToString(item["Mask"]) ?? "";
                            route.InterfaceIndex = item["InterfaceIndex"] == null ? 0 : Convert.ToInt32(item["InterfaceIndex"]);
                            route.Metric1 = item["Metric1"] == null ? 0 : Convert.ToInt32(item["Metric1"]);
                            snapshot.Routes.Add(route);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                snapshot.Available = false;
                snapshot.Error = ex.Message;
            }
            return snapshot;
        }
    }

    public enum NetworkStatusKind
    {
        Normal,
        VpnIdle,
        VpnDefault,
        Unknown
    }

    public sealed class NetworkStatus
    {
        public NetworkStatusKind Kind { get; set; }
        public string AdapterNames { get; set; }
        public string Error { get; set; }
        // 1.1.0: есть рабочий маршрут по умолчанию (сеть доступна). Unknown/без маршрута watchdog не проверяет.
        public bool HasNetwork { get; set; }

        public NetworkStatus()
        {
            Kind = NetworkStatusKind.Unknown;
            AdapterNames = "";
            Error = "";
            HasNetwork = false;
        }
    }

    public static class NetworkStatusEvaluator
    {
        // Та же маска, что в движке v1.12.0 ($vpnPattern).
        public const string VpnPattern = @"(?i)vpn|wireguard|wintun|tap-|tap windows|openvpn|nordlynx|amnezia|outline|happ|tailscale|zerotier|globalprotect|anyconnect|wan miniport|sstp|pptp|l2tp|warp|sing-box|clash|tun2socks|nekoray|v2ray|xray";
        private static readonly Regex VpnRegex = new Regex(VpnPattern, RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public static bool IsVpnAdapter(AdapterSnapshot adapter)
        {
            if (adapter == null) return false;
            return VpnRegex.IsMatch(adapter.Name ?? "") || VpnRegex.IsMatch(adapter.Description ?? "");
        }

        public static bool IsDefaultRoute(RouteSnapshot route)
        {
            if (route == null) return false;
            string dest = (route.Destination ?? "").Trim();
            string mask = (route.Mask ?? "").Trim();
            if (dest == "0.0.0.0/0" || dest == "0.0.0.0/0.0.0.0") return true;
            return dest == "0.0.0.0" && mask == "0.0.0.0";
        }

        public static NetworkStatus Evaluate(NetworkSnapshot snapshot)
        {
            NetworkStatus status = new NetworkStatus();
            if (snapshot == null || !snapshot.Available)
            {
                status.Kind = NetworkStatusKind.Unknown;
                status.Error = snapshot == null ? "WMI snapshot is null" : (snapshot.Error ?? "");
                return status;
            }

            List<AdapterSnapshot> adapters = snapshot.Adapters ?? new List<AdapterSnapshot>();
            List<RouteSnapshot> routes = snapshot.Routes ?? new List<RouteSnapshot>();

            List<RouteSnapshot> defaults = routes.Where(IsDefaultRoute)
                .OrderBy(r => r.Metric1).ThenBy(r => r.InterfaceIndex).ToList();
            bool hasNetwork = false;
            foreach (RouteSnapshot route in defaults)
            {
                AdapterSnapshot adapter = adapters.FirstOrDefault(a => a.InterfaceIndex == route.InterfaceIndex);
                if (adapter == null) continue;
                hasNetwork = true;
                if (IsVpnAdapter(adapter))
                {
                    status.Kind = NetworkStatusKind.VpnDefault;
                    status.AdapterNames = DisplayName(adapter);
                    status.HasNetwork = hasNetwork;
                    return status;
                }
            }
            status.HasNetwork = hasNetwork;

            List<AdapterSnapshot> activeVpn = adapters.Where(a => a.IsUp && IsVpnAdapter(a)).ToList();
            if (activeVpn.Count > 0)
            {
                status.Kind = NetworkStatusKind.VpnIdle;
                status.AdapterNames = string.Join(", ", activeVpn.Select(DisplayName).Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray());
                status.HasNetwork = hasNetwork;
                return status;
            }

            status.Kind = NetworkStatusKind.Normal;
            return status;
        }

        private static string DisplayName(AdapterSnapshot adapter)
        {
            if (adapter == null) return "";
            if (!string.IsNullOrWhiteSpace(adapter.Name)) return adapter.Name.Trim();
            return (adapter.Description ?? "").Trim();
        }
    }

    public static class BypassServiceMap
    {
        public static Dictionary<int, string> Build(IList<BypassProcessInfo> processes, ServiceSnapshot services)
        {
            Dictionary<int, string> map = new Dictionary<int, string>();
            if (processes == null || services == null || !services.Available || services.Services == null) return map;
            foreach (BypassProcessInfo process in processes)
            {
                ServiceEntry match = services.Services.FirstOrDefault(s => s.ProcessId == process.Pid && !string.IsNullOrEmpty(s.Name));
                if (match != null) map[process.Pid] = match.Name;
            }
            return map;
        }

        public static ServiceEntry FindService(ServiceSnapshot snapshot, string name)
        {
            if (snapshot == null || !snapshot.Available || snapshot.Services == null) return null;
            return snapshot.Services.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
        }
    }

    public sealed class BypassSnapshot
    {
        public List<BypassProcessInfo> Processes { get; set; }
        public BypassKind Kind { get; set; }
        public Dictionary<int, string> ServiceByPid { get; set; }
        public bool AnyServiceOwned { get; set; }
        public string RunningServiceName { get; set; }
        public bool InstalledZapretService { get; set; }
        public string ZapretServiceState { get; set; }
        public int ZapretServiceProcessId { get; set; }
        // 1.2.0: среди процессов winws/winws2 есть неотвечающий (Responding = false).
        public bool HasUnresponsiveProcess { get; set; }

        public BypassSnapshot()
        {
            Processes = new List<BypassProcessInfo>();
            ServiceByPid = new Dictionary<int, string>();
            RunningServiceName = "";
            ZapretServiceState = "";
        }
    }

    public sealed class BypassMonitor
    {
        private readonly IBypassProcessApi _processApi;
        private readonly IServiceProbe _serviceProbe;
        private readonly INetworkSnapshotProvider _networkProvider;
        private readonly Func<DateTime> _nowUtc;
        private readonly TimeSpan _serviceCacheDuration;
        private readonly TimeSpan _networkCacheDuration;
        // 0.6.0: фоновые (скрытое окно, нет операции) интервалы кэшей WMI.
        private readonly TimeSpan _backgroundServiceCacheDuration;
        private readonly TimeSpan _backgroundNetworkCacheDuration;

        private ServiceSnapshot _serviceCache;
        private DateTime _serviceCacheUtc;
        private string _lastPidSignature;
        private NetworkStatus _networkCache;
        private DateTime _networkCacheUtc;

        public BypassMonitor(IBypassProcessApi processApi, IServiceProbe serviceProbe, INetworkSnapshotProvider networkProvider)
            : this(processApi, serviceProbe, networkProvider, null, null, null, null, null) { }

        public BypassMonitor(IBypassProcessApi processApi, IServiceProbe serviceProbe, INetworkSnapshotProvider networkProvider,
            Func<DateTime> nowUtc, TimeSpan? serviceCacheDuration, TimeSpan? networkCacheDuration,
            TimeSpan? backgroundServiceCacheDuration = null, TimeSpan? backgroundNetworkCacheDuration = null)
        {
            if (processApi == null) throw new ArgumentNullException("processApi");
            if (serviceProbe == null) throw new ArgumentNullException("serviceProbe");
            if (networkProvider == null) throw new ArgumentNullException("networkProvider");
            _processApi = processApi;
            _serviceProbe = serviceProbe;
            _networkProvider = networkProvider;
            _nowUtc = nowUtc ?? (() => DateTime.UtcNow);
            _serviceCacheDuration = serviceCacheDuration ?? TimeSpan.FromSeconds(15);
            _networkCacheDuration = networkCacheDuration ?? TimeSpan.FromSeconds(30);
            _backgroundServiceCacheDuration = backgroundServiceCacheDuration ?? TimeSpan.FromSeconds(60);
            _backgroundNetworkCacheDuration = backgroundNetworkCacheDuration ?? TimeSpan.FromSeconds(120);
        }

        public List<BypassProcessInfo> GetProcesses()
        {
            List<BypassProcessInfo> list;
            try { list = _processApi.List() ?? new List<BypassProcessInfo>(); }
            catch (Exception) { list = new List<BypassProcessInfo>(); }
            list.Sort(delegate (BypassProcessInfo a, BypassProcessInfo b) { return a.Pid.CompareTo(b.Pid); });
            return list;
        }

        public BypassSnapshot GetBypassSnapshot(bool forceService)
        {
            return GetBypassSnapshot(forceService, false);
        }

        public BypassSnapshot GetBypassSnapshot(bool forceService, bool background)
        {
            List<BypassProcessInfo> processes = GetProcesses();
            string signature = string.Join(";", processes.Select(p => p.Name + ":" + p.Pid.ToString()).ToArray());
            DateTime now = _nowUtc();
            TimeSpan serviceTtl = background ? _backgroundServiceCacheDuration : _serviceCacheDuration;
            bool needService = forceService
                || _serviceCache == null
                || !string.Equals(signature, _lastPidSignature, StringComparison.Ordinal)
                || (now - _serviceCacheUtc) >= serviceTtl;
            if (needService)
            {
                try
                {
                    _serviceCache = _serviceProbe.Query() ?? new ServiceSnapshot { Available = false, Error = "empty service snapshot" };
                }
                catch (Exception ex)
                {
                    _serviceCache = new ServiceSnapshot { Available = false, Error = ex.Message };
                }
                _serviceCacheUtc = now;
                _lastPidSignature = signature;
            }
            return Evaluate(processes, _serviceCache);
        }

        public static BypassSnapshot Evaluate(IList<BypassProcessInfo> processes, ServiceSnapshot services)
        {
            BypassSnapshot snapshot = new BypassSnapshot();
            snapshot.Processes = (processes ?? new List<BypassProcessInfo>()).OrderBy(p => p.Pid).ToList();
            snapshot.ServiceByPid = BypassServiceMap.Build(snapshot.Processes, services);
            snapshot.HasUnresponsiveProcess = snapshot.Processes.Any(p => p != null && !p.Responding);

            ServiceEntry zapret = BypassServiceMap.FindService(services, "zapret");
            if (zapret != null)
            {
                snapshot.InstalledZapretService = true;
                snapshot.ZapretServiceState = zapret.State ?? "";
                snapshot.ZapretServiceProcessId = zapret.ProcessId;
            }

            snapshot.AnyServiceOwned = snapshot.ServiceByPid.Count > 0;
            if (snapshot.AnyServiceOwned)
            {
                // Для сообщения важнее имя службы процесса; при нескольких — первое по PID.
                foreach (BypassProcessInfo process in snapshot.Processes)
                {
                    string serviceName;
                    if (snapshot.ServiceByPid.TryGetValue(process.Pid, out serviceName))
                    {
                        snapshot.RunningServiceName = serviceName;
                        break;
                    }
                }
            }
            else
            {
                snapshot.RunningServiceName = "";
            }

            if (snapshot.Processes.Count == 0)
            {
                snapshot.Kind = BypassKind.NotRunning;
            }
            else if (snapshot.Processes.Count == 1)
            {
                snapshot.Kind = snapshot.AnyServiceOwned ? BypassKind.ServiceManaged : BypassKind.RunningManual;
            }
            else
            {
                snapshot.Kind = BypassKind.Conflict;
            }
            return snapshot;
        }

        public NetworkStatus GetNetworkStatus(bool force)
        {
            return GetNetworkStatus(force, false);
        }

        public NetworkStatus GetNetworkStatus(bool force, bool background)
        {
            DateTime now = _nowUtc();
            TimeSpan networkTtl = background ? _backgroundNetworkCacheDuration : _networkCacheDuration;
            if (force || _networkCache == null || (now - _networkCacheUtc) >= networkTtl)
            {
                try
                {
                    NetworkSnapshot raw = _networkProvider.GetSnapshot();
                    _networkCache = NetworkStatusEvaluator.Evaluate(raw);
                }
                catch (Exception ex)
                {
                    _networkCache = new NetworkStatus { Kind = NetworkStatusKind.Unknown, Error = ex.Message };
                }
                _networkCacheUtc = now;
            }
            return _networkCache;
        }
    }
}
