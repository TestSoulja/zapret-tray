using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace ZapretTray.Core
{
    public enum StopResultKind
    {
        Stopped,
        NotRunning,
        RefusedService,
        StillRunning,
        Error
    }

    public sealed class StopResult
    {
        public StopResultKind Kind { get; set; }
        public string ServiceName { get; set; }
        public string Error { get; set; }
        public List<int> KilledPids { get; set; }
        public List<int> RemainingPids { get; set; }

        public StopResult()
        {
            ServiceName = "";
            Error = "";
            KilledPids = new List<int>();
            RemainingPids = new List<int>();
        }
    }

    /// <summary>Останавливает только ручные winws/winws2; службу не трогает.</summary>
    public sealed class BypassStopper
    {
        private readonly IBypassProcessApi _processApi;
        private readonly IServiceProbe _serviceProbe;
        private readonly TimeSpan _timeout;
        private readonly int _pollMilliseconds;
        private readonly Action<int> _sleep;

        public BypassStopper(IBypassProcessApi processApi, IServiceProbe serviceProbe)
            : this(processApi, serviceProbe, null, null, null) { }

        public BypassStopper(IBypassProcessApi processApi, IServiceProbe serviceProbe,
            TimeSpan? timeout, int? pollMilliseconds, Action<int> sleep)
        {
            if (processApi == null) throw new ArgumentNullException("processApi");
            if (serviceProbe == null) throw new ArgumentNullException("serviceProbe");
            _processApi = processApi;
            _serviceProbe = serviceProbe;
            _timeout = timeout ?? TimeSpan.FromSeconds(5);
            _pollMilliseconds = pollMilliseconds ?? 100;
            _sleep = sleep ?? (ms => System.Threading.Thread.Sleep(ms));
        }

        public StopResult StopManual()
        {
            StopResult result = new StopResult();
            try
            {
                List<BypassProcessInfo> processes = _processApi.List() ?? new List<BypassProcessInfo>();
                if (processes.Count == 0)
                {
                    result.Kind = StopResultKind.NotRunning;
                    return result;
                }

                ServiceSnapshot services;
                try { services = _serviceProbe.Query() ?? new ServiceSnapshot { Available = false, Error = "empty" }; }
                catch (Exception ex) { services = new ServiceSnapshot { Available = false, Error = ex.Message }; }

                Dictionary<int, string> serviceByPid = BypassServiceMap.Build(processes, services);
                if (serviceByPid.Count > 0)
                {
                    result.Kind = StopResultKind.RefusedService;
                    BypassProcessInfo first = processes.First(p => serviceByPid.ContainsKey(p.Pid));
                    result.ServiceName = serviceByPid[first.Pid];
                    return result;
                }

                Dictionary<int, BypassProcessInfo> targets = processes.GroupBy(p => p.Pid).ToDictionary(g => g.Key, g => g.First());
                foreach (int pid in targets.Keys)
                {
                    if (_processApi.Kill(pid)) result.KilledPids.Add(pid);
                }

                Stopwatch watch = Stopwatch.StartNew();
                List<BypassProcessInfo> remaining = new List<BypassProcessInfo>();
                while (true)
                {
                    List<BypassProcessInfo> current = _processApi.List() ?? new List<BypassProcessInfo>();
                    remaining = current.Where(p => targets.ContainsKey(p.Pid)).ToList();
                    if (remaining.Count == 0) break;
                    if (watch.Elapsed >= _timeout) break;
                    _sleep(_pollMilliseconds);
                }

                if (remaining.Count > 0)
                {
                    result.Kind = StopResultKind.StillRunning;
                    result.RemainingPids = remaining.Select(p => p.Pid).Distinct().ToList();
                }
                else
                {
                    result.Kind = StopResultKind.Stopped;
                }
                return result;
            }
            catch (Exception ex)
            {
                result.Kind = StopResultKind.Error;
                result.Error = ex.Message;
                return result;
            }
        }
    }
}
