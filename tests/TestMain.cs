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
        public NetworkSnapshot Snapshot = new NetworkSnapshot();
        public int Calls;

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

        public EngineRunResult Run(IList<string> engineArgs, Action<string> onLine)
        {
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
        public FakeServiceProbe Services = new FakeServiceProbe();
        public FakeNetworkProvider Network = new FakeNetworkProvider();
        public FakeEngineHost Engine = new FakeEngineHost();
        public FakeDiscordController Discord = new FakeDiscordController();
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
            BypassMonitor monitor = new BypassMonitor(Processes, Services, Network);
            Stopper = new BypassStopper(Processes, Services, TimeSpan.FromMilliseconds(200), 5, delegate (int ms) { });
            Controller = new AppController(Settings, Active, Engine, monitor, Stopper, Hosts, Discord, LocalAppData, null, null);
            Controller.OperationCompleted += delegate (object s, OperationOutcomeEventArgs e)
            {
                LastOutcome = e.Outcome;
                CompletedCount++;
                Completed.Set();
            };
            Controller.StateChanged += delegate { StateChangedCount++; };
            Controller.Initialize();
            return Controller;
        }

        public bool RunOp(Func<bool> start)
        {
            Completed.Reset();
            LastOutcome = null;
            bool ok = start();
            if (!ok) return false;
            if (!Completed.Wait(7000)) throw new Exception("operation did not complete in 7 s");
            return true;
        }
    }

    internal static partial class TestMain
    {
        private static int _passed;
        private static int _failed;
        private static int _skipped;
        private static readonly List<string> Failures = new List<string>();
        private static string _root;
        private static string _tmpRoot;

        private static int Main(string[] args)
        {
            if (args.Length >= 2 && args[0] == "--sleep")
            {
                int ms;
                if (int.TryParse(args[1], out ms)) Thread.Sleep(ms);
                return 0;
            }

            Console.OutputEncoding = new UTF8Encoding(false);
            _root = FindRoot();
            _tmpRoot = Path.Combine(Path.GetTempPath(), "zapret-tray-tests-" + Guid.NewGuid().ToString("N"));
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
                RunGroup("guard", TestGuard);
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
            if (_skipped > 0) Console.WriteLine("SKIPPED: " + _skipped);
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
            string dir = Path.Combine(_tmpRoot, name);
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

        private static void Skip(string name, string reason)
        {
            _skipped++;
            Console.WriteLine("[SKIP] " + name + " -- " + reason);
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

        private static T Throws<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T ex) { return ex; }
            return null;
        }
    }
}
