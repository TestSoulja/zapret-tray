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
    internal sealed class FakeProcessApi : IBypassProcessApi
    {
        public List<BypassProcessInfo> Processes = new List<BypassProcessInfo>();
        public List<int> Killed = new List<int>();

        public List<BypassProcessInfo> List()
        {
            return new List<BypassProcessInfo>(Processes);
        }

        public bool Kill(int pid)
        {
            Killed.Add(pid);
            Processes.RemoveAll(p => p.Pid == pid);
            return true;
        }

        public static BypassProcessInfo Proc(string name, int pid)
        {
            return Proc(name, pid, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(pid));
        }

        public static BypassProcessInfo Proc(string name, int pid, DateTime startUtc)
        {
            BypassProcessInfo p = new BypassProcessInfo();
            p.Name = name;
            p.Pid = pid;
            p.StartTimeUtc = startUtc;
            return p;
        }
    }

    internal sealed class StubbornProcessApi : IBypassProcessApi
    {
        public List<BypassProcessInfo> Processes = new List<BypassProcessInfo>();
        public int KillCalls;

        public List<BypassProcessInfo> List()
        {
            return new List<BypassProcessInfo>(Processes);
        }

        public bool Kill(int pid)
        {
            KillCalls++;
            return true; // Pretends to kill, but the process stays alive.
        }
    }

    // 1.2.0: фейковая read-only проба окружения запуска (S10).
    internal sealed class FakeStartupEnvironmentProbe : IStartupEnvironmentProbe
    {
        public StartupEnvironmentInfo Info = new StartupEnvironmentInfo();
        public int Calls;
        public string LastZapretDir = "";

        public StartupEnvironmentInfo Probe(string zapretDir)
        {
            Calls++;
            LastZapretDir = zapretDir ?? "";
            StartupEnvironmentInfo copy = new StartupEnvironmentInfo();
            copy.IsAdministrator = Info.IsAdministrator;
            copy.Winws2Exists = Info.Winws2Exists;
            copy.Winws2BlockedZone = Info.Winws2BlockedZone;
            copy.DriverConflict = Info.DriverConflict;
            copy.DriversDirectory = Info.DriversDirectory;
            return copy;
        }
    }

    // 1.2.0: фейковая проба свежести IP блока hosts (S03), без сети.
    internal sealed class FakeHostsFreshnessProbe : IHostsFreshnessProbe
    {
        public HostsFreshnessResult Result = new HostsFreshnessResult();
        public int Calls;
        public string LastIp = "";
        public bool LastHasNetwork;

        public HostsFreshnessResult Check(HostsBlockStatus hosts, bool hasNetwork)
        {
            Calls++;
            LastHasNetwork = hasNetwork;
            LastIp = hosts != null && hosts.Addresses != null && hosts.Addresses.Count > 0 ? (hosts.Addresses[0] ?? "") : "";
            HostsFreshnessResult copy = new HostsFreshnessResult();
            copy.State = Result.State;
            copy.TestedIp = Result.TestedIp;
            copy.Host = Result.Host;
            copy.Detail = Result.Detail;
            return copy;
        }
    }

    internal sealed class FakeServiceProbe : IServiceProbe
    {
        public ServiceSnapshot Snapshot = new ServiceSnapshot();
        public int Calls;

        public ServiceSnapshot Query()
        {
            Calls++;
            return Snapshot;
        }

        public void SetProcessService(string name, int pid, string state)
        {
            Snapshot = new ServiceSnapshot();
            ServiceEntry entry = new ServiceEntry();
            entry.Name = name;
            entry.ProcessId = pid;
            entry.State = state;
            Snapshot.Services.Add(entry);
        }
    }

    internal sealed class FakeNetworkProvider : INetworkSnapshotProvider
    {
        // 1.1.0: по умолчанию сеть доступна (адаптер up + маршрут по умолчанию), как на стенде.
        public NetworkSnapshot Snapshot = MakeNormalSnapshot();
        public int Calls;

        public static NetworkSnapshot MakeNormalSnapshot()
        {
            NetworkSnapshot snap = new NetworkSnapshot();
            snap.Adapters.Add(new AdapterSnapshot { Name = "Ethernet", InterfaceIndex = 1, IsUp = true });
            snap.Routes.Add(new RouteSnapshot { Destination = "0.0.0.0", Mask = "0.0.0.0", InterfaceIndex = 1, Metric1 = 25 });
            return snap;
        }

        public NetworkSnapshot GetSnapshot()
        {
            Calls++;
            return Snapshot;
        }
    }

    internal sealed class FakeEngineHost : IEngineHost
    {
        public List<List<string>> Calls = new List<List<string>>();
        public Func<IList<string>, Action<string>, EngineRunResult> Handler;
        public string LogDirectory { get; set; }
        public string LatestLog = "";

        public FakeEngineHost()
        {
            LogDirectory = "";
        }

        public string GetLatestEngineLogPath()
        {
            return LatestLog;
        }

        public EngineAttempt Attempt;
        public EngineRunResult Run(IList<string> engineArgs, Action<string> onLine, EngineAttempt attempt = null)
        {
            Attempt = attempt;
            Calls.Add(new List<string>(engineArgs));
            if (onLine != null) onLine("fake engine line");
            if (Handler != null) return Handler(engineArgs, onLine);
            return FakeEngineHost.Result(0);
        }

        public static EngineRunResult Result(int code, string log = "C:\\fake\\engine.log")
        {
            EngineRunResult r = new EngineRunResult();
            r.Started = true;
            r.ExitCode = code;
            r.LogPath = log;
            r.Output = "";
            r.ErrorOutput = "";
            r.CommandLine = "pwsh fake";
            return r;
        }

        public static EngineRunResult NotStarted(string error)
        {
            EngineRunResult r = new EngineRunResult();
            r.Started = false;
            r.ExitCode = -1;
            r.LaunchError = error;
            r.LogPath = "C:\\fake\\engine.log";
            return r;
        }
    }

    internal sealed class FakeConsoleWindowHider : IConsoleWindowHider
    {
        public List<int> Calls = new List<int>();

        public int HideForProcess(int processId)
        {
            Calls.Add(processId);
            return 1;
        }
    }

    internal sealed class FakeDiscordEnvironment : IDiscordEnvironment
    {
        public string BaseFolder;
        public Dictionary<string, List<int>> Pids = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
        public List<int> Killed = new List<int>();
        public List<string> StartedFiles = new List<string>();
        public List<string> StartedArgs = new List<string>();
        public List<int> Delays = new List<int>();
        public HashSet<string> ExistingFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> ThrowOnStart = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public string GetLocalAppData() { return BaseFolder; }

        public IList<int> GetProcessIds(string processName)
        {
            List<int> list;
            if (Pids.TryGetValue(processName, out list)) return new List<int>(list);
            return new List<int>();
        }

        public void Kill(int pid)
        {
            Killed.Add(pid);
            foreach (List<int> list in Pids.Values) list.Remove(pid);
        }

        public bool FileExists(string path) { return ExistingFiles.Contains(path); }

        public void StartProcess(string fileName, string arguments)
        {
            StartedFiles.Add(fileName);
            StartedArgs.Add(arguments);
            foreach (string channel in ThrowOnStart)
            {
                if (fileName.IndexOf("\\" + channel + "\\", StringComparison.OrdinalIgnoreCase) >= 0)
                    throw new InvalidOperationException("start failed for " + channel);
            }
        }

        public void Delay(int milliseconds) { Delays.Add(milliseconds); }
    }

    internal sealed class FakeDiscordController : IDiscordController
    {
        public List<string> Running = new List<string>();
        public Func<DiscordRestartResult> Handler;
        public ManualResetEventSlim Entered = new ManualResetEventSlim(false);
        public ManualResetEventSlim Gate = new ManualResetEventSlim(true);
        public int RestartCalls;

        public IList<string> GetRunningChannels() { return new List<string>(Running); }

        public DiscordRestartResult RestartRunning()
        {
            RestartCalls++;
            Entered.Set();
            Gate.Wait(5000);
            if (Handler != null) return Handler();
            DiscordRestartResult r = new DiscordRestartResult();
            r.RunningChannels.AddRange(Running);
            r.RestartedChannels.AddRange(Running);
            return r;
        }
    }

    internal sealed class FakeAssets : IAssetProvider
    {
        public Dictionary<string, byte[]> Map = new Dictionary<string, byte[]>(StringComparer.Ordinal);

        public byte[] Read(string resourceName)
        {
            byte[] data;
            if (!Map.TryGetValue(resourceName, out data)) throw new InvalidOperationException("no fake resource " + resourceName);
            return data;
        }
    }

    /// <summary>Фабрика результатов проверок для тестов вердикта и контроллера.</summary>
    internal static class ProbeFixtures
    {
        public static readonly DateTime CheckedAt = new DateTime(2026, 12, 21, 9, 30, 15, DateTimeKind.Utc);

        public static HostProbeResult Host(string host, string ip, int exitCode, string http, long ms)
        {
            HostProbeResult h = new HostProbeResult();
            h.Host = host;
            h.ResolveIp = ip;
            h.Url = "https://" + host + ProbeConstants.DiscordProbePath;
            h.ExitCode = exitCode;
            h.HttpCode = http ?? "";
            h.ElapsedMs = ms;
            if (exitCode == 0 && (http == "200" || http == "302" || http == "404"))
            {
                h.Served = true;
                h.Reason = ProbeConstants.ReasonOk;
            }
            else
            {
                h.Served = false;
                h.Reason = exitCode == 0 ? (http == "403" ? ProbeConstants.ReasonHttp403 : ProbeConstants.ReasonHttp421) : ProbeService.ClassifyFailure(exitCode);
            }
            return h;
        }

        public static DiscordProbeStatus Discord(string mediaHttp, string cdnHttp)
        {
            DiscordProbeStatus d = new DiscordProbeStatus();
            d.Hosts.Add(Host(ProbeConstants.DiscordMediaHost, ProbeConstants.DiscordMediaIp, 0, mediaHttp, 120));
            d.Hosts.Add(Host(ProbeConstants.DiscordCdnHost, ProbeConstants.DiscordCdnIp, 0, cdnHttp, 110));
            d.ElapsedMs = 230;
            if (mediaHttp == "200" && cdnHttp == "200") { d.State = ProbeConstants.StateOk; d.Reason = ProbeConstants.ReasonOk; }
            else if (mediaHttp == "200") { d.State = ProbeConstants.StatePartial; d.Reason = ProbeConstants.ReasonOk; }
            return d;
        }

        public static DiscordVoiceStatus VoiceOk()
        {
            List<DiscordVoicePortResult> ports = new List<DiscordVoicePortResult>();
            foreach (int port in ProbeConstants.DiscordVoicePorts)
                ports.Add(new DiscordVoicePortResult { Port = port, Ok = true, State = "ok", Reason = ProbeConstants.ReasonOk, ElapsedMs = 20 });
            return DiscordVoiceClassifier.Classify(true, "", new List<string> { "162.159.128.235" }, ports, 120, "");
        }

        public static DiscordVoiceStatus VoicePartial()
        {
            List<DiscordVoicePortResult> ports = new List<DiscordVoicePortResult>();
            foreach (int port in ProbeConstants.DiscordVoicePorts)
            {
                bool ok = port != 2083;
                ports.Add(new DiscordVoicePortResult { Port = port, Ok = ok, State = ok ? "ok" : "timeout", Reason = ok ? ProbeConstants.ReasonOk : ProbeConstants.ReasonTimeout, ElapsedMs = ok ? 20 : 1000 });
            }
            return DiscordVoiceClassifier.Classify(true, "", new List<string> { "162.159.128.235" }, ports, 1080, "");
        }

        public static DiscordVoiceStatus VoiceFailed(string reason = ProbeConstants.ReasonTimeout)
        {
            List<DiscordVoicePortResult> ports = new List<DiscordVoicePortResult>();
            foreach (int port in ProbeConstants.DiscordVoicePorts)
                ports.Add(new DiscordVoicePortResult { Port = port, Ok = false, State = "timeout", Reason = reason, ElapsedMs = 1000 });
            return DiscordVoiceClassifier.Classify(true, "", new List<string> { "162.159.128.235" }, ports, 5000, "");
        }

        public static DiscordVoiceStatus VoiceFailedDns(string reason = ProbeConstants.ReasonDns)
        {
            return DiscordVoiceClassifier.Classify(false, reason, new List<string>(), new List<DiscordVoicePortResult>(), 30, "");
        }

        public static ProbeResults Ok()
        {
            ProbeResults r = new ProbeResults();
            r.Completed = true;
            r.CheckedAtUtc = CheckedAt;
            r.DurationMs = 456;
            r.Discord = Discord("200", "200");
            r.Youtube = new YoutubeProbeStatus { State = ProbeConstants.StateOk, Reason = ProbeConstants.ReasonOk, HttpCode = "200", ExitCode = 0, ElapsedMs = 210 };
            r.Voice = VoiceOk();
            return r;
        }

        public static ProbeResults DiscordFailed(string reason = ProbeConstants.ReasonTimeout)
        {
            ProbeResults r = Ok();
            DiscordProbeStatus d = new DiscordProbeStatus();
            d.Hosts.Add(new HostProbeResult { Host = ProbeConstants.DiscordMediaHost, ResolveIp = ProbeConstants.DiscordMediaIp, ExitCode = 28, Reason = reason, Served = false, ElapsedMs = 6000 });
            d.Hosts.Add(new HostProbeResult { Host = ProbeConstants.DiscordCdnHost, ResolveIp = ProbeConstants.DiscordCdnIp, ExitCode = 28, Reason = reason, Served = false, ElapsedMs = 6000 });
            d.State = ProbeConstants.StateFailed;
            d.Reason = reason;
            d.ElapsedMs = 12000;
            r.Discord = d;
            return r;
        }

        public static ProbeResults DiscordPartial(string reason = ProbeConstants.ReasonHttp421)
        {
            ProbeResults r = Ok();
            DiscordProbeStatus d = new DiscordProbeStatus();
            d.Hosts.Add(new HostProbeResult { Host = ProbeConstants.DiscordMediaHost, ResolveIp = ProbeConstants.DiscordMediaIp, ExitCode = 0, HttpCode = "200", Reason = ProbeConstants.ReasonOk, Served = true, ElapsedMs = 120 });
            d.Hosts.Add(new HostProbeResult { Host = ProbeConstants.DiscordCdnHost, ResolveIp = ProbeConstants.DiscordCdnIp, ExitCode = 0, HttpCode = "421", Reason = reason, Served = false, ElapsedMs = 110 });
            d.State = ProbeConstants.StatePartial;
            d.Reason = reason;
            d.ElapsedMs = 230;
            r.Discord = d;
            return r;
        }

        public static ProbeResults DiscordError(string reason = ProbeConstants.ReasonNoCurl)
        {
            ProbeResults r = Ok();
            DiscordProbeStatus d = new DiscordProbeStatus();
            d.Hosts.Add(new HostProbeResult { Host = ProbeConstants.DiscordMediaHost, ErrorResult = true, Reason = reason });
            d.Hosts.Add(new HostProbeResult { Host = ProbeConstants.DiscordCdnHost, ErrorResult = true, Reason = reason });
            d.State = ProbeConstants.StateError;
            d.Reason = reason;
            r.Discord = d;
            return r;
        }

        public static ProbeResults YoutubeLimited(string reason = ProbeConstants.ReasonHttp429, string code = "429")
        {
            ProbeResults r = Ok();
            r.Youtube = new YoutubeProbeStatus { State = ProbeConstants.StateLimited, Reason = reason, HttpCode = code, ExitCode = 0, ElapsedMs = 310 };
            return r;
        }

        public static ProbeResults YoutubeFailed(string reason = ProbeConstants.ReasonTimeout)
        {
            ProbeResults r = Ok();
            r.Youtube = new YoutubeProbeStatus { State = ProbeConstants.StateFailed, Reason = reason, HttpCode = "", ExitCode = 28, ElapsedMs = 8000 };
            return r;
        }

        public static ProbeResults YoutubeError(string reason = ProbeConstants.ReasonNoCurl)
        {
            ProbeResults r = Ok();
            r.Youtube = new YoutubeProbeStatus { State = ProbeConstants.StateError, Reason = reason, HttpCode = "", ExitCode = -1, ElapsedMs = 0 };
            return r;
        }
    }

    internal sealed class FakeDiscordVoiceProbe : IDiscordVoiceProbe
    {
        public int Calls;
        public List<int> Timeouts = new List<int>();
        public Func<int, DiscordVoiceStatus> Handler;

        public DiscordVoiceStatus Probe(int timeoutMs)
        {
            Calls++;
            Timeouts.Add(timeoutMs);
            if (Handler != null) return Handler(timeoutMs);
            return ProbeFixtures.VoiceOk();
        }
    }

    internal sealed class FakeProbeService : IProbeService
    {
        public int Calls;
        public Func<ProbeResults> Handler;
        public bool Block;
        public ManualResetEventSlim Entered = new ManualResetEventSlim(false);
        public ManualResetEventSlim Gate = new ManualResetEventSlim(true);

        public bool LastIncludeYoutube;
        public ProbeResults Run(bool includeYoutube = true)
        {
            LastIncludeYoutube = includeYoutube;
            Calls++;
            Entered.Set();
            if (Block) Gate.Wait(7000);
            ProbeResults result = Handler != null ? Handler() : ProbeFixtures.Ok();
            if (result != null) result.YoutubeSkipped = !includeYoutube;
            return result;
        }
    }

    internal sealed class FakeDiscordWatchdogProbe : IDiscordWatchdogProbe
    {
        public int Calls;
        public Func<DiscordWatchdogResult> Handler;
        public ManualResetEventSlim Entered = new ManualResetEventSlim(false);
        public ManualResetEventSlim Gate = new ManualResetEventSlim(true);
        public bool Block;

        public DiscordWatchdogResult Check()
        {
            Calls++;
            Entered.Set();
            if (Block) Gate.Wait(7000);
            if (Handler != null) return Handler();
            return DiscordWatchdogResult.Create(ProbeFixtures.Discord("200", "200"), ProbeFixtures.VoiceOk());
        }

        public static DiscordWatchdogResult Healthy()
        {
            return DiscordWatchdogResult.Create(ProbeFixtures.Discord("200", "200"), ProbeFixtures.VoiceOk());
        }

        public static DiscordWatchdogResult MediaDown(string reason = ProbeConstants.ReasonTimeout)
        {
            ProbeResults p = ProbeFixtures.DiscordFailed(reason);
            return DiscordWatchdogResult.Create(p.Discord, ProbeFixtures.VoiceOk());
        }

        public static DiscordWatchdogResult VoiceDown()
        {
            return DiscordWatchdogResult.Create(ProbeFixtures.Discord("200", "200"), ProbeFixtures.VoiceFailed());
        }
    }

    internal sealed class FakeUpdateCheckService : IUpdateCheckService
    {
        public int Calls;
        public List<string> Dirs = new List<string>();
        public Func<string, UpdateCheckResult> Handler;

        public UpdateCheckResult Check(string zapretDir)
        {
            Calls++;
            Dirs.Add(zapretDir ?? "");
            if (Handler != null) return Handler(zapretDir);
            return FakeUpdateCheckService.UpToDate();
        }

        public static UpdateCheckResult UpToDate()
        {
            UpdateCheckResult r = new UpdateCheckResult();
            r.CheckedAtUtc = ProbeFixtures.CheckedAt;
            r.Flowseal = new UpdateCheckItem { Name = Strings.UpdatesFlowsealName, Installed = "2.0.0", Latest = "2.0.0", State = UpdateState.UpToDate, Message = "Flowseal: 2.0.0 — актуально" };
            r.ZapretTray = new UpdateCheckItem { Name = Strings.UpdatesTrayName, Installed = "0.2.0", Latest = "0.2.0", State = UpdateState.UpToDate, Message = "Zapret Tray: 0.2.0 — актуально" };
            r.Summary = r.Flowseal.Message + "\n" + r.ZapretTray.Message;
            return r;
        }

        public static UpdateCheckResult WithUpdate()
        {
            UpdateCheckResult r = UpToDate();
            r.Flowseal.State = UpdateState.UpdateAvailable;
            r.Flowseal.Latest = "2.1.0";
            r.Flowseal.InstallInNextStep = true;
            r.Flowseal.Message = "Flowseal: 2.0.0 → доступна 2.1.0";
            r.AnyUpdate = true;
            r.Summary = r.Flowseal.Message + "\n" + r.ZapretTray.Message + "\n" + Strings.HintUpdateInstallNextStep;
            return r;
        }
    }

    internal sealed class Harness
    {
        public const string PinnedHosts =
            "127.0.0.1 localhost\r\n" +
            "# >>> discord-media-pin (auto) >>>\r\n" +
            "162.159.141.232 discord.com media.discordapp.net\r\n" +
            "162.159.131.233 cdn.discordapp.com\r\n" +
            "# <<< discord-media-pin (auto) <<<\r\n";

        public string Root;
        public string LocalAppData;
        public string ZapretDir;
        public string HostsPath;
        public string LogDir;
        public string LogDirectory { get { return LogDir; } }
        public FakeProcessApi Processes = new FakeProcessApi();
        public FakeConsoleWindowHider ConsoleHider = new FakeConsoleWindowHider();
        public FakeServiceProbe Services = new FakeServiceProbe();
        public FakeNetworkProvider Network = new FakeNetworkProvider();
        public Func<DateTime> Clock;
        public FakeEngineHost Engine = new FakeEngineHost();
        public FakeDiscordController Discord = new FakeDiscordController();
        public FakeProbeService Probe = new FakeProbeService();
        public FakeDiscordWatchdogProbe Watchdog = new FakeDiscordWatchdogProbe();
        // 1.2.0: фейковые read-only пробы S10/S03 (по умолчанию без сети и без вмешательства).
        public FakeStartupEnvironmentProbe StartupEnv = new FakeStartupEnvironmentProbe();
        public FakeHostsFreshnessProbe HostsFreshness = new FakeHostsFreshnessProbe();
        public FakeUpdateCheckService Updates = new FakeUpdateCheckService();
        public IFlowsealUpdateService Flowseal;
        public ISelfUpdateService SelfUpdate;
        public IAutostartManager Autostart;
        public ChainCoordinator Chain;
        public bool AutoRunProbe = true;
        public int AutoProbeCount;
        public SettingsStore Settings;
        public ActiveRunStore Active;
        public HostsInspector Hosts;
        public BypassStopper Stopper;
        public AppController Controller;
        public ManualResetEventSlim Completed = new ManualResetEventSlim(false);
        public OperationOutcome LastOutcome;
        public int CompletedCount;
        public int StateChangedCount;

        public Harness(string tmpRoot, string name, bool withPins = false)
        {
            Root = Path.Combine(tmpRoot, "h-" + name);
            LocalAppData = Path.Combine(Root, "local");
            ZapretDir = Path.Combine(Root, "flowseal");
            HostsPath = Path.Combine(Root, "hosts");
            LogDir = Path.Combine(LocalAppData, "ZapretTray", "logs");
            Directory.CreateDirectory(Path.Combine(ZapretDir, "bin"));
            File.WriteAllText(Path.Combine(ZapretDir, "bin", "winws2.exe"), "stub");
            foreach (string bat in new string[] { "general.bat", "general (ALT 2).bat", "general (ALT 10).bat", "service.bat" })
                File.WriteAllText(Path.Combine(ZapretDir, bat), "@echo off");
            File.WriteAllText(HostsPath, withPins ? PinnedHosts : "127.0.0.1 localhost\r\n", new UTF8Encoding(false));
            Settings = new SettingsStore(LocalAppData);
            Active = new ActiveRunStore(LocalAppData);
            Hosts = new HostsInspector(HostsPath);
            Engine.LogDirectory = LogDir;
        }

        public void SaveSettings(string selected)
        {
            AppSettings s = new AppSettings();
            s.ZapretDir = ZapretDir;
            s.SelectedConfig = selected ?? "";
            Settings.Save(s);
        }

        public AppController MakeController()
        {
            // WinForms-формы, созданные в других группах тестов, могли установить WindowsFormsSynchronizationContext;
            // в консольном harness без цикла сообщений PostToUi должен выполняться синхронно.
            SynchronizationContext.SetSynchronizationContext(null);
            Func<DateTime> clock = Clock ?? (delegate { return DateTime.UtcNow; });
            BypassMonitor monitor = new BypassMonitor(Processes, Services, Network, clock, TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(30));
            Stopper = new BypassStopper(Processes, Services, TimeSpan.FromMilliseconds(200), 5, delegate (int ms) { });
            Controller = new AppController(Settings, Active, Engine, monitor, Stopper, Hosts, Discord, LocalAppData, clock, null, Probe, Updates,
                Flowseal, SelfUpdate, Autostart, Chain, ConsoleHider, Watchdog, StartupEnv, HostsFreshness);
            Controller.OperationCompleted += delegate (object s, OperationOutcomeEventArgs e)
            {
                LastOutcome = e.Outcome;
                CompletedCount++;
                Completed.Set();
            };
            Controller.StateChanged += delegate { StateChangedCount++; };
            Controller.AutoProbeRequested += delegate
            {
                AutoProbeCount++;
                if (AutoRunProbe) Controller.TryProbe();
            };
            Controller.Initialize();
            return Controller;
        }

        public bool RunOp(Func<bool> start)
        {
            Completed.Reset();
            LastOutcome = null;
            bool ok = start();
            if (!ok) return false;
            if (!Completed.Wait(7000)) throw new Exception("operation did not complete in 7 s; busy=" + (Controller != null && Controller.State.IsBusy) +
                " kind=" + (Controller != null ? Controller.State.BusyKind.ToString() : "?") + " probeCalls=" + Probe.Calls + " autoProbe=" + AutoProbeCount +
                " engineCalls=" + Engine.Calls.Count + " completed=" + CompletedCount);
            WaitIdle();
            return true;
        }

        /// <summary>Ждёт, пока контроллер не занят (например, фоновой проверкой после запуска).</summary>
        public bool WaitIdle(int timeoutMs = 7000)
        {
            Stopwatch watch = Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < timeoutMs)
            {
                if (Controller == null || !Controller.State.IsBusy) return true;
                Thread.Sleep(4);
            }
            return Controller == null || !Controller.State.IsBusy;
        }

        /// <summary>Запускает проверку по кнопке (без OperationCompleted) и ждёт её завершения.</summary>
        public bool RunProbe()
        {
            bool ok = Controller.TryProbe();
            if (ok) WaitIdle();
            return ok;
        }
    }

    internal static partial class TestMain
    {
        private static int _passed;
        private static int _failed;
        private static readonly List<string> Failures = new List<string>();
        private static string _root;
        private static string _tmpRoot;

        private static int Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--interrupt-active")
            {
                AtomicFile.Write(args[1], new byte[] { 0 }, delegate { Environment.Exit(31); });
                return 30;
            }
            if (args.Length == 1 && args[0] == "--pipes")
            {
                Console.Error.Write(new string('e', 131072));
                Console.Out.Write(new string('o', 131072));
                return 7;
            }
            if (args.Length == 2 && args[0] == "--inherit")
            {
                using (Process p = Process.Start(new ProcessStartInfo(
                    Application.ExecutablePath, "--sleep 1500") { UseShellExecute = false }))
                {
                    File.WriteAllText(args[1], p.Id.ToString());
                    return 0;
                }
            }
            if (args.Length >= 2 && args[0] == "--sleep")
            {
                int ms;
                if (int.TryParse(args[1], out ms)) Thread.Sleep(ms);
                return 0;
            }

            Console.OutputEncoding = new UTF8Encoding(false);
            _root = FindRoot();
            // Leave room for nested ZIP fixtures under Framework's MAX_PATH.
            string parent = Path.GetTempPath();
            if (parent.Length > 80) parent = Path.Combine(_root, "tests", "bin");
            _tmpRoot = Path.Combine(parent, Path.GetRandomFileName());
            Console.WriteLine("Temporary root: " + _tmpRoot);
            Directory.CreateDirectory(_tmpRoot);
            Stopwatch watch = Stopwatch.StartNew();
            try
            {
                RunGroup("quoting", TestQuoting);
                RunGroup("configs", TestConfigs);
                RunGroup("settings", TestSettings);
                RunGroup("active", TestActive);
                RunGroup("hosts", TestHosts);
                RunGroup("discord", TestDiscord);
                RunGroup("network", TestNetwork);
                RunGroup("monitor", TestMonitor);
                RunGroup("stopper", TestStopper);
                RunGroup("stopper-real", TestStopperReal);
                RunGroup("engine", TestEngine);
                RunGroup("engine-real", TestEngineReal);
                RunGroup("status", TestStatus);
                RunGroup("outcomes", TestOutcomes);
                RunGroup("controller", TestController);
                RunGroup("icons", TestIcons);
                RunGroup("logs", TestLogs);
                RunGroup("probe", TestProbe);
                RunGroup("updates", TestUpdates);
                RunGroup("verdict", TestVerdict);
                RunGroup("autoselect", TestAutoSelect);
                RunGroup("ui-smoke", TestUiSmoke);
                RunGroup("guard", TestGuard);
                RunGroup("autostart", TestAutostart);
                RunGroup("github", TestGitHubAndHttp);
                RunGroup("chain-store", TestChainStateStore);
                RunGroup("flowseal-update", TestFlowsealUpdate);
                RunGroup("self-update", TestSelfUpdate);
                RunGroup("chain", TestChainCoordinator);
                RunGroup("controller-step3", TestControllerStep3);
                RunGroup("ui-step3", TestUiStep3);
                RunGroup("idle", TestIdle);
                RunGroup("doh", TestDoh);
                RunGroup("auto-step4", TestCombinedAuto);
                RunGroup("chain-step4", TestCombinedChain);
                RunGroup("ui-step4", TestUiStep4);
            RunGroup("ui-dark", TestUiDark);
            RunGroup("startup-flow", TestStartupFlow);
            RunGroup("startup-controller", TestStartupController);
            RunGroup("pin", TestPin);
            RunGroup("dialogs", TestDialogs);
            RunGroup("geometry", TestGeometry);
            RunGroup("icons-static", TestIconsStatic);
            RunGroup("bugfix-051", TestBugfix051);
            RunGroup("console-hide", TestConsoleHide);
            RunGroup("bugfix-063", TestBugfix063);
            RunGroup("bugfix-064", TestBugfix064);
            RunGroup("bugfix-065", TestBugfix065);
            RunGroup("bugfix-066", TestBugfix066);
            RunGroup("bugfix-067", TestBugfix067);
            RunGroup("bugfix-068", TestBugfix068);
            RunGroup("release-100", TestRelease100);
            RunGroup("release-110", TestRelease110);
                RunGroup("scenarios", TestScenarios);
                    RunGroup("v120", TestV120);
                    RunGroup("atomic-release-121", TestAtomicRelease121);
                    RunGroup("hosts-121", TestHosts121);
                    RunGroup("settings-121", TestSettings121);
                    RunGroup("log-121", TestLog121);
                RunGroup("candidate-123", TestCandidate);
            }
            catch (Exception ex)
            {
                _failed++;
                Failures.Add("unhandled exception: " + ex);
                Console.WriteLine("[FAIL] unhandled exception: " + ex);
            }
            finally
            {
                try { Directory.Delete(_tmpRoot, true); } catch (Exception) { }
            }

            Console.WriteLine();
            foreach (string failure in Failures) Console.WriteLine("FAILED: " + failure);
            int total = _passed + _failed;
            if (_failed == 0)
                Console.WriteLine("RESULT: all " + total + " checks passed");
            else
                Console.WriteLine("RESULT: " + _failed + " of " + total + " checks failed");
            Console.WriteLine("Elapsed: " + ((int)watch.Elapsed.TotalSeconds) + " s");
            return _failed == 0 ? 0 : 1;
        }

        private static string FindRoot()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            while (!string.IsNullOrEmpty(dir))
            {
                if (File.Exists(Path.Combine(dir, "vendor", "fix-discord-media", "fix-discord-media.ps1")) &&
                    File.Exists(Path.Combine(dir, "build.ps1")))
                    return dir;
                DirectoryInfo parent = Directory.GetParent(dir);
                if (parent == null) break;
                dir = parent.FullName;
            }
            throw new Exception("Repository root not found from " + AppDomain.CurrentDomain.BaseDirectory);
        }

        private static void RunGroup(string name, Action<string> body)
        {
            string dir = Path.Combine(_tmpRoot, name == "flowseal-update" ? "fs" : name);
            Directory.CreateDirectory(dir);
            Console.WriteLine("== " + name);
            body(dir);
        }

        private static void Check(string name, bool ok, string detail = null)
        {
            if (ok)
            {
                _passed++;
                return;
            }
            _failed++;
            string line = name + (string.IsNullOrEmpty(detail) ? "" : " -- " + detail);
            Failures.Add(line);
            Console.WriteLine("[FAIL] " + line);
        }

        private static void Eq(string name, string expected, string actual)
        {
            Check(name, string.Equals(expected, actual, StringComparison.Ordinal),
                "expected=[" + expected + "] actual=[" + actual + "]");
        }

        private static void EqInt(string name, int expected, int actual)
        {
            Check(name, expected == actual, "expected=" + expected + " actual=" + actual);
        }

        /// <summary>Сравнение значений нестроковых типов (enum, long, DateTime и т.п.).</summary>
        private static void Eq<T>(string name, T expected, T actual)
        {
            Check(name, EqualityComparer<T>.Default.Equals(expected, actual), "expected=[" + expected + "] actual=[" + actual + "]");
        }

        private static string Sha256(byte[] bytes)
        {
            return EngineHost.Sha256Hex(bytes);
        }

        private static byte[] ReadRepo(string relative)
        {
            return File.ReadAllBytes(Path.Combine(_root, relative));
        }

        private static string RepoPath(string relative)
        {
            return Path.Combine(_root, relative);
        }

        // Сравнения markdown/текста в тестах ожидают LF независимо от core.autocrlf на машине/CI.
        private static string NormalizeNewlines(string text)
        {
            return text == null ? "" : text.Replace("\r\n", "\n").Replace("\r", "\n");
        }

        private static T Throws<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T ex) { return ex; }
            return null;
        }
    }
}
