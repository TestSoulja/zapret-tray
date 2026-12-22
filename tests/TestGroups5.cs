using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using ZapretTray;
using ZapretTray.Core;
using ZapretTray.UI;

namespace ZapretTray.Tests
{
    // ================================================================ Фейки шага 3

    internal sealed class FakeScheduledTasks : IScheduledTaskManager
    {
        public bool Available = true;
        public bool Exists;
        public string Execute = "";
        public string Arguments = "";
        public string RunLevel = "";
        public string Trigger = "";
        public string QueryError = "";
        public string CreateError;
        public string DeleteError;
        public bool CreateNoOp;
        public bool DeleteNoOp;
        public bool QueryThrows;
        public int QueryCalls;
        public int CreateCalls;
        public int DeleteCalls;
        public string LastTaskName = "";
        public string LastExe = "";
        public string LastArguments = "";
        public bool LastHighest;

        public ScheduledTaskInfo Query(string taskName)
        {
            QueryCalls++;
            LastTaskName = taskName;
            if (QueryThrows) throw new InvalidOperationException("планировщик недоступен");
            ScheduledTaskInfo info = new ScheduledTaskInfo();
            info.Available = Available;
            info.Exists = Exists;
            info.Execute = Execute;
            info.Arguments = Arguments;
            info.RunLevel = RunLevel;
            info.Trigger = Trigger;
            info.Error = QueryError;
            return info;
        }

        public void CreateLogonTask(string taskName, string exePath, string arguments, bool highest)
        {
            CreateCalls++;
            LastTaskName = taskName;
            LastExe = exePath;
            LastArguments = arguments;
            LastHighest = highest;
            if (CreateError != null) throw new InvalidOperationException(CreateError);
            if (CreateNoOp) return;
            Exists = true;
            Execute = exePath;
            Arguments = arguments;
            RunLevel = highest ? "HighestAvailable" : "LeastPrivilege";
            Trigger = "LogonTrigger";
        }

        public void Delete(string taskName)
        {
            DeleteCalls++;
            LastTaskName = taskName;
            if (DeleteError != null) throw new InvalidOperationException(DeleteError);
            if (!DeleteNoOp) Exists = false;
        }
    }

    internal sealed class FakeAutostartManager : IAutostartManager
    {
        public FakeScheduledTasks Tasks = new FakeScheduledTasks();
        public string ExePath = @"C:\Apps\ZapretTray.exe";
        public int StatusCalls;
        public int EnableCalls;
        public int DisableCalls;
        public bool LastEnableAutoConnect = true;
        public string Error;
        public Func<AutostartStatus> StatusOverride;
        public AutostartStatus GetStatus()
        {
            return GetStatus(true);
        }
        public AutostartStatus GetStatus(bool autoConnectOnStart)
        {
            StatusCalls++;
            if (StatusOverride != null) return StatusOverride();
            AutostartManager real = new AutostartManager(Tasks, delegate { return ExePath; });
            return real.GetStatus(autoConnectOnStart);
        }
        public string Enable()
        {
            return Enable(true);
        }
        public string Enable(bool autoConnectOnStart)
        {
            EnableCalls++;
            LastEnableAutoConnect = autoConnectOnStart;
            if (Error != null) return Error;
            return new AutostartManager(Tasks, delegate { return ExePath; }).Enable(autoConnectOnStart);
        }
        public string Disable()
        {
            DisableCalls++;
            if (Error != null) return Error;
            return new AutostartManager(Tasks, delegate { return ExePath; }).Disable();
        }
        public void SetEnabled(bool enabled)
        {
            SetEnabled(enabled, true);
        }
        public void SetEnabled(bool enabled, bool autoConnect)
        {
            Tasks.Available = true;
            Tasks.Exists = enabled;
            Tasks.Execute = enabled ? ExePath : "";
            Tasks.Arguments = enabled ? (autoConnect ? "--chain" : "") : "";
            Tasks.RunLevel = enabled ? "HighestAvailable" : "";
            Tasks.Trigger = enabled ? "LogonTrigger" : "";
        }
    }

    internal sealed class FakeSchTasksRunner : ISchTasksRunner
    {
        public List<string> Calls = new List<string>();
        public Func<string, SchTasksResult> Handler;
        public SchTasksResult Run(string arguments)
        {
            Calls.Add(arguments);
            if (Handler != null) return Handler(arguments);
            return new SchTasksResult();
        }
    }

    internal sealed class FakeReleaseSource : IGitHubReleaseSource
    {
        public int Calls;
        public List<string> Repos = new List<string>();
        public Func<string, GitHubLookupResult> Handler;
        public GitHubLookupResult GetLatestStableRelease(string repo, Func<bool> isCancelled)
        {
            Calls++;
            Repos.Add(repo);
            if (Handler != null) return Handler(repo);
            GitHubLookupResult r = new GitHubLookupResult();
            r.Status = GitHubLookupStatus.NoReleases;
            return r;
        }
        public static GitHubLookupResult FromRelease(GitHubRelease release)
        {
            GitHubLookupResult r = new GitHubLookupResult();
            r.Status = GitHubLookupStatus.Ok;
            r.Release = release;
            return r;
        }
        public static GitHubLookupResult Error(string error)
        {
            GitHubLookupResult r = new GitHubLookupResult();
            r.Status = GitHubLookupStatus.Error;
            r.Error = error ?? "";
            return r;
        }
        public static GitHubLookupResult NoReleases()
        {
            GitHubLookupResult r = new GitHubLookupResult();
            r.Status = GitHubLookupStatus.NoReleases;
            return r;
        }
    }

    internal sealed class FakeDownloader : IHttpDownloader
    {
        public int Calls;
        public List<string> Urls = new List<string>();
        public List<string> Targets = new List<string>();
        public Func<string, string, long, DownloadResult> Handler;

        public DownloadResult Download(string url, string targetPath, long maxBytes, int timeoutMs, Func<bool> isCancelled, Action<long, long> onProgress)
        {
            Calls++;
            Urls.Add(url);
            Targets.Add(targetPath);
            if (Handler != null) return Handler(url, targetPath, maxBytes);
            DownloadResult r = new DownloadResult();
            r.Error = "нет обработчика";
            return r;
        }

        public static DownloadResult Write(string targetPath, byte[] data)
        {
            DownloadResult r = new DownloadResult();
            string parent = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
            File.WriteAllBytes(targetPath, data ?? new byte[0]);
            r.Success = true;
            r.Bytes = data == null ? 0 : data.Length;
            r.HttpStatus = 200;
            r.FinalUrl = "https://github.com/fake";
            return r;
        }

        public static DownloadResult Fail(string error)
        {
            DownloadResult r = new DownloadResult();
            r.Error = error ?? "";
            return r;
        }

        public static DownloadResult Cancelled()
        {
            DownloadResult r = new DownloadResult();
            r.Cancelled = true;
            r.Error = Strings.UpdateDownloadCancelled;
            return r;
        }
    }

    internal sealed class FakeFlowsealUpdateService : IFlowsealUpdateService
    {
        public int CheckCalls;
        public int InstallCalls;
        public List<string> Dirs = new List<string>();
        public List<bool> RestartFlags = new List<bool>();
        public List<string> PreferredConfigs = new List<string>();
        public Func<string, Func<bool>, FlowsealUpdatePlan> CheckHandler;
        public Func<FlowsealUpdatePlan, Func<bool>, FlowsealInstallResult> InstallHandler;

        public FlowsealUpdatePlan Check(string zapretDir, Func<bool> isCancelled)
        {
            CheckCalls++;
            Dirs.Add(zapretDir ?? "");
            if (CheckHandler != null) return CheckHandler(zapretDir, isCancelled);
            return UpToDate();
        }

        public FlowsealInstallResult Install(string zapretDir, FlowsealUpdatePlan plan, bool restartIfRunning, string preferredConfig, Func<bool> isCancelled)
        {
            InstallCalls++;
            RestartFlags.Add(restartIfRunning);
            PreferredConfigs.Add(preferredConfig ?? "");
            if (InstallHandler != null) return InstallHandler(plan, isCancelled);
            FlowsealInstallResult r = new FlowsealInstallResult();
            r.Kind = FlowsealInstallKind.Installed;
            r.OldVersion = plan == null ? "" : plan.InstalledVersion;
            r.NewVersion = plan == null ? "" : plan.LatestVersion;
            r.Message = "Flowseal обновлён";
            r.LogPath = "fake-update.log";
            return r;
        }

        public static FlowsealUpdatePlan UpToDate()
        {
            FlowsealUpdatePlan p = new FlowsealUpdatePlan();
            p.Kind = FlowsealPlanKind.UpToDate;
            p.InstalledVersion = "2.0.0";
            p.LatestVersion = "2.0.0";
            p.Message = string.Format(Strings.UpdateUpToDateFormat, Strings.UpdatesFlowsealName, "2.0.0", "2.0.0");
            return p;
        }

        public static FlowsealUpdatePlan Available(string installed = "2.0.0", string latest = "2.4.0")
        {
            FlowsealUpdatePlan p = new FlowsealUpdatePlan();
            p.Kind = FlowsealPlanKind.UpdateAvailable;
            p.InstalledVersion = installed;
            p.LatestVersion = latest;
            p.AssetName = "zapret-discord-youtube-" + latest + ".zip";
            p.DownloadUrl = "https://github.com/Flowseal/zapret-discord-youtube/releases/download/v" + latest + "/" + p.AssetName;
            p.SourceUrl = "https://github.com/Flowseal/zapret-discord-youtube/releases/tag/v" + latest;
            p.Size = 123456;
            p.Digest = "sha256:" + new string('a', 64);
            p.ZipAsset = new GitHubAsset { Name = p.AssetName, DownloadUrl = p.DownloadUrl, Size = p.Size, Digest = p.Digest };
            p.Message = string.Format(Strings.UpdateAvailableFormat, Strings.UpdatesFlowsealName, installed, latest);
            return p;
        }

        public static FlowsealUpdatePlan Error(string error)
        {
            return FlowsealUpdatePlan.FromError(error);
        }

        public static FlowsealInstallResult Installed(string oldVersion, string newVersion)
        {
            FlowsealInstallResult r = new FlowsealInstallResult();
            r.Kind = FlowsealInstallKind.Installed;
            r.OldVersion = oldVersion;
            r.NewVersion = newVersion;
            r.BackupPath = @"C:\backup\flowseal";
            r.Message = string.Format(Strings.UpdateFlowsealUpdatedMessageFormat, oldVersion, newVersion, r.BackupPath);
            r.LogPath = "fake-flowseal-update.log";
            return r;
        }
    }

    internal sealed class FakeSelfUpdateService : ISelfUpdateService
    {
        public int CheckCalls;
        public int InstallCalls;
        public List<bool> InChainFlags = new List<bool>();
        public Func<Func<bool>, TrayUpdatePlan> CheckHandler;
        public Func<TrayUpdatePlan, bool, Func<bool>, Action, TrayInstallResult> InstallHandler;

        public TrayUpdatePlan Check(Func<bool> isCancelled)
        {
            CheckCalls++;
            if (CheckHandler != null) return CheckHandler(isCancelled);
            return UpToDate();
        }

        public TrayInstallResult Install(TrayUpdatePlan plan, bool inChain, Func<bool> isCancelled, Action beforeHandoff)
        {
            InstallCalls++;
            InChainFlags.Add(inChain);
            if (InstallHandler != null) return InstallHandler(plan, inChain, isCancelled, beforeHandoff);
            TrayInstallResult r = new TrayInstallResult();
            r.Kind = TrayInstallKind.Error;
            r.Error = "нет обработчика";
            return r;
        }

        public static TrayUpdatePlan UpToDate()
        {
            TrayUpdatePlan p = new TrayUpdatePlan();
            p.Kind = TrayPlanKind.UpToDate;
            p.InstalledVersion = AppInfo.Version;
            p.LatestVersion = AppInfo.Version;
            p.Message = string.Format(Strings.UpdateUpToDateFormat, Strings.UpdatesTrayName, AppInfo.Version, AppInfo.Version);
            return p;
        }

        public static TrayUpdatePlan Available(string latest = "0.4.0")
        {
            TrayUpdatePlan p = new TrayUpdatePlan();
            p.Kind = TrayPlanKind.UpdateAvailable;
            p.InstalledVersion = AppInfo.Version;
            p.LatestVersion = latest;
            p.AssetName = "ZapretTray.exe";
            p.ChecksumName = "SHA256SUMS.txt";
            p.DownloadUrl = "https://github.com/TestSoulja/zapret-tray/releases/download/v" + latest + "/ZapretTray.exe";
            p.ChecksumUrl = "https://github.com/TestSoulja/zapret-tray/releases/download/v" + latest + "/SHA256SUMS.txt";
            p.SourceUrl = "https://github.com/TestSoulja/zapret-tray/releases/tag/v" + latest;
            p.Size = 500000;
            p.Digest = "sha256:" + new string('b', 64);
            p.ExeAsset = new GitHubAsset { Name = p.AssetName, DownloadUrl = p.DownloadUrl, Size = p.Size, Digest = p.Digest };
            p.SumsAsset = new GitHubAsset { Name = p.ChecksumName, DownloadUrl = p.ChecksumUrl, Size = 100 };
            p.Message = string.Format(Strings.UpdateAvailableFormat, Strings.UpdatesTrayName, p.InstalledVersion, latest);
            return p;
        }

        public static TrayUpdatePlan Error(string error)
        {
            TrayUpdatePlan p = new TrayUpdatePlan();
            p.Kind = TrayPlanKind.Error;
            p.Error = error ?? "";
            p.Message = string.Format(Strings.UpdateCheckErrorFormat, Strings.UpdatesTrayName, p.Error);
            return p;
        }
    }

    internal sealed class FakeLaunchedProcess : ILaunchedProcess
    {
        public bool Exited;
        public bool Killed;
        public bool Disposed;
        public bool HasExited { get { return Exited || Killed; } }
        public bool WaitForExit(int milliseconds)
        {
            if (milliseconds > 0) Thread.Sleep(Math.Min(milliseconds, 8));
            return HasExited;
        }
        public void Kill() { Killed = true; }
        public void Dispose() { Disposed = true; }
    }

    internal sealed class FakeProcessLauncher : IProcessLauncher
    {
        public List<string> Files = new List<string>();
        public List<string> Args = new List<string>();
        public List<FakeLaunchedProcess> Processes = new List<FakeLaunchedProcess>();
        public Action<string, string, FakeLaunchedProcess> OnStart;
        public string ThrowError;

        public ILaunchedProcess Start(string fileName, string arguments)
        {
            Files.Add(fileName);
            Args.Add(arguments ?? "");
            if (ThrowError != null) throw new InvalidOperationException(ThrowError);
            FakeLaunchedProcess process = new FakeLaunchedProcess();
            Processes.Add(process);
            if (OnStart != null) OnStart(fileName, arguments ?? "", process);
            return process;
        }
    }

    internal sealed class FakeReadySignal : IReadySignal
    {
        public string Name { get; private set; }
        public bool Ready;
        public bool Disposed;
        public int Waits;
        public FakeReadySignal(string name) { Name = name ?? ""; }
        public void Signal() { Ready = true; }
        public bool WaitOne(int milliseconds)
        {
            Waits++;
            if (Ready) return true;
            if (milliseconds > 0) Thread.Sleep(Math.Min(milliseconds, 4));
            return Ready;
        }
        public void Dispose() { Disposed = true; }
    }

    internal sealed class FakeReadySignalFactory : IReadySignalFactory
    {
        public List<FakeReadySignal> Signals = new List<FakeReadySignal>();
        public IReadySignal Create(string name)
        {
            FakeReadySignal signal = new FakeReadySignal(name);
            Signals.Add(signal);
            return signal;
        }
    }

    internal sealed class FakeLease : ISingleInstanceLease
    {
        public int Releases;
        public int Reacquires;
        public bool Released;
        public bool ReacquireResult = true;
        public string ThrowOnRelease;
        public Action OnRelease;
        public Action OnReacquire;

        public void Release()
        {
            Releases++;
            if (ThrowOnRelease != null) throw new InvalidOperationException(ThrowOnRelease);
            if (OnRelease != null) OnRelease();
            Released = true;
        }

        public bool Reacquire()
        {
            Reacquires++;
            if (OnReacquire != null) OnReacquire();
            if (ReacquireResult) Released = false;
            return ReacquireResult;
        }
    }

    internal static partial class TestMain
    {
        // ================================================================ вспомогательные методы ZIP/JSON

        private static byte[] BuildZip(params string[] nameTextPairs)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (ZipArchive zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
                {
                    for (int i = 0; i + 1 < nameTextPairs.Length; i += 2)
                    {
                        ZipArchiveEntry entry = zip.CreateEntry(nameTextPairs[i], CompressionLevel.Optimal);
                        using (Stream s = entry.Open())
                        {
                            byte[] data = Encoding.UTF8.GetBytes(nameTextPairs[i + 1]);
                            s.Write(data, 0, data.Length);
                        }
                    }
                }
                return ms.ToArray();
            }
        }

        private static byte[] FlowsealZip(string version, bool winws = true, bool service = true, bool general = true,
            bool withAlt2 = true, string extraName = null, string extraText = null, bool rootFolder = true, bool includeUsers = true)
        {
            string root = rootFolder ? "zapret-discord-youtube-" + version + "/" : "";
            List<string> pairs = new List<string>();
            if (winws) { pairs.Add(root + "bin/winws2.exe"); pairs.Add("stub-winws2-" + version); }
            if (service) { pairs.Add(root + "service.bat"); pairs.Add("@echo off\r\nset \"LOCAL_VERSION=" + version + "\"\r\n"); }
            if (general) { pairs.Add(root + "general.bat"); pairs.Add("@echo off\r\necho general " + version + "\r\n"); }
            if (general && withAlt2) { pairs.Add(root + "general (ALT 2).bat"); pairs.Add("@echo off\r\necho alt2 " + version + "\r\n"); }
            pairs.Add(root + "lists/list-general.txt"); pairs.Add("archive-list-" + version + "\r\n");
            if (includeUsers)
            {
                pairs.Add(root + "lists/list-general-user.txt"); pairs.Add("archive-user\r\n");
                pairs.Add(root + "lists/list-exclude-user.txt"); pairs.Add("archive-exclude\r\n");
                pairs.Add(root + "last-config.txt"); pairs.Add("general.bat\r\n");
            }
            if (extraName != null)
            {
                pairs.Add(extraName);
                pairs.Add(extraText ?? "extra");
            }
            return BuildZip(pairs.ToArray());
        }

        private static string JoinArgs(IList<string> args)
        {
            return string.Join("|", args.ToArray());
        }

        private static string GhReleaseJson(string tag, bool draft, bool prerelease, params GitHubAsset[] assets)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"tag_name\":\"").Append(tag).Append("\",\"name\":\"").Append(tag)
                .Append("\",\"html_url\":\"https://github.com/o/r/releases/tag/").Append(tag).Append("\",");
            sb.Append("\"draft\":").Append(draft ? "true" : "false")
                .Append(",\"prerelease\":").Append(prerelease ? "true" : "false").Append(",\"assets\":[");
            for (int i = 0; i < assets.Length; i++)
            {
                if (i > 0) sb.Append(",");
                GitHubAsset a = assets[i];
                sb.Append("{\"name\":\"").Append(a.Name).Append("\",\"browser_download_url\":\"").Append(a.DownloadUrl)
                    .Append("\",\"size\":").Append(a.Size).Append(",\"digest\":\"").Append(a.Digest ?? "").Append("\"}");
            }
            sb.Append("]}");
            return sb.ToString();
        }

        private static GitHubRelease GhRelease(string tag, params GitHubAsset[] assets)
        {
            GitHubRelease r = new GitHubRelease();
            r.TagName = tag;
            r.Name = tag;
            r.HtmlUrl = "https://github.com/o/r/releases/tag/" + tag;
            if (assets != null) r.Assets.AddRange(assets);
            return r;
        }

        // ================================================================ автозапуск

        private static void TestAutostart(string tmp)
        {
            // StartupArguments.
            StartupArguments none = StartupArguments.Parse(null);
            Check("args none", !none.Chain && !none.ResumeChain && none.ReadyEventName == "");
            StartupArguments plain = StartupArguments.Parse(new string[0]);
            Check("args plain", !plain.Chain && !plain.ResumeChain && plain.ReadyEventName == "");
            StartupArguments chain = StartupArguments.Parse(new[] { "--chain" });
            Check("args chain", chain.Chain && !chain.ResumeChain);
            StartupArguments resume = StartupArguments.Parse(new[] { "--RESUME-CHAIN" });
            Check("args resume case", !resume.Chain && resume.ResumeChain);
            StartupArguments ready = StartupArguments.Parse(new[] { "--self-update-ready", "Local\\Evt.1", "--chain" });
            Check("args ready+chain", ready.Chain && ready.ReadyEventName == "Local\\Evt.1");
            StartupArguments missingEvent = StartupArguments.Parse(new[] { "--self-update-ready" });
            Check("args ready missing value", missingEvent.ReadyEventName == "");
            StartupArguments unknown = StartupArguments.Parse(new[] { "--foo", "bar" });
            Check("args unknown ignored", !unknown.Chain && !unknown.ResumeChain && unknown.ReadyEventName == "");

            // HasChainArgument / SamePath.
            Check("autostart has chain exact", AutostartManager.HasChainArgument("--chain"));
            Check("autostart has chain quoted", AutostartManager.HasChainArgument("\"--chain\""));
            Check("autostart has chain extra", AutostartManager.HasChainArgument("  --foo   --CHAIN  "));
            Check("autostart has chain no", !AutostartManager.HasChainArgument("--chainx") && !AutostartManager.HasChainArgument("") && !AutostartManager.HasChainArgument(null));
            Check("autostart same path", AutostartManager.SamePath(@"C:\Apps\ZapretTray.exe", "c:\\apps\\zaprettray.exe"));
            Check("autostart same path quoted", AutostartManager.SamePath("\"C:\\Apps\\ZapretTray.exe\"", @"C:\Apps\ZapretTray.exe"));
            Check("autostart not same path", !AutostartManager.SamePath(@"C:\Apps\ZapretTray.exe", @"C:\Other\ZapretTray.exe") && !AutostartManager.SamePath("", ""));

            // schtasks arguments.
            Eq("schtasks query args", "/Query /TN \"Zapret Tray\" /XML", SchTasksScheduledTaskManager.QueryArguments("Zapret Tray"));
            Eq("schtasks query list args", "/Query /TN \"Zapret Tray\" /FO LIST", SchTasksScheduledTaskManager.QueryListArguments("Zapret Tray"));
            Eq("schtasks create args", "/Create /TN \"Zapret Tray\" /TR \"\\\"C:\\Apps\\ZapretTray.exe\\\" --chain\" /SC ONLOGON /RL HIGHEST /F",
                SchTasksScheduledTaskManager.CreateArguments("Zapret Tray", @"C:\Apps\ZapretTray.exe", "--chain"));
            Eq("schtasks create args no args", "/Create /TN \"Zapret Tray\" /TR \"\\\"C:\\Apps\\ZapretTray.exe\\\"\" /SC ONLOGON /RL HIGHEST /F",
                SchTasksScheduledTaskManager.CreateArguments("Zapret Tray", @"C:\Apps\ZapretTray.exe", ""));
            Eq("schtasks delete args", "/Delete /TN \"Zapret Tray\" /F", SchTasksScheduledTaskManager.DeleteArguments("Zapret Tray"));

            // SchTasksScheduledTaskManager against fake runner.
            FakeSchTasksRunner runner = new FakeSchTasksRunner();
            SchTasksScheduledTaskManager tasks = new SchTasksScheduledTaskManager(runner);
            const string xml = "<?xml version=\"1.0\" encoding=\"UTF-16\"?><Task><Triggers><LogonTrigger><UserId>u</UserId></LogonTrigger></Triggers>" +
                "<Principals><Principal><RunLevel>HighestAvailable</RunLevel></Principal></Principals>" +
                "<Actions><Exec><Command>\"C:\\Apps\\ZapretTray.exe\"</Command><Arguments>--chain</Arguments></Exec></Actions></Task>";
            runner.Handler = delegate (string a) { return new SchTasksResult { ExitCode = 0, StdOut = xml }; };
            ScheduledTaskInfo info = tasks.Query("Zapret Tray");
            Check("schtasks query xml", info.Available && info.Exists && info.Execute == "\"C:\\Apps\\ZapretTray.exe\"" && info.Arguments == "--chain" &&
                info.RunLevel == "HighestAvailable" && info.Trigger == "LogonTrigger", info.Execute + "|" + info.Arguments + "|" + info.RunLevel + "|" + info.Trigger);
            Check("schtasks query calls", runner.Calls.Count == 1 && runner.Calls[0].StartsWith("/Query /TN \"Zapret Tray\" /XML", StringComparison.Ordinal));
            runner.Handler = delegate { return new SchTasksResult { ExitCode = 1, StdErr = "ERROR: The system cannot find the file specified." }; };
            ScheduledTaskInfo missing = tasks.Query("Zapret Tray");
            Check("schtasks not found", missing.Available && !missing.Exists, missing.Error);
            runner.Handler = delegate { return new SchTasksResult { ExitCode = 1, StdErr = "ОШИБКА: Не удается найти указанный файл." }; };
            Check("schtasks not found ru", tasks.Query("Zapret Tray").Available && !tasks.Query("Zapret Tray").Exists);
            runner.Handler = delegate { return new SchTasksResult { ExitCode = 1, StdErr = "Access is denied." }; };
            ScheduledTaskInfo denied = tasks.Query("Zapret Tray");
            Check("schtasks denied unavailable", !denied.Available && denied.Error.Contains("Access is denied") && denied.Error.Contains("1"), denied.Error);
            runner.Handler = delegate { return new SchTasksResult { ExitCode = -1, LaunchError = Strings.AutostartTimeout }; };
            ScheduledTaskInfo timeout = tasks.Query("Zapret Tray");
            Check("schtasks timeout", !timeout.Available && timeout.Error == Strings.AutostartTimeout, timeout.Error);
            runner.Handler = delegate { return null; };
            ScheduledTaskInfo noresp = tasks.Query("Zapret Tray");
            Check("schtasks null response", !noresp.Available && noresp.Error == Strings.AutostartNoResponse, noresp.Error);
            runner.Handler = delegate { return new SchTasksResult { ExitCode = 0, StdOut = "<not-xml" }; };
            ScheduledTaskInfo badXml = tasks.Query("Zapret Tray");
            Check("schtasks bad xml unknown", !badXml.Available && badXml.Error.Length > 0);
            runner.Handler = delegate { return new SchTasksResult { ExitCode = 1, StdErr = "Access is denied." }; };
            bool createThrew = false;
            try { tasks.CreateLogonTask("Zapret Tray", @"C:\Apps\ZapretTray.exe", "--chain", true); }
            catch (InvalidOperationException ex) { createThrew = ex.Message.Contains("Access is denied"); }
            Check("schtasks create failure throws", createThrew);
            bool deleteThrew = false;
            runner.Handler = delegate { return new SchTasksResult { ExitCode = 1, StdErr = "Access is denied." }; };
            try { tasks.Delete("Zapret Tray"); }
            catch (InvalidOperationException ex) { deleteThrew = ex.Message.Contains("Access is denied"); }
            Check("schtasks delete failure throws", deleteThrew);
            runner.Handler = delegate { return new SchTasksResult { ExitCode = 1, StdErr = "ERROR: The system cannot find the file specified." }; };
            bool deleteMissingOk = true;
            try { tasks.Delete("Zapret Tray"); } catch (Exception) { deleteMissingOk = false; }
            Check("schtasks delete missing ok", deleteMissingOk);
            runner.Handler = delegate (string a)
            {
                Check("schtasks create args call", a.Contains("/Create /TN \"Zapret Tray\"") && a.Contains("/SC ONLOGON /RL HIGHEST /F"));
                return new SchTasksResult { ExitCode = 0 };
            };
            tasks.CreateLogonTask("Zapret Tray", @"C:\Apps\ZapretTray.exe", "--chain", true);
            runner.Handler = delegate { return new SchTasksResult { ExitCode = 0 }; };
            tasks.Delete("Zapret Tray");

            // UnavailableScheduledTaskManager: no schtasks.exe at all.
            UnavailableScheduledTaskManager unavailable = new UnavailableScheduledTaskManager();
            Check("autostart unavailable query", !unavailable.Query("Zapret Tray").Available);
            bool unavailableThrew = false;
            try { unavailable.CreateLogonTask("Zapret Tray", "x", "--chain", true); }
            catch (InvalidOperationException) { unavailableThrew = true; }
            Check("autostart unavailable create throws", unavailableThrew);

            // AutostartManager states.
            string exe = Path.Combine(tmp, "ZapretTray.exe");
            File.WriteAllBytes(exe, new byte[] { 1, 2, 3 });
            string otherExe = Path.Combine(tmp, "Old", "ZapretTray.exe");
            FakeScheduledTasks fake = new FakeScheduledTasks();
            AutostartManager mgr = new AutostartManager(fake, delegate { return exe; });
            AutostartStatus st = mgr.GetStatus();
            Check("autostart default disabled", st.State == AutostartState.Disabled && st.Message == Strings.AutostartStateDisabled && st.CurrentExePath == exe);
            Check("autostart enable creates", mgr.Enable() == null && fake.LastTaskName == "Zapret Tray" && fake.LastExe == exe &&
                fake.LastArguments == "--chain" && fake.LastHighest && fake.LastArguments == AutostartManager.ChainArgument);
            st = mgr.GetStatus();
            Check("autostart enabled", st.State == AutostartState.Enabled && st.Message == Strings.AutostartStateEnabled && st.TaskExecutePath == exe &&
                st.TaskArguments == "--chain" && st.TaskRunLevel == "HighestAvailable" && st.Trigger == "LogonTrigger", st.State + "|" + st.Message);
            Check("autostart disable removes", mgr.Disable() == null && mgr.GetStatus().State == AutostartState.Disabled);
            int deletesBefore = fake.DeleteCalls;
            Check("autostart disable when disabled no call", mgr.Disable() == null && fake.DeleteCalls == deletesBefore);
            fake.Exists = true;
            fake.Execute = otherExe;
            fake.Arguments = "--chain";
            st = mgr.GetStatus();
            Check("autostart other path", st.State == AutostartState.OtherPath && st.Message.Contains(otherExe), st.Message);
            fake.Execute = exe;
            fake.Arguments = "--other";
            Check("autostart other args -> other path", mgr.GetStatus().State == AutostartState.OtherPath);
            fake.Execute = "\"" + exe + "\"";
            fake.Arguments = "--chain";
            Check("autostart quoted execute enabled", mgr.GetStatus().State == AutostartState.Enabled);
            fake.Available = false;
            fake.QueryError = "Access is denied";
            st = mgr.GetStatus();
            Check("autostart unknown", st.State == AutostartState.Unknown && st.Message.Contains("Access is denied") && st.Message.StartsWith("Не удалось определить"), st.Message);
            fake.Available = true;
            fake.QueryThrows = true;
            Check("autostart query throws unknown", mgr.GetStatus().State == AutostartState.Unknown);
            fake.QueryThrows = false;
            fake.Exists = false;
            fake.CreateError = "Access is denied";
            string err = mgr.Enable();
            Check("autostart enable error text", err != null && err.StartsWith("Не удалось изменить автозапуск:") && err.Contains("Access is denied"), err);
            fake.CreateError = null;
            fake.CreateNoOp = true;
            err = mgr.Enable();
            Check("autostart enable verify failed", err != null && err.Contains("не подтвердила"), err);
            fake.CreateNoOp = false;
            fake.Exists = true;
            fake.Execute = exe;
            fake.Arguments = "--chain";
            fake.DeleteError = "Access is denied";
            err = mgr.Disable();
            Check("autostart disable error text", err != null && err.StartsWith("Не удалось изменить автозапуск:"), err);
            fake.DeleteError = null;
            fake.DeleteNoOp = true;
            err = mgr.Disable();
            Check("autostart disable verify failed", err == Strings.AutostartErrorVerifyDisable, err);
            fake.DeleteNoOp = false;
            // 0.6.0: пассивный режим (автоподключение при старте выключено) — задача без --chain.
            FakeScheduledTasks pf = new FakeScheduledTasks();
            AutostartManager pm = new AutostartManager(pf, delegate { return exe; });
            Check("autostart passive enable no chain", pm.Enable(false) == null && pf.LastArguments == "" && pf.LastHighest && pf.Exists && pf.Arguments == "");
            st = pm.GetStatus(false);
            Check("autostart passive enabled", st.State == AutostartState.Enabled && st.Message == Strings.AutostartStateEnabledPassive &&
                st.TaskArguments == "" && pm.Enable(false) == null, st.State + "|" + st.Message);
            st = pm.GetStatus(true);
            Check("autostart passive missing chain detected", st.State == AutostartState.OtherPath &&
                st.Message == Strings.AutostartStateMissingChainMessage, st.Message);
            pf.Arguments = "--chain";
            st = pm.GetStatus(false);
            Check("autostart passive unexpected chain detected", st.State == AutostartState.OtherPath &&
                st.Message == Strings.AutostartStateUnexpectedChainMessage, st.Message);
            pf.Arguments = "--foo bar";
            st = pm.GetStatus(false);
            Check("autostart passive other args detected", st.State == AutostartState.OtherPath &&
                st.Message == string.Format(Strings.AutostartStateOtherArgsFormat, "--foo bar"), st.Message);
            st = pm.GetStatus(true);
            Check("autostart active other args detected", st.State == AutostartState.OtherPath &&
                st.Message == string.Format(Strings.AutostartStateOtherArgsFormat, "--foo bar"), st.Message);
            pf.Arguments = "";
            Check("autostart passive enabled after args cleared", pm.GetStatus(false).State == AutostartState.Enabled);
            AutostartManager mgrMissing = new AutostartManager(new FakeScheduledTasks(), delegate { return Path.Combine(tmp, "missing.exe"); });
            Eq("autostart exe missing", Strings.AutostartErrorExeMissing, mgrMissing.Enable());
        }

        // ================================================================ GitHub API и HTTP

        private static void TestGitHubAndHttp(string tmp)
        {
            Check("gh allowed host api", GitHubHosts.IsAllowedHost("api.github.com") && GitHubHosts.IsAllowedHost("GITHUB.COM") && GitHubHosts.IsAllowedHost("objects.githubusercontent.com"));
            Check("gh disallowed host", !GitHubHosts.IsAllowedHost("evil.com") && !GitHubHosts.IsAllowedHost("api.github.com.evil.com") && !GitHubHosts.IsAllowedHost(""));
            string urlErr;
            Check("gh url https ok", GitHubHosts.IsAllowedUrl("https://github.com/a/b/releases/download/v1/x.zip", out urlErr));
            Check("gh url http rejected", !GitHubHosts.IsAllowedUrl("http://github.com/a/b/x.zip", out urlErr) && urlErr.Contains("HTTPS"));
            Check("gh url host rejected", !GitHubHosts.IsAllowedUrl("https://evil.com/x.zip", out urlErr) && urlErr.Contains("официальных"));
            Check("gh url userinfo rejected", !GitHubHosts.IsAllowedUrl("https://user@github.com/x.zip", out urlErr));
            Check("gh url port rejected", !GitHubHosts.IsAllowedUrl("https://github.com:8443/x.zip", out urlErr));
            Check("gh url relative rejected", !GitHubHosts.IsAllowedUrl("/x.zip", out urlErr) && !GitHubHosts.IsAllowedUrl("", out urlErr));

            // GitHubReleaseClient.
            FakeHttpClient http = new FakeHttpClient();
            GitHubReleaseClient client = new GitHubReleaseClient(http, 1234);
            GitHubAsset zip = new GitHubAsset { Name = "zapret-discord-youtube-2.0.0.zip", DownloadUrl = "https://github.com/Flowseal/zapret-discord-youtube/releases/download/2.0.0/zapret-discord-youtube-2.0.0.zip", Size = 1795254, Digest = "sha256:abc" };
            GitHubRelease stable = GhRelease("2.0.0", zip);
            http.Handler = delegate (string url) { return FakeHttpClient.Json(200, GhReleaseJson("2.0.0", false, false, zip)); };
            GitHubLookupResult r = client.GetLatestStableRelease("Flowseal/zapret-discord-youtube", null);
            Check("gh stable ok", r.Status == GitHubLookupStatus.Ok && r.Release != null && r.Release.TagName == "2.0.0" && r.Release.IsStable &&
                r.Release.Assets.Count == 1 && r.Release.Assets[0].Name == zip.Name && r.Release.Assets[0].Size == 1795254 &&
                r.Release.Assets[0].Digest == "sha256:abc" && r.Release.Assets[0].DownloadUrl == zip.DownloadUrl);
            EqInt("gh one request", 1, http.Urls.Count);
            Eq("gh latest url", "https://api.github.com/repos/Flowseal/zapret-discord-youtube/releases/latest", http.Urls[0]);
            EqInt("gh timeout passed", 1234, http.Timeouts[0]);

            http.Urls.Clear();
            http.Handler = delegate { return FakeHttpClient.Json(404, "{\"message\":\"Not Found\"}"); };
            r = client.GetLatestStableRelease("TestSoulja/zapret-tray", null);
            Check("gh 404 no releases", r.Status == GitHubLookupStatus.NoReleases && r.Release == null && http.Urls.Count == 1 && r.HttpStatus == 404);

            http.Urls.Clear();
            http.Handler = delegate { return FakeHttpClient.Json(403, "{\"message\":\"rate limit\"}"); };
            r = client.GetLatestStableRelease("Flowseal/zapret-discord-youtube", null);
            Check("gh 403 error", r.Status == GitHubLookupStatus.Error && r.Error == "GitHub ответил HTTP 403" && http.Urls.Count == 1, r.Error);

            http.Urls.Clear();
            http.Handler = delegate { return FakeHttpClient.Json(500, "oops"); };
            r = client.GetLatestStableRelease("Flowseal/zapret-discord-youtube", null);
            Check("gh 500 error", r.Status == GitHubLookupStatus.Error && r.Error == "GitHub ответил HTTP 500");

            http.Urls.Clear();
            http.Handler = delegate { return FakeHttpClient.NoNetwork("timeout"); };
            r = client.GetLatestStableRelease("Flowseal/zapret-discord-youtube", null);
            Check("gh network error", r.Status == GitHubLookupStatus.Error && r.Error.Contains("GitHub недоступен") && r.Error.Contains("timeout"), r.Error);
            http.Urls.Clear();
            http.Handler = delegate { return null; };
            r = client.GetLatestStableRelease("Flowseal/zapret-discord-youtube", null);
            Check("gh null response", r.Status == GitHubLookupStatus.Error && r.Error.Contains("GitHub недоступен"));

            http.Urls.Clear();
            http.Handler = delegate { return FakeHttpClient.Json(200, "not json"); };
            r = client.GetLatestStableRelease("Flowseal/zapret-discord-youtube", null);
            Check("gh bad json", r.Status == GitHubLookupStatus.Error && r.Error == Strings.UpdateBadJson);

            http.Urls.Clear();
            http.Handler = delegate { return new HttpResponse { StatusCode = 302, Body = "", Location = "https://evil.example/x" }; };
            r = client.GetLatestStableRelease("Flowseal/zapret-discord-youtube", null);
            Check("gh redirect foreign host", r.Status == GitHubLookupStatus.Error && r.Error.Contains("редирект на посторонний хост"), r.Error);
            http.Urls.Clear();
            http.Handler = delegate { return new HttpResponse { StatusCode = 301, Body = "", Location = "https://github.com/other" }; };
            r = client.GetLatestStableRelease("Flowseal/zapret-discord-youtube", null);
            Check("gh redirect not followed", r.Status == GitHubLookupStatus.Error && http.Urls.Count == 1 && r.Error.Contains("HTTP"), r.Error);

            // draft/prerelease on /latest -> fallback to /releases list.
            http.Urls.Clear();
            http.Handler = delegate (string url)
            {
                if (url.EndsWith("/latest", StringComparison.Ordinal))
                    return FakeHttpClient.Json(200, GhReleaseJson("2.1.0-rc1", true, true, zip));
                string list = "[" + GhReleaseJson("2.1.0-rc1", false, true, zip) + "," + GhReleaseJson("2.0.1", true, false, zip) + "," +
                    GhReleaseJson("2.0.0", false, false, zip) + "]";
                return FakeHttpClient.Json(200, list);
            };
            r = client.GetLatestStableRelease("Flowseal/zapret-discord-youtube", null);
            Check("gh draft prerelease skipped", r.Status == GitHubLookupStatus.Ok && r.Release != null && r.Release.TagName == "2.0.0" && http.Urls.Count == 2 &&
                http.Urls[1] == "https://api.github.com/repos/Flowseal/zapret-discord-youtube/releases?per_page=30", r.Release == null ? r.Error : r.Release.TagName);

            http.Urls.Clear();
            http.Handler = delegate (string url)
            {
                if (url.EndsWith("/latest", StringComparison.Ordinal))
                    return FakeHttpClient.Json(200, GhReleaseJson("2.1.0-rc1", false, true, zip));
                return FakeHttpClient.Json(200, "[" + GhReleaseJson("2.1.0-rc1", false, true, zip) + "," + GhReleaseJson("2.1.0-beta", true, false, zip) + "]");
            };
            r = client.GetLatestStableRelease("Flowseal/zapret-discord-youtube", null);
            Check("gh only unstable -> no releases", r.Status == GitHubLookupStatus.NoReleases && http.Urls.Count == 2);
            http.Urls.Clear();
            http.Handler = delegate (string url)
            {
                if (url.EndsWith("/latest", StringComparison.Ordinal))
                    return FakeHttpClient.Json(200, GhReleaseJson("2.1.0-rc1", true, false, zip));
                return FakeHttpClient.Json(403, "denied");
            };
            r = client.GetLatestStableRelease("Flowseal/zapret-discord-youtube", null);
            Check("gh list error", r.Status == GitHubLookupStatus.Error && r.Error == "GitHub ответил HTTP 403" && http.Urls.Count == 2);
            http.Urls.Clear();
            http.Handler = delegate (string url)
            {
                if (url.EndsWith("/latest", StringComparison.Ordinal))
                    return FakeHttpClient.Json(200, GhReleaseJson("2.1.0-rc1", true, false, zip));
                return FakeHttpClient.Json(200, "not-an-array");
            };
            Check("gh list bad json", client.GetLatestStableRelease("Flowseal/zapret-discord-youtube", null).Status == GitHubLookupStatus.Error);
            http.Urls.Clear();
            http.Handler = delegate { return FakeHttpClient.Json(200, GhReleaseJson("2.0.0", false, false, zip)); };
            r = client.GetLatestStableRelease("Flowseal/zapret-discord-youtube", delegate { return true; });
            Check("gh cancelled before request", r.Status == GitHubLookupStatus.Error && r.Error == Strings.UpdateDownloadCancelled && http.Urls.Count == 0, r.Error);
            Check("gh empty repo", client.GetLatestStableRelease("", null).Status == GitHubLookupStatus.Error && http.Urls.Count == 0);
            Eq("gh urls", "https://api.github.com/repos/a/b/releases/latest|https://api.github.com/repos/a/b/releases?per_page=30",
                GitHubReleaseClient.LatestReleaseUrl("a/b") + "|" + GitHubReleaseClient.ReleasesListUrl("a/b"));

            // HttpDownloader: redirects and allowlist without any real network calls.
            string next, redirErr;
            Check("dl redirect absolute allowed", HttpDownloader.TryResolveRedirect("https://github.com/a/b", "https://objects.githubusercontent.com/x", 0, out next, out redirErr) &&
                next == "https://objects.githubusercontent.com/x");
            Check("dl redirect relative", HttpDownloader.TryResolveRedirect("https://github.com/a/b", "/c/d", 1, out next, out redirErr) &&
                next == "https://github.com/c/d");
            Check("dl redirect foreign", !HttpDownloader.TryResolveRedirect("https://github.com/a/b", "https://evil.com/x", 0, out next, out redirErr) &&
                redirErr.Contains("редирект на посторонний хост отклонён"));
            Check("dl redirect http downgrade", !HttpDownloader.TryResolveRedirect("https://github.com/a/b", "http://github.com/x", 0, out next, out redirErr));
            Check("dl redirect empty", !HttpDownloader.TryResolveRedirect("https://github.com/a/b", "", 0, out next, out redirErr));
            Check("dl redirect too many", !HttpDownloader.TryResolveRedirect("https://github.com/a/b", "https://github.com/x", HttpDownloader.MaxRedirects, out next, out redirErr) &&
                redirErr == Strings.UpdateRedirectTooMany);
            HttpDownloader downloader = new HttpDownloader();
            string target = Path.Combine(tmp, "dl-target.bin");
            DownloadResult dl = downloader.Download("https://evil.com/file.zip", target, 1024, 500, null, null);
            Check("dl disallowed url rejected", !dl.Success && dl.Error.Contains("официальных") && !File.Exists(target));
            dl = downloader.Download("http://github.com/file.zip", target, 1024, 500, null, null);
            Check("dl non https rejected", !dl.Success && dl.Error.Contains("HTTPS") && !File.Exists(target));
            dl = downloader.Download("https://github.com/file.zip", target, 1024, 500, delegate { return true; }, null);
            Check("dl cancelled before start", !dl.Success && dl.Cancelled && dl.Error == Strings.UpdateDownloadCancelled && !File.Exists(target));
        }

        // ================================================================ chain.json

        private static void TestChainStateStore(string tmp)
        {
            string local = Path.Combine(tmp, "local");
            ChainStateStore store = new ChainStateStore(local);
            Check("chainstore path", store.FilePath == Path.Combine(Path.Combine(local, "ZapretTray"), "chain.json") && !store.Exists());
            bool corrupt;
            Check("chainstore missing", store.Load(out corrupt) == null && !corrupt);
            Check("chainstore delete missing", !store.Delete());
            DateTime started = new DateTime(2026, 12, 21, 10, 11, 12, DateTimeKind.Utc);
            ChainState state = new ChainState();
            state.StartedAtUtc = started;
            store.Save(state);
            Check("chainstore exists", store.Exists());
            string json = File.ReadAllText(store.FilePath, Encoding.UTF8);
            Check("chainstore json fields", json.Contains("\"schema\":1") && json.Contains("\"nextStep\":\"checks\"") &&
                json.Contains("\"startedAtUtc\":\"2026-12-21T10:11:12Z\"") && json.Contains("\"selfUpdateDone\":true"), json);
            ChainState loaded = store.Load(out corrupt);
            Check("chainstore roundtrip", !corrupt && loaded != null && loaded.Schema == 1 && loaded.NextStep == "checks" &&
                loaded.SelfUpdateDone && loaded.StartedAtUtc == started, loaded == null ? "null" : loaded.StartedAtUtc.ToString("o"));
            Check("chainstore delete", store.Delete() && !store.Exists() && !store.Delete());
            Directory.CreateDirectory(Path.GetDirectoryName(store.FilePath));
            string[] bad = new[]
            {
                "not json",
                "",
                "{\"schema\":2,\"nextStep\":\"checks\",\"startedAtUtc\":\"2026-12-21T10:11:12Z\",\"selfUpdateDone\":true}",
                "{\"schema\":1,\"nextStep\":\"updates\",\"startedAtUtc\":\"2026-12-21T10:11:12Z\",\"selfUpdateDone\":true}",
                "{\"schema\":1,\"nextStep\":\"checks\",\"startedAtUtc\":\"bad-date\",\"selfUpdateDone\":true}",
                "{\"schema\":1,\"nextStep\":\"checks\",\"startedAtUtc\":\"2026-12-21T10:11:12Z\",\"selfUpdateDone\":false}",
                "{\"schema\":1,\"nextStep\":\"checks\",\"startedAtUtc\":\"2026-12-21T10:11:12Z\"}",
                "[]"
            };
            for (int i = 0; i < bad.Length; i++)
            {
                File.WriteAllText(store.FilePath, bad[i], new UTF8Encoding(false));
                ChainState parsed = store.Load(out corrupt);
                Check("chainstore corrupt " + i, parsed == null && corrupt);
            }
            ChainState direct;
            Check("chainstore parse static", ChainStateStore.TryParse(ChainStateStore.Serialize(state), out direct) && direct != null && direct.StartedAtUtc == started);
            Check("chainstore parse null", !ChainStateStore.TryParse(null, out direct));
        }

        // ================================================================ Flowseal update service

        private sealed class FlowCase
        {
            public string Root;
            public string Local;
            public string ZapretDir;
            public string LogDir;
            public FakeProcessApi Processes = new FakeProcessApi();
            public FakeServiceProbe Services = new FakeServiceProbe();
            public FakeEngineHost Engine = new FakeEngineHost();
            public FakeReleaseSource Releases = new FakeReleaseSource();
            public FakeDownloader Downloader = new FakeDownloader();
            public BypassStopper Stopper;
            public FlowsealUpdateService Service;

            public string UpdatesRoot { get { return Path.Combine(Path.Combine(Local, "ZapretTray"), "updates"); } }
            public string BackupsRoot { get { return Path.Combine(Path.Combine(Local, "ZapretTray"), "backups"); } }
            public string EngineLastConfigPath { get { return Path.Combine(Path.Combine(Local, "discord-media-hosts-fix"), "last-config.txt"); } }
        }

        private static FlowCase NewFlowCase(string tmp, string name)
        {
            FlowCase c = new FlowCase();
            c.Root = Path.Combine(tmp, name);
            c.Local = Path.Combine(c.Root, "local");
            c.ZapretDir = Path.Combine(c.Root, "flowseal");
            c.LogDir = Path.Combine(c.Local, "ZapretTray", "logs");
            Directory.CreateDirectory(Path.Combine(c.ZapretDir, "bin"));
            Directory.CreateDirectory(Path.Combine(c.ZapretDir, "lists"));
            File.WriteAllText(Path.Combine(c.ZapretDir, "bin", "winws2.exe"), "old-winws2");
            File.WriteAllText(Path.Combine(c.ZapretDir, "service.bat"), "@echo off\r\nset \"LOCAL_VERSION=2.0.0\"\r\n");
            File.WriteAllText(Path.Combine(c.ZapretDir, "general.bat"), "@echo off\r\necho old general\r\n");
            File.WriteAllText(Path.Combine(c.ZapretDir, "general (ALT 2).bat"), "@echo off\r\necho old alt2\r\n");
            File.WriteAllText(Path.Combine(c.ZapretDir, "old-only.txt"), "old-only");
            File.WriteAllText(Path.Combine(c.ZapretDir, "lists", "list-general.txt"), "old-list");
            File.WriteAllText(Path.Combine(c.ZapretDir, "lists", "list-general-user.txt"), "user-general");
            File.WriteAllText(Path.Combine(c.ZapretDir, "lists", "list-exclude-user.txt"), "user-exclude");
            File.WriteAllText(Path.Combine(c.ZapretDir, "last-config.txt"), "general (ALT 2).bat");
            Directory.CreateDirectory(Path.GetDirectoryName(c.EngineLastConfigPath));
            File.WriteAllText(c.EngineLastConfigPath, "general (ALT 2).bat", Encoding.Default);
            c.Engine.LogDirectory = c.LogDir;
            c.Stopper = new BypassStopper(c.Processes, c.Services, TimeSpan.FromMilliseconds(60), 5, delegate (int ms) { });
            DateTime fixedUtc = new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);
            DateTime fixedLocal = new DateTime(2026, 12, 21, 15, 0, 0, DateTimeKind.Local);
            c.Service = new FlowsealUpdateService(c.Releases, c.Downloader, c.Engine, c.Stopper, c.Processes, c.Services,
                c.Local, c.LogDir, delegate { return fixedUtc; }, delegate { return fixedLocal; });
            return c;
        }

        private static FlowsealUpdatePlan FlowPlan(byte[] zip, string version, string digestOverride = null)
        {
            FlowsealUpdatePlan p = new FlowsealUpdatePlan();
            string assetName = "zapret-discord-youtube-" + version + ".zip";
            string digest = digestOverride != null ? digestOverride : "sha256:" + Sha256(zip).ToLowerInvariant();
            p.Kind = FlowsealPlanKind.UpdateAvailable;
            p.InstalledVersion = "2.0.0";
            p.LatestVersion = version;
            p.AssetName = assetName;
            p.DownloadUrl = "https://github.com/Flowseal/zapret-discord-youtube/releases/download/" + version + "/" + assetName;
            p.SourceUrl = "https://github.com/Flowseal/zapret-discord-youtube/releases/tag/" + version;
            p.Size = zip == null ? 0 : zip.Length;
            p.Digest = digest;
            p.ZipAsset = new GitHubAsset { Name = assetName, DownloadUrl = p.DownloadUrl, Size = p.Size, Digest = digest };
            p.Release = GhRelease(version, p.ZipAsset);
            return p;
        }

        private static void SetupFlowDownload(FlowCase c, byte[] zip)
        {
            c.Downloader.Handler = delegate (string url, string targetPath, long maxBytes)
            {
                return FakeDownloader.Write(targetPath, zip);
            };
        }

        private static string ReadText(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8).Trim() : "(missing)";
        }

        private static bool DirHasFile(string dir, string relative)
        {
            return File.Exists(Path.Combine(dir, relative));
        }

        private static void TestFlowsealUpdate(string tmp)
        {
            // Digest parser.
            string hex64 = new string('a', 64);
            string parsed;
            Check("flow digest parse", FlowsealUpdateService.TryParseDigest("sha256:" + hex64, out parsed) && parsed == new string('A', 64));
            Check("flow digest invalid prefix", !FlowsealUpdateService.TryParseDigest("md5:" + hex64, out parsed));
            Check("flow digest short", !FlowsealUpdateService.TryParseDigest("sha256:abc", out parsed));
            Check("flow digest non hex", !FlowsealUpdateService.TryParseDigest("sha256:" + new string('z', 64), out parsed));
            Check("flow digest empty", !FlowsealUpdateService.TryParseDigest("", out parsed) && !FlowsealUpdateService.TryParseDigest(null, out parsed));

            // ZIP validation (static).
            string zipDir = Path.Combine(tmp, "zipcheck");
            Directory.CreateDirectory(zipDir);
            string zipRoot;
            string zipErr;
            byte[] goodZip = FlowsealZip("2.4.0");
            string goodPath = Path.Combine(zipDir, "good.zip");
            File.WriteAllBytes(goodPath, goodZip);
            Check("flow zip valid", FlowsealUpdateService.TryExtractAndValidate(goodPath, Path.Combine(zipDir, "s1"), "2.4.0", out zipRoot, out zipErr) &&
                zipRoot.EndsWith("zapret-discord-youtube-2.4.0", StringComparison.OrdinalIgnoreCase) && DirHasFile(zipRoot, "bin\\winws2.exe"), zipErr);
            Check("flow zip flat root valid", FlowsealUpdateService.TryExtractAndValidate(
                WriteBytes(zipDir, "flat.zip", FlowsealZip("2.4.0", rootFolder: false)), Path.Combine(zipDir, "s1b"), "2.4.0", out zipRoot, out zipErr), zipErr);
            Check("flow zip wrong version", !FlowsealUpdateService.TryExtractAndValidate(goodPath, Path.Combine(zipDir, "s2"), "2.5.0", out zipRoot, out zipErr) &&
                zipErr.Contains("не совпадает с ожидаемой"), zipErr);
            Check("flow zip missing winws", !FlowsealUpdateService.TryExtractAndValidate(
                WriteBytes(zipDir, "nowinws.zip", FlowsealZip("2.4.0", winws: false)), Path.Combine(zipDir, "s3"), "2.4.0", out zipRoot, out zipErr) &&
                zipErr == Strings.UpdateFlowsealZipStructure, zipErr);
            Check("flow zip missing service", !FlowsealUpdateService.TryExtractAndValidate(
                WriteBytes(zipDir, "nosvc.zip", FlowsealZip("2.4.0", service: false)), Path.Combine(zipDir, "s4"), "2.4.0", out zipRoot, out zipErr) &&
                zipErr == Strings.UpdateFlowsealZipStructure, zipErr);
            Check("flow zip missing general", !FlowsealUpdateService.TryExtractAndValidate(
                WriteBytes(zipDir, "nogen.zip", FlowsealZip("2.4.0", general: false)), Path.Combine(zipDir, "s5"), "2.4.0", out zipRoot, out zipErr) &&
                zipErr == Strings.UpdateFlowsealZipStructure, zipErr);
            Check("flow zip not zip", !FlowsealUpdateService.TryExtractAndValidate(
                WriteBytes(zipDir, "garbage.zip", Encoding.UTF8.GetBytes("this is not a zip archive at all, definitely not")),
                Path.Combine(zipDir, "s6"), "2.4.0", out zipRoot, out zipErr) && zipErr.Contains("повреждён"), zipErr);
            byte[] corrupted = (byte[])goodZip.Clone();
            int firstName = corrupted[26] | (corrupted[27] << 8);
            int firstExtra = corrupted[28] | (corrupted[29] << 8);
            corrupted[30 + firstName + firstExtra + 2] ^= 0xFF;
            Check("flow zip corrupted", !FlowsealUpdateService.TryExtractAndValidate(
                WriteBytes(zipDir, "corrupted.zip", corrupted), Path.Combine(zipDir, "s7"), "2.4.0", out zipRoot, out zipErr) &&
                zipErr.Contains("повреждён"), zipErr);
            byte[] badCrcZip = (byte[])goodZip.Clone();
            // Испортить CRC первой записи в центральном каталоге (sig 0x02014B50, CRC со смещения 16).
            for (int i = badCrcZip.Length - 22; i >= 0; i--)
            {
                if (badCrcZip[i] == 0x50 && badCrcZip[i + 1] == 0x4B && badCrcZip[i + 2] == 0x01 && badCrcZip[i + 3] == 0x02)
                {
                    badCrcZip[i + 16] ^= 0xFF;
                    break;
                }
            }
            Check("flow zip bad crc", !FlowsealUpdateService.TryExtractAndValidate(
                WriteBytes(zipDir, "badcrc.zip", badCrcZip), Path.Combine(zipDir, "s7b"), "2.4.0", out zipRoot, out zipErr) &&
                zipErr.Contains("контрольная сумма"), zipErr);
            string slipStaging = Path.Combine(zipDir, "slip-staging");
            Check("flow zip slip dotdot", !FlowsealUpdateService.TryExtractAndValidate(
                WriteBytes(zipDir, "slip1.zip", FlowsealZip("2.4.0", extraName: "zapret-discord-youtube-2.4.0/../../evil.txt", extraText: "evil")),
                slipStaging, "2.4.0", out zipRoot, out zipErr) && zipErr.Contains("опасный путь"), zipErr);
            Check("flow zip slip backslash", !FlowsealUpdateService.TryExtractAndValidate(
                WriteBytes(zipDir, "slip2.zip", FlowsealZip("2.4.0", extraName: "..\\evil2.txt", extraText: "evil")),
                slipStaging, "2.4.0", out zipRoot, out zipErr) && zipErr.Contains("опасный путь"), zipErr);
            Check("flow zip slip absolute", !FlowsealUpdateService.TryExtractAndValidate(
                WriteBytes(zipDir, "slip3.zip", FlowsealZip("2.4.0", extraName: "/abs-evil.txt", extraText: "evil")),
                slipStaging, "2.4.0", out zipRoot, out zipErr) && zipErr.Contains("опасный путь"), zipErr);
            Check("flow zip slip no outside file", !File.Exists(Path.Combine(zipDir, "evil.txt")) && !File.Exists(Path.Combine(zipDir, "evil2.txt")));
            Check("flow resolve under root escapes", Throws<IOException>(delegate { UpdateFiles.ResolveUnderRoot(zipDir, "..\\x.txt"); }) != null &&
                Throws<IOException>(delegate { UpdateFiles.ResolveUnderRoot(zipDir, "C:\\x.txt"); }) != null &&
                Throws<IOException>(delegate { UpdateFiles.ResolveUnderRoot(zipDir, "a/../../x.txt"); }) != null);
            Check("flow resolve under root ok", UpdateFiles.ResolveUnderRoot(zipDir, "bin\\winws2.exe").StartsWith(Path.GetFullPath(zipDir), StringComparison.OrdinalIgnoreCase));

            // Check: up-to-date / available / unknown / no releases / error / structure.
            FlowCase chk = NewFlowCase(tmp, "flow-check");
            chk.Releases.Handler = delegate { return FakeReleaseSource.FromRelease(GhRelease("2.0.0",
                new GitHubAsset { Name = "zapret-discord-youtube-2.0.0.zip", DownloadUrl = "https://github.com/Flowseal/zapret-discord-youtube/releases/download/2.0.0/zapret-discord-youtube-2.0.0.zip", Size = 10, Digest = "sha256:" + hex64 })); };
            FlowsealUpdatePlan plan = chk.Service.Check(chk.ZapretDir, null);
            Check("flow check uptodate", plan.Kind == FlowsealPlanKind.UpToDate && plan.InstalledVersion == "2.0.0" && plan.LatestVersion == "2.0.0" &&
                plan.Message == "Flowseal: 2.0.0 — актуально", plan.Kind + "|" + plan.Message);
            Eq("flow check repo", "Flowseal/zapret-discord-youtube", chk.Releases.Repos[0]);
            chk.Releases.Handler = delegate { return FakeReleaseSource.FromRelease(GhRelease("2.10.0",
                new GitHubAsset { Name = "zapret-discord-youtube-2.10.0.zip", DownloadUrl = "https://github.com/Flowseal/zapret-discord-youtube/releases/download/2.10.0/zapret-discord-youtube-2.10.0.zip", Size = 777, Digest = "sha256:" + hex64 },
                new GitHubAsset { Name = "readme.txt", DownloadUrl = "https://github.com/x/y", Size = 1 })); };
            plan = chk.Service.Check(chk.ZapretDir, null);
            Check("flow check numeric available", plan.Kind == FlowsealPlanKind.UpdateAvailable && plan.CanInstall && plan.LatestVersion == "2.10.0" &&
                plan.InstalledVersion == "2.0.0" && plan.AssetName == "zapret-discord-youtube-2.10.0.zip" && plan.Size == 777 &&
                plan.Digest == "sha256:" + hex64 && plan.DownloadUrl.Contains("/2.10.0/") && plan.SourceUrl.Contains("/tag/2.10.0"), plan.Kind + "|" + plan.LatestVersion);
            Check("flow check message", plan.Message == "Flowseal: 2.0.0 → доступна 2.10.0", plan.Message);
            chk.Releases.Handler = delegate { return FakeReleaseSource.FromRelease(GhRelease("2.0.0", new GitHubAsset { Name = "x.zip", DownloadUrl = "https://github.com/x/y.zip", Size = 1 })); };
            plan = chk.Service.Check(Path.Combine(chk.Root, "empty-dir"), null);
            Check("flow check installed unknown", plan.Kind == FlowsealPlanKind.InstalledUnknown && plan.Message.Contains("установленная версия не определена"), plan.Kind + "|" + plan.Message);
            chk.Releases.Handler = delegate { return FakeReleaseSource.NoReleases(); };
            plan = chk.Service.Check(chk.ZapretDir, null);
            Check("flow check no releases", plan.Kind == FlowsealPlanKind.NoReleases && plan.Message == "Flowseal: релизов пока нет", plan.Message);
            chk.Releases.Handler = delegate { return FakeReleaseSource.Error("GitHub ответил HTTP 403"); };
            plan = chk.Service.Check(chk.ZapretDir, null);
            Check("flow check error", plan.Kind == FlowsealPlanKind.Error && plan.Error == "GitHub ответил HTTP 403" && plan.Message.Contains("HTTP 403"), plan.Message);
            chk.Releases.Handler = delegate { return FakeReleaseSource.FromRelease(GhRelease("2.5.0")); };
            plan = chk.Service.Check(chk.ZapretDir, null);
            Check("flow check no zip", plan.Kind == FlowsealPlanKind.Error && plan.Error == Strings.UpdateFlowsealNoZip, plan.Error);
            chk.Releases.Handler = delegate { return FakeReleaseSource.FromRelease(GhRelease("2.5.0",
                new GitHubAsset { Name = "a.zip", DownloadUrl = "https://github.com/a/a.zip" },
                new GitHubAsset { Name = "b.zip", DownloadUrl = "https://github.com/a/b.zip" })); };
            plan = chk.Service.Check(chk.ZapretDir, null);
            Check("flow check many zips", plan.Kind == FlowsealPlanKind.Error && plan.Error.Contains("несколько .zip"), plan.Error);
            chk.Releases.Handler = delegate { return FakeReleaseSource.FromRelease(GhRelease("2.5.0",
                new GitHubAsset { Name = "a.zip", DownloadUrl = "https://evil.com/a.zip" })); };
            plan = chk.Service.Check(chk.ZapretDir, null);
            Check("flow check asset url not allowed", plan.Kind == FlowsealPlanKind.Error && plan.Error.Contains("ссылка на ассет не разрешена"), plan.Error);
            chk.Releases.Handler = delegate { return FakeReleaseSource.Error(Strings.UpdateDownloadCancelled); };
            plan = chk.Service.Check(chk.ZapretDir, delegate { return false; });
            Check("flow check cancelled", plan.Kind == FlowsealPlanKind.Error && plan.Cancelled && plan.Error == Strings.UpdateDownloadCancelled);

            // Install: full success, user files priority, backup, cleanup, engine last-config untouched.
            FlowCase ok = NewFlowCase(tmp, "flow-ok");
            byte[] zip24 = FlowsealZip("2.4.0", extraName: "zapret-discord-youtube-2.4.0/new-only.txt", extraText: "new-only");
            SetupFlowDownload(ok, zip24);
            string engineLastBefore = ReadText(ok.EngineLastConfigPath);
            FlowsealInstallResult inst = ok.Service.Install(ok.ZapretDir, FlowPlan(zip24, "2.4.0"), true, "general (ALT 2).bat", null);
            Check("flow install kind", inst.Kind == FlowsealInstallKind.Installed && inst.Updated && inst.OldVersion == "2.0.0" && inst.NewVersion == "2.4.0", inst.Kind + "|" + inst.Error);
            Check("flow install version", UpdateCheckService.ReadFlowsealVersion(ok.ZapretDir) == "2.4.0" && File.ReadAllText(Path.Combine(ok.ZapretDir, "service.bat")).Contains("2.4.0"));
            Check("flow install new files", DirHasFile(ok.ZapretDir, "new-only.txt") && File.ReadAllText(Path.Combine(ok.ZapretDir, "bin", "winws2.exe")) == "stub-winws2-2.4.0");
            Check("flow install old only removed", !DirHasFile(ok.ZapretDir, "old-only.txt"));
            Check("flow install user files kept", ReadText(Path.Combine(ok.ZapretDir, "lists", "list-general-user.txt")) == "user-general" &&
                ReadText(Path.Combine(ok.ZapretDir, "lists", "list-exclude-user.txt")) == "user-exclude" &&
                ReadText(Path.Combine(ok.ZapretDir, "last-config.txt")) == "general (ALT 2).bat");
            Check("flow install archive list replaced", ReadText(Path.Combine(ok.ZapretDir, "lists", "list-general.txt")) == "archive-list-2.4.0");
            Check("flow install engine last-config untouched", ReadText(ok.EngineLastConfigPath) == engineLastBefore && engineLastBefore == "general (ALT 2).bat");
            Check("flow install backup created", inst.BackupPath.Length > 0 && Directory.Exists(inst.BackupPath) &&
                inst.BackupPath.StartsWith(ok.BackupsRoot, StringComparison.OrdinalIgnoreCase) &&
                Path.GetFileName(inst.BackupPath) == "flowseal-2.0.0-20261221-150000" &&
                ReadText(Path.Combine(inst.BackupPath, "service.bat")).Contains("2.0.0") && DirHasFile(inst.BackupPath, "old-only.txt"), inst.BackupPath);
            Check("flow install temp cleaned", !Directory.Exists(ok.UpdatesRoot) || Directory.GetFileSystemEntries(ok.UpdatesRoot).Length == 0);
            Check("flow install log created", inst.LogPath.Length > 0 && File.Exists(inst.LogPath) && Path.GetFileName(inst.LogPath).StartsWith("update-", StringComparison.Ordinal));
            Check("flow install app log", File.Exists(Path.Combine(ok.LogDir, "app.log")) && File.ReadAllText(Path.Combine(ok.LogDir, "app.log")).Contains("Flowseal"));
            Check("flow install no restart when not running", !inst.RestartAttempted && !inst.ManualWasRunning && ok.Engine.Calls.Count == 0);
            Check("flow install message", inst.Message == string.Format(Strings.UpdateFlowsealUpdatedMessageFormat, "2.0.0", "2.4.0", inst.BackupPath), inst.Message);
            Check("flow install downloader urls", ok.Downloader.Urls.Count == 1 && ok.Downloader.Urls[0].EndsWith("/2.4.0/zapret-discord-youtube-2.4.0.zip", StringComparison.Ordinal));
            Check("flow install without exe stays without own files", !DirHasFile(ok.ZapretDir, "ZapretTray.exe") && !DirHasFile(ok.ZapretDir, "ZapretTray.exe.old"));

            // Own files: ZapretTray.exe и ZapretTray.exe.old в папке Flowseal переживают установку (архив + 3 пользовательских + exe/.old).
            FlowCase own = NewFlowCase(tmp, "flow-own-files");
            byte[] zipOwn = FlowsealZip("2.4.0", extraName: "zapret-discord-youtube-2.4.0/new-only.txt", extraText: "new");
            SetupFlowDownload(own, zipOwn);
            File.WriteAllText(Path.Combine(own.ZapretDir, "ZapretTray.exe"), "MZ-tray-exe");
            File.WriteAllText(Path.Combine(own.ZapretDir, "ZapretTray.exe.old"), "MZ-tray-old");
            inst = own.Service.Install(own.ZapretDir, FlowPlan(zipOwn, "2.4.0"), false, "", null);
            Check("flow own install kind", inst.Kind == FlowsealInstallKind.Installed && UpdateCheckService.ReadFlowsealVersion(own.ZapretDir) == "2.4.0", inst.Kind + "|" + inst.Error);
            Check("flow own install keeps exe and old", DirHasFile(own.ZapretDir, "ZapretTray.exe") && DirHasFile(own.ZapretDir, "ZapretTray.exe.old") &&
                ReadText(Path.Combine(own.ZapretDir, "ZapretTray.exe")) == "MZ-tray-exe" && ReadText(Path.Combine(own.ZapretDir, "ZapretTray.exe.old")) == "MZ-tray-old");
            Check("flow own install archive files", DirHasFile(own.ZapretDir, "new-only.txt") && DirHasFile(own.ZapretDir, "bin\\winws2.exe") &&
                ReadText(Path.Combine(own.ZapretDir, "bin", "winws2.exe")) == "stub-winws2-2.4.0" && !DirHasFile(own.ZapretDir, "old-only.txt"));
            Check("flow own install keeps user files", ReadText(Path.Combine(own.ZapretDir, "lists", "list-general-user.txt")) == "user-general" &&
                ReadText(Path.Combine(own.ZapretDir, "lists", "list-exclude-user.txt")) == "user-exclude" && ReadText(Path.Combine(own.ZapretDir, "last-config.txt")) == "general (ALT 2).bat");
            Check("flow own backup contains exe and old", inst.BackupPath.Length > 0 && DirHasFile(inst.BackupPath, "ZapretTray.exe") &&
                DirHasFile(inst.BackupPath, "ZapretTray.exe.old") && ReadText(Path.Combine(inst.BackupPath, "ZapretTray.exe")) == "MZ-tray-exe");
            Check("flow own install temp cleaned", !Directory.Exists(own.UpdatesRoot) || Directory.GetFileSystemEntries(own.UpdatesRoot).Length == 0);

            // Own files + только один .old (без exe) — тоже сохраняется.
            FlowCase ownOld = NewFlowCase(tmp, "flow-own-old-only");
            SetupFlowDownload(ownOld, zipOwn);
            File.WriteAllText(Path.Combine(ownOld.ZapretDir, "ZapretTray.exe.old"), "MZ-only-old");
            inst = ownOld.Service.Install(ownOld.ZapretDir, FlowPlan(zipOwn, "2.4.0"), false, "", null);
            Check("flow own old only kept", inst.Kind == FlowsealInstallKind.Installed &&
                ReadText(Path.Combine(ownOld.ZapretDir, "ZapretTray.exe.old")) == "MZ-only-old" && !DirHasFile(ownOld.ZapretDir, "ZapretTray.exe"), inst.Kind + "|" + inst.Error);

            // Откат возвращает exe/.old; чужой файл после копирования — ошибка и полный откат.
            FlowCase ownRb = NewFlowCase(tmp, "flow-own-rollback");
            SetupFlowDownload(ownRb, zipOwn);
            File.WriteAllText(Path.Combine(ownRb.ZapretDir, "ZapretTray.exe"), "MZ-tray-exe-rb");
            File.WriteAllText(Path.Combine(ownRb.ZapretDir, "ZapretTray.exe.old"), "MZ-tray-old-rb");
            ownRb.Service.AfterCopyHook = delegate (string dir) { File.WriteAllText(Path.Combine(dir, "foreign.txt"), "evil"); };
            inst = ownRb.Service.Install(ownRb.ZapretDir, FlowPlan(zipOwn, "2.4.0"), false, "", null);
            Check("flow own foreign file rollback", inst.Kind == FlowsealInstallKind.RolledBack && !DirHasFile(ownRb.ZapretDir, "foreign.txt") &&
                !DirHasFile(ownRb.ZapretDir, "new-only.txt") && UpdateCheckService.ReadFlowsealVersion(ownRb.ZapretDir) == "2.0.0" &&
                DirHasFile(ownRb.ZapretDir, "old-only.txt") && ReadText(Path.Combine(ownRb.ZapretDir, "ZapretTray.exe")) == "MZ-tray-exe-rb" &&
                ReadText(Path.Combine(ownRb.ZapretDir, "ZapretTray.exe.old")) == "MZ-tray-old-rb", inst.Kind + "|" + inst.Error);
            ownRb.Service.AfterCopyHook = delegate (string dir) { throw new IOException("own after copy failed"); };
            inst = ownRb.Service.Install(ownRb.ZapretDir, FlowPlan(zipOwn, "2.4.0"), false, "", null);
            Check("flow own rollback restores exe", inst.Kind == FlowsealInstallKind.RolledBack && inst.Error == "own after copy failed" &&
                UpdateCheckService.ReadFlowsealVersion(ownRb.ZapretDir) == "2.0.0" && DirHasFile(ownRb.ZapretDir, "old-only.txt") &&
                ReadText(Path.Combine(ownRb.ZapretDir, "ZapretTray.exe")) == "MZ-tray-exe-rb" && ReadText(Path.Combine(ownRb.ZapretDir, "ZapretTray.exe.old")) == "MZ-tray-old-rb" &&
                !DirHasFile(ownRb.ZapretDir, "new-only.txt"), inst.Kind + "|" + inst.Error);
            Check("flow own rollback temp cleaned", !Directory.Exists(ownRb.UpdatesRoot) || Directory.GetFileSystemEntries(ownRb.UpdatesRoot).Length == 0);

            // Чужой файл без exe — тоже ошибка и откат (исключение только для собственных файлов Zapret Tray).
            FlowCase foreign = NewFlowCase(tmp, "flow-foreign");
            SetupFlowDownload(foreign, zipOwn);
            foreign.Service.AfterCopyHook = delegate (string dir) { File.WriteAllText(Path.Combine(dir, "ZapretTray.exe.old.bak"), "foreign"); };
            inst = foreign.Service.Install(foreign.ZapretDir, FlowPlan(zipOwn, "2.4.0"), false, "", null);
            Check("flow foreign lookalike file rollback", inst.Kind == FlowsealInstallKind.RolledBack && !DirHasFile(foreign.ZapretDir, "ZapretTray.exe.old.bak") &&
                UpdateCheckService.ReadFlowsealVersion(foreign.ZapretDir) == "2.0.0" && DirHasFile(foreign.ZapretDir, "old-only.txt"), inst.Kind + "|" + inst.Error);
            foreign.Service.AfterCopyHook = delegate (string dir) { File.WriteAllText(Path.Combine(dir, "sub-foreign.txt"), "foreign"); };
            inst = foreign.Service.Install(foreign.ZapretDir, FlowPlan(zipOwn, "2.4.0"), false, "", null);
            Check("flow foreign file rollback", inst.Kind == FlowsealInstallKind.RolledBack && !DirHasFile(foreign.ZapretDir, "sub-foreign.txt") &&
                UpdateCheckService.ReadFlowsealVersion(foreign.ZapretDir) == "2.0.0", inst.Kind + "|" + inst.Error);

            // UpdateFiles: собственные файлы разрешены только в корне и только из списка.
            string tfRoot = Path.Combine(tmp, "flow-trees");
            string tfA = Path.Combine(tfRoot, "a");
            string tfB = Path.Combine(tfRoot, "b");
            Directory.CreateDirectory(Path.Combine(tfA, "bin"));
            Directory.CreateDirectory(Path.Combine(tfB, "bin"));
            File.WriteAllText(Path.Combine(tfA, "bin", "x.txt"), "x");
            File.WriteAllText(Path.Combine(tfB, "bin", "x.txt"), "x");
            File.WriteAllText(Path.Combine(tfB, "ZapretTray.exe"), "exe");
            string[] ownNames = new string[] { "ZapretTray.exe", "ZapretTray.exe.old" };
            Check("flow trees allowed own extra", UpdateFiles.TreesHaveSameFiles(tfA, tfB, ownNames) && !UpdateFiles.TreesHaveSameFiles(tfA, tfB) &&
                !UpdateFiles.TreesHaveSameFiles(tfB, tfA, ownNames));
            File.WriteAllText(Path.Combine(tfB, "other.exe"), "other");
            Check("flow trees foreign extra rejected", !UpdateFiles.TreesHaveSameFiles(tfA, tfB, ownNames));
            File.Delete(Path.Combine(tfB, "other.exe"));
            Directory.CreateDirectory(Path.Combine(tfB, "bin"));
            File.WriteAllText(Path.Combine(tfB, "bin", "ZapretTray.exe"), "exe");
            Check("flow trees own name in subfolder rejected", !UpdateFiles.TreesHaveSameFiles(tfA, tfB, ownNames));

            // Install with running manual bypass: stop only manual, restart ALT, engine args.
            FlowCase run = NewFlowCase(tmp, "flow-restart");
            byte[] zip24b = FlowsealZip("2.4.0");
            SetupFlowDownload(run, zip24b);
            run.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 100));
            run.Engine.Handler = delegate (IList<string> args, Action<string> onLine)
            {
                run.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 200));
                return FakeEngineHost.Result(0);
            };
            inst = run.Service.Install(run.ZapretDir, FlowPlan(zip24b, "2.4.0"), true, "general (ALT 2).bat", null);
            Check("flow restart kind", inst.Kind == FlowsealInstallKind.Installed && inst.ManualWasRunning && inst.RestartAttempted && inst.RestartOk &&
                !inst.RestartFallback && inst.RestartAlt == "general (ALT 2).bat" && inst.RestartError == "", inst.Kind + "|" + inst.RestartError);
            Check("flow restart manual stopped", run.Processes.Killed.Contains(100) && run.Processes.Processes.Count == 1 && run.Processes.Processes[0].Pid == 200);
            Check("flow restart engine args", run.Engine.Calls.Count == 1 &&
                JoinArgs(run.Engine.Calls[0]) == JoinArgs(EngineCommands.LaunchAlt(run.ZapretDir, "general (ALT 2).bat")), run.Engine.Calls.Count == 0 ? "no calls" : JoinArgs(run.Engine.Calls[0]));

            // Restart fallback when preferred ALT disappeared: engine last-config -> general.bat -> first.
            FlowCase fb = NewFlowCase(tmp, "flow-fallback");
            byte[] zipNoAlt = FlowsealZip("2.4.0", withAlt2: false);
            SetupFlowDownload(fb, zipNoAlt);
            fb.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 100));
            fb.Engine.Handler = delegate { fb.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 201)); return FakeEngineHost.Result(0); };
            inst = fb.Service.Install(fb.ZapretDir, FlowPlan(zipNoAlt, "2.4.0"), true, "general (ALT 99).bat", null);
            Check("flow restart fallback general", inst.Kind == FlowsealInstallKind.Installed && inst.RestartAttempted && inst.RestartOk &&
                inst.RestartAlt == "general.bat" && inst.RestartFallback, inst.RestartAlt + "|" + inst.RestartFallback + "|" + inst.RestartError);
            FlowCase fb2 = NewFlowCase(tmp, "flow-fallback-last");
            SetupFlowDownload(fb2, zipNoAlt);
            // Archive without ALT 2 rewrites the folder; empty last choice and empty preferred -> general.bat.
            File.Delete(fb2.EngineLastConfigPath);
            fb2.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 100));
            fb2.Engine.Handler = delegate { fb2.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 202)); return FakeEngineHost.Result(0); };
            inst = fb2.Service.Install(fb2.ZapretDir, FlowPlan(zipNoAlt, "2.4.0"), true, "", null);
            Check("flow restart fallback default", inst.Kind == FlowsealInstallKind.Installed && inst.RestartOk && inst.RestartAlt == "general.bat", inst.RestartAlt + "|" + inst.RestartError);

            // Restart failure does not roll back the folder.
            FlowCase rf = NewFlowCase(tmp, "flow-restart-fail");
            byte[] zip24c = FlowsealZip("2.4.0");
            SetupFlowDownload(rf, zip24c);
            rf.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 100));
            rf.Engine.Handler = delegate { return FakeEngineHost.NotStarted("pwsh not found"); };
            inst = rf.Service.Install(rf.ZapretDir, FlowPlan(zip24c, "2.4.0"), true, "general.bat", null);
            Check("flow restart fail keeps update", inst.Kind == FlowsealInstallKind.Installed && inst.RestartAttempted && !inst.RestartOk &&
                inst.RestartError.Contains("pwsh not found") && UpdateCheckService.ReadFlowsealVersion(rf.ZapretDir) == "2.4.0", inst.RestartError);
            rf.Engine.Handler = delegate { return FakeEngineHost.Result(7); };
            FlowCase rf2 = NewFlowCase(tmp, "flow-restart-fail2");
            SetupFlowDownload(rf2, zip24c);
            rf2.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 100));
            rf2.Engine.Handler = delegate { return FakeEngineHost.Result(7); };
            inst = rf2.Service.Install(rf2.ZapretDir, FlowPlan(zip24c, "2.4.0"), true, "general.bat", null);
            Check("flow restart fail code", inst.Kind == FlowsealInstallKind.Installed && !inst.RestartOk && inst.RestartError.Contains("7"), inst.RestartError);

            // Chain mode restartIfRunning=false: bypass stopped, engine not called.
            FlowCase ch = NewFlowCase(tmp, "flow-chain");
            byte[] zip24d = FlowsealZip("2.4.0");
            SetupFlowDownload(ch, zip24d);
            ch.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 100));
            inst = ch.Service.Install(ch.ZapretDir, FlowPlan(zip24d, "2.4.0"), false, "general.bat", null);
            Check("flow chain no restart", inst.Kind == FlowsealInstallKind.Installed && inst.ManualWasRunning && !inst.RestartAttempted &&
                ch.Engine.Calls.Count == 0 && ch.Processes.Killed.Contains(100), inst.Kind + "|" + inst.Error);

            // Service-managed process: refused before download, nothing changed.
            FlowCase sm = NewFlowCase(tmp, "flow-service");
            SetupFlowDownload(sm, zip24d);
            sm.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 300));
            sm.Services.SetProcessService("zapret", 300, "Running");
            inst = sm.Service.Install(sm.ZapretDir, FlowPlan(zip24d, "2.4.0"), true, "general.bat", null);
            Check("flow service blocked", inst.Kind == FlowsealInstallKind.ServiceManagedBlocked && inst.Error.Contains("zapret") &&
                sm.Downloader.Calls == 0 && UpdateCheckService.ReadFlowsealVersion(sm.ZapretDir) == "2.0.0" && sm.Engine.Calls.Count == 0, inst.Kind + "|" + inst.Error);
            Check("flow service no backup", !Directory.Exists(sm.BackupsRoot) || Directory.GetDirectories(sm.BackupsRoot).Length == 0);

            // Installed but stopped zapret service: warning, continues, service untouched.
            FlowCase sw = NewFlowCase(tmp, "flow-service-stopped");
            SetupFlowDownload(sw, zip24d);
            sw.Services.SetProcessService("zapret", 0, "Stopped");
            inst = sw.Service.Install(sw.ZapretDir, FlowPlan(zip24d, "2.4.0"), true, "general.bat", null);
            Check("flow stopped service warning", inst.Kind == FlowsealInstallKind.InstalledWithWarning && inst.Warning == Strings.UpdateFlowsealServiceInstalledWarning &&
                UpdateCheckService.ReadFlowsealVersion(sw.ZapretDir) == "2.4.0" && sw.Engine.Calls.Count == 0, inst.Kind + "|" + inst.Warning);

            // Digest mismatch / invalid digest / no digest.
            FlowCase dg = NewFlowCase(tmp, "flow-digest");
            SetupFlowDownload(dg, zip24d);
            inst = dg.Service.Install(dg.ZapretDir, FlowPlan(zip24d, "2.4.0", "sha256:" + new string('0', 64)), true, "general.bat", null);
            Check("flow digest mismatch", inst.Kind == FlowsealInstallKind.Error && inst.Error.Contains("не совпадает с digest") &&
                UpdateCheckService.ReadFlowsealVersion(dg.ZapretDir) == "2.0.0" && !DirHasFile(dg.ZapretDir, "new-only.txt"), inst.Error);
            Check("flow digest mismatch no backup", !Directory.Exists(dg.BackupsRoot) || Directory.GetDirectories(dg.BackupsRoot).Length == 0);
            Check("flow digest mismatch temp cleaned", !Directory.Exists(dg.UpdatesRoot) || Directory.GetFileSystemEntries(dg.UpdatesRoot).Length == 0);
            inst = dg.Service.Install(dg.ZapretDir, FlowPlan(zip24d, "2.4.0", "md5:123"), true, "general.bat", null);
            Check("flow digest invalid", inst.Kind == FlowsealInstallKind.Error && inst.Error.Contains("некорректный digest"), inst.Error);
            FlowsealUpdatePlan noDigest = FlowPlan(zip24d, "2.4.0", "");
            noDigest.Digest = "";
            noDigest.Size = 0;
            inst = dg.Service.Install(dg.ZapretDir, noDigest, false, "", null);
            Check("flow digest optional when empty", inst.Kind == FlowsealInstallKind.Installed && UpdateCheckService.ReadFlowsealVersion(dg.ZapretDir) == "2.4.0", inst.Kind + "|" + inst.Error);

            // Size mismatch.
            FlowCase sz = NewFlowCase(tmp, "flow-size");
            SetupFlowDownload(sz, zip24d);
            FlowsealUpdatePlan badSize = FlowPlan(zip24d, "2.4.0");
            badSize.Size = zip24d.Length + 10;
            inst = sz.Service.Install(sz.ZapretDir, badSize, true, "", null);
            Check("flow size mismatch", inst.Kind == FlowsealInstallKind.Error && inst.Error.Contains("размер скачанного файла") && UpdateCheckService.ReadFlowsealVersion(sz.ZapretDir) == "2.0.0", inst.Error);

            // Download errors and cancel.
            FlowCase dl = NewFlowCase(tmp, "flow-download");
            dl.Downloader.Handler = delegate { return FakeDownloader.Fail("сеть недоступна"); };
            inst = dl.Service.Install(dl.ZapretDir, FlowPlan(zip24d, "2.4.0"), true, "", null);
            Check("flow download error", inst.Kind == FlowsealInstallKind.Error && inst.Error == "сеть недоступна" && UpdateCheckService.ReadFlowsealVersion(dl.ZapretDir) == "2.0.0");
            dl.Downloader.Handler = delegate { return FakeDownloader.Cancelled(); };
            inst = dl.Service.Install(dl.ZapretDir, FlowPlan(zip24d, "2.4.0"), true, "", null);
            Check("flow download cancelled", inst.Kind == FlowsealInstallKind.Cancelled && inst.Error == Strings.UpdateDownloadCancelled && UpdateCheckService.ReadFlowsealVersion(dl.ZapretDir) == "2.0.0");
            dl.Downloader.Calls = 0;
            inst = dl.Service.Install(dl.ZapretDir, FlowPlan(zip24d, "2.4.0"), true, "", delegate { return true; });
            Check("flow cancelled before download", inst.Kind == FlowsealInstallKind.Cancelled && dl.Downloader.Calls == 0);
            inst = dl.Service.Install(dl.ZapretDir, null, true, "", null);
            Check("flow install null plan", inst.Kind == FlowsealInstallKind.Error && inst.Error == Strings.UpdateFlowsealNotConfigured);
            inst = dl.Service.Install("", FlowPlan(zip24d, "2.4.0"), true, "", null);
            Check("flow install no folder", inst.Kind == FlowsealInstallKind.Error && inst.Error == Strings.UpdateFlowsealNotConfigured);

            // Archive structure error in install: nothing changed, temp cleaned.
            FlowCase badZip = NewFlowCase(tmp, "flow-badzip");
            byte[] noWinws = FlowsealZip("2.4.0", winws: false);
            SetupFlowDownload(badZip, noWinws);
            inst = badZip.Service.Install(badZip.ZapretDir, FlowPlan(noWinws, "2.4.0"), true, "", null);
            Check("flow install bad zip untouched", inst.Kind == FlowsealInstallKind.Error && inst.Error == Strings.UpdateFlowsealZipStructure &&
                UpdateCheckService.ReadFlowsealVersion(badZip.ZapretDir) == "2.0.0" && DirHasFile(badZip.ZapretDir, "old-only.txt"), inst.Error);
            Check("flow install bad zip temp empty", !Directory.Exists(badZip.UpdatesRoot) || Directory.GetFileSystemEntries(badZip.UpdatesRoot).Length == 0);

            // Rollback after exception during swap (BeforeSwapHook) and after partial copy (AfterCopyHook).
            FlowCase rb = NewFlowCase(tmp, "flow-rollback");
            byte[] zip24e = FlowsealZip("2.4.0", extraName: "zapret-discord-youtube-2.4.0/new-only.txt", extraText: "new");
            SetupFlowDownload(rb, zip24e);
            rb.Service.BeforeSwapHook = delegate (string dir) { throw new IOException("swap hook failed"); };
            inst = rb.Service.Install(rb.ZapretDir, FlowPlan(zip24e, "2.4.0"), true, "general.bat", null);
            Check("flow rollback before swap", inst.Kind == FlowsealInstallKind.RolledBack && inst.Error == "swap hook failed" &&
                inst.Message.Contains(inst.BackupPath) && Directory.Exists(inst.BackupPath) && UpdateCheckService.ReadFlowsealVersion(rb.ZapretDir) == "2.0.0" &&
                DirHasFile(rb.ZapretDir, "old-only.txt") && !DirHasFile(rb.ZapretDir, "new-only.txt") &&
                ReadText(Path.Combine(rb.ZapretDir, "lists", "list-general-user.txt")) == "user-general", inst.Kind + "|" + inst.Error);
            rb.Service.BeforeSwapHook = null;
            rb.Service.AfterCopyHook = delegate (string dir) { throw new IOException("after copy failed"); };
            inst = rb.Service.Install(rb.ZapretDir, FlowPlan(zip24e, "2.4.0"), true, "general.bat", null);
            Check("flow rollback after copy", inst.Kind == FlowsealInstallKind.RolledBack && inst.Error == "after copy failed" &&
                UpdateCheckService.ReadFlowsealVersion(rb.ZapretDir) == "2.0.0" && DirHasFile(rb.ZapretDir, "old-only.txt") &&
                !DirHasFile(rb.ZapretDir, "new-only.txt") && ReadText(Path.Combine(rb.ZapretDir, "bin", "winws2.exe")) == "old-winws2", inst.Kind + "|" + inst.Error);
            Check("flow rollback temp cleaned", !Directory.Exists(rb.UpdatesRoot) || Directory.GetFileSystemEntries(rb.UpdatesRoot).Length == 0);

            // Rollback failed (backup vanishes): honest message with backup path and no success claim.
            FlowCase rbf = NewFlowCase(tmp, "flow-rollback-fail");
            SetupFlowDownload(rbf, zip24e);
            rbf.Service.AfterCopyHook = delegate (string dir)
            {
                string[] dirs = Directory.Exists(rbf.BackupsRoot) ? Directory.GetDirectories(rbf.BackupsRoot) : new string[0];
                foreach (string d in dirs) Directory.Delete(d, true);
                throw new IOException("new copy exploded");
            };
            FlowsealInstallResult rbfRes = rbf.Service.Install(rbf.ZapretDir, FlowPlan(zip24e, "2.4.0"), true, "general.bat", null);
            Check("flow rollback failed kind", rbfRes.Kind == FlowsealInstallKind.RollbackFailed && rbfRes.Message.Contains(rbfRes.BackupPath) &&
                rbfRes.Message.Contains("Не удалось полностью восстановить") && rbfRes.Message.IndexOf("успех", StringComparison.OrdinalIgnoreCase) < 0 &&
                rbfRes.Error.Contains("new copy exploded"), rbfRes.Kind + "|" + rbfRes.Message);

            // Stop failure (stubborn manual process): error before swap, folder unchanged.
            FlowCase sf = NewFlowCase(tmp, "flow-stop-fail");
            SetupFlowDownload(sf, zip24e);
            StubbornProcessApi stubborn = new StubbornProcessApi();
            stubborn.Processes.Add(FakeProcessApi.Proc("winws2.exe", 100));
            BypassStopper stubbornStopper = new BypassStopper(stubborn, sf.Services, TimeSpan.FromMilliseconds(20), 2, delegate (int ms) { });
            FlowsealUpdateService stubbornSvc = new FlowsealUpdateService(sf.Releases, sf.Downloader, sf.Engine, stubbornStopper, stubborn, sf.Services,
                sf.Local, sf.LogDir, null, null);
            inst = stubbornSvc.Install(sf.ZapretDir, FlowPlan(zip24e, "2.4.0"), true, "general.bat", null);
            Check("flow stop failed", inst.Kind == FlowsealInstallKind.Error && inst.Error.Contains("не удалось остановить ручной bypass") &&
                UpdateCheckService.ReadFlowsealVersion(sf.ZapretDir) == "2.0.0" && DirHasFile(sf.ZapretDir, "old-only.txt"), inst.Error);
            Check("flow stop failed kill attempted", stubborn.KillCalls > 0);
        }

        private static string WriteBytes(string dir, string name, byte[] bytes)
        {
            string path = Path.Combine(dir, name);
            File.WriteAllBytes(path, bytes);
            return path;
        }

        // ================================================================ Self-update

        private sealed class SelfCase
        {
            public string Root;
            public string Local;
            public string LogDir;
            public string ExeDir;
            public string ExePath;
            public byte[] OldBytes = Encoding.UTF8.GetBytes("old-zapret-tray-exe");
            public byte[] NewPe = MakePe(256);
            public FakeReleaseSource Releases = new FakeReleaseSource();
            public FakeDownloader Downloader = new FakeDownloader();
            public FakeProcessLauncher Launcher = new FakeProcessLauncher();
            public FakeReadySignalFactory Signals = new FakeReadySignalFactory();
            public FakeLease Lease = new FakeLease();
            public SelfUpdateService Service;

            public string DownloadDir { get { return Path.Combine(Path.Combine(Path.Combine(Local, "ZapretTray"), "update"), "0.4.0"); } }
        }

        private static byte[] MakePe(int size)
        {
            byte[] data = new byte[size];
            data[0] = (byte)'M';
            data[1] = (byte)'Z';
            int peOffset = 0x80;
            data[0x3C] = (byte)(peOffset & 0xFF);
            data[0x3D] = (byte)((peOffset >> 8) & 0xFF);
            data[0x3E] = (byte)((peOffset >> 16) & 0xFF);
            data[0x3F] = (byte)((peOffset >> 24) & 0xFF);
            data[peOffset] = (byte)'P';
            data[peOffset + 1] = (byte)'E';
            data[peOffset + 2] = 0;
            data[peOffset + 3] = 0;
            for (int i = peOffset + 4; i < size; i++) data[i] = (byte)(i & 0xFF);
            return data;
        }

        private static SelfCase NewSelfCase(string tmp, string name, int readyTimeoutMs = 2000)
        {
            SelfCase c = new SelfCase();
            c.Root = Path.Combine(tmp, name);
            c.Local = Path.Combine(c.Root, "local");
            c.LogDir = Path.Combine(c.Local, "ZapretTray", "logs");
            c.ExeDir = Path.Combine(c.Root, "app");
            Directory.CreateDirectory(c.ExeDir);
            c.ExePath = Path.Combine(c.ExeDir, "ZapretTray.exe");
            File.WriteAllBytes(c.ExePath, c.OldBytes);
            c.Service = new SelfUpdateService(c.Releases, c.Downloader, c.Launcher, c.Signals, c.Lease, c.Local, c.LogDir,
                delegate { return c.ExePath; }, "0.3.0", delegate { return new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc); },
                delegate { return new DateTime(2026, 12, 21, 15, 0, 0, DateTimeKind.Local); }, readyTimeoutMs, 1000);
            return c;
        }

        private static string SelfSums(byte[] exe, string assetName = "ZapretTray.exe", bool lower = true)
        {
            string hex = Sha256(exe);
            return (lower ? hex.ToLowerInvariant() : hex) + "  " + assetName + "\n";
        }

        private static TrayUpdatePlan SelfPlan(byte[] exe, string assetName = "ZapretTray.exe", long? sizeOverride = null)
        {
            TrayUpdatePlan p = new TrayUpdatePlan();
            GitHubAsset exeAsset = new GitHubAsset();
            exeAsset.Name = assetName;
            exeAsset.DownloadUrl = "https://github.com/TestSoulja/zapret-tray/releases/download/v0.4.0/" + assetName;
            exeAsset.Size = sizeOverride ?? exe.Length;
            exeAsset.Digest = "sha256:" + Sha256(exe).ToLowerInvariant();
            GitHubAsset sums = new GitHubAsset();
            sums.Name = "SHA256SUMS.txt";
            sums.DownloadUrl = "https://github.com/TestSoulja/zapret-tray/releases/download/v0.4.0/SHA256SUMS.txt";
            sums.Size = 100;
            p.Kind = TrayPlanKind.UpdateAvailable;
            p.InstalledVersion = "0.3.0";
            p.LatestVersion = "0.4.0";
            p.ExeAsset = exeAsset;
            p.SumsAsset = sums;
            p.AssetName = assetName;
            p.ChecksumName = "SHA256SUMS.txt";
            p.Size = exeAsset.Size;
            p.Digest = exeAsset.Digest;
            p.DownloadUrl = exeAsset.DownloadUrl;
            p.ChecksumUrl = sums.DownloadUrl;
            p.SourceUrl = "https://github.com/TestSoulja/zapret-tray/releases/tag/v0.4.0";
            p.Release = GhRelease("0.4.0", exeAsset, sums);
            p.Message = string.Format(Strings.UpdateAvailableFormat, Strings.UpdatesTrayName, "0.3.0", "0.4.0");
            return p;
        }

        private static void SetupSelfDownload(SelfCase c, byte[] exeBytes, string sumsText)
        {
            string exeUrl = "https://github.com/TestSoulja/zapret-tray/releases/download/v0.4.0/ZapretTray.exe";
            string sumsUrl = "https://github.com/TestSoulja/zapret-tray/releases/download/v0.4.0/SHA256SUMS.txt";
            c.Downloader.Handler = delegate (string url, string targetPath, long maxBytes)
            {
                if (url == exeUrl) return FakeDownloader.Write(targetPath, exeBytes);
                if (url == sumsUrl) return FakeDownloader.Write(targetPath, Encoding.UTF8.GetBytes(sumsText ?? ""));
                return FakeDownloader.Fail("unexpected url " + url);
            };
        }

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        private static void TestSelfUpdate(string tmp)
        {
            // SHA256SUMS parser.
            string h = new string('A', 64);
            Eq("self sums parse", h, SelfUpdateService.ParseExpectedSha256(h.ToLowerInvariant() + "  ZapretTray.exe\n", "ZapretTray.exe"));
            Eq("self sums parse star", h, SelfUpdateService.ParseExpectedSha256(h + " *ZapretTray.exe\r\n", "zaprettray.exe"));
            Check("self sums other file", SelfUpdateService.ParseExpectedSha256("0000  Other.txt\n" + new string('b', 64) + "  Other2.txt\n", "ZapretTray.exe") == null);
            Check("self sums missing", SelfUpdateService.ParseExpectedSha256(new string('a', 64) + "  Other.exe\n", "ZapretTray.exe") == null);
            Check("self sums bad hex", SelfUpdateService.ParseExpectedSha256(new string('z', 64) + "  ZapretTray.exe\n", "ZapretTray.exe") == null);
            Check("self sums short hex", SelfUpdateService.ParseExpectedSha256("abcd  ZapretTray.exe\n", "ZapretTray.exe") == null);
            Check("self sums empty", SelfUpdateService.ParseExpectedSha256("", "ZapretTray.exe") == null && SelfUpdateService.ParseExpectedSha256(null, "ZapretTray.exe") == null);

            // Check.
            SelfCase chk = NewSelfCase(tmp, "self-check");
            GitHubAsset exeAsset = new GitHubAsset { Name = "ZapretTray.exe", DownloadUrl = "https://github.com/TestSoulja/zapret-tray/releases/download/v0.4.0/ZapretTray.exe", Size = 321, Digest = "sha256:abc" };
            GitHubAsset sumsAsset = new GitHubAsset { Name = "SHA256SUMS.txt", DownloadUrl = "https://github.com/TestSoulja/zapret-tray/releases/download/v0.4.0/SHA256SUMS.txt", Size = 12 };
            chk.Releases.Handler = delegate { return FakeReleaseSource.FromRelease(GhRelease("0.3.0", exeAsset, sumsAsset)); };
            TrayUpdatePlan plan = chk.Service.Check(null);
            Check("self check uptodate", plan.Kind == TrayPlanKind.UpToDate && plan.Message == "Zapret Tray: 0.3.0 — актуально" && !plan.CanInstall, plan.Kind + "|" + plan.Message);
            chk.Releases.Handler = delegate { return FakeReleaseSource.FromRelease(GhRelease("0.4.0", exeAsset, sumsAsset)); };
            plan = chk.Service.Check(null);
            Check("self check available", plan.Kind == TrayPlanKind.UpdateAvailable && plan.CanInstall && plan.InstalledVersion == "0.3.0" &&
                plan.LatestVersion == "0.4.0" && plan.AssetName == "ZapretTray.exe" && plan.ChecksumName == "SHA256SUMS.txt" &&
                plan.Size == 321 && plan.Digest == "sha256:abc" && plan.DownloadUrl == exeAsset.DownloadUrl &&
                plan.ChecksumUrl == sumsAsset.DownloadUrl && plan.SourceUrl == "https://github.com/o/r/releases/tag/0.4.0", plan.Kind + "|" + plan.Error);
            Eq("self check repo", "TestSoulja/zapret-tray", chk.Releases.Repos[0]);
            Check("self check message", plan.Message == "Zapret Tray: 0.3.0 → доступна 0.4.0", plan.Message);
            chk.Releases.Handler = delegate { return FakeReleaseSource.FromRelease(GhRelease("0.4.0", exeAsset)); };
            plan = chk.Service.Check(null);
            Check("self check no checksums", plan.Kind == TrayPlanKind.Error && plan.Error == Strings.UpdateNoChecksums && !plan.CanInstall &&
                plan.Message == string.Format(Strings.UpdateTrayNoChecksumsFormat, "0.3.0", "0.4.0"), plan.Message);
            chk.Releases.Handler = delegate { return FakeReleaseSource.FromRelease(GhRelease("0.4.0", sumsAsset)); };
            Check("self check no exe", chk.Service.Check(null).Error == Strings.UpdateNoTrayExeAsset);
            GitHubAsset badExe = new GitHubAsset { Name = "ZapretTray.exe", DownloadUrl = "http://github.com/x/ZapretTray.exe", Size = 1 };
            chk.Releases.Handler = delegate { return FakeReleaseSource.FromRelease(GhRelease("0.4.0", badExe, sumsAsset)); };
            plan = chk.Service.Check(null);
            Check("self check exe url rejected", plan.Kind == TrayPlanKind.Error && plan.Error.Contains("ссылка на ассет не разрешена"), plan.Error);
            GitHubAsset badSums = new GitHubAsset { Name = "SHA256SUMS.txt", DownloadUrl = "https://evil.com/SHA256SUMS.txt", Size = 1 };
            chk.Releases.Handler = delegate { return FakeReleaseSource.FromRelease(GhRelease("0.4.0", exeAsset, badSums)); };
            plan = chk.Service.Check(null);
            Check("self check sums url rejected", plan.Kind == TrayPlanKind.Error && plan.Error.Contains("ссылка на ассет не разрешена"), plan.Error);
            chk.Releases.Handler = delegate { return FakeReleaseSource.NoReleases(); };
            plan = chk.Service.Check(null);
            Check("self check no releases", plan.Kind == TrayPlanKind.NoReleases && plan.Message == Strings.UpdateNoReleasesFormatTray, plan.Message);
            chk.Releases.Handler = delegate { return FakeReleaseSource.Error("GitHub ответил HTTP 403"); };
            plan = chk.Service.Check(null);
            Check("self check error", plan.Kind == TrayPlanKind.Error && plan.Error == "GitHub ответил HTTP 403" && plan.Message.Contains("HTTP 403"));
            chk.Releases.Handler = delegate { return FakeReleaseSource.FromRelease(GhRelease("v-next", exeAsset, sumsAsset)); };
            Check("self check unparseable tag", chk.Service.Check(null).Error == Strings.UpdateVersionUnparseable);
            chk.Releases.Handler = delegate { return FakeReleaseSource.Error(Strings.UpdateDownloadCancelled); };
            Check("self check cancelled", chk.Service.Check(delegate { return true; }).Cancelled);

            // Install: success with handoff (standalone).
            SelfCase ok = NewSelfCase(tmp, "self-ok");
            SetupSelfDownload(ok, ok.NewPe, SelfSums(ok.NewPe));
            List<string> order = new List<string>();
            ok.Lease.OnRelease = delegate { order.Add("release"); };
            ok.Launcher.OnStart = delegate (string file, string args, FakeLaunchedProcess p)
            {
                order.Add("start");
                ok.Signals.Signals[ok.Signals.Signals.Count - 1].Ready = true;
                p.Exited = false;
            };
            int beforeHandoffCalls = 0;
            TrayInstallResult res = ok.Service.Install(SelfPlan(ok.NewPe), false, null, delegate { beforeHandoffCalls++; order.Add("before"); });
            Check("self install handoff kind", res.Kind == TrayInstallKind.HandedOff && res.HandedOff && res.OldVersion == "0.3.0" && res.NewVersion == "0.4.0",
                res.Kind + "|" + res.Error);
            Check("self install message", res.Message == string.Format(Strings.UpdateTrayHandoffBalloonFormat, "0.4.0"), res.Message);
            Check("self install new exe in place", BytesEqual(File.ReadAllBytes(ok.ExePath), ok.NewPe));
            Check("self install old kept", File.Exists(ok.ExePath + ".old") && BytesEqual(File.ReadAllBytes(ok.ExePath + ".old"), ok.OldBytes));
            Check("self install no temp files", Directory.GetFiles(ok.ExeDir, "*.tmp").Length == 0);
            Check("self install launch args", ok.Launcher.Files.Count == 1 && ok.Launcher.Files[0] == ok.ExePath &&
                ok.Launcher.Args[0].StartsWith("--self-update-ready ", StringComparison.Ordinal) &&
                ok.Launcher.Args[0].IndexOf("--resume-chain", StringComparison.Ordinal) < 0, ok.Launcher.Args.Count == 0 ? "" : ok.Launcher.Args[0]);
            Check("self install launch order", beforeHandoffCalls == 1 && order.Count == 3 && order[0] == "release" && order[1] == "before" && order[2] == "start",
                string.Join(",", order.ToArray()));
            Check("self install lease", ok.Lease.Releases == 1 && ok.Lease.Released && ok.Lease.Reacquires == 0);
            Check("self install signal disposed", ok.Signals.Signals.Count == 1 && ok.Signals.Signals[0].Disposed && ok.Signals.Signals[0].Name.StartsWith("Local\\ZapretTray.SelfUpdate.Ready.", StringComparison.Ordinal));
            Check("self install download cleaned", !Directory.Exists(ok.DownloadDir));
            Check("self install log", res.LogPath.Length > 0 && File.Exists(res.LogPath) && Path.GetFileName(res.LogPath).StartsWith("update-", StringComparison.Ordinal));
            Check("self install app log", File.Exists(Path.Combine(ok.LogDir, "app.log")) && File.ReadAllText(Path.Combine(ok.LogDir, "app.log")).Contains("handoff ok"));
            Check("self install downloader two files", ok.Downloader.Calls == 2 && ok.Downloader.Urls[0] == SelfPlan(ok.NewPe).DownloadUrl &&
                ok.Downloader.Urls[1] == SelfPlan(ok.NewPe).ChecksumUrl);

            // Install in chain: --resume-chain + beforeHandoff called.
            SelfCase chain = NewSelfCase(tmp, "self-chain");
            SetupSelfDownload(chain, chain.NewPe, SelfSums(chain.NewPe));
            chain.Launcher.OnStart = delegate { chain.Signals.Signals[chain.Signals.Signals.Count - 1].Ready = true; };
            bool chainBefore = false;
            res = chain.Service.Install(SelfPlan(chain.NewPe), true, null, delegate { chainBefore = true; });
            Check("self chain handoff", res.Kind == TrayInstallKind.HandedOff && chainBefore);
            Check("self chain resume arg", chain.Launcher.Args.Count == 1 && chain.Launcher.Args[0].StartsWith("--resume-chain --self-update-ready ", StringComparison.Ordinal), chain.Launcher.Args.Count == 0 ? "" : chain.Launcher.Args[0]);

            // Existing unlocked .old is removed before swap.
            SelfCase old = NewSelfCase(tmp, "self-old");
            File.WriteAllText(old.ExePath + ".old", "stale old");
            SetupSelfDownload(old, old.NewPe, SelfSums(old.NewPe, "ZapretTray.exe", false));
            old.Launcher.OnStart = delegate { old.Signals.Signals[old.Signals.Signals.Count - 1].Ready = true; };
            res = old.Service.Install(SelfPlan(old.NewPe), false, null, null);
            Check("self stale old replaced", res.Kind == TrayInstallKind.HandedOff && BytesEqual(File.ReadAllBytes(old.ExePath + ".old"), old.OldBytes), res.Kind + "|" + res.Error);

            // SHA mismatch: nothing changed, download removed, lease untouched.
            SelfCase sha = NewSelfCase(tmp, "self-sha");
            byte[] otherPe = MakePe(256);
            otherPe[200] ^= 0x55;
            SetupSelfDownload(sha, sha.NewPe, SelfSums(otherPe));
            res = sha.Service.Install(SelfPlan(sha.NewPe), false, null, null);
            Check("self sha mismatch", res.Kind == TrayInstallKind.Error && res.Error.Contains("не совпадает") && res.Error.Contains("ZapretTray.exe"), res.Error);
            Check("self sha mismatch untouched", BytesEqual(File.ReadAllBytes(sha.ExePath), sha.OldBytes) && !File.Exists(sha.ExePath + ".old") &&
                sha.Lease.Releases == 0 && sha.Launcher.Files.Count == 0 && !Directory.Exists(sha.DownloadDir));
            Check("self sha mismatch no tmp", Directory.GetFiles(sha.ExeDir, "*").Length == 1);

            // SHA256SUMS without our file.
            SelfCase nosum = NewSelfCase(tmp, "self-nosum");
            SetupSelfDownload(nosum, nosum.NewPe, new string('c', 64) + "  Other.exe\n");
            res = nosum.Service.Install(SelfPlan(nosum.NewPe), false, null, null);
            Check("self sums missing entry", res.Kind == TrayInstallKind.Error && res.Error == string.Format(Strings.UpdateChecksumMissingFormat, "ZapretTray.exe"), res.Error);

            // Empty exe / not PE / size mismatch.
            SelfCase empty = NewSelfCase(tmp, "self-empty");
            SetupSelfDownload(empty, new byte[0], new string('a', 64) + "  ZapretTray.exe\n");
            res = empty.Service.Install(SelfPlan(new byte[0]), false, null, null);
            Check("self empty exe", res.Kind == TrayInstallKind.Error && res.Error == Strings.UpdateExeEmpty, res.Error);
            SelfCase notPe = NewSelfCase(tmp, "self-notpe");
            byte[] notPeBytes = Encoding.UTF8.GetBytes("MZ this is definitely not a valid PE file, too short");
            SetupSelfDownload(notPe, notPeBytes, SelfSums(notPeBytes));
            res = notPe.Service.Install(SelfPlan(notPeBytes), false, null, null);
            Check("self not pe", res.Kind == TrayInstallKind.Error && res.Error == Strings.UpdateExeNotPe, res.Error);
            SelfCase size = NewSelfCase(tmp, "self-size");
            SetupSelfDownload(size, size.NewPe, SelfSums(size.NewPe));
            res = size.Service.Install(SelfPlan(size.NewPe, "ZapretTray.exe", size.NewPe.Length + 5), false, null, null);
            Check("self size mismatch", res.Kind == TrayInstallKind.Error && res.Error.Contains("размер скачанного файла"), res.Error);
            Check("self size mismatch untouched", BytesEqual(File.ReadAllBytes(size.ExePath), size.OldBytes) && size.Lease.Releases == 0);

            // Download errors / cancel.
            SelfCase dl = NewSelfCase(tmp, "self-dl");
            dl.Downloader.Handler = delegate { return FakeDownloader.Fail("HTTP 503"); };
            res = dl.Service.Install(SelfPlan(dl.NewPe), false, null, null);
            Check("self download error", res.Kind == TrayInstallKind.Error && res.Error == "HTTP 503" && !Directory.Exists(dl.DownloadDir) && dl.Lease.Releases == 0);
            dl.Downloader.Handler = delegate (string url, string targetPath, long maxBytes)
            {
                if (url.EndsWith("ZapretTray.exe", StringComparison.Ordinal)) return FakeDownloader.Write(targetPath, dl.NewPe);
                return FakeDownloader.Cancelled();
            };
            res = dl.Service.Install(SelfPlan(dl.NewPe), false, null, null);
            Check("self download sums cancelled", res.Kind == TrayInstallKind.Cancelled && res.Error == Strings.UpdateDownloadCancelled &&
                BytesEqual(File.ReadAllBytes(dl.ExePath), dl.OldBytes) && !Directory.Exists(dl.DownloadDir));
            dl.Downloader.Calls = 0;
            res = dl.Service.Install(SelfPlan(dl.NewPe), false, delegate { return true; }, null);
            Check("self cancelled before download", res.Kind == TrayInstallKind.Cancelled && dl.Downloader.Calls == 0);
            res = dl.Service.Install(null, false, null, null);
            Check("self null plan", res.Kind == TrayInstallKind.Error && res.Error == Strings.UpdateTrayPlanMissing);

            // Ready timeout: kill new process, remove new exe, restore .old, reacquire lease, cleanup.
            SelfCase to = NewSelfCase(tmp, "self-timeout", 120);
            SetupSelfDownload(to, to.NewPe, SelfSums(to.NewPe));
            res = to.Service.Install(SelfPlan(to.NewPe), false, null, null);
            Check("self ready timeout rolled back", res.Kind == TrayInstallKind.RolledBack && res.Error == Strings.UpdateTrayHandoffTimeout &&
                res.Message.Contains("Текущая версия восстановлена: 0.3.0"), res.Kind + "|" + res.Error);
            Check("self ready timeout restored", BytesEqual(File.ReadAllBytes(to.ExePath), to.OldBytes) && !File.Exists(to.ExePath + ".old") &&
                Directory.GetFiles(to.ExeDir, "*").Length == 1);
            Check("self ready timeout process killed", to.Launcher.Processes.Count == 1 && to.Launcher.Processes[0].Killed && to.Launcher.Processes[0].Disposed);
            Check("self ready timeout lease", to.Lease.Releases == 1 && to.Lease.Reacquires == 1 && !to.Lease.Released);
            Check("self ready timeout signal disposed", to.Signals.Signals.Count == 1 && to.Signals.Signals[0].Disposed && to.Signals.Signals[0].Waits > 0);
            Check("self ready timeout cleaned", !Directory.Exists(to.DownloadDir));

            // New process exits before ready.
            SelfCase ex = NewSelfCase(tmp, "self-exited", 300);
            SetupSelfDownload(ex, ex.NewPe, SelfSums(ex.NewPe));
            ex.Launcher.OnStart = delegate (string file, string args, FakeLaunchedProcess p) { p.Exited = true; };
            res = ex.Service.Install(SelfPlan(ex.NewPe), false, null, null);
            Check("self exited rolled back", res.Kind == TrayInstallKind.RolledBack && res.Error == Strings.UpdateTrayHandoffExited &&
                !ex.Launcher.Processes[0].Killed && BytesEqual(File.ReadAllBytes(ex.ExePath), ex.OldBytes) && ex.Lease.Reacquires == 1, res.Kind + "|" + res.Error);

            // Launcher throws.
            SelfCase lf = NewSelfCase(tmp, "self-launchfail");
            SetupSelfDownload(lf, lf.NewPe, SelfSums(lf.NewPe));
            lf.Launcher.ThrowError = "access denied";
            res = lf.Service.Install(SelfPlan(lf.NewPe), false, null, null);
            Check("self launch failed rolled back", res.Kind == TrayInstallKind.RolledBack && res.Error.Contains("не удалось запустить новый процесс") &&
                res.Error.Contains("access denied") && BytesEqual(File.ReadAllBytes(lf.ExePath), lf.OldBytes) && lf.Lease.Reacquires == 1, res.Error);
            Check("self launch failed lease", lf.Lease.Releases == 1 && !lf.Lease.Released);

            // Lease reacquire failure is reported honestly.
            SelfCase rq = NewSelfCase(tmp, "self-reacquire", 100);
            SetupSelfDownload(rq, rq.NewPe, SelfSums(rq.NewPe));
            rq.Lease.ReacquireResult = false;
            res = rq.Service.Install(SelfPlan(rq.NewPe), false, null, null);
            Check("self lease reacquire failed", res.Kind == TrayInstallKind.RolledBack && res.Message.Contains(Strings.UpdateTrayLeaseReacquireFailed) &&
                rq.Lease.Reacquires == 1 && BytesEqual(File.ReadAllBytes(rq.ExePath), rq.OldBytes), res.Message);

            // Lease release throws: rollback without reacquire.
            SelfCase lr = NewSelfCase(tmp, "self-leasethrow");
            SetupSelfDownload(lr, lr.NewPe, SelfSums(lr.NewPe));
            lr.Lease.ThrowOnRelease = "lease broken";
            res = lr.Service.Install(SelfPlan(lr.NewPe), false, null, null);
            Check("self lease release throws rolled back", res.Kind == TrayInstallKind.RolledBack && res.Error.Contains("lease broken") &&
                lr.Lease.Releases == 1 && lr.Lease.Reacquires == 0 && lr.Launcher.Files.Count == 0 &&
                BytesEqual(File.ReadAllBytes(lr.ExePath), lr.OldBytes), res.Error);

            // Rename current exe to .old fails (file locked): error before any swap.
            SelfCase rn = NewSelfCase(tmp, "self-renamefail");
            SetupSelfDownload(rn, rn.NewPe, SelfSums(rn.NewPe));
            using (FileStream lockStream = new FileStream(rn.ExePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                res = rn.Service.Install(SelfPlan(rn.NewPe), false, null, null);
            }
            Check("self rename fail", res.Kind == TrayInstallKind.Error && res.Error.Contains("не удалось переименовать текущий exe в .old") &&
                rn.Lease.Releases == 0 && !File.Exists(rn.ExePath + ".old") && Directory.GetFiles(rn.ExeDir, "*.tmp").Length == 0 && !Directory.Exists(rn.DownloadDir), res.Kind + "|" + res.Error);

            // Old .old locked: error before replacement.
            SelfCase ol = NewSelfCase(tmp, "self-oldlocked");
            SetupSelfDownload(ol, ol.NewPe, SelfSums(ol.NewPe));
            File.WriteAllText(ol.ExePath + ".old", "busy old");
            using (FileStream lockOld = new FileStream(ol.ExePath + ".old", FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                res = ol.Service.Install(SelfPlan(ol.NewPe), false, null, null);
            }
            Check("self old locked", res.Kind == TrayInstallKind.Error && res.Error.Contains("не удалось удалить старый файл .old") &&
                BytesEqual(File.ReadAllBytes(ol.ExePath), ol.OldBytes) && ol.Lease.Releases == 0 && Directory.GetFiles(ol.ExeDir, "*.tmp").Length == 0, res.Kind + "|" + res.Error);

            // Current exe missing.
            SelfCase miss = NewSelfCase(tmp, "self-missing");
            SetupSelfDownload(miss, miss.NewPe, SelfSums(miss.NewPe));
            File.Delete(miss.ExePath);
            res = miss.Service.Install(SelfPlan(miss.NewPe), false, null, null);
            Check("self current exe missing", res.Kind == TrayInstallKind.Error && res.Error.Contains("текущий exe не найден") && miss.Lease.Releases == 0, res.Error);

            // SelfUpdateReady: signal + delete .old + log.
            string evtName = "Local\\ZapretTray.Test.Ready." + Guid.NewGuid().ToString("N");
            using (EventReadySignal signal = new EventReadySignal(evtName))
            {
                Check("ready event name", signal.Name == evtName && !signal.WaitOne(5));
                Check("ready try signal", SelfUpdateReady.TrySignal(evtName) && signal.WaitOne(50));
                Check("ready try signal missing", !SelfUpdateReady.TrySignal("Local\\ZapretTray.Missing." + Guid.NewGuid().ToString("N")));
                string readyDir = Path.Combine(tmp, "ready");
                Directory.CreateDirectory(readyDir);
                string exe = Path.Combine(readyDir, "ZapretTray.exe");
                File.WriteAllText(exe + ".old", "old");
                string readyLogs = Path.Combine(readyDir, "logs");
                SelfUpdateReady.SignalAndCleanup(evtName, exe, readyLogs);
                Check("ready deleted old", !File.Exists(exe + ".old") && SelfUpdateReady.TryDeleteOld(exe));
                Check("ready log written", File.Exists(Path.Combine(readyLogs, "app.log")) && File.ReadAllText(Path.Combine(readyLogs, "app.log")).Contains("event=True"));
            }
            EventReadySignalFactory realFactory = new EventReadySignalFactory();
            using (IReadySignal real = realFactory.Create("Local\\ZapretTray.Test.Factory." + Guid.NewGuid().ToString("N")))
            {
                Check("ready factory real", real != null && real.Name.StartsWith("Local\\ZapretTray.Test.Factory.", StringComparison.Ordinal));
            }
        }

        // ================================================================ ChainCoordinator

        private static readonly DateTime ChainFixedUtc = new DateTime(2026, 12, 21, 10, 11, 12, DateTimeKind.Utc);

        private sealed class ChainCase
        {
            public string Root;
            public string Local;
            public string ZapretDir;
            public string LogDir;
            public FakeProcessApi Processes = new FakeProcessApi();
            public FakeServiceProbe Services = new FakeServiceProbe();
            public FakeNetworkProvider Network = new FakeNetworkProvider();
            public FakeEngineHost Engine = new FakeEngineHost();
            public FakeProbeService Probe = new FakeProbeService();
            public FakeFlowsealUpdateService Flowseal = new FakeFlowsealUpdateService();
            public FakeSelfUpdateService Tray = new FakeSelfUpdateService();
            public BypassMonitor Monitor;
            public ChainStateStore Store;
            public ChainCoordinator Coord;
            public List<int> Steps = new List<int>();
            public List<string> EngineLines = new List<string>();
            public int ConfirmFlowsealCalls;
            public int ConfirmTrayCalls;
            public int ConfirmLaunchCalls;
            public string LastLaunchConfirmConfig = "";
            public bool ConfirmFlowsealResult = true;
            public bool ConfirmTrayResult = true;
            public bool ConfirmLaunchResult = true;
            public Func<FlowsealUpdatePlan, bool> OnConfirmFlowseal;
            public Func<TrayUpdatePlan, bool> OnConfirmTray;
            public Func<string, bool> OnConfirmLaunch;
            public Action<int> OnStep;
            public bool KnownConfigThrows;
            public bool ResolveThrows;
            public string KnownManualConfig = "";
            public string ResolveConfig = "";

            public string LastChoicePath { get { return Path.Combine(Path.Combine(Local, "discord-media-hosts-fix"), "last-config.txt"); } }
        }

        private static ChainCase NewChainCase(string tmp, string name)
        {
            ChainCase c = new ChainCase();
            c.Root = Path.Combine(tmp, name);
            c.Local = Path.Combine(c.Root, "local");
            c.ZapretDir = Path.Combine(c.Root, "flowseal");
            c.LogDir = Path.Combine(c.Local, "ZapretTray", "logs");
            Directory.CreateDirectory(Path.Combine(c.ZapretDir, "bin"));
            File.WriteAllText(Path.Combine(c.ZapretDir, "bin", "winws2.exe"), "stub");
            File.WriteAllText(Path.Combine(c.ZapretDir, "general.bat"), "@echo off");
            File.WriteAllText(Path.Combine(c.ZapretDir, "general (ALT 2).bat"), "@echo off");
            File.WriteAllText(Path.Combine(c.ZapretDir, "service.bat"), "@echo off\r\nset \"LOCAL_VERSION=2.0.0\"\r\n");
            c.Engine.LogDirectory = c.LogDir;
            c.Monitor = new BypassMonitor(c.Processes, c.Services, c.Network);
            c.Store = new ChainStateStore(c.Local);
            c.Coord = new ChainCoordinator(c.Store, c.Flowseal, c.Tray, c.Probe, c.Engine, c.Monitor, c.Local, c.LogDir,
                delegate { return ChainFixedUtc; });
            return c;
        }

        private static ChainCallbacks MakeChainCallbacks(ChainCase c)
        {
            ChainCallbacks cb = new ChainCallbacks();
            cb.ConfirmFlowseal = delegate (FlowsealUpdatePlan p)
            {
                c.ConfirmFlowsealCalls++;
                if (c.OnConfirmFlowseal != null) return c.OnConfirmFlowseal(p);
                return c.ConfirmFlowsealResult;
            };
            cb.ConfirmTray = delegate (TrayUpdatePlan p)
            {
                c.ConfirmTrayCalls++;
                if (c.OnConfirmTray != null) return c.OnConfirmTray(p);
                return c.ConfirmTrayResult;
            };
            cb.ConfirmLaunchDiscord = delegate (string config)
            {
                c.ConfirmLaunchCalls++;
                c.LastLaunchConfirmConfig = config ?? "";
                if (c.OnConfirmLaunch != null) return c.OnConfirmLaunch(config);
                return c.ConfirmLaunchResult;
            };
            cb.StepStarted = delegate (int step)
            {
                c.Steps.Add(step);
                if (c.OnStep != null) c.OnStep(step);
            };
            cb.EngineLine = delegate (string line) { c.EngineLines.Add(line ?? ""); };
            cb.GetKnownManualConfig = delegate (BypassSnapshot snap)
            {
                if (c.KnownConfigThrows) throw new InvalidOperationException("known boom");
                return c.KnownManualConfig;
            };
            cb.ResolveSelectedConfig = delegate
            {
                if (c.ResolveThrows) throw new InvalidOperationException("resolve boom");
                return c.ResolveConfig;
            };
            return cb;
        }

        private static ChainResult RunChainWith(ChainCase c, ChainCallbacks callbacks, bool resume, string selected, Func<bool> isCancelled)
        {
            ChainRunOptions o = new ChainRunOptions();
            o.ZapretDir = c.ZapretDir;
            o.SelectedConfig = selected;
            o.ResumeFromChain = resume;
            o.StartedAtUtc = ChainFixedUtc;
            return c.Coord.Run(o, callbacks, isCancelled ?? delegate { return false; });
        }

        private static ChainResult RunChain(ChainCase c, bool resume = false, string selected = "general (ALT 2).bat", Func<bool> isCancelled = null)
        {
            return RunChainWith(c, MakeChainCallbacks(c), resume, selected, isCancelled);
        }

        private static string JoinInts(IList<int> values)
        {
            return string.Join(",", values.Select(v => v.ToString()).ToArray());
        }

        private static string AppLogText(string logDir)
        {
            string p = Path.Combine(logDir, "app.log");
            return File.Exists(p) ? File.ReadAllText(p, Encoding.UTF8) : "";
        }

        private static void SettleChain(ChainCase c)
        {
            c.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 600));
            c.KnownManualConfig = "general.bat";
            c.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            c.Engine.Handler = delegate { return FakeEngineHost.Result(99); };
        }

        private static void WriteLastChoice(ChainCase c, string config)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(c.LastChoicePath));
            File.WriteAllText(c.LastChoicePath, config, Encoding.Default);
        }

        private static NetworkSnapshot VpnDefaultSnapshot()
        {
            NetworkSnapshot snap = new NetworkSnapshot();
            snap.Adapters.Add(new AdapterSnapshot { Name = "WireGuard Tunnel", InterfaceIndex = 7, IsUp = true });
            snap.Routes.Add(new RouteSnapshot { Destination = "0.0.0.0", Mask = "0.0.0.0", InterfaceIndex = 7, Metric1 = 1 });
            return snap;
        }

        private static void TestChainCoordinator(string tmp)
        {
            // --- static summaries.
            Eq("chain discord summary null", Strings.ChainDiscordUnknown, ChainCoordinator.DiscordSummary(null));
            Eq("chain discord summary ok", Strings.ChainDiscordOk, ChainCoordinator.DiscordSummary(ProbeFixtures.Ok()));
            string discFailed = ChainCoordinator.DiscordSummary(ProbeFixtures.DiscordFailed());
            Check("chain discord summary failed", discFailed == string.Format(Strings.ChainDiscordNotOkFormat, StatusEvaluator.DiscordShortState(ProbeConstants.StateFailed)) &&
                discFailed.StartsWith("не OK ("), discFailed);
            Eq("chain youtube summary ok", Strings.ChainYoutubeOk, ChainCoordinator.YoutubeSummary(ProbeFixtures.Ok()));
            string ytLimited = ChainCoordinator.YoutubeSummary(ProbeFixtures.YoutubeLimited());
            Check("chain youtube summary limited", ytLimited == string.Format(Strings.ChainYoutubeLimitedFormat, ProbeText.DescribeReason(ProbeConstants.ReasonHttp429)) &&
                ytLimited.StartsWith("ограничен (") && ytLimited.Contains("429"), ytLimited);
            string ytFailed = ChainCoordinator.YoutubeSummary(ProbeFixtures.YoutubeFailed());
            Check("chain youtube summary failed", ytFailed.StartsWith("не OK (") && ytFailed.Contains("таймаут"), ytFailed);
            Eq("chain youtube summary null", Strings.ChainYoutubeUnknown, ChainCoordinator.YoutubeSummary(null));
            Eq("chain discord summary empty state", Strings.ChainDiscordUnknown, ChainCoordinator.DiscordSummary(new ProbeResults { Discord = new DiscordProbeStatus { State = "" } }));

            // --- happy path: updates up to date, Discord OK, bypass not running -> launch selected ALT.
            ChainCase c = NewChainCase(tmp, "chain-happy");
            c.ResolveConfig = "general (ALT 2).bat";
            c.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            c.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                c.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 501));
                return FakeEngineHost.Result(0);
            };
            ChainResult r = RunChain(c);
            string happyAlt = string.Format(Strings.ChainAltFormat, "general (ALT 2).bat");
            string happySummary = string.Format(Strings.ChainSummaryFormat, Strings.ChainFlowsealNoChange, Strings.ChainTrayNoChange, happyAlt,
                Strings.ChainDiscordOk, Strings.ChainYoutubeOk);
            Check("chain happy kind", r.Kind == ChainResultKind.Done && !r.HandedOff && !r.Cancelled, r.Kind + "|" + r.Error);
            Eq("chain happy steps", "1,2,3,4", JoinInts(c.Steps));
            EqInt("chain happy flowseal check", 1, c.Flowseal.CheckCalls);
            EqInt("chain happy flowseal install", 0, c.Flowseal.InstallCalls);
            EqInt("chain happy tray check", 1, c.Tray.CheckCalls);
            EqInt("chain happy tray install", 0, c.Tray.InstallCalls);
            EqInt("chain happy flowseal confirm", 0, c.ConfirmFlowsealCalls);
            EqInt("chain happy tray confirm", 0, c.ConfirmTrayCalls);
            Check("chain happy auto not needed", r.AutoSelect.NotNeeded && !r.AutoSelect.Ran && !r.AutoSelect.Blocked && !r.AutoSelect.LeftLive && !r.AutoSelect.SkippedKnown);
            Check("chain happy launch", r.Launch.Ran && r.Launch.Launched && !r.Launch.Declined && r.Launch.Config == "general (ALT 2).bat" && r.Launch.Reason == "",
                r.Launch.Reason + "|" + r.Launch.Config);
            EqInt("chain happy launch confirm", 1, c.ConfirmLaunchCalls);
            Eq("chain happy launch confirm config", "general (ALT 2).bat", c.LastLaunchConfirmConfig);
            EqInt("chain happy engine calls", 1, c.Engine.Calls.Count);
            if (c.Engine.Calls.Count > 0)
                Eq("chain happy engine args", JoinArgs(EngineCommands.LaunchAlt(c.ZapretDir, "general (ALT 2).bat")), JoinArgs(c.Engine.Calls[0]));
            Check("chain happy engine lines", c.EngineLines.Count == 1 && c.EngineLines[0] == "fake engine line", string.Join("|", c.EngineLines.ToArray()));
            EqInt("chain happy probe calls", 2, c.Probe.Calls);
            Eq("chain happy selected config", "general (ALT 2).bat", r.SelectedConfig);
            Eq("chain happy flowseal part", Strings.ChainFlowsealNoChange, r.FlowsealPart);
            Eq("chain happy tray part", Strings.ChainTrayNoChange, r.TrayPart);
            Eq("chain happy alt part", happyAlt, r.AltPart);
            Eq("chain happy discord part", Strings.ChainDiscordOk, r.DiscordPart);
            Eq("chain happy youtube part", Strings.ChainYoutubeOk, r.YoutubePart);
            Eq("chain happy summary", happySummary, r.Summary);
            Eq("chain happy message", happySummary, r.Message);
            Check("chain happy no warnings", r.Warnings.Count == 0 && r.Errors.Count == 0 && r.Error == "");
            Check("chain happy started utc", r.StartedAtUtc == ChainFixedUtc);
            Check("chain happy store deleted", !c.Store.Exists());
            string happyLog = AppLogText(c.LogDir);
            Check("chain happy log summary", happyLog.Contains(string.Format(Strings.ChainLogSummaryFormat, happySummary)), happyLog);
            Check("chain happy log steps", happyLog.Contains("шаг 1") && happyLog.Contains("шаг 2") && happyLog.Contains("шаг 3") && happyLog.Contains("шаг 4"));

            // --- launch declined / fallback to options.SelectedConfig.
            ChainCase dec = NewChainCase(tmp, "chain-launch-declined");
            dec.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            dec.ResolveConfig = "";
            dec.ConfirmLaunchResult = false;
            r = RunChain(dec, false, "general.bat");
            Check("chain launch declined kind", r.Kind == ChainResultKind.DoneWithWarnings && r.Launch.Ran && r.Launch.Declined && !r.Launch.Launched,
                r.Kind + "|" + r.Launch.Reason);
            Eq("chain launch declined config from options", "general.bat", dec.LastLaunchConfirmConfig);
            Eq("chain launch declined reason", Strings.ChainLaunchDeclined, r.Launch.Reason);
            Eq("chain launch declined alt part", Strings.ChainLaunchDeclined, r.AltPart);
            Check("chain launch declined warning", r.Warnings.Contains(Strings.ChainLaunchDeclined) && r.Warnings.Count == 1);
            EqInt("chain launch declined engine", 0, dec.Engine.Calls.Count);
            EqInt("chain launch declined probe", 1, dec.Probe.Calls);
            Check("chain launch declined summary", r.Summary == string.Format(Strings.ChainSummaryFormat, Strings.ChainFlowsealNoChange, Strings.ChainTrayNoChange,
                Strings.ChainLaunchDeclined, Strings.ChainDiscordOk, Strings.ChainYoutubeOk), r.Summary);

            // No selection at all -> declined without confirmation callback.
            ChainCase nosel = NewChainCase(tmp, "chain-no-selected");
            nosel.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            nosel.ResolveConfig = "";
            nosel.ResolveThrows = true; // callback exception is swallowed; falls back to options.SelectedConfig ("")
            r = RunChain(nosel, false, "");
            Check("chain no selection declined", r.Launch.Ran && r.Launch.Declined && r.Launch.Config == "" && nosel.ConfirmLaunchCalls == 0 &&
                r.Kind == ChainResultKind.DoneWithWarnings && nosel.Engine.Calls.Count == 0, r.Launch.Reason);

            // Confirm callback throws -> declined.
            ChainCase thc = NewChainCase(tmp, "chain-confirm-throws");
            thc.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            thc.ResolveConfig = "general.bat";
            thc.OnConfirmLaunch = delegate { throw new InvalidOperationException("ui gone"); };
            r = RunChain(thc, false, "general.bat");
            Check("chain launch confirm throws declined", r.Launch.Declined && r.Kind == ChainResultKind.DoneWithWarnings && thc.Engine.Calls.Count == 0);

            // --- launch failures.
            ChainCase lf3 = NewChainCase(tmp, "chain-launch-code3");
            lf3.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            lf3.ResolveConfig = "general (ALT 2).bat";
            lf3.Engine.Handler = delegate { return FakeEngineHost.Result(3); };
            r = RunChain(lf3);
            Check("chain launch code3", r.Launch.Ran && !r.Launch.Launched && r.Launch.Reason == string.Format(Strings.ChainLaunchFailedFormat, "general (ALT 2).bat", Strings.ChainReasonLaunchCode3) &&
                r.AltPart == r.Launch.Reason && r.Warnings.Contains(r.Launch.Reason) && lf3.Probe.Calls == 1 && r.Kind == ChainResultKind.DoneWithWarnings, r.Launch.Reason);

            ChainCase lf5 = NewChainCase(tmp, "chain-launch-code5");
            lf5.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            lf5.ResolveConfig = "general (ALT 2).bat";
            lf5.Engine.Handler = delegate { return FakeEngineHost.Result(5); };
            r = RunChain(lf5);
            Check("chain launch code5", !r.Launch.Launched && r.Launch.Reason.Contains("кодом 5") && r.Kind == ChainResultKind.DoneWithWarnings, r.Launch.Reason);

            ChainCase lfns = NewChainCase(tmp, "chain-launch-notstarted");
            lfns.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            lfns.ResolveConfig = "general (ALT 2).bat";
            lfns.Engine.Handler = delegate { return FakeEngineHost.NotStarted("pwsh not found"); };
            r = RunChain(lfns);
            Check("chain launch not started", !r.Launch.Launched && r.Launch.Reason.Contains("pwsh not found") && r.Kind == ChainResultKind.DoneWithWarnings, r.Launch.Reason);

            ChainCase lfnull = NewChainCase(tmp, "chain-launch-null");
            lfnull.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            lfnull.ResolveConfig = "general (ALT 2).bat";
            lfnull.Engine.Handler = delegate { return null; };
            r = RunChain(lfnull);
            Check("chain launch engine null", !r.Launch.Launched && r.Launch.Reason.Contains("нет результата") && r.Kind == ChainResultKind.DoneWithWarnings, r.Launch.Reason);

            ChainCase lfex = NewChainCase(tmp, "chain-launch-throws");
            lfex.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            lfex.ResolveConfig = "general (ALT 2).bat";
            lfex.Engine.Handler = delegate { throw new InvalidOperationException("движок упал"); };
            r = RunChain(lfex);
            Check("chain launch engine throws", !r.Launch.Launched && r.Launch.Reason.Contains("движок упал") && r.Kind == ChainResultKind.DoneWithWarnings && lfex.Probe.Calls == 1, r.Launch.Reason);

            ChainCase lfnp = NewChainCase(tmp, "chain-launch-noprocess");
            lfnp.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            lfnp.ResolveConfig = "general (ALT 2).bat";
            lfnp.Engine.Handler = delegate { return FakeEngineHost.Result(0); };
            r = RunChain(lfnp);
            Check("chain launch no process", !r.Launch.Launched && r.Launch.Reason.Contains(Strings.ChainReasonAutoSelectNoProcess) &&
                r.Kind == ChainResultKind.DoneWithWarnings && lfnp.Probe.Calls == 1, r.Launch.Reason);

            // --- service / conflict / VPN block auto-select.
            ChainCase bs = NewChainCase(tmp, "chain-block-service");
            bs.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 300));
            bs.Services.SetProcessService("zapret", 300, "Running");
            bs.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            r = RunChain(bs);
            Eq("chain block service reason", string.Format(Strings.ChainAutoSelectBlockedServiceFormat, "zapret"), r.AutoSelect.Reason);
            Check("chain block service", r.AutoSelect.Blocked && !r.AutoSelect.Ran && !r.AutoSelect.LeftLive && r.AltPart == r.AutoSelect.Reason &&
                r.Warnings.Contains(r.AutoSelect.Reason) && bs.Engine.Calls.Count == 0 && bs.Probe.Calls == 1 && r.Kind == ChainResultKind.DoneWithWarnings,
                r.Kind + "|" + r.AutoSelect.Reason);
            Check("chain block service no launch", !r.Launch.Ran && bs.ConfirmLaunchCalls == 0);

            ChainCase bc = NewChainCase(tmp, "chain-block-conflict");
            bc.Processes.Processes.Add(FakeProcessApi.Proc("winws.exe", 301));
            bc.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 302));
            bc.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            r = RunChain(bc);
            Check("chain block conflict", r.AutoSelect.Blocked && r.AutoSelect.Reason == Strings.ChainAutoSelectBlockedConflict &&
                r.AltPart == Strings.ChainAutoSelectBlockedConflict && bc.Engine.Calls.Count == 0 && r.Kind == ChainResultKind.DoneWithWarnings, r.AutoSelect.Reason);

            ChainCase bcs = NewChainCase(tmp, "chain-block-conflict-service");
            bcs.Processes.Processes.Add(FakeProcessApi.Proc("winws.exe", 311));
            bcs.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 312));
            bcs.Services.SetProcessService("zapret", 312, "Running");
            bcs.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            r = RunChain(bcs);
            Check("chain block conflict service-owned", r.AutoSelect.Blocked && r.AutoSelect.Reason.Contains("служба zapret") && bcs.Engine.Calls.Count == 0, r.AutoSelect.Reason);

            // 0.6.1: VPN/TUN с маршрутом по умолчанию не блокирует цепочку — только предупреждение.
            ChainCase cv = NewChainCase(tmp, "chain-vpn-launch");
            cv.Network.Snapshot = VpnDefaultSnapshot();
            cv.ResolveConfig = "general (ALT 2).bat";
            cv.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            cv.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (JoinArgs(args) == JoinArgs(EngineCommands.LaunchAlt(cv.ZapretDir, "general (ALT 2).bat")))
                {
                    cv.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 321));
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(9);
            };
            r = RunChain(cv);
            Check("chain vpn does not block launch", !r.AutoSelect.Blocked && r.AutoSelect.NotNeeded && r.Launch.Ran && r.Launch.Launched &&
                r.Launch.Config == "general (ALT 2).bat" && cv.Engine.Calls.Count == 1 && r.Kind == ChainResultKind.Done,
                r.Kind + "|" + r.Launch.Reason + "|" + r.AutoSelect.Reason);

            ChainCase bv = NewChainCase(tmp, "chain-vpn-autoselect");
            bv.Network.Snapshot = VpnDefaultSnapshot();
            bv.Probe.Handler = delegate { return bv.Probe.Calls == 1 ? ProbeFixtures.DiscordFailed() : ProbeFixtures.Ok(); };
            bv.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (JoinArgs(args) == JoinArgs(EngineCommands.AutoSelect(bv.ZapretDir)))
                {
                    bv.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 322));
                    WriteLastChoice(bv, "general (ALT 2).bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(7);
            };
            r = RunChain(bv);
            Check("chain vpn does not block autoselect", r.AutoSelect.Ran && !r.AutoSelect.Blocked && r.AutoSelect.LeftLive &&
                r.AutoSelect.Winner == "general (ALT 2).bat" && bv.Engine.Calls.Count == 1 && r.Kind == ChainResultKind.Done,
                r.Kind + "|" + r.AutoSelect.Reason + "|" + r.AutoSelect.Winner);

            // --- skipped known: Discord OK + manual bypass with known config.
            ChainCase sk = NewChainCase(tmp, "chain-skip-known");
            SettleChain(sk);
            r = RunChain(sk);
            Check("chain skipped known", r.AutoSelect.SkippedKnown && !r.AutoSelect.Ran && r.AutoSelect.LeftLive == false &&
                r.SelectedConfig == "general.bat" && r.AltPart == Strings.ChainAltNotNeeded && r.Kind == ChainResultKind.Done &&
                sk.Engine.Calls.Count == 0 && sk.Probe.Calls == 1 && !r.Launch.Ran && r.Warnings.Count == 0, r.Kind + "|" + r.Error);

            ChainCase skt = NewChainCase(tmp, "chain-known-throws");
            skt.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 601));
            skt.KnownConfigThrows = true;
            skt.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            skt.Engine.Handler = delegate { return FakeEngineHost.Result(3); };
            r = RunChain(skt);
            Check("chain known config throws -> auto runs", r.AutoSelect.Ran && !r.AutoSelect.Blocked && skt.Engine.Calls.Count == 1 &&
                r.Kind == ChainResultKind.DoneWithWarnings, r.AutoSelect.Reason);

            // --- auto-select success: Discord failed -> engine auto-select -> winner from last-config -> final probe.
            ChainCase aok = NewChainCase(tmp, "chain-auto-ok");
            aok.Probe.Handler = delegate { return aok.Probe.Calls == 1 ? ProbeFixtures.DiscordFailed() : ProbeFixtures.Ok(); };
            aok.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                string joined = JoinArgs(args);
                if (joined == JoinArgs(EngineCommands.AutoSelect(aok.ZapretDir)))
                {
                    aok.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 700));
                    WriteLastChoice(aok, "general (ALT 2).bat");
                    return FakeEngineHost.Result(0);
                }
                return FakeEngineHost.Result(7);
            };
            r = RunChain(aok);
            Check("chain auto ok", r.AutoSelect.Ran && r.AutoSelect.LeftLive && r.AutoSelect.Winner == "general (ALT 2).bat" && !r.AutoSelect.Blocked &&
                !r.AutoSelect.NotNeeded && !r.AutoSelect.SkippedKnown && r.AutoSelect.BeforePids.Count == 0 && r.AutoSelect.Result != null,
                r.AutoSelect.Reason + "|" + r.AutoSelect.Winner);
            EqInt("chain auto ok engine calls", 1, aok.Engine.Calls.Count);
            if (aok.Engine.Calls.Count > 0)
                Eq("chain auto ok engine args", JoinArgs(EngineCommands.AutoSelect(aok.ZapretDir)), JoinArgs(aok.Engine.Calls[0]));
            Check("chain auto ok launch skipped", !r.Launch.Ran && aok.ConfirmLaunchCalls == 0);
            EqInt("chain auto ok probes", 3, aok.Probe.Calls);
            Eq("chain auto ok alt part", string.Format(Strings.ChainAutoSelectYoutubeOkFormat, "general (ALT 2).bat", 1, 2), r.AltPart);
            Eq("chain auto ok selected", "general (ALT 2).bat", r.SelectedConfig);
            Eq("chain auto ok discord", Strings.ChainDiscordOk, r.DiscordPart);
            Check("chain auto ok kind", r.Kind == ChainResultKind.Done && r.Warnings.Count == 0, r.Kind + "|" + string.Join(";", r.Warnings.ToArray()));

            // Auto-select left live process, but final Discord is still not OK -> warning, no repeated auto-select.
            ChainCase afail = NewChainCase(tmp, "chain-auto-final-not-ok");
            afail.Probe.Handler = delegate { return ProbeFixtures.DiscordFailed(); };
            afail.Engine.Handler = delegate
            {
                afail.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 701));
                WriteLastChoice(afail, "general.bat");
                return FakeEngineHost.Result(0);
            };
            r = RunChain(afail);
            Check("chain auto final not ok", r.Kind == ChainResultKind.DoneWithWarnings && r.AutoSelect.LeftLive && r.Warnings.Count == 1 &&
                r.Warnings[0].StartsWith("Discord-медиа не OK (") && afail.Engine.Calls.Count == 1 && afail.Probe.Calls == 3 &&
                r.DiscordPart.StartsWith("не OK (") && r.AltPart == string.Format(Strings.ChainAltFormat, "general.bat"), r.Kind + "|" + string.Join(";", r.Warnings.ToArray()) + "|probes=" + afail.Probe.Calls);

            // Auto-select failure branches.
            string[] autoCodes = new[] { "code3", "code2", "code7", "notstarted", "null", "throws", "noprocess", "nowinner", "serviceafter" };
            for (int i = 0; i < autoCodes.Length; i++)
            {
                string mode = autoCodes[i];
                ChainCase ac = NewChainCase(tmp, "chain-auto-" + mode);
                ac.Probe.Handler = delegate { return ProbeFixtures.DiscordFailed(); };
                ac.Engine.Handler = delegate (IList<string> args, Action<string> line)
                {
                    if (mode == "code3") return FakeEngineHost.Result(3);
                    if (mode == "code2") return FakeEngineHost.Result(2);
                    if (mode == "code7") return FakeEngineHost.Result(7);
                    if (mode == "notstarted") return FakeEngineHost.NotStarted("нет pwsh");
                    if (mode == "null") return null;
                    if (mode == "throws") throw new InvalidOperationException("движок упал");
                    if (mode == "noprocess") return FakeEngineHost.Result(0);
                    ac.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 710 + i));
                    if (mode == "serviceafter") ac.Services.SetProcessService("zapret", 710 + i, "Running");
                    if (mode != "nowinner") WriteLastChoice(ac, "general (ALT 2).bat");
                    return FakeEngineHost.Result(0);
                };
                r = RunChain(ac);
                string expectedPart = "";
                if (mode == "code3") expectedPart = Strings.ChainReasonAutoSelectCode3;
                else if (mode == "code2") expectedPart = Strings.ChainReasonAutoSelectCode2;
                else if (mode == "code7") expectedPart = string.Format(Strings.ChainReasonAutoSelectErrorFormat, 7);
                else if (mode == "notstarted") expectedPart = string.Format(Strings.ChainReasonAutoSelectStartFailedFormat, "нет pwsh");
                else if (mode == "null") expectedPart = string.Format(Strings.ChainReasonAutoSelectStartFailedFormat, "нет результата");
                else if (mode == "throws") expectedPart = string.Format(Strings.ChainReasonAutoSelectStartFailedFormat, "движок упал");
                else if (mode == "noprocess" || mode == "serviceafter") expectedPart = Strings.ChainReasonAutoSelectNoProcess;
                else expectedPart = Strings.ChainReasonAutoSelectNoWinner;
                string fullReason = string.Format(Strings.ChainAutoSelectFailedFormat, expectedPart);
                Check("chain auto fail " + mode, r.AutoSelect.Ran && !r.AutoSelect.LeftLive && r.AutoSelect.Reason == fullReason &&
                    r.AltPart == fullReason && r.Warnings.Contains(fullReason) && r.Kind == ChainResultKind.DoneWithWarnings &&
                    ac.Probe.Calls == 1 && ac.Engine.Calls.Count == 1 && !r.Launch.Ran && ac.ConfirmLaunchCalls == 0,
                    r.AutoSelect.Reason + " expected=[" + fullReason + "] kind=" + r.Kind + " probes=" + ac.Probe.Calls);
            }

            // --- probe failed / throws / null.
            ChainCase pf = NewChainCase(tmp, "chain-probe-failed");
            pf.Probe.Handler = delegate { return ProbeResults.InternalError("curl missing"); };
            pf.Engine.Handler = delegate { return FakeEngineHost.Result(2); };
            r = RunChain(pf);
            Check("chain probe failed continues", r.Warnings.Contains(string.Format(Strings.ChainReasonProbeFailedFormat, "curl missing")) &&
                r.AutoSelect.Ran && !r.AutoSelect.LeftLive && pf.Probe.Calls == 1 && r.Kind == ChainResultKind.DoneWithWarnings,
                string.Join(";", r.Warnings.ToArray()));
            Check("chain probe failed discord part", r.DiscordPart.StartsWith("не OK ("), r.DiscordPart);

            ChainCase pth = NewChainCase(tmp, "chain-probe-throws");
            pth.Probe.Handler = delegate { throw new InvalidOperationException("probe boom"); };
            pth.Engine.Handler = delegate { return FakeEngineHost.Result(3); };
            r = RunChain(pth);
            Check("chain probe throws continues", r.Warnings.Contains(string.Format(Strings.ChainReasonProbeFailedFormat, "probe boom")) &&
                pth.Probe.Calls == 1 && r.Kind == ChainResultKind.DoneWithWarnings, string.Join(";", r.Warnings.ToArray()));

            ChainCase pn = NewChainCase(tmp, "chain-probe-null");
            pn.Probe.Handler = delegate { return null; };
            pn.Engine.Handler = delegate { return FakeEngineHost.Result(3); };
            r = RunChain(pn);
            Check("chain probe null continues", r.Warnings.Contains(string.Format(Strings.ChainReasonProbeFailedFormat, "нет результата")) &&
                r.Kind == ChainResultKind.DoneWithWarnings, string.Join(";", r.Warnings.ToArray()));

            // --- updates available with confirmations.
            ChainCase up = NewChainCase(tmp, "chain-updates");
            SettleChain(up);
            up.Flowseal.CheckHandler = delegate { return FakeFlowsealUpdateService.Available("2.0.0", "2.4.0"); };
            up.Flowseal.InstallHandler = delegate (FlowsealUpdatePlan plan, Func<bool> cancel)
            {
                return FakeFlowsealUpdateService.Installed("2.0.0", "2.4.0");
            };
            r = RunChain(up);
            Check("chain flowseal updated", r.Kind == ChainResultKind.Done && r.FlowsealUpdated && r.FlowsealInstall != null &&
                r.FlowsealPart == string.Format(Strings.ChainFlowsealUpdatedFormat, "2.0.0", "2.4.0") && up.ConfirmFlowsealCalls == 1 &&
                up.Flowseal.InstallCalls == 1 && up.ConfirmTrayCalls == 0, r.Kind + "|" + r.FlowsealPart + "|" + string.Join(";", r.Warnings.ToArray()));
            Check("chain flowseal install args", up.Flowseal.RestartFlags.Count == 1 && !up.Flowseal.RestartFlags[0] &&
                up.Flowseal.PreferredConfigs.Count == 1 && up.Flowseal.PreferredConfigs[0] == "general (ALT 2).bat",
                (up.Flowseal.RestartFlags.Count > 0 ? up.Flowseal.RestartFlags[0].ToString() : "?") + "|" + (up.Flowseal.PreferredConfigs.Count > 0 ? up.Flowseal.PreferredConfigs[0] : ""));
            Check("chain flowseal updated summary", r.Summary.StartsWith("Flowseal: обновлён 2.0.0 → 2.4.0 · Zapret Tray: без изменений · ALT не менялся · Discord OK · YouTube OK"), r.Summary);

            // Flowseal declined / confirm throws / null callback.
            ChainCase fd = NewChainCase(tmp, "chain-flowseal-declined");
            SettleChain(fd);
            fd.Flowseal.CheckHandler = delegate { return FakeFlowsealUpdateService.Available("2.0.0", "2.4.0"); };
            fd.ConfirmFlowsealResult = false;
            r = RunChain(fd);
            Check("chain flowseal declined", r.Kind == ChainResultKind.Done && r.FlowsealPart == Strings.ChainFlowsealDeclined && fd.Flowseal.InstallCalls == 0 &&
                fd.Tray.CheckCalls == 1 && !r.FlowsealUpdated && r.Warnings.Count == 0, r.FlowsealPart + "|" + r.Kind);

            ChainCase fdt = NewChainCase(tmp, "chain-flowseal-decline-throws");
            SettleChain(fdt);
            fdt.Flowseal.CheckHandler = delegate { return FakeFlowsealUpdateService.Available("2.0.0", "2.4.0"); };
            fdt.OnConfirmFlowseal = delegate { throw new InvalidOperationException("dialog failed"); };
            r = RunChain(fdt);
            Check("chain flowseal confirm throws declined", r.FlowsealPart == Strings.ChainFlowsealDeclined && fdt.Flowseal.InstallCalls == 0 && r.Kind == ChainResultKind.Done);

            ChainCase fdn = NewChainCase(tmp, "chain-flowseal-null-confirm");
            SettleChain(fdn);
            fdn.Flowseal.CheckHandler = delegate { return FakeFlowsealUpdateService.Available("2.0.0", "2.4.0"); };
            ChainCallbacks nullCb = MakeChainCallbacks(fdn);
            nullCb.ConfirmFlowseal = null;
            r = RunChainWith(fdn, nullCb, false, "general (ALT 2).bat", null);
            Check("chain flowseal null confirm declined", r.FlowsealPart == Strings.ChainFlowsealDeclined && fdn.Flowseal.InstallCalls == 0 && r.Kind == ChainResultKind.Done);

            // Flowseal install outcomes.
            ChainCase fw = NewChainCase(tmp, "chain-flowseal-warn");
            SettleChain(fw);
            fw.Flowseal.CheckHandler = delegate { return FakeFlowsealUpdateService.Available("2.0.0", "2.4.0"); };
            fw.Flowseal.InstallHandler = delegate
            {
                FlowsealInstallResult x = FakeFlowsealUpdateService.Installed("2.0.0", "2.4.0");
                x.Kind = FlowsealInstallKind.InstalledWithWarning;
                x.Warning = "служба zapret установлена, но остановлена";
                return x;
            };
            r = RunChain(fw);
            Check("chain flowseal installed with warning", r.Kind == ChainResultKind.DoneWithWarnings && r.FlowsealUpdated &&
                r.FlowsealPart == string.Format(Strings.ChainFlowsealUpdatedFormat, "2.0.0", "2.4.0") &&
                r.Warnings.Contains("служба zapret установлена, но остановлена") && AppLogText(fw.LogDir).Contains("служба zapret установлена"), string.Join(";", r.Warnings.ToArray()));

            ChainCase fe = NewChainCase(tmp, "chain-flowseal-install-error");
            SettleChain(fe);
            fe.Flowseal.CheckHandler = delegate { return FakeFlowsealUpdateService.Available("2.0.0", "2.4.0"); };
            fe.Flowseal.InstallHandler = delegate { return FlowsealInstallResult.FromError("диск полон"); };
            r = RunChain(fe);
            Check("chain flowseal install error continues", r.Kind == ChainResultKind.DoneWithWarnings && !r.FlowsealUpdated &&
                r.FlowsealPart == string.Format(Strings.ChainFlowsealErrorFormat, "диск полон") && r.Warnings.Contains(r.FlowsealPart) &&
                fe.Tray.CheckCalls == 1 && r.FlowsealInstall != null, r.FlowsealPart + "|" + r.Kind);

            ChainCase frb = NewChainCase(tmp, "chain-flowseal-rolledback");
            SettleChain(frb);
            frb.Flowseal.CheckHandler = delegate { return FakeFlowsealUpdateService.Available("2.0.0", "2.4.0"); };
            frb.Flowseal.InstallHandler = delegate
            {
                FlowsealInstallResult x = new FlowsealInstallResult();
                x.Kind = FlowsealInstallKind.RolledBack;
                x.Error = "swap failed";
                x.Message = "Обновление отменено, папка восстановлена из бэкапа";
                return x;
            };
            r = RunChain(frb);
            Check("chain flowseal rolled back continues", r.Kind == ChainResultKind.DoneWithWarnings && !r.FlowsealUpdated &&
                r.FlowsealPart == string.Format(Strings.ChainFlowsealErrorFormat, "swap failed") && frb.Tray.CheckCalls == 1 && r.Errors.Count == 0,
                r.FlowsealPart + "|" + r.Kind);

            ChainCase fth = NewChainCase(tmp, "chain-flowseal-install-throws");
            SettleChain(fth);
            fth.Flowseal.CheckHandler = delegate { return FakeFlowsealUpdateService.Available("2.0.0", "2.4.0"); };
            fth.Flowseal.InstallHandler = delegate { throw new InvalidOperationException("install boom"); };
            r = RunChain(fth);
            Check("chain flowseal install throws continues", r.Kind == ChainResultKind.DoneWithWarnings &&
                r.FlowsealPart == string.Format(Strings.ChainFlowsealErrorFormat, "install boom") && fth.Tray.CheckCalls == 1, r.FlowsealPart + "|" + r.Kind);

            ChainCase frbf = NewChainCase(tmp, "chain-flowseal-rollbackfailed");
            frbf.Store.Save(new ChainState());
            frbf.Flowseal.CheckHandler = delegate { return FakeFlowsealUpdateService.Available("2.0.0", "2.4.0"); };
            frbf.Flowseal.InstallHandler = delegate
            {
                FlowsealInstallResult x = new FlowsealInstallResult();
                x.Kind = FlowsealInstallKind.RollbackFailed;
                x.Error = "swap failed";
                x.Message = "Не удалось полностью восстановить папку Flowseal. Бэкап: C:\\backup\\flowseal";
                return x;
            };
            r = RunChain(frbf);
            Check("chain flowseal rollback failed", r.Kind == ChainResultKind.Failed && !r.HandedOff && r.Errors.Contains(r.Error) &&
                r.Error == "Не удалось полностью восстановить папку Flowseal. Бэкап: C:\\backup\\flowseal" &&
                r.Message == r.Error && r.AltPart == Strings.ChainAltNotNeeded && r.Probe == null &&
                frbf.Probe.Calls == 0 && frbf.Tray.CheckCalls == 0 && !frbf.Store.Exists() && !r.FlowsealUpdated,
                r.Kind + "|" + r.Error);
            Check("chain flowseal rollback failed summary", r.Summary == string.Format(Strings.ChainSummaryFormat,
                string.Format(Strings.ChainFlowsealErrorFormat, "swap failed"), "", Strings.ChainAltNotNeeded, Strings.ChainDiscordUnknown, Strings.ChainYoutubeUnknown), r.Summary);

            // Flowseal check outcomes.
            ChainCase fc = NewChainCase(tmp, "chain-flowseal-check-error");
            SettleChain(fc);
            fc.Flowseal.CheckHandler = delegate { return FakeFlowsealUpdateService.Error("HTTP 403"); };
            r = RunChain(fc);
            Check("chain flowseal check error", r.Kind == ChainResultKind.DoneWithWarnings &&
                r.FlowsealPart == string.Format(Strings.ChainFlowsealErrorFormat, "HTTP 403") && r.Warnings.Contains(r.FlowsealPart) &&
                fc.Tray.CheckCalls == 1 && fc.Flowseal.InstallCalls == 0, r.FlowsealPart + "|" + r.Kind);

            ChainCase fcn = NewChainCase(tmp, "chain-flowseal-check-null");
            SettleChain(fcn);
            fcn.Flowseal.CheckHandler = delegate { return null; };
            r = RunChain(fcn);
            Check("chain flowseal check null", r.FlowsealPart == string.Format(Strings.ChainFlowsealErrorFormat, "нет результата") && r.Kind == ChainResultKind.DoneWithWarnings, r.FlowsealPart);

            ChainCase fct = NewChainCase(tmp, "chain-flowseal-check-throws");
            SettleChain(fct);
            fct.Flowseal.CheckHandler = delegate { throw new InvalidOperationException("check boom"); };
            r = RunChain(fct);
            Check("chain flowseal check throws", r.FlowsealPart == string.Format(Strings.ChainFlowsealErrorFormat, "check boom") && r.Kind == ChainResultKind.DoneWithWarnings, r.FlowsealPart);

            ChainCase fnr = NewChainCase(tmp, "chain-flowseal-no-releases");
            SettleChain(fnr);
            fnr.Flowseal.CheckHandler = delegate
            {
                FlowsealUpdatePlan p = new FlowsealUpdatePlan();
                p.Kind = FlowsealPlanKind.NoReleases;
                return p;
            };
            r = RunChain(fnr);
            Check("chain flowseal no releases", r.FlowsealPart == Strings.ChainFlowsealNoChange && r.Kind == ChainResultKind.Done);

            ChainCase fiu = NewChainCase(tmp, "chain-flowseal-installed-unknown");
            SettleChain(fiu);
            fiu.Flowseal.CheckHandler = delegate
            {
                FlowsealUpdatePlan p = new FlowsealUpdatePlan();
                p.Kind = FlowsealPlanKind.InstalledUnknown;
                return p;
            };
            r = RunChain(fiu);
            Check("chain flowseal installed unknown", r.FlowsealPart == Strings.ChainFlowsealInstalledUnknown && r.Kind == ChainResultKind.Done);

            // --- Tray self-update outcomes.
            ChainCase td = NewChainCase(tmp, "chain-tray-declined");
            SettleChain(td);
            td.Tray.CheckHandler = delegate { return FakeSelfUpdateService.Available("0.4.0"); };
            td.ConfirmTrayResult = false;
            r = RunChain(td);
            Check("chain tray declined", r.Kind == ChainResultKind.Done && r.TrayPart == Strings.ChainTrayDeclined && td.Tray.InstallCalls == 0 &&
                td.ConfirmTrayCalls == 1 && !r.TrayUpdateAttempted && r.Warnings.Count == 0, r.TrayPart + "|" + r.Kind);

            ChainCase tdt = NewChainCase(tmp, "chain-tray-decline-throws");
            SettleChain(tdt);
            tdt.Tray.CheckHandler = delegate { return FakeSelfUpdateService.Available("0.4.0"); };
            tdt.OnConfirmTray = delegate { throw new InvalidOperationException("dialog failed"); };
            r = RunChain(tdt);
            Check("chain tray confirm throws declined", r.TrayPart == Strings.ChainTrayDeclined && tdt.Tray.InstallCalls == 0 && r.Kind == ChainResultKind.Done);

            ChainCase th = NewChainCase(tmp, "chain-tray-handoff");
            SettleChain(th);
            th.Tray.CheckHandler = delegate { return FakeSelfUpdateService.Available("0.4.0"); };
            bool chainStateSavedInHandoff = false;
            bool chainStateFieldsOk = false;
            th.Tray.InstallHandler = delegate (TrayUpdatePlan plan, bool inChain, Func<bool> cancel, Action beforeHandoff)
            {
                if (beforeHandoff != null) beforeHandoff();
                bool corrupt;
                ChainState saved = th.Store.Load(out corrupt);
                chainStateSavedInHandoff = saved != null && !corrupt;
                chainStateFieldsOk = saved != null && saved.Schema == 1 && saved.NextStep == "checks" && saved.SelfUpdateDone &&
                    saved.StartedAtUtc == ChainFixedUtc;
                TrayInstallResult x = new TrayInstallResult();
                x.Kind = TrayInstallKind.HandedOff;
                x.OldVersion = "0.3.0";
                x.NewVersion = "0.4.0";
                x.Message = "Zapret Tray обновлён до версии 0.4.0";
                return x;
            };
            r = RunChain(th);
            Check("chain tray handoff kind", r.Kind == ChainResultKind.HandedOff && r.HandedOff && !r.Cancelled,
                r.Kind + "|" + r.Error);
            Eq("chain tray handoff steps", "1", JoinInts(th.Steps));
            Check("chain tray handoff install flags", th.Tray.InstallCalls == 1 && th.Tray.InChainFlags.Count == 1 && th.Tray.InChainFlags[0] &&
                th.ConfirmTrayCalls == 1 && r.TrayUpdateAttempted && r.TrayInstall != null);
            Check("chain tray handoff saved before handoff", chainStateSavedInHandoff && chainStateFieldsOk);
            Check("chain tray handoff keeps chain.json", th.Store.Exists());
            ChainState afterHandoff;
            bool corruptAfter;
            afterHandoff = th.Store.Load(out corruptAfter);
            Check("chain tray handoff stored state", !corruptAfter && afterHandoff != null && afterHandoff.SelfUpdateDone && afterHandoff.NextStep == "checks" &&
                afterHandoff.StartedAtUtc == ChainFixedUtc);
            Check("chain tray handoff no checks", th.Probe.Calls == 0 && th.Engine.Calls.Count == 0);
            Eq("chain tray handoff message", "Zapret Tray обновлён до версии 0.4.0", r.Message);
            Eq("chain tray handoff tray part", string.Format(Strings.ChainTrayUpdatedFormat, "0.4.0"), r.TrayPart);
            Eq("chain tray handoff alt part", Strings.ChainAltNotNeeded, r.AltPart);
            Eq("chain tray handoff summary", string.Format(Strings.ChainSummaryFormat, Strings.ChainFlowsealNoChange,
                string.Format(Strings.ChainTrayUpdatedFormat, "0.4.0"), Strings.ChainAltNotNeeded, Strings.ChainDiscordUnknown, Strings.ChainYoutubeUnknown), r.Summary);
            string handoffLog = AppLogText(th.LogDir);
            Check("chain tray handoff log", handoffLog.Contains(Strings.ChainLogSaved) && handoffLog.Contains("передача управления"), handoffLog);

            ChainCase te = NewChainCase(tmp, "chain-tray-error");
            SettleChain(te);
            te.Tray.CheckHandler = delegate { return FakeSelfUpdateService.Available("0.4.0"); };
            te.Tray.InstallHandler = delegate
            {
                TrayInstallResult x = new TrayInstallResult();
                x.Kind = TrayInstallKind.Error;
                x.Error = "загрузка сорвалась";
                return x;
            };
            r = RunChain(te);
            Check("chain tray install error continues", r.Kind == ChainResultKind.DoneWithWarnings && !r.HandedOff &&
                r.TrayPart == string.Format(Strings.ChainTrayErrorFormat, "загрузка сорвалась") && r.Warnings.Contains(r.TrayPart) &&
                te.Probe.Calls == 1 && !te.Store.Exists(), r.TrayPart + "|" + r.Kind);

            ChainCase trb = NewChainCase(tmp, "chain-tray-rolledback");
            SettleChain(trb);
            trb.Tray.CheckHandler = delegate { return FakeSelfUpdateService.Available("0.4.0"); };
            trb.Tray.InstallHandler = delegate
            {
                TrayInstallResult x = new TrayInstallResult();
                x.Kind = TrayInstallKind.RolledBack;
                x.Error = "новый процесс не подал сигнал готовности вовремя";
                x.Message = "Текущая версия восстановлена: 0.3.0";
                return x;
            };
            r = RunChain(trb);
            Check("chain tray rolled back continues", r.Kind == ChainResultKind.DoneWithWarnings &&
                r.TrayPart == string.Format(Strings.ChainTrayErrorFormat, "новый процесс не подал сигнал готовности вовремя") &&
                trb.Probe.Calls == 1 && !trb.Store.Exists(), r.TrayPart + "|" + r.Kind);

            ChainCase trf = NewChainCase(tmp, "chain-tray-rollbackfailed");
            trf.Store.Save(new ChainState());
            trf.Tray.CheckHandler = delegate { return FakeSelfUpdateService.Available("0.4.0"); };
            trf.Tray.InstallHandler = delegate
            {
                TrayInstallResult x = new TrayInstallResult();
                x.Kind = TrayInstallKind.RollbackFailed;
                x.Error = "не удалось вернуть прежний exe";
                x.Message = "Не удалось восстановить прежнюю версию. Файлы: C:\\update";
                return x;
            };
            r = RunChain(trf);
            Check("chain tray rollback failed", r.Kind == ChainResultKind.Failed && r.Error == "Не удалось восстановить прежнюю версию. Файлы: C:\\update" &&
                r.Message == r.Error && r.Errors.Contains(r.Error) && r.Probe == null && trf.Probe.Calls == 0 && !trf.Store.Exists(),
                r.Kind + "|" + r.Error);
            Check("chain tray rollback failed parts", r.TrayPart == string.Format(Strings.ChainTrayErrorFormat, "не удалось вернуть прежний exe") &&
                r.AltPart == Strings.ChainAltNotNeeded && r.Summary.Contains(Strings.ChainAltNotNeeded));

            ChainCase tc = NewChainCase(tmp, "chain-tray-cancelled-install");
            SettleChain(tc);
            tc.Tray.CheckHandler = delegate { return FakeSelfUpdateService.Available("0.4.0"); };
            tc.Tray.InstallHandler = delegate
            {
                TrayInstallResult x = new TrayInstallResult();
                x.Kind = TrayInstallKind.Cancelled;
                x.Error = Strings.UpdateDownloadCancelled;
                return x;
            };
            r = RunChain(tc);
            Check("chain tray install cancelled continues", r.Kind == ChainResultKind.Done && r.TrayPart == Strings.ChainTrayCancelled &&
                tc.Probe.Calls == 1 && !tc.Store.Exists() && r.Warnings.Count == 0, r.TrayPart + "|" + r.Kind);

            ChainCase tcc = NewChainCase(tmp, "chain-tray-cancelled-flag");
            SettleChain(tcc);
            tcc.Tray.CheckHandler = delegate { return FakeSelfUpdateService.Available("0.4.0"); };
            bool trayCancelFlag = false;
            tcc.Tray.InstallHandler = delegate
            {
                trayCancelFlag = true;
                TrayInstallResult x = new TrayInstallResult();
                x.Kind = TrayInstallKind.Cancelled;
                x.Error = Strings.UpdateDownloadCancelled;
                return x;
            };
            r = RunChainWith(tcc, MakeChainCallbacks(tcc), false, "general (ALT 2).bat", delegate { return trayCancelFlag; });
            Check("chain tray install cancelled by user", r.Kind == ChainResultKind.Cancelled && r.Error == "отменено во время загрузки обновления Zapret Tray" &&
                tcc.Probe.Calls == 0 && !tcc.Store.Exists(), r.Kind + "|" + r.Error);

            ChainCase tth = NewChainCase(tmp, "chain-tray-install-throws");
            SettleChain(tth);
            tth.Tray.CheckHandler = delegate { return FakeSelfUpdateService.Available("0.4.0"); };
            tth.Tray.InstallHandler = delegate { throw new InvalidOperationException("tray install boom"); };
            r = RunChain(tth);
            Check("chain tray install throws continues", r.Kind == ChainResultKind.DoneWithWarnings &&
                r.TrayPart == string.Format(Strings.ChainTrayErrorFormat, "tray install boom") && tth.Probe.Calls == 1, r.TrayPart + "|" + r.Kind);

            ChainCase tcn = NewChainCase(tmp, "chain-tray-check-nochecksums");
            SettleChain(tcn);
            tcn.Tray.CheckHandler = delegate { return FakeSelfUpdateService.Error(Strings.UpdateNoChecksums); };
            r = RunChain(tcn);
            Check("chain tray no checksums not warning", r.Kind == ChainResultKind.Done && r.Warnings.Count == 0 &&
                r.TrayPart == string.Format(Strings.ChainTrayErrorFormat, Strings.UpdateNoChecksums) && AppLogText(tcn.LogDir).Contains(Strings.UpdateNoChecksums),
                r.Kind + "|" + string.Join(";", r.Warnings.ToArray()));

            ChainCase tce = NewChainCase(tmp, "chain-tray-check-error");
            SettleChain(tce);
            tce.Tray.CheckHandler = delegate { return FakeSelfUpdateService.Error("HTTP 500"); };
            r = RunChain(tce);
            Check("chain tray check error warning", r.Kind == ChainResultKind.DoneWithWarnings &&
                r.TrayPart == string.Format(Strings.ChainTrayErrorFormat, "HTTP 500") && r.Warnings.Contains(r.TrayPart), r.TrayPart + "|" + r.Kind);

            ChainCase tct = NewChainCase(tmp, "chain-tray-check-throws");
            SettleChain(tct);
            tct.Tray.CheckHandler = delegate { throw new InvalidOperationException("tray check boom"); };
            r = RunChain(tct);
            Check("chain tray check throws", r.Kind == ChainResultKind.DoneWithWarnings &&
                r.TrayPart == string.Format(Strings.ChainTrayErrorFormat, "tray check boom"), r.TrayPart);

            ChainCase tnr = NewChainCase(tmp, "chain-tray-no-releases");
            SettleChain(tnr);
            tnr.Tray.CheckHandler = delegate
            {
                TrayUpdatePlan p = new TrayUpdatePlan();
                p.Kind = TrayPlanKind.NoReleases;
                return p;
            };
            r = RunChain(tnr);
            Check("chain tray no releases", r.Kind == ChainResultKind.Done && r.TrayPart == Strings.ChainTrayNoChange, r.TrayPart);

            // --- cancel on different steps.
            ChainCase cz = NewChainCase(tmp, "chain-cancel-start");
            cz.Flowseal.CheckHandler = delegate { return FakeFlowsealUpdateService.UpToDate(); };
            r = RunChainWith(cz, MakeChainCallbacks(cz), false, "general (ALT 2).bat", delegate { return true; });
            string emptySummary = string.Format(Strings.ChainSummaryFormat, Strings.ChainFlowsealNoChange, Strings.ChainTrayNoChange,
                Strings.ChainAltNotNeeded, Strings.ChainDiscordUnknown, Strings.ChainYoutubeUnknown);
            Check("chain cancel before start", r.Kind == ChainResultKind.Cancelled && r.Cancelled && r.Error == "отменено до начала" &&
                r.Summary == emptySummary && r.Message == string.Format(Strings.ChainCancelledMessageFormat, emptySummary) &&
                cz.Steps.Count == 0 && cz.Flowseal.CheckCalls == 0 && cz.Tray.CheckCalls == 0 && cz.Probe.Calls == 0 && !cz.Store.Exists(),
                r.Kind + "|" + r.Error + "|" + r.Summary);

            ChainCase cf = NewChainCase(tmp, "chain-cancel-flowseal-check");
            cf.Flowseal.CheckHandler = delegate { return FakeFlowsealUpdateService.UpToDate(); };
            bool cfFlag = false;
            cf.OnStep = delegate (int step) { if (step == 1) cfFlag = false; };
            cf.Flowseal.CheckHandler = delegate { cfFlag = true; return FakeFlowsealUpdateService.UpToDate(); };
            r = RunChainWith(cf, MakeChainCallbacks(cf), false, "general (ALT 2).bat", delegate { return cfFlag; });
            Check("chain cancel during flowseal check", r.Kind == ChainResultKind.Cancelled && r.Error == "отменено во время проверки Flowseal" &&
                cf.Tray.CheckCalls == 0 && cf.Probe.Calls == 0 && cf.Steps.Count == 1, r.Error);

            ChainCase cfp = NewChainCase(tmp, "chain-cancel-flowseal-plan");
            cfp.Flowseal.CheckHandler = delegate
            {
                FlowsealUpdatePlan p = FakeFlowsealUpdateService.UpToDate();
                p.Cancelled = true;
                return p;
            };
            r = RunChain(cfp);
            Check("chain cancel flowseal plan cancelled", r.Kind == ChainResultKind.Cancelled && r.Error == "отменено во время проверки Flowseal" && cfp.Tray.CheckCalls == 0);

            ChainCase cfi = NewChainCase(tmp, "chain-cancel-flowseal-install");
            cfi.Flowseal.CheckHandler = delegate { return FakeFlowsealUpdateService.Available("2.0.0", "2.4.0"); };
            bool cfiFlag = false;
            cfi.Flowseal.InstallHandler = delegate
            {
                cfiFlag = true;
                FlowsealInstallResult x = new FlowsealInstallResult();
                x.Kind = FlowsealInstallKind.Cancelled;
                x.Error = Strings.UpdateDownloadCancelled;
                return x;
            };
            r = RunChainWith(cfi, MakeChainCallbacks(cfi), false, "general (ALT 2).bat", delegate { return cfiFlag; });
            Check("chain cancel flowseal install", r.Kind == ChainResultKind.Cancelled && r.Error == "отменено во время обновления Flowseal" &&
                cfi.Tray.CheckCalls == 0 && cfi.Probe.Calls == 0 && !cfi.Store.Exists(), r.Error);

            ChainCase caf = NewChainCase(tmp, "chain-cancel-after-flowseal");
            caf.Flowseal.CheckHandler = delegate { return FakeFlowsealUpdateService.Available("2.0.0", "2.4.0"); };
            caf.Flowseal.InstallHandler = delegate { return FakeFlowsealUpdateService.Installed("2.0.0", "2.4.0"); };
            bool cafFlag = false;
            caf.OnConfirmFlowseal = delegate { cafFlag = true; return true; };
            r = RunChainWith(caf, MakeChainCallbacks(caf), false, "general (ALT 2).bat", delegate { return cafFlag; });
            Check("chain cancel after flowseal", r.Kind == ChainResultKind.Cancelled && r.Error == "отменено после Flowseal" &&
                r.FlowsealPart == string.Format(Strings.ChainFlowsealUpdatedFormat, "2.0.0", "2.4.0") && r.FlowsealUpdated &&
                caf.Tray.CheckCalls == 0 && caf.Probe.Calls == 0 && !caf.Store.Exists(), r.Error + "|" + r.FlowsealPart);

            ChainCase ctc = NewChainCase(tmp, "chain-cancel-tray-check");
            bool ctcFlag = false;
            ctc.Tray.CheckHandler = delegate { ctcFlag = true; return FakeSelfUpdateService.UpToDate(); };
            r = RunChainWith(ctc, MakeChainCallbacks(ctc), false, "general (ALT 2).bat", delegate { return ctcFlag; });
            Check("chain cancel during tray check", r.Kind == ChainResultKind.Cancelled && r.Error == "отменено во время проверки Zapret Tray" &&
                ctc.Probe.Calls == 0 && ctc.Steps.Count == 1, r.Error);

            ChainCase cpc = NewChainCase(tmp, "chain-cancel-before-checks");
            cpc.Tray.CheckHandler = delegate { return FakeSelfUpdateService.Available("0.4.0"); };
            bool cpcFlag = false;
            cpc.OnConfirmTray = delegate { cpcFlag = true; return false; };
            r = RunChainWith(cpc, MakeChainCallbacks(cpc), false, "general (ALT 2).bat", delegate { return cpcFlag; });
            Check("chain cancel before checks", r.Kind == ChainResultKind.Cancelled && r.Error == "отменено перед проверками" &&
                JoinInts(cpc.Steps) == "1,2" && cpc.Probe.Calls == 0 && r.TrayPart == Strings.ChainTrayDeclined && !cpc.Store.Exists(), r.Error + "|" + JoinInts(cpc.Steps));

            ChainCase cac = NewChainCase(tmp, "chain-cancel-after-checks");
            bool cacFlag = false;
            cac.Probe.Handler = delegate { cacFlag = true; return ProbeFixtures.Ok(); };
            r = RunChainWith(cac, MakeChainCallbacks(cac), false, "general (ALT 2).bat", delegate { return cacFlag; });
            Check("chain cancel after checks", r.Kind == ChainResultKind.Cancelled && r.Error == "отменено после проверок" &&
                JoinInts(cac.Steps) == "1,2" && cac.Engine.Calls.Count == 0 && r.DiscordPart == Strings.ChainDiscordOk && !cac.Store.Exists(), r.Error);

            ChainCase cba = NewChainCase(tmp, "chain-cancel-before-autoselect");
            bool cbaFlag = false;
            cba.OnStep = delegate (int step) { if (step == 3) cbaFlag = true; };
            r = RunChainWith(cba, MakeChainCallbacks(cba), false, "general (ALT 2).bat", delegate { return cbaFlag; });
            Check("chain cancel before autoselect", r.Kind == ChainResultKind.Cancelled && r.Error == "отменено перед автоподбором" &&
                JoinInts(cba.Steps) == "1,2,3" && cba.Engine.Calls.Count == 0 && cba.Probe.Calls == 1, r.Error + "|" + JoinInts(cba.Steps));

            ChainCase caa = NewChainCase(tmp, "chain-cancel-after-autoselect");
            caa.Probe.Handler = delegate { return ProbeFixtures.DiscordFailed(); };
            bool caaFlag = false;
            caa.Engine.Handler = delegate { caaFlag = true; return FakeEngineHost.Result(3); };
            r = RunChainWith(caa, MakeChainCallbacks(caa), false, "general (ALT 2).bat", delegate { return caaFlag; });
            Check("chain cancel inside first engine", r.Kind == ChainResultKind.Cancelled && r.AutoSelect.Cancelled &&
                !r.AutoSelect.LeftLive && r.Error == string.Format(Strings.ChainAutoSelectCancelledFormat, 0, 2) &&
                JoinInts(caa.Steps) == "1,2,3" && caa.Engine.Calls.Count == 1 && !r.Launch.Ran && caa.Probe.Calls == 1 &&
                caa.ConfirmLaunchCalls == 0 && !caa.Store.Exists(), r.Error + "|" + JoinInts(caa.Steps));

            // --- resume after self-update.
            ChainCase rs = NewChainCase(tmp, "chain-resume");
            ChainState rsState = new ChainState();
            rsState.StartedAtUtc = ChainFixedUtc.AddMinutes(-5);
            rs.Store.Save(rsState);
            rs.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            rs.ResolveConfig = "general (ALT 2).bat";
            rs.Engine.Handler = delegate
            {
                rs.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 801));
                return FakeEngineHost.Result(0);
            };
            r = RunChain(rs, true, "general (ALT 2).bat");
            Check("chain resume kind", r.Kind == ChainResultKind.Done && r.HandedOff == false, r.Kind + "|" + r.Error);
            Eq("chain resume steps", "2,3,4", JoinInts(rs.Steps));
            EqInt("chain resume flowseal not checked", 0, rs.Flowseal.CheckCalls);
            EqInt("chain resume tray not checked", 0, rs.Tray.CheckCalls);
            Eq("chain resume flowseal part", Strings.ChainFlowsealResumed, r.FlowsealPart);
            Eq("chain resume tray part", string.Format(Strings.ChainTrayResumedFormat, AppInfo.Version), r.TrayPart);
            Check("chain resume started utc from chain.json", r.StartedAtUtc == ChainFixedUtc.AddMinutes(-5), r.StartedAtUtc.ToString("o"));
            Check("chain resume summary", r.Summary == string.Format(Strings.ChainSummaryFormat, Strings.ChainFlowsealResumed,
                string.Format(Strings.ChainTrayResumedFormat, AppInfo.Version), string.Format(Strings.ChainAltFormat, "general (ALT 2).bat"),
                Strings.ChainDiscordOk, Strings.ChainYoutubeOk), r.Summary);
            Check("chain resume store deleted", !rs.Store.Exists());
            string rsLog = AppLogText(rs.LogDir);
            Check("chain resume log", rsLog.Contains(Strings.ChainLogResume) && rsLog.Contains(Strings.ChainLogDeleted), rsLog);
            Check("chain resume engine launch", rs.Engine.Calls.Count == 1 && JoinArgs(rs.Engine.Calls[0]) == JoinArgs(EngineCommands.LaunchAlt(rs.ZapretDir, "general (ALT 2).bat")));
            Check("chain resume probe twice", rs.Probe.Calls == 2);

            // Stale chain.json on a normal run is deleted.
            ChainCase stale = NewChainCase(tmp, "chain-stale");
            stale.Store.Save(new ChainState());
            SettleChain(stale);
            r = RunChain(stale);
            Check("chain stale state deleted", r.Kind == ChainResultKind.Done && !stale.Store.Exists() && stale.Flowseal.CheckCalls == 1 &&
                AppLogText(stale.LogDir).Contains("chain.json") && r.FlowsealPart == Strings.ChainFlowsealNoChange && JoinInts(stale.Steps) == "1,2,3,4",
                r.Kind + "|" + r.FlowsealPart);

            // Resume with corrupt chain.json: deleted, logged, continues from checks.
            ChainCase rc = NewChainCase(tmp, "chain-resume-corrupt");
            Directory.CreateDirectory(Path.GetDirectoryName(rc.Store.FilePath));
            File.WriteAllText(rc.Store.FilePath, "{not json", new UTF8Encoding(false));
            rc.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            rc.ResolveConfig = "general (ALT 2).bat";
            rc.Engine.Handler = delegate
            {
                rc.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 802));
                return FakeEngineHost.Result(0);
            };
            r = RunChain(rc, true, "general (ALT 2).bat");
            Check("chain resume corrupt", r.Kind == ChainResultKind.Done && JoinInts(rc.Steps) == "2,3,4" && rc.Flowseal.CheckCalls == 0 &&
                rc.Tray.CheckCalls == 0 && !rc.Store.Exists() && r.StartedAtUtc == ChainFixedUtc && AppLogText(rc.LogDir).Contains(Strings.ChainLogCorrupt),
                r.Kind + "|" + r.Error + "|" + AppLogText(rc.LogDir));

            // Resume with missing chain.json and cancellation.
            ChainCase rm = NewChainCase(tmp, "chain-resume-missing");
            r = RunChainWith(rm, MakeChainCallbacks(rm), true, "general (ALT 2).bat", delegate { return true; });
            Check("chain resume missing cancelled", r.Kind == ChainResultKind.Cancelled && r.Error == "отменено до начала" &&
                r.FlowsealPart == Strings.ChainFlowsealResumed && rm.Probe.Calls == 0 && !rm.Store.Exists() && JoinInts(rm.Steps) == "", r.Error);

            // Callbacks that throw in StepStarted are ignored.
            ChainCase st = NewChainCase(tmp, "chain-step-throws");
            SettleChain(st);
            st.OnStep = delegate { throw new InvalidOperationException("ui step boom"); };
            r = RunChain(st);
            Check("chain step callback throws ignored", r.Kind == ChainResultKind.Done && st.Engine.Calls.Count == 0 && st.Probe.Calls == 1, r.Kind + "|" + r.Error);
        }

        // ================================================================ AppController: шаг 3

        private static void TestControllerStep3(string tmp)
        {
            // ---------- возможности без сервисов и настроек
            Harness h0 = new Harness(tmp, "s3-none");
            AppController c0 = h0.MakeController();
            Check("s3 none flags", !c0.State.CanCheckFlowseal && !c0.State.CanCheckTrayUpdate && !c0.State.CanRunChain &&
                c0.State.CanToggleAutostart && !c0.State.AutostartEnabled && !c0.State.AutostartOtherPath && c0.State.AutostartUnknown &&
                c0.State.AutostartStatusText.StartsWith("Не удалось определить") && !c0.State.ChainRunning && c0.State.ChainProgressText == "" && !c0.State.CanCancelChain,
                c0.State.AutostartStatusText + "|" + c0.State.CheckFlowsealBlockedReason);
            Check("s3 none flags reasons", c0.State.CheckFlowsealBlockedReason == Strings.ReasonNotConfigured &&
                c0.State.CheckTrayUpdateBlockedReason == Strings.UpdateTrayPlanMissing &&
                c0.State.RunChainBlockedReason == Strings.ChainDisabledReasonNotConfigured &&
                c0.State.CancelChainBlockedReason == Strings.ChainCancelNotAvailable,
                c0.State.CheckFlowsealBlockedReason + "|" + c0.State.CheckTrayUpdateBlockedReason + "|" + c0.State.RunChainBlockedReason);
            Check("s3 none calls rejected", !c0.TryCheckFlowseal() && !c0.TryCheckTrayUpdate() && !c0.TryRunChain() && !c0.TryRunChain(true) && !c0.TryCancelChain());
            Check("s3 none chain not configured logged", AppLogText(h0.LogDir).Contains(Strings.ChainNotConfiguredMessage), AppLogText(h0.LogDir));
            h0.SaveSettings("general (ALT 2).bat");
            c0 = h0.MakeController();
            Check("s3 configured without services", c0.State.Configured && !c0.State.CanCheckFlowseal && !c0.State.CanRunChain &&
                !c0.State.CanCheckTrayUpdate && c0.State.CanToggleAutostart && c0.State.Updates == null);
            Check("s3 configured chain rejected", !c0.TryRunChain() && !c0.TryCheckFlowseal() && !c0.TryCheckTrayUpdate());

            // ---------- автозапуск
            // 0.6.0: чистая установка — после выбора папки задача создаётся сама и включается автоподключение.
            Harness hclean = new Harness(tmp, "s3-clean-install");
            FakeAutostartManager amc = new FakeAutostartManager();
            amc.ExePath = Path.Combine(hclean.Root, "app", "ZapretTray.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(amc.ExePath));
            File.WriteAllText(amc.ExePath, "exe");
            hclean.Autostart = amc;
            AppController cclean = hclean.MakeController();
            Check("s3 clean install defaults no task yet", amc.EnableCalls == 0 && !amc.Tasks.Exists && cclean.State.AutostartWithWindows &&
                cclean.State.AutoConnectOnStart && cclean.State.CanToggleAutostart, amc.EnableCalls + "|" + amc.Tasks.Exists);
            Check("s3 clean install folder set", cclean.SetZapretDirectory(hclean.ZapretDir) == null);
            Check("s3 clean install auto task", amc.EnableCalls == 1 && amc.Tasks.Exists && amc.Tasks.Execute == amc.ExePath &&
                amc.Tasks.Arguments == "--chain" && amc.Tasks.RunLevel == "HighestAvailable" && cclean.State.AutostartEnabled &&
                cclean.State.AutostartStatusText == Strings.AutostartStateEnabled &&
                cclean.State.LaunchNotice.Contains(Strings.LaunchTaskCreatedSuffix) && cclean.State.LaunchNotice.Contains(Strings.LaunchDefaultsNotice),
                amc.EnableCalls + "|" + cclean.State.LaunchNotice);
            bool cleanCorrupt = true; AppSettings cleanSaved = hclean.Settings.Load(out cleanCorrupt);
            Check("s3 clean install settings saved", !cleanCorrupt && cleanSaved != null && cleanSaved.AutostartWithWindows &&
                cleanSaved.AutoConnectOnStart && !cleanSaved.HadMissingLaunchSettings);

            // 0.6.0: старый settings.json без полей запуска — миграция, лог, уведомление в окне и создание задачи.
            Harness hm = new Harness(tmp, "s3-launch-migration");
            Directory.CreateDirectory(Path.GetDirectoryName(hm.Settings.FilePath));
            File.WriteAllText(hm.Settings.FilePath,
                "{\"schema\":1,\"zapretDir\":\"" + hm.ZapretDir.Replace("\\", "\\\\") + "\",\"selectedConfig\":\"general.bat\"}",
                new UTF8Encoding(false));
            FakeAutostartManager amm = new FakeAutostartManager();
            amm.ExePath = Path.Combine(hm.Root, "app", "ZapretTray.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(amm.ExePath));
            File.WriteAllText(amm.ExePath, "exe");
            hm.Autostart = amm;
            AppController cm = hm.MakeController();
            bool migCorrupt = true; AppSettings migSaved = hm.Settings.Load(out migCorrupt);
            string migJson = File.ReadAllText(hm.Settings.FilePath, Encoding.UTF8);
            string migLog = AppLogText(hm.LogDir);
            Check("s3 migration settings saved", !migCorrupt && migSaved != null && migSaved.AutostartWithWindows &&
                migSaved.AutoConnectOnStart && !migSaved.HadMissingLaunchSettings &&
                migJson.Contains("\"autostartWithWindows\":true") && migJson.Contains("\"autoConnectOnStart\":true"), migJson);
            Check("s3 migration log notice task", migLog.Contains(Strings.LaunchMigrationLog) && amm.EnableCalls == 1 &&
                amm.Tasks.Exists && amm.Tasks.Arguments == "--chain" && cm.State.AutostartEnabled &&
                cm.State.LaunchNotice.Contains(Strings.LaunchMigrationNotice) &&
                cm.State.LaunchNotice.Contains(Strings.LaunchTaskCreatedSuffix), migLog + "|" + cm.State.LaunchNotice);

            Harness ha = new Harness(tmp, "s3-autostart");
            ha.SaveSettings("general (ALT 2).bat");
            FakeAutostartManager am = new FakeAutostartManager();
            string exePath = Path.Combine(ha.Root, "app", "ZapretTray.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(exePath));
            File.WriteAllText(exePath, "exe");
            am.ExePath = exePath;
            ha.Autostart = am;
            AppController ca = ha.MakeController();
            // 0.6.0: автозапуск включён по умолчанию — задача создаётся сама при инициализации.
            Check("s3 autostart initial auto-created", ca.State.CanToggleAutostart && ca.State.AutostartEnabled &&
                ca.State.AutostartStatusText == Strings.AutostartStateEnabled && ca.GetAutostartStatus() != null &&
                am.StatusCalls >= 2 && am.EnableCalls == 1 && am.Tasks.Exists && am.Tasks.Execute == exePath &&
                am.Tasks.Arguments == "--chain" && am.Tasks.RunLevel == "HighestAvailable" && am.Tasks.Trigger == "LogonTrigger",
                am.StatusCalls + "|" + am.EnableCalls + "|" + ca.State.AutostartStatusText);
            Check("s3 autostart auto-created log", AppLogText(ha.LogDir).Contains("создан автоматически"), AppLogText(ha.LogDir));
            Check("s3 autostart disable op", ha.RunOp(delegate { return ca.TrySetAutostart(false); }));
            Check("s3 autostart disable outcome", ha.LastOutcome != null && ha.LastOutcome.Kind == OperationKind.Autostart && ha.LastOutcome.IsSuccess &&
                ha.LastOutcome.Title == Strings.AutostartDisabledTitle && ha.LastOutcome.Message == Strings.AutostartDisabledMessage);
            Check("s3 autostart disabled state", !ca.State.AutostartEnabled && ca.State.AutostartStatusText == Strings.AutostartStateDisabled &&
                am.DisableCalls == 1 && !am.Tasks.Exists);
            bool disableSaveCorrupt = true; AppSettings disableSaved = ha.Settings.Load(out disableSaveCorrupt);
            Check("s3 autostart disable saved", !disableSaveCorrupt && disableSaved != null && !disableSaved.AutostartWithWindows && disableSaved.AutoConnectOnStart);
            Check("s3 autostart enable op", ha.RunOp(delegate { return ca.TrySetAutostart(true); }));
            Check("s3 autostart enable outcome", ha.LastOutcome != null && ha.LastOutcome.Kind == OperationKind.Autostart && ha.LastOutcome.IsSuccess &&
                ha.LastOutcome.Title == Strings.AutostartEnabledTitle && ha.LastOutcome.Message == Strings.AutostartEnabledMessage,
                ha.LastOutcome == null ? "null" : ha.LastOutcome.Title + "|" + ha.LastOutcome.Message);
            Check("s3 autostart enabled state", ca.State.AutostartEnabled && !ca.State.AutostartOtherPath && !ca.State.AutostartUnknown &&
                ca.State.AutostartStatusText == Strings.AutostartStateEnabled && ca.State.CanToggleAutostart && !ca.State.IsBusy, ca.State.AutostartStatusText);
            Check("s3 autostart task created", am.EnableCalls == 2 && am.Tasks.Exists && am.Tasks.Execute == exePath && am.Tasks.Arguments == "--chain" &&
                am.Tasks.RunLevel == "HighestAvailable" && am.Tasks.Trigger == "LogonTrigger");
            Check("s3 autostart log enabled", AppLogText(ha.LogDir).Contains(string.Format(Strings.AutostartLogFormat, "включён; state=Enabled")), AppLogText(ha.LogDir));
            Check("s3 autostart disable again", ha.RunOp(delegate { return ca.TrySetAutostart(false); }) && !ca.State.AutostartEnabled);
            am.Error = "Access is denied.";
            ha.RunOp(delegate { return ca.TrySetAutostart(true); });
            Check("s3 autostart error outcome", ha.LastOutcome != null && ha.LastOutcome.Kind == OperationKind.Autostart && ha.LastOutcome.IsError &&
                !ha.LastOutcome.IsSuccess && ha.LastOutcome.Title == Strings.AutostartFailedTitle && ha.LastOutcome.Message == "Access is denied.",
                ha.LastOutcome == null ? "null" : ha.LastOutcome.Title + "|" + ha.LastOutcome.Message);
            Check("s3 autostart error state", !ca.State.AutostartEnabled && ca.State.AutostartStatusText == Strings.AutostartStateDisabled &&
                ca.State.AutostartErrorText == "Access is denied.", ca.State.AutostartStatusText + "|" + ca.State.AutostartErrorText);
            Check("s3 autostart error log", AppLogText(ha.LogDir).Contains("ошибка: Access is denied."), AppLogText(ha.LogDir));
            bool errSaveCorrupt = true; AppSettings errSaved = ha.Settings.Load(out errSaveCorrupt);
            Check("s3 autostart error saved actual", !errSaveCorrupt && errSaved != null && !errSaved.AutostartWithWindows);
            am.Error = null;
            // exe переехал: задача указывает на другой путь.
            string otherExe = Path.Combine(ha.Root, "old", "ZapretTray.exe");
            am.Tasks.Exists = true;
            am.Tasks.Execute = otherExe;
            am.Tasks.Arguments = "--chain";
            am.Tasks.RunLevel = "HighestAvailable";
            am.Tasks.Trigger = "LogonTrigger";
            ca.RefreshNow();
            Check("s3 autostart other path state", ca.State.AutostartOtherPath && !ca.State.AutostartEnabled &&
                ca.State.AutostartStatusText.Contains(otherExe) && am.StatusCalls >= 2, ca.State.AutostartStatusText);
            Check("s3 autostart repair recreates", ha.RunOp(delegate { return ca.TrySetAutostart(true); }) && ca.State.AutostartEnabled &&
                !ca.State.AutostartOtherPath && am.Tasks.Execute == exePath && ha.LastOutcome.IsSuccess, ca.State.AutostartStatusText);
            // Ошибка получения статуса -> Unknown, настройки не ломаются.
            am.StatusOverride = delegate { throw new InvalidOperationException("планировщик недоступен"); };
            ca.RefreshNow();
            Check("s3 autostart unknown state", ca.State.AutostartUnknown && !ca.State.AutostartEnabled && !ca.State.AutostartOtherPath &&
                !ca.State.AutostartEnabled && ca.State.AutostartStatusText.StartsWith("Не удалось определить") &&
                ca.State.AutostartStatusText.Contains("планировщик недоступен"), ca.State.AutostartStatusText);
            Check("s3 autostart unknown can toggle", ca.State.CanToggleAutostart && ca.State.AutostartBlockedReason == "");
            bool autostartCorrupt = true;
            AppSettings autostartSettings = ha.Settings.Load(out autostartCorrupt);
            Check("s3 autostart settings intact", !autostartCorrupt && autostartSettings != null && autostartSettings.ZapretDir == ha.ZapretDir &&
                autostartSettings.SelectedConfig == "general (ALT 2).bat");
            // Включение проходит, но статус после него не читается -> честный Unknown.
            Check("s3 autostart enable with unknown status", ha.RunOp(delegate { return ca.TrySetAutostart(true); }) &&
                ha.LastOutcome.IsSuccess && ha.LastOutcome.Title == Strings.AutostartEnabledTitle &&
                ca.State.AutostartUnknown && ca.State.AutostartStatusText.Contains("нет планировщика") == false &&
                ca.State.AutostartStatusText.Contains("планировщик недоступен"), ca.State.AutostartStatusText);
            am.StatusOverride = null;
            ca.RefreshNow();

            // 0.6.0: переключение автоподключения при старте — задача пересоздаётся без --chain и обратно.
            int acEnableBefore = am.EnableCalls;
            Check("s3 autoconnect off op", ha.RunOp(delegate { return ca.TrySetAutoConnectOnStart(false); }));
            Check("s3 autoconnect off outcome", ha.LastOutcome != null && ha.LastOutcome.Kind == OperationKind.Autostart &&
                ha.LastOutcome.IsSuccess && ha.LastOutcome.Title == Strings.AutostartSyncTitle &&
                ha.LastOutcome.Message == Strings.AutostartSyncPassiveMessage,
                ha.LastOutcome == null ? "null" : ha.LastOutcome.Title + "|" + ha.LastOutcome.Message);
            Check("s3 autoconnect off task passive", !ca.State.AutoConnectOnStart && ca.State.AutostartEnabled &&
                ca.State.AutostartWithWindows && am.EnableCalls == acEnableBefore + 1 && am.LastEnableAutoConnect == false &&
                am.Tasks.Exists && am.Tasks.Arguments == "" && ca.State.AutostartStatusText == Strings.AutostartStateEnabledPassive,
                ca.State.AutostartStatusText + "|" + am.Tasks.Arguments);
            bool acOffCorrupt = true; AppSettings acOffSaved = ha.Settings.Load(out acOffCorrupt);
            Check("s3 autoconnect off saved", !acOffCorrupt && acOffSaved != null && !acOffSaved.AutoConnectOnStart &&
                acOffSaved.AutostartWithWindows);
            Check("s3 autoconnect off log", AppLogText(ha.LogDir).Contains(string.Format(Strings.AutoConnectLogFormat, "выключено")),
                AppLogText(ha.LogDir));
            Check("s3 autoconnect on op", ha.RunOp(delegate { return ca.TrySetAutoConnectOnStart(true); }));
            Check("s3 autoconnect on outcome", ha.LastOutcome != null && ha.LastOutcome.IsSuccess &&
                ha.LastOutcome.Title == Strings.AutostartSyncTitle && ha.LastOutcome.Message == Strings.AutostartSyncChainMessage,
                ha.LastOutcome == null ? "null" : ha.LastOutcome.Title + "|" + ha.LastOutcome.Message);
            Check("s3 autoconnect on task chain", ca.State.AutoConnectOnStart && ca.State.AutostartEnabled &&
                am.EnableCalls == acEnableBefore + 2 && am.LastEnableAutoConnect && am.Tasks.Arguments == "--chain" &&
                ca.State.AutostartStatusText == Strings.AutostartStateEnabled, ca.State.AutostartStatusText);
            // Автозапуск выключен -> переключение автоподключения не трогает планировщик.
            Check("s3 autoconnect setup disabled", ha.RunOp(delegate { return ca.TrySetAutostart(false); }) && !ca.State.AutostartEnabled);
            int acEnableDisabled = am.EnableCalls;
            Check("s3 autoconnect off while task disabled", ca.TrySetAutoConnectOnStart(false) && !ca.State.IsBusy &&
                am.EnableCalls == acEnableDisabled && !ca.State.AutoConnectOnStart && !ca.State.AutostartEnabled);
            Check("s3 autoconnect enable task passive", ha.RunOp(delegate { return ca.TrySetAutostart(true); }) &&
                ca.State.AutostartEnabled && !ca.State.AutoConnectOnStart && am.Tasks.Arguments == "" &&
                ha.LastOutcome != null && ha.LastOutcome.IsSuccess && ha.LastOutcome.Title == Strings.AutostartEnabledTitle &&
                ha.LastOutcome.Message == Strings.AutostartEnabledPassiveMessage,
                ha.LastOutcome == null ? "null" : ha.LastOutcome.Message);
            // Ошибка schtasks при переключении автоподключения: настройка сохранена, ошибка видна, задача остаётся пассивной.
            am.Error = "Access is denied.";
            Check("s3 autoconnect sync error op", ha.RunOp(delegate { return ca.TrySetAutoConnectOnStart(true); }));
            Check("s3 autoconnect sync error state", ca.State.AutoConnectOnStart && !ca.State.AutostartEnabled &&
                ca.State.AutostartErrorText == "Access is denied." && ha.LastOutcome != null && ha.LastOutcome.IsError &&
                ha.LastOutcome.Title == Strings.AutostartFailedTitle && ha.LastOutcome.Message == "Access is denied.",
                ca.State.AutostartErrorText + "|" + ca.State.AutostartStatusText);
            am.Error = null;

            // ---------- Flowseal update
            Harness hf = new Harness(tmp, "s3-flowseal");
            hf.SaveSettings("general (ALT 2).bat");
            FakeFlowsealUpdateService fs = new FakeFlowsealUpdateService();
            hf.Flowseal = fs;
            AppController cf = hf.MakeController();
            Check("s3 flowseal can check", cf.State.CanCheckFlowseal && cf.State.CanCheckUpdates && cf.State.CheckFlowsealBlockedReason == "");

            Check("s3 flowseal uptodate op", hf.RunOp(delegate { return cf.TryCheckFlowseal(); }));
            Check("s3 flowseal uptodate outcome", hf.LastOutcome != null && hf.LastOutcome.Kind == OperationKind.FlowsealUpdate && hf.LastOutcome.IsSuccess &&
                hf.LastOutcome.Title == Strings.UpdateFlowsealNoChangeTitle && hf.LastOutcome.Message == "Flowseal: 2.0.0 — актуально" &&
                hf.LastOutcome.LogPath == "", hf.LastOutcome.Title + "|" + hf.LastOutcome.Message);
            Check("s3 flowseal uptodate state", cf.State.Updates != null && cf.State.Updates.Flowseal.State == UpdateState.UpToDate &&
                cf.State.Updates.Flowseal.Message == "Flowseal: 2.0.0 — актуально" && !cf.State.Updates.Flowseal.InstallInNextStep &&
                cf.State.Updates.CheckedAtUtc != default(DateTime) && fs.CheckCalls == 1 && fs.InstallCalls == 0 && !cf.State.IsBusy,
                cf.State.Updates == null ? "null updates" : cf.State.Updates.Flowseal.State.ToString());
            Check("s3 flowseal uptodate log", AppLogText(hf.LogDir).Contains("Обновления: Flowseal: 2.0.0 — актуально"), AppLogText(hf.LogDir));

            fs.CheckHandler = delegate { return FakeFlowsealUpdateService.Available("2.0.0", "2.4.0"); };
            Check("s3 flowseal declined op", hf.RunOp(delegate { return cf.TryCheckFlowseal(); }));
            Check("s3 flowseal declined outcome", hf.LastOutcome != null && hf.LastOutcome.Kind == OperationKind.FlowsealUpdate &&
                hf.LastOutcome.IsSuccess && !hf.LastOutcome.IsError && hf.LastOutcome.Title == Strings.UpdateFlowsealNoChangeTitle &&
                hf.LastOutcome.Message == Strings.UpdateFlowsealDeclinedMessage, hf.LastOutcome.Title + "|" + hf.LastOutcome.Message);
            Check("s3 flowseal declined state", cf.State.Updates.Flowseal.State == UpdateState.UpdateAvailable &&
                cf.State.Updates.Flowseal.Installed == "2.0.0" && cf.State.Updates.Flowseal.Latest == "2.4.0" &&
                cf.State.Updates.Flowseal.InstallInNextStep && cf.State.Updates.Flowseal.Error == "" &&
                cf.State.Updates.Flowseal.Message == string.Format(Strings.UpdateAvailableFormat, Strings.UpdatesFlowsealName, "2.0.0", "2.4.0") &&
                cf.State.Updates.AnyUpdate && fs.InstallCalls == 0, cf.State.Updates.Flowseal.Message);

            FlowsealUpdatePlan confirmedFlowPlan = null;
            cf.FlowsealUpdateConfirmation = delegate (FlowsealUpdatePlan p) { confirmedFlowPlan = p; return true; };
            fs.InstallHandler = delegate (FlowsealUpdatePlan p, Func<bool> cancel) { return FakeFlowsealUpdateService.Installed("2.0.0", "2.4.0"); };
            Check("s3 flowseal update op", hf.RunOp(delegate { return cf.TryCheckFlowseal(); }));
            Check("s3 flowseal confirm got plan", confirmedFlowPlan != null && confirmedFlowPlan.Kind == FlowsealPlanKind.UpdateAvailable &&
                confirmedFlowPlan.LatestVersion == "2.4.0" && confirmedFlowPlan.InstalledVersion == "2.0.0");
            Check("s3 flowseal update outcome", hf.LastOutcome.IsSuccess && !hf.LastOutcome.IsWarning && hf.LastOutcome.Title == Strings.UpdateFlowsealUpdatedTitle &&
                hf.LastOutcome.Message == string.Format(Strings.UpdateFlowsealUpdatedMessageFormat, "2.0.0", "2.4.0", @"C:\backup\flowseal") &&
                hf.LastOutcome.LogPath == "fake-flowseal-update.log", hf.LastOutcome.Title + "|" + hf.LastOutcome.Message);
            Check("s3 flowseal install args", fs.InstallCalls == 1 && fs.RestartFlags.Count == 1 && fs.RestartFlags[0] &&
                fs.PreferredConfigs.Count == 1 && fs.PreferredConfigs[0] == "general (ALT 2).bat");
            Check("s3 flowseal update state", cf.State.Updates.Flowseal.State == UpdateState.UpToDate && cf.State.Updates.Flowseal.Installed == "2.4.0" &&
                cf.State.Updates.Flowseal.Latest == "2.4.0" && cf.State.Updates.Flowseal.Error == "" && !cf.State.Updates.Flowseal.InstallInNextStep &&
                cf.State.Updates.Flowseal.Message == string.Format(Strings.UpdateFlowsealRowUpdatedFormat, "2.0.0", "2.4.0") &&
                !cf.State.Updates.AnyUpdate, cf.State.Updates.Flowseal.Message);

            // Варианты результата установки.
            fs.InstallHandler = delegate (FlowsealUpdatePlan p, Func<bool> cancel)
            {
                FlowsealInstallResult x = FakeFlowsealUpdateService.Installed("2.0.0", "2.4.0");
                x.Kind = FlowsealInstallKind.InstalledWithWarning;
                x.Warning = "служба zapret установлена и остановлена";
                return x;
            };
            Check("s3 flowseal install warning op", hf.RunOp(delegate { return cf.TryCheckFlowseal(); }));
            Check("s3 flowseal install warning outcome", hf.LastOutcome != null && hf.LastOutcome.IsWarning && !hf.LastOutcome.IsError &&
                hf.LastOutcome.Title == Strings.UpdateFlowsealWarnTitle && hf.LastOutcome.Message.Contains("служба zapret установлена и остановлена") &&
                hf.LastOutcome.Message.StartsWith(string.Format(Strings.UpdateFlowsealUpdatedMessageFormat, "2.0.0", "2.4.0", @"C:\backup\flowseal")),
                hf.LastOutcome.Title + "|" + hf.LastOutcome.Message);

            fs.InstallHandler = delegate (FlowsealUpdatePlan p, Func<bool> cancel)
            {
                FlowsealInstallResult x = FakeFlowsealUpdateService.Installed("2.0.0", "2.4.0");
                x.RestartAttempted = true;
                x.RestartOk = true;
                x.RestartAlt = "general (ALT 2).bat";
                return x;
            };
            Check("s3 flowseal restart ok op", hf.RunOp(delegate { return cf.TryCheckFlowseal(); }));
            Check("s3 flowseal restart ok outcome", hf.LastOutcome.IsSuccess && !hf.LastOutcome.IsWarning && hf.LastOutcome.Title == Strings.UpdateFlowsealUpdatedTitle &&
                hf.LastOutcome.Message.EndsWith("\n" + Strings.UpdateFlowsealRestartOk, StringComparison.Ordinal), hf.LastOutcome.Message);

            fs.InstallHandler = delegate (FlowsealUpdatePlan p, Func<bool> cancel)
            {
                FlowsealInstallResult x = FakeFlowsealUpdateService.Installed("2.0.0", "2.4.0");
                x.RestartAttempted = true;
                x.RestartOk = false;
                x.RestartError = "движок не запустился";
                return x;
            };
            Check("s3 flowseal restart failed op", hf.RunOp(delegate { return cf.TryCheckFlowseal(); }));
            Check("s3 flowseal restart failed outcome", hf.LastOutcome.IsWarning && hf.LastOutcome.Title == Strings.UpdateFlowsealWarnTitle &&
                hf.LastOutcome.Message.Contains(string.Format(Strings.UpdateFlowsealRestartFailedFormat, "движок не запустился")), hf.LastOutcome.Message);

            fs.InstallHandler = delegate { return FlowsealInstallResult.FromError("boom"); };
            Check("s3 flowseal install error op", hf.RunOp(delegate { return cf.TryCheckFlowseal(); }));
            Check("s3 flowseal install error outcome", hf.LastOutcome.IsError && hf.LastOutcome.Title == Strings.UpdateFlowsealErrorTitle &&
                hf.LastOutcome.Message == "boom", hf.LastOutcome.Title + "|" + hf.LastOutcome.Message);
            Check("s3 flowseal install error row", cf.State.Updates.Flowseal.State == UpdateState.Error && cf.State.Updates.Flowseal.Error == "boom" &&
                cf.State.Updates.Flowseal.InstallInNextStep && !cf.State.Updates.AnyUpdate && cf.State.Updates.HadError,
                cf.State.Updates.Flowseal.State + "|" + cf.State.Updates.Flowseal.Error + "|" + cf.State.Updates.Flowseal.InstallInNextStep + "|" + cf.State.Updates.AnyUpdate);

            fs.InstallHandler = delegate
            {
                FlowsealInstallResult x = new FlowsealInstallResult();
                x.Kind = FlowsealInstallKind.ServiceManagedBlocked;
                x.Error = "служба zapret управляет процессом winws2.exe — обновление отменено";
                return x;
            };
            Check("s3 flowseal service blocked op", hf.RunOp(delegate { return cf.TryCheckFlowseal(); }));
            Check("s3 flowseal service blocked outcome", hf.LastOutcome.IsError && hf.LastOutcome.Title == Strings.UpdateFlowsealErrorTitle &&
                hf.LastOutcome.Message.Contains("служба zapret управляет процессом") && cf.State.Updates.Flowseal.State == UpdateState.Error, hf.LastOutcome.Message);

            fs.InstallHandler = delegate
            {
                FlowsealInstallResult x = new FlowsealInstallResult();
                x.Kind = FlowsealInstallKind.RolledBack;
                x.Error = "swap failed";
                x.Message = "Обновление отменено, папка восстановлена из бэкапа";
                return x;
            };
            Check("s3 flowseal rolled back op", hf.RunOp(delegate { return cf.TryCheckFlowseal(); }));
            Check("s3 flowseal rolled back outcome", hf.LastOutcome.IsError && hf.LastOutcome.Title == Strings.UpdateFlowsealErrorTitle &&
                hf.LastOutcome.Message == "Обновление отменено, папка восстановлена из бэкапа" && cf.State.Updates.Flowseal.State == UpdateState.Error &&
                cf.State.Updates.Flowseal.Error == "swap failed", hf.LastOutcome.Message);

            fs.InstallHandler = delegate
            {
                FlowsealInstallResult x = new FlowsealInstallResult();
                x.Kind = FlowsealInstallKind.Cancelled;
                x.Error = Strings.UpdateDownloadCancelled;
                return x;
            };
            Check("s3 flowseal cancelled op", hf.RunOp(delegate { return cf.TryCheckFlowseal(); }));
            Check("s3 flowseal cancelled outcome", hf.LastOutcome.IsSuccess && hf.LastOutcome.Title == Strings.UpdateFlowsealCancelledTitle &&
                hf.LastOutcome.Message == Strings.UpdateFlowsealCancelledMessage && cf.State.Updates.Flowseal.State == UpdateState.UpdateAvailable &&
                cf.State.Updates.Flowseal.InstallInNextStep, hf.LastOutcome.Title + "|" + hf.LastOutcome.Message);

            fs.InstallHandler = delegate { throw new InvalidOperationException("install boom"); };
            Check("s3 flowseal install throws op", hf.RunOp(delegate { return cf.TryCheckFlowseal(); }));
            Check("s3 flowseal install throws outcome", hf.LastOutcome.IsError && hf.LastOutcome.Title == Strings.UpdateFlowsealErrorTitle &&
                hf.LastOutcome.Message == "install boom", hf.LastOutcome.Message);

            fs.CheckHandler = delegate { return FlowsealUpdatePlan.FromError("HTTP 403"); };
            Check("s3 flowseal check error op", hf.RunOp(delegate { return cf.TryCheckFlowseal(); }));
            Check("s3 flowseal check error outcome", hf.LastOutcome.IsError && hf.LastOutcome.Title == Strings.UpdateFlowsealErrorTitle &&
                hf.LastOutcome.Message == FlowsealUpdatePlan.FromError("HTTP 403").Message && cf.State.Updates.Flowseal.State == UpdateState.Error &&
                cf.State.Updates.Flowseal.Error == "HTTP 403", hf.LastOutcome.Message);

            fs.CheckHandler = delegate { throw new InvalidOperationException("check boom"); };
            Check("s3 flowseal check throws op", hf.RunOp(delegate { return cf.TryCheckFlowseal(); }));
            Check("s3 flowseal check throws outcome", hf.LastOutcome.IsError && hf.LastOutcome.Title == Strings.UpdateFlowsealErrorTitle &&
                hf.LastOutcome.Message == FlowsealUpdatePlan.FromError("check boom").Message && cf.State.Updates.Flowseal.Error == "check boom", hf.LastOutcome.Message);

            fs.CheckHandler = delegate { return null; };
            Check("s3 flowseal check null op", hf.RunOp(delegate { return cf.TryCheckFlowseal(); }));
            Check("s3 flowseal check null outcome", hf.LastOutcome.IsError && hf.LastOutcome.Title == Strings.UpdateFlowsealErrorTitle &&
                hf.LastOutcome.Message == FlowsealUpdatePlan.FromError("нет результата").Message && cf.State.Updates.Flowseal.Error == "нет результата", hf.LastOutcome.Message);

            fs.CheckHandler = delegate
            {
                FlowsealUpdatePlan p = new FlowsealUpdatePlan();
                p.Kind = FlowsealPlanKind.NoReleases;
                p.Message = "Flowseal: релизов пока нет";
                return p;
            };
            Check("s3 flowseal no releases op", hf.RunOp(delegate { return cf.TryCheckFlowseal(); }));
            Check("s3 flowseal no releases outcome", hf.LastOutcome.IsSuccess && hf.LastOutcome.Title == Strings.UpdateFlowsealNoChangeTitle &&
                hf.LastOutcome.Message == "Flowseal: релизов пока нет" && cf.State.Updates.Flowseal.State == UpdateState.NoReleases &&
                !cf.State.Updates.Flowseal.InstallInNextStep, hf.LastOutcome.Message);

            // Подтверждение не спрашивается, если установка невозможна (ошибка проверки).
            bool confirmAsked = false;
            cf.FlowsealUpdateConfirmation = delegate (FlowsealUpdatePlan p) { confirmAsked = true; return true; };
            fs.CheckHandler = delegate { return FlowsealUpdatePlan.FromError("HTTP 500"); };
            hf.RunOp(delegate { return cf.TryCheckFlowseal(); });
            Check("s3 flowseal no confirm on error", !confirmAsked && hf.LastOutcome.IsError);

            // ---------- Zapret Tray self-update
            Harness ht = new Harness(tmp, "s3-tray");
            FakeSelfUpdateService su = new FakeSelfUpdateService();
            ht.SelfUpdate = su;
            AppController ct = ht.MakeController();
            Check("s3 tray can check without folder", ct.State.CanCheckTrayUpdate && !ct.State.Configured && !ct.State.CanCheckFlowseal &&
                ct.State.CheckTrayUpdateBlockedReason == "" && !ct.State.CanRunChain);

            Check("s3 tray uptodate op", ht.RunOp(delegate { return ct.TryCheckTrayUpdate(); }));
            Check("s3 tray uptodate outcome", ht.LastOutcome != null && ht.LastOutcome.Kind == OperationKind.SelfUpdate && ht.LastOutcome.IsSuccess &&
                ht.LastOutcome.Title == Strings.UpdateTrayNoChangeTitle && ht.LastOutcome.Message == "Zapret Tray: " + AppInfo.Version + " — актуально" &&
                !ht.LastOutcome.IsHandoff, ht.LastOutcome.Title + "|" + ht.LastOutcome.Message);
            Check("s3 tray uptodate state", ct.State.Updates.ZapretTray.State == UpdateState.UpToDate &&
                ct.State.Updates.ZapretTray.Message == "Zapret Tray: " + AppInfo.Version + " — актуально" && !ct.State.Updates.ZapretTray.InstallInNextStep &&
                su.CheckCalls == 1 && su.InstallCalls == 0 && !ct.State.IsBusy, ct.State.Updates.ZapretTray.Message);

            su.CheckHandler = delegate { return FakeSelfUpdateService.Available("0.4.0"); };
            Check("s3 tray declined op", ht.RunOp(delegate { return ct.TryCheckTrayUpdate(); }));
            Check("s3 tray declined outcome", ht.LastOutcome.IsSuccess && ht.LastOutcome.Title == Strings.UpdateTrayNoChangeTitle &&
                ht.LastOutcome.Message == Strings.UpdateTrayDeclinedMessage && !ht.LastOutcome.IsHandoff, ht.LastOutcome.Title + "|" + ht.LastOutcome.Message);
            Check("s3 tray declined state", ct.State.Updates.ZapretTray.State == UpdateState.UpdateAvailable &&
                ct.State.Updates.ZapretTray.Installed == AppInfo.Version && ct.State.Updates.ZapretTray.Latest == "0.4.0" &&
                ct.State.Updates.ZapretTray.InstallInNextStep && ct.State.Updates.ZapretTray.Error == "" &&
                ct.State.Updates.ZapretTray.Message == string.Format(Strings.UpdateAvailableFormat, Strings.UpdatesTrayName, AppInfo.Version, "0.4.0") &&
                su.InstallCalls == 0, ct.State.Updates.ZapretTray.Message);

            TrayUpdatePlan confirmedTrayPlan = null;
            int handoffEvents = 0;
            ManualResetEventSlim handoffSignal = new ManualResetEventSlim(false);
            ct.TrayUpdateConfirmation = delegate (TrayUpdatePlan p) { confirmedTrayPlan = p; return true; };
            ct.HandoffRequested += delegate { handoffEvents++; handoffSignal.Set(); };
            su.InstallHandler = delegate (TrayUpdatePlan p, bool inChain, Func<bool> cancel, Action beforeHandoff)
            {
                TrayInstallResult x = new TrayInstallResult();
                x.Kind = TrayInstallKind.HandedOff;
                x.OldVersion = "0.3.0";
                x.NewVersion = "0.4.0";
                x.Message = string.Format(Strings.UpdateTrayHandoffBalloonFormat, "0.4.0");
                x.LogPath = "fake-self-update.log";
                return x;
            };
            Check("s3 tray handoff op", ht.RunOp(delegate { return ct.TryCheckTrayUpdate(); }));
            Check("s3 tray handoff event", handoffSignal.Wait(2000) && handoffEvents == 1, "handoffs=" + handoffEvents);
            Check("s3 tray handoff plan", confirmedTrayPlan != null && confirmedTrayPlan.Kind == TrayPlanKind.UpdateAvailable && confirmedTrayPlan.LatestVersion == "0.4.0");
            Check("s3 tray handoff outcome", ht.LastOutcome != null && ht.LastOutcome.Kind == OperationKind.SelfUpdate && ht.LastOutcome.IsHandoff &&
                ht.LastOutcome.IsSuccess && ht.LastOutcome.Title == Strings.UpdateTrayUpdatedTitle &&
                ht.LastOutcome.Message == "Zapret Tray обновлён до версии 0.4.0" && ht.LastOutcome.LogPath == "fake-self-update.log",
                ht.LastOutcome.Title + "|" + ht.LastOutcome.Message + "|handoff=" + ht.LastOutcome.IsHandoff);
            Check("s3 tray handoff install args", su.InstallCalls == 1 && su.InChainFlags.Count == 1 && !su.InChainFlags[0]);
            Check("s3 tray handoff state", ct.State.Updates.ZapretTray.State == UpdateState.UpToDate && ct.State.Updates.ZapretTray.Installed == "0.4.0" &&
                ct.State.Updates.ZapretTray.Latest == "0.4.0" && ct.State.Updates.ZapretTray.Error == "" && !ct.State.Updates.ZapretTray.InstallInNextStep &&
                ct.State.Updates.ZapretTray.Message == string.Format(Strings.UpdateTrayRowUpdatedFormat, "0.3.0", "0.4.0") && !ct.State.IsBusy,
                ct.State.Updates.ZapretTray.Message);

            su.InstallHandler = delegate
            {
                TrayInstallResult x = new TrayInstallResult();
                x.Kind = TrayInstallKind.Error;
                x.Error = "SHA-256 не совпадает";
                return x;
            };
            Check("s3 tray install error op", ht.RunOp(delegate { return ct.TryCheckTrayUpdate(); }));
            Check("s3 tray install error outcome", ht.LastOutcome.IsError && !ht.LastOutcome.IsHandoff && ht.LastOutcome.Title == Strings.UpdateTrayErrorTitle &&
                ht.LastOutcome.Message == "SHA-256 не совпадает" && handoffEvents == 1, ht.LastOutcome.Title + "|" + ht.LastOutcome.Message);
            Check("s3 tray install error row", ct.State.Updates.ZapretTray.State == UpdateState.Error && ct.State.Updates.ZapretTray.Error == "SHA-256 не совпадает" &&
                ct.State.Updates.ZapretTray.InstallInNextStep && su.InChainFlags.Count == 2 && !su.InChainFlags[1], ct.State.Updates.ZapretTray.State.ToString());

            su.InstallHandler = delegate
            {
                TrayInstallResult x = new TrayInstallResult();
                x.Kind = TrayInstallKind.RolledBack;
                x.Error = "новый процесс не подал сигнал готовности вовремя";
                x.Message = "Текущая версия восстановлена: 0.3.0";
                return x;
            };
            Check("s3 tray rolled back op", ht.RunOp(delegate { return ct.TryCheckTrayUpdate(); }));
            Check("s3 tray rolled back outcome", ht.LastOutcome.IsError && !ht.LastOutcome.IsHandoff && ht.LastOutcome.Title == Strings.UpdateTrayErrorTitle &&
                ht.LastOutcome.Message == "Текущая версия восстановлена: 0.3.0" && ct.State.Updates.ZapretTray.State == UpdateState.Error &&
                ct.State.Updates.ZapretTray.Error.Contains("сигнал готовности"), ht.LastOutcome.Message);

            su.InstallHandler = delegate
            {
                TrayInstallResult x = new TrayInstallResult();
                x.Kind = TrayInstallKind.Cancelled;
                x.Error = Strings.UpdateDownloadCancelled;
                return x;
            };
            Check("s3 tray cancelled op", ht.RunOp(delegate { return ct.TryCheckTrayUpdate(); }));
            Check("s3 tray cancelled outcome", ht.LastOutcome.IsSuccess && ht.LastOutcome.Title == Strings.UpdateTrayCancelledTitle &&
                ht.LastOutcome.Message == Strings.UpdateTrayCancelledMessage && ct.State.Updates.ZapretTray.State == UpdateState.UpdateAvailable &&
                ct.State.Updates.ZapretTray.InstallInNextStep, ht.LastOutcome.Title + "|" + ht.LastOutcome.Message);

            su.InstallHandler = delegate { throw new InvalidOperationException("tray boom"); };
            Check("s3 tray install throws op", ht.RunOp(delegate { return ct.TryCheckTrayUpdate(); }));
            Check("s3 tray install throws outcome", ht.LastOutcome.IsError && ht.LastOutcome.Title == Strings.UpdateTrayErrorTitle &&
                ht.LastOutcome.Message == "tray boom", ht.LastOutcome.Message);

            ct.TrayUpdateConfirmation = delegate { throw new InvalidOperationException("dialog failed"); };
            su.InstallHandler = delegate { throw new InvalidOperationException("must not be called"); };
            int installsBefore = su.InstallCalls;
            Check("s3 tray confirm throws op", ht.RunOp(delegate { return ct.TryCheckTrayUpdate(); }));
            Check("s3 tray confirm throws declined", ht.LastOutcome.IsSuccess && ht.LastOutcome.Title == Strings.UpdateTrayNoChangeTitle &&
                ht.LastOutcome.Message == Strings.UpdateTrayDeclinedMessage && su.InstallCalls == installsBefore, ht.LastOutcome.Title + "|" + ht.LastOutcome.Message);

            su.CheckHandler = delegate { return FakeSelfUpdateService.Error("HTTP 403"); };
            Check("s3 tray check error op", ht.RunOp(delegate { return ct.TryCheckTrayUpdate(); }));
            Check("s3 tray check error outcome", ht.LastOutcome.IsError && ht.LastOutcome.Title == Strings.UpdateTrayErrorTitle &&
                ht.LastOutcome.Message.Contains("HTTP 403") && ct.State.Updates.ZapretTray.State == UpdateState.Error &&
                ct.State.Updates.ZapretTray.Error == "HTTP 403", ht.LastOutcome.Message);

            su.CheckHandler = delegate { throw new InvalidOperationException("tray check boom"); };
            Check("s3 tray check throws op", ht.RunOp(delegate { return ct.TryCheckTrayUpdate(); }));
            Check("s3 tray check throws outcome", ht.LastOutcome.IsError && ht.LastOutcome.Title == Strings.UpdateTrayErrorTitle &&
                ht.LastOutcome.Message.Contains("tray check boom") && ct.State.Updates.ZapretTray.Error == "tray check boom", ht.LastOutcome.Message);

            su.CheckHandler = delegate { return null; };
            Check("s3 tray check null op", ht.RunOp(delegate { return ct.TryCheckTrayUpdate(); }));
            Check("s3 tray check null outcome", ht.LastOutcome.IsError && ht.LastOutcome.Title == Strings.UpdateTrayErrorTitle &&
                ht.LastOutcome.Message.Contains("нет результата") && ct.State.Updates.ZapretTray.Error == "нет результата", ht.LastOutcome.Message);

            // ---------- цепочка через контроллер
            Harness hc = new Harness(tmp, "s3-chain");
            hc.SaveSettings("general (ALT 2).bat");
            FakeFlowsealUpdateService cfs = new FakeFlowsealUpdateService();
            FakeSelfUpdateService csu = new FakeSelfUpdateService();
            hc.Flowseal = cfs;
            hc.SelfUpdate = csu;
            AppController cc = hc.MakeController();
            Check("s3 chain can run", cc.State.CanRunChain && cc.State.RunChainBlockedReason == "" && !cc.State.ChainRunning &&
                cc.State.ChainProgressText == "" && !cc.State.CanCancelChain && cc.State.CancelChainBlockedReason == Strings.ChainCancelNotAvailable);

            // Успешная цепочка: up-to-date -> проверки -> автоподбор не нужен -> запуск выбранного ALT.
            List<string> progressSeen = new List<string>();
            List<string> titlesSeen = new List<string>();
            cc.StateChanged += delegate
            {
                AppState st = cc.State;
                if (st != null && st.ChainRunning && !string.IsNullOrEmpty(st.ChainProgressText))
                {
                    lock (progressSeen)
                    {
                        if (!progressSeen.Contains(st.ChainProgressText)) progressSeen.Add(st.ChainProgressText);
                    }
                    lock (titlesSeen)
                    {
                        if (!titlesSeen.Contains(st.BusyTitle)) titlesSeen.Add(st.BusyTitle);
                    }
                }
            };
            string chainConfirmConfig = null;
            string startupConfirmPurpose = null;
            cc.ChainDiscordRestartConfirmation = delegate (string config) { chainConfirmConfig = config; return true; };
            cc.StartupDiscordRestartConfirmation = delegate (string purpose) { startupConfirmPurpose = purpose; return true; };
            hc.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                hc.Processes.Processes.Clear();
                hc.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 900));
                WriteLastChoiceFile(hc, "general (ALT 2).bat");
                return FakeEngineHost.Result(0);
            };
            Check("s3 chain run op", hc.RunOp(delegate { return cc.TryRunChain(); }));
            string chainSummary = string.Format(Strings.ChainSummaryFormat, Strings.ChainFlowsealNoChange, Strings.ChainTrayNoChange,
                string.Format(Strings.ChainAltFormat, "general (ALT 2).bat"), Strings.ChainDiscordOk, Strings.ChainYoutubeOk);
            Check("s3 chain outcome", hc.LastOutcome != null && hc.LastOutcome.Kind == OperationKind.Chain && hc.LastOutcome.IsSuccess &&
                !hc.LastOutcome.IsWarning && !hc.LastOutcome.IsError && !hc.LastOutcome.IsHandoff &&
                hc.LastOutcome.Title == Strings.ChainDoneTitle && hc.LastOutcome.Message == chainSummary,
                hc.LastOutcome == null ? "null" : hc.LastOutcome.Title + "|" + hc.LastOutcome.Message);
            Check("s3 chain progress strings", progressSeen.Contains(string.Format(Strings.ChainProgressFormat, 1, 4, Strings.ChainStepUpdates)) &&
                progressSeen.Contains(string.Format(Strings.ChainProgressFormat, 2, 4, Strings.ChainStepChecks)) &&
                progressSeen.Contains(string.Format(Strings.ChainProgressFormat, 3, 4, Strings.ChainStepAutoSelect)) &&
                progressSeen.Contains(string.Format(Strings.ChainProgressFormat, 4, 4, Strings.ChainStepLaunch)),
                string.Join("|", progressSeen.ToArray()));
            Check("s3 chain busy titles", titlesSeen.Contains(string.Format(Strings.OpChainStepFormat, 2, 4, Strings.ChainStepChecks)) &&
                titlesSeen.Contains(string.Format(Strings.OpChainStepFormat, 4, 4, Strings.ChainStepLaunch)),
                string.Join("|", titlesSeen.ToArray()));
            // 0.5.0: шаг 3 — StartupAutoFlow: сохранённый ALT запускается и проверяется там, шаг 4 не дублирует запуск/проверку.
            Check("s3 chain launch via startup flow", chainConfirmConfig == null && startupConfirmPurpose == null);
            Check("s3 chain engine launch", hc.Engine.Calls.Count == 1 &&
                JoinArgs(hc.Engine.Calls[0]) == JoinArgs(EngineCommands.LaunchAlt(hc.ZapretDir, "general (ALT 2).bat")), hc.Engine.Calls.Count.ToString());
            // Проба 1 — проверки шага 2, проба 2 — StartupAutoFlow на шаге 3; шаг 4 повторно не проверяет (SkipFinalProbe).
            Check("s3 chain probe once", hc.Probe.Calls == 2 && cfs.CheckCalls == 1 && cfs.InstallCalls == 0 && csu.CheckCalls == 1 && csu.InstallCalls == 0,
                "probe=" + hc.Probe.Calls);
            Check("s3 chain state after", !cc.State.IsBusy && !cc.State.ChainRunning && cc.State.ChainProgressText == "" && !cc.State.CanCancelChain &&
                cc.State.CanRunChain && cc.State.ChainSummary == chainSummary && cc.State.SelectedConfig == "general (ALT 2).bat", cc.State.ChainSummary);
            Check("s3 chain rows updated", cc.State.Updates != null && cc.State.Updates.Flowseal.State == UpdateState.UpToDate &&
                cc.State.Updates.Flowseal.Message == Strings.UpdatesFlowsealName + ": без изменений" && !cc.State.Updates.Flowseal.InstallInNextStep &&
                cc.State.Updates.Flowseal.Error == "" && cc.State.Updates.ZapretTray.State == UpdateState.UpToDate &&
                cc.State.Updates.ZapretTray.Message == Strings.UpdatesTrayName + ": без изменений" && !cc.State.Updates.ZapretTray.InstallInNextStep &&
                cc.State.Updates.ZapretTray.Error == "" && !cc.State.Updates.AnyUpdate,
                cc.State.Updates.Flowseal.Message + "|" + cc.State.Updates.ZapretTray.Message);
            bool chainCorrupt = true;
            AppSettings chainSettings = hc.Settings.Load(out chainCorrupt);
            Check("s3 chain settings saved", !chainCorrupt && chainSettings != null && chainSettings.SelectedConfig == "general (ALT 2).bat");
            ActiveRun chainActive = hc.Active.Load();
            Check("s3 chain active claimed", chainActive != null && chainActive.Config == "general (ALT 2).bat" && chainActive.Source == "manual" &&
                chainActive.Processes.Count == 1 && cc.State.ClaimedConfig == "general (ALT 2).bat" && cc.State.ClaimedSource == "manual" && cc.State.ConfigKnown,
                chainActive == null ? "no active" : chainActive.Config + "|" + chainActive.Source);
            Check("s3 chain probe state", cc.State.Probe != null && cc.State.Probe.Discord != null && !cc.State.ProbeStale);
            Check("s3 chain log", AppLogText(hc.LogDir).Contains(string.Format(Strings.ChainLastFormat, chainSummary)), AppLogText(hc.LogDir));

            // Автоподбор в цепочке: победитель из last-config.txt становится выбранным ALT и сохраняется в настройках.
            Harness hw = new Harness(tmp, "s3-chain-winner");
            hw.SaveSettings("general.bat");
            FakeFlowsealUpdateService wfs = new FakeFlowsealUpdateService();
            FakeSelfUpdateService wsu = new FakeSelfUpdateService();
            hw.Flowseal = wfs;
            hw.SelfUpdate = wsu;
            AppController cw = hw.MakeController();
            hw.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            hw.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                if (JoinArgs(args) == JoinArgs(EngineCommands.AutoSelect(hw.ZapretDir)))
                {
                    hw.Processes.Processes.Clear();
                    hw.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 701));
                    WriteLastChoiceFile(hw, "general (ALT 2).bat");
                    return FakeEngineHost.Result(0);
                }
                // Сохранённый general.bat не подтверждается — шаг 3 переходит к автоподбору.
                return FakeEngineHost.Result(9);
            };
            Check("s3 chain winner op", hw.RunOp(delegate { return cw.TryRunChain(); }));
            string winnerSummary = string.Format(Strings.ChainSummaryFormat, Strings.ChainFlowsealNoChange, Strings.ChainTrayNoChange,
                string.Format(Strings.ChainAutoSelectYoutubeOkFormat, "general (ALT 2).bat", 1, 3), Strings.ChainDiscordOk, Strings.ChainYoutubeOk);
            Check("s3 chain winner outcome", hw.LastOutcome.Kind == OperationKind.Chain && hw.LastOutcome.IsSuccess &&
                hw.LastOutcome.Title == Strings.ChainDoneTitle && hw.LastOutcome.Message == winnerSummary, hw.LastOutcome.Title + "|" + hw.LastOutcome.Message);
            bool winnerCorrupt = true;
            AppSettings winnerSettings = hw.Settings.Load(out winnerCorrupt);
            Check("s3 chain winner saved settings", !winnerCorrupt && winnerSettings != null && winnerSettings.SelectedConfig == "general (ALT 2).bat" &&
                cw.State.SelectedConfig == "general (ALT 2).bat", winnerSettings == null ? "no settings" : winnerSettings.SelectedConfig);
            ActiveRun winnerActive = hw.Active.Load();
            Check("s3 chain winner active auto", winnerActive != null && winnerActive.Config == "general (ALT 2).bat" && winnerActive.Source == "auto" &&
                cw.State.ClaimedConfig == "general (ALT 2).bat" && cw.State.ClaimedSource == "auto", winnerActive == null ? "no active" : winnerActive.Source);
            Check("s3 chain winner engine saved then auto", hw.Engine.Calls.Count == 2 &&
                JoinArgs(hw.Engine.Calls[0]) == JoinArgs(EngineCommands.LaunchAlt(hw.ZapretDir, "general.bat")) &&
                JoinArgs(hw.Engine.Calls[1]) == JoinArgs(EngineCommands.AutoSelect(hw.ZapretDir)) && hw.Probe.Calls == 3,
                hw.Engine.Calls.Count + "/probes=" + hw.Probe.Calls);

            // Цепочка с замечанием (ошибка проверки Flowseal) -> DoneWithWarnings.
            wfs.CheckHandler = delegate { return FakeFlowsealUpdateService.Error("HTTP 403"); };
            cw.StateChanged += delegate { };
            hw.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            hw.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                hw.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 702));
                return FakeEngineHost.Result(0);
            };
            cw.ChainDiscordRestartConfirmation = delegate { return true; };
            Check("s3 chain warning op", hw.RunOp(delegate { return cw.TryRunChain(); }));
            Check("s3 chain warning outcome", hw.LastOutcome.IsWarning && hw.LastOutcome.Title == Strings.ChainDoneWarningTitle &&
                !hw.LastOutcome.IsError && hw.LastOutcome.Message.Contains("без изменений (ошибка: HTTP 403)") &&
                hw.LastOutcome.Message.Contains("Диск" + "орд OK") == false && hw.LastOutcome.Message.Contains("Discord OK"),
                hw.LastOutcome.Title + "|" + hw.LastOutcome.Message);
            Check("s3 chain warning rows", cw.State.Updates.Flowseal.State == UpdateState.Error &&
                cw.State.Updates.Flowseal.Error == "без изменений (ошибка: HTTP 403)" &&
                cw.State.Updates.Flowseal.Message == Strings.UpdatesFlowsealName + ": без изменений (ошибка: HTTP 403)" &&
                cw.State.Updates.ZapretTray.State == UpdateState.UpToDate, cw.State.Updates.Flowseal.Message);

            // Цепочка: отказ установки Flowseal (RollbackFailed) -> Failed.
            wfs.CheckHandler = delegate { return FakeFlowsealUpdateService.Available("2.0.0", "2.4.0"); };
            cw.FlowsealUpdateConfirmation = delegate { return true; };
            wfs.InstallHandler = delegate
            {
                FlowsealInstallResult x = new FlowsealInstallResult();
                x.Kind = FlowsealInstallKind.RollbackFailed;
                x.Error = "swap failed";
                x.Message = "Не удалось полностью восстановить папку Flowseal. Бэкап: C:\\backup";
                return x;
            };
            int probesBefore = hw.Probe.Calls;
            Check("s3 chain failed op", hw.RunOp(delegate { return cw.TryRunChain(); }));
            Check("s3 chain failed outcome", hw.LastOutcome.IsError && hw.LastOutcome.Title == Strings.ChainFailedTitle &&
                hw.LastOutcome.Message.StartsWith("Не удалось полностью восстановить папку Flowseal. Бэкап: C:\\backup", StringComparison.Ordinal) &&
                hw.LastOutcome.Message.Contains("Flowseal: без изменений (ошибка: swap failed)") &&
                hw.Probe.Calls == probesBefore && !(new ChainStateStore(hw.LocalAppData)).Exists(),
                hw.LastOutcome.Title + "|" + hw.LastOutcome.Message);
            Check("s3 chain failed row", cw.State.Updates.Flowseal.State == UpdateState.Error);

            // Цепочка: self-update handoff -> IsHandoff + HandoffRequested + chain.json для --resume-chain.
            Harness hh = new Harness(tmp, "s3-chain-handoff");
            hh.SaveSettings("general (ALT 2).bat");
            FakeFlowsealUpdateService hfs = new FakeFlowsealUpdateService();
            FakeSelfUpdateService hsu = new FakeSelfUpdateService();
            hh.Flowseal = hfs;
            hh.SelfUpdate = hsu;
            AppController ch = hh.MakeController();
            hfs.CheckHandler = delegate { return FakeFlowsealUpdateService.UpToDate(); };
            hsu.CheckHandler = delegate { return FakeSelfUpdateService.Available("0.4.0"); };
            ch.TrayUpdateConfirmation = delegate { return true; };
            int chainHandoffs = 0;
            ManualResetEventSlim chainHandoffSignal = new ManualResetEventSlim(false);
            ch.HandoffRequested += delegate { chainHandoffs++; chainHandoffSignal.Set(); };
            hsu.InstallHandler = delegate (TrayUpdatePlan plan, bool inChain, Func<bool> cancel, Action beforeHandoff)
            {
                if (beforeHandoff != null) beforeHandoff();
                TrayInstallResult x = new TrayInstallResult();
                x.Kind = TrayInstallKind.HandedOff;
                x.OldVersion = AppInfo.Version;
                x.NewVersion = "0.4.0";
                x.Message = string.Format(Strings.UpdateTrayHandoffBalloonFormat, "0.4.0");
                return x;
            };
            DateTime beforeChain = DateTime.UtcNow.AddSeconds(-2);
            Check("s3 chain handoff op", hh.RunOp(delegate { return ch.TryRunChain(); }));
            Check("s3 chain handoff event", chainHandoffSignal.Wait(2000) && chainHandoffs == 1, "handoffs=" + chainHandoffs);
            Check("s3 chain handoff outcome", hh.LastOutcome != null && hh.LastOutcome.Kind == OperationKind.Chain && hh.LastOutcome.IsHandoff &&
                hh.LastOutcome.IsSuccess && hh.LastOutcome.Title == Strings.UpdateTrayUpdatedTitle &&
                hh.LastOutcome.Message == string.Format(Strings.UpdateTrayHandoffBalloonFormat, "0.4.0") && !ch.State.IsBusy &&
                !ch.State.ChainRunning && ch.State.ChainProgressText == "", hh.LastOutcome.Title + "|" + hh.LastOutcome.Message);
            Check("s3 chain handoff install in chain", hsu.InstallCalls == 1 && hsu.InChainFlags.Count == 1 && hsu.InChainFlags[0] &&
                hh.Engine.Calls.Count == 0 && hh.Probe.Calls == 0);
            ChainStateStore hhStore = new ChainStateStore(hh.LocalAppData);
            bool hhCorrupt = true;
            ChainState hhState = hhStore.Load(out hhCorrupt);
            Check("s3 chain handoff chain.json", hhStore.Exists() && !hhCorrupt && hhState != null && hhState.Schema == 1 &&
                hhState.NextStep == "checks" && hhState.SelfUpdateDone && hhState.StartedAtUtc >= beforeChain && hhState.StartedAtUtc <= DateTime.UtcNow.AddSeconds(2),
                hhState == null ? "null" : hhState.StartedAtUtc.ToString("o"));
            Check("s3 chain handoff rows", ch.State.Updates.ZapretTray.State == UpdateState.UpToDate && ch.State.Updates.ZapretTray.Installed == "0.4.0" &&
                ch.State.Updates.ZapretTray.Message == string.Format(Strings.UpdateTrayRowUpdatedFormat, AppInfo.Version, "0.4.0") &&
                ch.State.Updates.Flowseal.State == UpdateState.UpToDate && ch.State.ChainSummary.Contains("Zapret Tray: обновлён до 0.4.0"),
                ch.State.ChainSummary);

            // Продолжение --resume-chain: шаг 1 пропущен, обновления не проверяются, chain.json удаляется в конце.
            hfs.CheckCalls = 0;
            hsu.CheckCalls = 0;
            hh.Probe.Calls = 0;
            hh.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            hh.Engine.Handler = delegate (IList<string> args, Action<string> line)
            {
                hh.Processes.Processes.Clear();
                hh.Processes.Processes.Add(FakeProcessApi.Proc("winws2.exe", 903));
                WriteLastChoiceFile(hh, "general (ALT 2).bat");
                return FakeEngineHost.Result(0);
            };
            ch.ChainDiscordRestartConfirmation = delegate { return true; };
            Check("s3 chain resume op", hh.RunOp(delegate { return ch.TryRunChain(true); }));
            string resumeSummary = string.Format(Strings.ChainSummaryFormat, Strings.ChainFlowsealResumed,
                string.Format(Strings.ChainTrayResumedFormat, AppInfo.Version), string.Format(Strings.ChainAltFormat, "general (ALT 2).bat"),
                Strings.ChainDiscordOk, Strings.ChainYoutubeOk);
            Check("s3 chain resume outcome", hh.LastOutcome.Kind == OperationKind.Chain && hh.LastOutcome.IsSuccess &&
                !hh.LastOutcome.IsHandoff && hh.LastOutcome.Title == Strings.ChainDoneTitle && hh.LastOutcome.Message == resumeSummary,
                hh.LastOutcome.Title + "|" + hh.LastOutcome.Message);
            // Проба 1 — проверки шага 2, проба 2 — StartupAutoFlow на шаге 3; шаг 4 повторно не проверяет.
            Check("s3 chain resume skips updates", hfs.CheckCalls == 0 && hsu.CheckCalls == 0 && hsu.InstallCalls == 1 && hh.Probe.Calls == 2 &&
                hh.Engine.Calls.Count == 1 && JoinArgs(hh.Engine.Calls[0]) == JoinArgs(EngineCommands.LaunchAlt(hh.ZapretDir, "general (ALT 2).bat")),
                "fs=" + hfs.CheckCalls + " su=" + hsu.CheckCalls + " probe=" + hh.Probe.Calls);
            Check("s3 chain resume deletes chain.json", !hhStore.Exists());
            Check("s3 chain resume rows", ch.State.Updates.Flowseal.Message == Strings.UpdatesFlowsealName + ": " + Strings.ChainFlowsealResumed &&
                ch.State.Updates.ZapretTray.Message == Strings.UpdatesTrayName + ": " + string.Format(Strings.ChainTrayResumedFormat, AppInfo.Version),
                ch.State.Updates.Flowseal.Message + "|" + ch.State.Updates.ZapretTray.Message);

            // Отмена во время цепочки + блокировка действий.
            Harness hb = new Harness(tmp, "s3-chain-busy");
            hb.SaveSettings("general (ALT 2).bat");
            FakeFlowsealUpdateService bfs = new FakeFlowsealUpdateService();
            FakeSelfUpdateService bsu = new FakeSelfUpdateService();
            hb.Flowseal = bfs;
            hb.SelfUpdate = bsu;
            AppController cb = hb.MakeController();
            cb.FlowsealUpdateConfirmation = delegate { return false; };
            hb.Probe.Block = true;
            hb.Probe.Gate.Reset();
            hb.Probe.Entered.Reset();
            hb.Probe.Handler = delegate { return ProbeFixtures.Ok(); };
            hb.Completed.Reset();
            hb.LastOutcome = null;
            Check("s3 chain busy started", cb.TryRunChain());
            Check("s3 chain busy entered probe", hb.Probe.Entered.Wait(4000));
            string expectedProgress = string.Format(Strings.ChainProgressFormat, 2, 4, Strings.ChainStepChecks);
            Stopwatch busyWatch = Stopwatch.StartNew();
            while (busyWatch.ElapsedMilliseconds < 3000 && cb.State.ChainProgressText != expectedProgress) Thread.Sleep(5);
            Check("s3 chain busy state", cb.State.IsBusy && cb.State.BusyKind == OperationKind.Chain && cb.State.ChainRunning &&
                cb.State.ChainStep == 2 && cb.State.ChainProgressText == expectedProgress && cb.State.CanCancelChain &&
                cb.State.CancelChainBlockedReason == "" && !cb.State.CanRunChain && cb.State.RunChainBlockedReason == Strings.ChainDisabledReasonBusy &&
                !cb.State.CanCheckFlowseal && cb.State.CheckFlowsealBlockedReason == Strings.ReasonCheckFlowsealBusy &&
                !cb.State.CanCheckUpdates && cb.State.CheckUpdatesBlockedReason == Strings.ReasonCheckUpdatesBusy &&
                !cb.State.CanCheckTrayUpdate && cb.State.CheckTrayUpdateBlockedReason == Strings.ReasonCheckTrayBusy &&
                !cb.State.CanToggleAutostart && cb.State.AutostartBlockedReason == Strings.ReasonAutostartBusy &&
                !cb.State.CanStart && cb.State.StartBlockedReason == Strings.ReasonBusy &&
                !cb.State.CanProbe && cb.State.ProbeBlockedReason == Strings.ReasonProbeBusy &&
                !cb.State.CanExit && cb.State.ExitBlockedReason == Strings.ReasonBusy &&
                !cb.State.CanChooseFolder && cb.State.ChooseFolderBlockedReason == Strings.ReasonBusy,
                cb.State.ChainProgressText + "|" + cb.State.BusyKind + "|" + cb.State.RunChainBlockedReason);
            Check("s3 chain busy actions blocked", !cb.TrySetAutostart(true) && !cb.TryCheckFlowseal() && !cb.TryCheckTrayUpdate() &&
                !cb.TryRunChain() && !cb.TryRunChain(true) && !cb.TryProbe() && !cb.TryStartLaunchAlt() && !cb.TryStopBypass() &&
                !cb.TryAutoSelect() && !cb.TryRestartDiscord() && bfs.CheckCalls == 1 && bsu.CheckCalls == 1 && bfs.InstallCalls == 0 && bsu.InstallCalls == 0 &&
                hb.Engine.Calls.Count == 0,
                "fs=" + bfs.CheckCalls + " su=" + bsu.CheckCalls + " eng=" + hb.Engine.Calls.Count);
            Check("s3 chain cancel requested", cb.TryCancelChain());
            Check("s3 chain cancel pending state", cb.State.ChainRunning && cb.State.ChainCancelPending && cb.State.ChainProgressText == Strings.ChainCancelPending &&
                !cb.State.CanCancelChain && cb.State.CancelChainBlockedReason == Strings.ChainCancelPending && !cb.TryCancelChain(),
                cb.State.ChainProgressText + "|" + cb.State.CanCancelChain);
            hb.Probe.Block = false;
            hb.Probe.Gate.Set();
            Check("s3 chain cancel completed", hb.Completed.Wait(6000) && hb.WaitIdle());
            string cancelSummary = string.Format(Strings.ChainSummaryFormat, Strings.ChainFlowsealNoChange, Strings.ChainTrayNoChange,
                Strings.ChainAltNotNeeded, Strings.ChainDiscordOk, Strings.ChainYoutubeOk);
            Check("s3 chain cancel outcome", hb.LastOutcome != null && hb.LastOutcome.Kind == OperationKind.Chain && !hb.LastOutcome.IsError &&
                !hb.LastOutcome.IsWarning && !hb.LastOutcome.IsHandoff && hb.LastOutcome.Title == Strings.ChainCancelledTitle &&
                hb.LastOutcome.Message == string.Format(Strings.ChainCancelledMessageFormat, cancelSummary),
                hb.LastOutcome == null ? "null" : hb.LastOutcome.Title + "|" + hb.LastOutcome.Message);
            Check("s3 chain cancel state", !cb.State.IsBusy && !cb.State.ChainRunning && cb.State.ChainProgressText == "" && !cb.State.CanCancelChain &&
                cb.State.CanRunChain && cb.State.CanToggleAutostart && cb.State.CanCheckFlowseal && cb.State.CanCheckTrayUpdate &&
                hb.Engine.Calls.Count == 0 && !(new ChainStateStore(hb.LocalAppData)).Exists(), cb.State.ChainSummary);
            Check("s3 chain cancel log", AppLogText(hb.LogDir).Contains(Strings.ChainLogCancel), AppLogText(hb.LogDir));
        }

        // ================================================================ UI шага 3

        private static AppState UiState3()
        {
            AppState s = UiState();
            s.CanToggleAutostart = true;
            s.AutostartStatusText = Strings.AutostartStateDisabled;
            s.CanCheckFlowseal = true;
            s.CanCheckTrayUpdate = true;
            s.CanRunChain = true;
            s.CanCancelChain = false;
            s.CancelChainBlockedReason = Strings.ChainCancelNotAvailable;
            return s;
        }

        private static void TestUiStep3(string tmp)
        {
            using (Icon appIcon = IconFactory.CreateAppIcon(32))
            {
                StatusForm form = new StatusForm(appIcon, 1.0f, 1.0f);
                try
                {
                    // Показываем форму за пределами экрана: Control.Visible детей действует только у показанной формы.
                    form.StartPosition = FormStartPosition.Manual;
                    form.Location = new Point(-32000, -32000);
                    form.Show();
                    // --- Tab order, aliases and labels.
                    EqInt("ui3 tab flowseal", 10, form.CheckUpdatesButton.TabIndex);
                    EqInt("ui3 tab close", 11, form.CloseButton.TabIndex);
                    EqInt("ui3 tab tray", 12, form.CheckTrayUpdateButton.TabIndex);
                    EqInt("ui3 tab chain", 13, form.RunChainButton.TabIndex);
                    EqInt("ui3 tab autostart", 14, form.AutostartCheck.TabIndex);
                    EqInt("ui3 tab autoconnect", 15, form.AutoConnectCheck.TabIndex);
                    EqInt("ui3 tab cancel chain", 16, form.CancelChainButton.TabIndex);
                    EqInt("ui3 tab repair autostart", 17, form.RepairAutostartButton.TabIndex);
                    Check("ui3 flowseal alias", ReferenceEquals(form.CheckFlowsealButton, form.CheckUpdatesButton));
                    Check("ui3 autostart alias", ReferenceEquals(form.AutostartCheckBox, form.AutostartCheck));
                    Check("ui3 autoconnect alias", ReferenceEquals(form.AutoConnectCheckBox, form.AutoConnectCheck));
                    Eq("ui3 flowseal button text", Strings.ButtonCheckFlowseal, form.CheckFlowsealButton.Text);
                    Eq("ui3 tray button text", Strings.ButtonCheckTrayUpdate, form.CheckTrayUpdateButton.Text);
                    Eq("ui3 chain button text", Strings.ButtonRunChain, form.RunChainButton.Text);
                    Eq("ui3 cancel chain text", Strings.ButtonCancelChain, form.CancelChainButton.Text);
                    Eq("ui3 autostart text", Strings.AutostartCheckBox, form.AutostartCheck.Text);
                    Eq("ui3 autoconnect text", Strings.AutoConnectCheckBox, form.AutoConnectCheck.Text);
                    Check("ui3 autoconnect wrap", form.AutoConnectCheck.WrapText);
                    Eq("ui3 repair text", Strings.AutostartRepairButton, form.RepairAutostartButton.Text);
                    Eq("ui3 autostart checkbox back", Theme.CardBackground.ToArgb(), form.AutostartCheck.BackColor.ToArgb());
                    Eq("ui3 autoconnect checkbox back", Theme.CardBackground.ToArgb(), form.AutoConnectCheck.BackColor.ToArgb());
                    Check("ui3 initial hidden widgets", !form.ChainProgressVisible && !form.CancelChainButton.Visible && !form.RepairAutostartButton.Visible &&
                        form.ChainProgressText == "", form.ChainProgressText);

                    // --- Autostart disabled (default) + updates up to date.
                    AppState st = UiState3();
                    st.Updates = FakeUpdateCheckService.UpToDate();
                    StatusEvaluator.Evaluate(st);
                    form.Bind(st);
                    Check("ui3 autostart disabled", !form.AutostartCheck.Checked && form.AutostartCheck.Enabled && form.AutostartCheck.Hint == "" &&
                        form.AutoConnectCheck.Checked && form.AutoConnectCheck.Enabled && form.AutoConnectCheck.Hint == "" &&
                        form.AutostartStatusText == Strings.AutostartStateDisabled && !form.RepairAutostartButton.Visible &&
                        form.RepairAutostartButton.Enabled, form.AutostartStatusText + "|" + form.AutostartCheck.Hint);
                    Check("ui3 enabled buttons", form.CheckFlowsealButton.Enabled && form.CheckTrayUpdateButton.Enabled && form.RunChainButton.Enabled &&
                        form.CheckUpdatesButton.Hint == "" && form.CheckTrayUpdateButton.Hint == "" && form.RunChainButton.Hint == "" &&
                        !form.CancelChainButton.Visible && !form.ChainProgressVisible && form.ChainProgressText == "");
                    Check("ui3 uptodate rows", form.UpdatesFlowsealText == FakeUpdateCheckService.UpToDate().Flowseal.Message &&
                        form.UpdatesTrayText == FakeUpdateCheckService.UpToDate().ZapretTray.Message && form.UpdatesHintText == "",
                        form.UpdatesFlowsealText + "|" + form.UpdatesTrayText + "|" + form.UpdatesHintText);
                    Check("ui3 accessible disabled autostart", AllButtonsHaveAccessibleName(form) && !string.IsNullOrEmpty(form.AutostartCheck.AccessibleName) &&
                        !string.IsNullOrEmpty(form.AutoConnectCheck.AccessibleName) &&
                        !string.IsNullOrEmpty(form.CheckFlowsealButton.AccessibleName) && !string.IsNullOrEmpty(form.CheckTrayUpdateButton.AccessibleName) &&
                        !string.IsNullOrEmpty(form.RunChainButton.AccessibleName) && !string.IsNullOrEmpty(form.CancelChainButton.AccessibleName) &&
                        !string.IsNullOrEmpty(form.RepairAutostartButton.AccessibleName));

                    // --- Autostart enabled.
                    AppState on = UiState3();
                    on.AutostartEnabled = true;
                    on.AutostartStatusText = Strings.AutostartStateEnabled;
                    on.Updates = FakeUpdateCheckService.UpToDate();
                    StatusEvaluator.Evaluate(on);
                    form.Bind(on);
                    Check("ui3 autostart enabled", form.AutostartCheck.Checked && form.AutostartCheck.Enabled && form.AutostartCheck.Hint == "" &&
                        form.AutostartStatusText == Strings.AutostartStateEnabled && !form.RepairAutostartButton.Visible, form.AutostartStatusText);

                    // --- Other exe path in the scheduled task.
                    AppState other = UiState3();
                    other.AutostartOtherPath = true;
                    other.AutostartStatusText = string.Format(Strings.AutostartStateOtherPathFormat, "D:\\Old\\ZapretTray.exe");
                    other.Updates = FakeUpdateCheckService.UpToDate();
                    StatusEvaluator.Evaluate(other);
                    form.Bind(other);
                    Check("ui3 autostart other path", !form.AutostartCheck.Checked && form.RepairAutostartButton.Visible && form.RepairAutostartButton.Enabled &&
                        form.RepairAutostartButton.Hint == Strings.AutostartRepairHint && form.AutostartStatusText == other.AutostartStatusText,
                        form.AutostartStatusText + "|" + form.RepairAutostartButton.Hint);

                    // --- Autostart status unknown.
                    AppState unknown = UiState3();
                    unknown.AutostartUnknown = true;
                    unknown.AutostartStatusText = string.Format(Strings.AutostartUnknownFormat, Strings.AutostartSchedulerUnavailable);
                    unknown.Updates = FakeUpdateCheckService.UpToDate();
                    StatusEvaluator.Evaluate(unknown);
                    form.Bind(unknown);
                    Check("ui3 autostart unknown", form.AutostartStatusText == "Не удалось определить автозапуск: планировщик задач недоступен" &&
                        !form.AutostartCheck.Checked && form.AutostartCheck.Enabled && !form.RepairAutostartButton.Visible, form.AutostartStatusText);

                    // --- Autostart toggle blocked by a busy operation.
                    AppState busyAuto = UiState3();
                    busyAuto.CanToggleAutostart = false;
                    busyAuto.AutostartBlockedReason = Strings.ReasonAutostartBusy;
                    busyAuto.Updates = FakeUpdateCheckService.UpToDate();
                    StatusEvaluator.Evaluate(busyAuto);
                    form.Bind(busyAuto);
                    Check("ui3 autostart busy", !form.AutostartCheck.Enabled && form.AutostartCheck.Hint == Strings.ReasonAutostartBusy &&
                        !form.AutoConnectCheck.Enabled && form.AutoConnectCheck.Hint == Strings.ReasonAutostartBusy &&
                        form.AutostartCheck.AccessibleDescription == Strings.ReasonAutostartBusy && !form.RepairAutostartButton.Enabled &&
                        form.RepairAutostartButton.Hint == Strings.ReasonAutostartBusy, form.AutostartCheck.Hint);

                    // --- 0.6.0: автоподключение при старте, уведомление о миграции и ошибка schtasks.
                    AppState launch = UiState3();
                    launch.AutoConnectOnStart = false;
                    launch.LaunchNotice = Strings.LaunchMigrationNotice + " " + Strings.LaunchTaskCreatedSuffix;
                    launch.Updates = FakeUpdateCheckService.UpToDate();
                    StatusEvaluator.Evaluate(launch);
                    form.Bind(launch);
                    Check("ui3 autoconnect off and notice", !form.AutoConnectCheck.Checked && form.AutoConnectCheck.Enabled &&
                        form.LaunchNoticeText == Strings.LaunchMigrationNotice + " " + Strings.LaunchTaskCreatedSuffix,
                        form.LaunchNoticeText);
                    AppState launchErr = UiState3();
                    launchErr.AutostartErrorText = "Access is denied.";
                    launchErr.AutostartStatusText = Strings.AutostartStateDisabled;
                    launchErr.Updates = FakeUpdateCheckService.UpToDate();
                    StatusEvaluator.Evaluate(launchErr);
                    form.Bind(launchErr);
                    Check("ui3 autostart error text shown", !form.AutostartCheck.Checked && form.AutostartStatusText == "Access is denied." &&
                        form.AutostartStatusText.Contains("Access is denied."), form.AutostartStatusText);

                    // --- Updates available: hint and tooltip on the Flowseal button.
                    AppState upd = UiState3();
                    upd.Updates = FakeUpdateCheckService.WithUpdate();
                    StatusEvaluator.Evaluate(upd);
                    form.Bind(upd);
                    Check("ui3 update hint", form.UpdatesHintText == Strings.HintUpdateInstallNextStep &&
                        form.CheckFlowsealButton.Hint == Strings.HintUpdateInstallNextStep &&
                        form.AutoSelectButton.Hint == Strings.HintAutoSelect && form.ProbeButton.Hint == "",
                        form.UpdatesHintText + "|" + form.CheckFlowsealButton.Hint);
                    Eq("ui3 update flowseal row", "Flowseal: 2.0.0 → доступна 2.1.0", form.UpdatesFlowsealText);

                    // --- Legacy fallback: CanCheckUpdates without CanCheckFlowseal still enables the button.
                    AppState legacy = UiState3();
                    legacy.CanCheckFlowseal = false;
                    legacy.CheckFlowsealBlockedReason = "";
                    legacy.CanCheckUpdates = true;
                    legacy.Updates = FakeUpdateCheckService.UpToDate();
                    form.Bind(legacy);
                    Check("ui3 legacy check flag enables flowseal button", form.CheckFlowsealButton.Enabled && form.CheckFlowsealButton.Hint == "" &&
                        form.UpdatesHintText == "" && !form.RepairAutostartButton.Visible, form.CheckFlowsealButton.Hint);

                    // --- Busy chain: all actions blocked with reasons; step progress and cancel visible.
                    AppState chain = UiState3();
                    chain.IsBusy = true;
                    chain.BusyKind = OperationKind.Chain;
                    chain.BusyTitle = "Цепочка: шаг 2/4: Проверки Discord и YouTube";
                    chain.CanStart = false; chain.StartBlockedReason = Strings.ReasonBusy;
                    chain.CanStop = false; chain.StopBlockedReason = Strings.ReasonBusy;
                    chain.CanAutoSelect = false; chain.AutoSelectBlockedReason = Strings.ReasonBusy;
                    chain.CanProbe = false; chain.ProbeBlockedReason = Strings.ReasonProbeBusy;
                    chain.CanCheckUpdates = false; chain.CheckUpdatesBlockedReason = Strings.ReasonCheckUpdatesBusy;
                    chain.CanToggleAutostart = false; chain.AutostartBlockedReason = Strings.ReasonAutostartBusy;
                    chain.CanCheckFlowseal = false; chain.CheckFlowsealBlockedReason = Strings.ReasonCheckFlowsealBusy;
                    chain.CanCheckTrayUpdate = false; chain.CheckTrayUpdateBlockedReason = Strings.ReasonCheckTrayBusy;
                    chain.CanRunChain = false; chain.RunChainBlockedReason = Strings.ChainDisabledReasonBusy;
                    chain.ChainRunning = true;
                    chain.ChainStep = 2;
                    chain.ChainProgressText = string.Format(Strings.ChainProgressFormat, 2, 4, Strings.ChainStepChecks);
                    chain.CanCancelChain = true;
                    chain.CancelChainBlockedReason = "";
                    chain.Updates = FakeUpdateCheckService.UpToDate();
                    StatusEvaluator.Evaluate(chain);
                    form.Bind(chain);
                    Check("ui3 chain progress visible", form.ChainProgressVisible && form.ChainProgressText == string.Format(Strings.ChainProgressFormat, 2, 4, Strings.ChainStepChecks) &&
                        form.ChainProgressText.StartsWith("Шаг 2/4: "), form.ChainProgressText);
                    Check("ui3 chain cancel visible enabled", form.CancelChainButton.Visible && form.CancelChainButton.Enabled && form.CancelChainButton.Hint == "");
                    Check("ui3 chain buttons disabled with reasons",
                        !form.CheckFlowsealButton.Enabled && form.CheckFlowsealButton.Hint == Strings.ReasonCheckFlowsealBusy &&
                        !form.CheckTrayUpdateButton.Enabled && form.CheckTrayUpdateButton.Hint == Strings.ReasonCheckTrayBusy &&
                        !form.RunChainButton.Enabled && form.RunChainButton.Hint == Strings.ChainDisabledReasonBusy &&
                        !form.AutostartCheck.Enabled && form.AutostartCheck.Hint == Strings.ReasonAutostartBusy &&
                        !form.AutoConnectCheck.Enabled && form.AutoConnectCheck.Hint == Strings.ReasonAutostartBusy &&
                        !form.RepairAutostartButton.Enabled && form.RepairAutostartButton.Hint == Strings.ReasonAutostartBusy &&
                        !form.StartButton.Enabled && !form.StopButton.Enabled && !form.AutoSelectButton.Enabled && !form.ProbeButton.Enabled,
                        form.CheckFlowsealButton.Hint + "|" + form.CheckTrayUpdateButton.Hint + "|" + form.RunChainButton.Hint);
                    Check("ui3 chain progress accessible", AllButtonsHaveAccessibleName(form));

                    // --- Cancel pending.
                    chain.ChainProgressText = Strings.ChainCancelPending;
                    chain.ChainCancelPending = true;
                    chain.CanCancelChain = false;
                    chain.CancelChainBlockedReason = Strings.ChainCancelPending;
                    form.Bind(chain);
                    Check("ui3 chain cancel pending", form.ChainProgressVisible && form.ChainProgressText == Strings.ChainCancelPending &&
                        form.CancelChainButton.Visible && !form.CancelChainButton.Enabled && form.CancelChainButton.Hint == Strings.ChainCancelPending,
                        form.ChainProgressText + "|" + form.CancelChainButton.Hint);

                    // --- After the chain finishes: progress and cancel hidden again.
                    form.Bind(upd);
                    Check("ui3 chain widgets hidden after finish", !form.ChainProgressVisible && !form.CancelChainButton.Visible && form.ChainProgressText == "" &&
                        form.RunChainButton.Enabled && form.CheckFlowsealButton.Enabled && form.CheckTrayUpdateButton.Enabled && form.AutostartCheck.Enabled &&
                        form.CheckFlowsealButton.Hint == Strings.HintUpdateInstallNextStep, form.ChainProgressText);
                }
                finally
                {
                    form.Hide();
                    form.Dispose();
                }

                // --- Events.
                StatusForm events = new StatusForm(appIcon, 1.0f, 1.0f);
                try
                {
                    int flow = 0, legacyUpdates = 0, tray = 0, chain = 0, cancel = 0, repair = 0, toggles = 0, autoToggles = 0;
                    bool lastToggle = true, lastAutoToggle = true;
                    List<bool> toggleValues = new List<bool>();
                    List<bool> autoToggleValues = new List<bool>();
                    events.CheckFlowsealRequested += delegate { flow++; };
                    events.CheckUpdatesRequested += delegate { legacyUpdates++; };
                    events.CheckTrayUpdateRequested += delegate { tray++; };
                    events.RunChainRequested += delegate { chain++; };
                    events.CancelChainRequested += delegate { cancel++; };
                    events.RepairAutostartRequested += delegate { repair++; };
                    events.AutostartToggleRequested = delegate (bool value) { toggles++; lastToggle = value; toggleValues.Add(value); };
                    events.AutoConnectToggleRequested = delegate (bool value) { autoToggles++; lastAutoToggle = value; autoToggleValues.Add(value); };
                    AppState st = UiState3();
                    st.AutostartOtherPath = true;
                    st.AutostartStatusText = string.Format(Strings.AutostartStateOtherPathFormat, "D:\\Old\\ZapretTray.exe");
                    st.Updates = FakeUpdateCheckService.UpToDate();
                    StatusEvaluator.Evaluate(st);
                    events.Bind(st);
                    ClickFlatButton(events.CheckFlowsealButton);
                    ClickFlatButton(events.CheckTrayUpdateButton);
                    ClickFlatButton(events.RunChainButton);
                    ClickFlatButton(events.RepairAutostartButton);
                    Check("ui3 events fire", flow == 1 && legacyUpdates == 1 && tray == 1 && chain == 1 && repair == 1 && cancel == 0,
                        flow + "," + legacyUpdates + "," + tray + "," + chain + "," + repair + "," + cancel);

                    AppState running = UiState3();
                    running.IsBusy = true;
                    running.BusyKind = OperationKind.Chain;
                    running.ChainRunning = true;
                    running.ChainStep = 1;
                    running.ChainProgressText = string.Format(Strings.ChainProgressFormat, 1, 4, Strings.ChainStepUpdates);
                    running.CanCancelChain = true;
                    running.Updates = FakeUpdateCheckService.UpToDate();
                    events.Bind(running);
                    ClickFlatButton(events.CancelChainButton);
                    Check("ui3 cancel fires when chain running", cancel == 1, cancel.ToString());

                    AppState off = UiState3();
                    off.Updates = FakeUpdateCheckService.UpToDate();
                    events.Bind(off);
                    events.AutostartCheck.Checked = true;
                    events.AutostartCheck.Checked = false;
                    Check("ui3 autostart toggle events", toggles == 2 && toggleValues.Count == 2 && toggleValues[0] && !toggleValues[1] &&
                        !lastToggle && !events.AutostartCheck.Checked, toggles + "|" + lastToggle);
                    events.AutoConnectCheck.Checked = false;
                    events.AutoConnectCheck.Checked = true;
                    Check("ui3 autoconnect toggle events", autoToggles == 2 && autoToggleValues.Count == 2 && !autoToggleValues[0] && autoToggleValues[1] &&
                        lastAutoToggle && events.AutoConnectCheck.Checked, autoToggles + "|" + lastAutoToggle);
                }
                finally
                {
                    events.Dispose();
                }

                // --- 150% DPI layout.
                // 2026-12-23: on GitHub hosted windows-latest (1024x768) the 1.5x form is clamped by
                // SystemInformation.MaxWindowTrackSize (1044x788); then width/height stop at the track
                // limit and ContentHeight/MinimumSize still grow, so assert the clamp explicitly.
                StatusForm normal = new StatusForm(appIcon, 1.0f, 1.0f);
                StatusForm big = new StatusForm(appIcon, 1.5f, 1.5f);
                try
                {
                    AppState ds = UiState3();
                    ds.AutostartEnabled = true;
                    ds.AutostartStatusText = Strings.AutostartStateEnabled;
                    ds.Updates = FakeUpdateCheckService.UpToDate();
                    normal.Bind(ds);
                    big.Bind(ds);
                    Size maxTrack = SystemInformation.MaxWindowTrackSize;
                    bool widthClamped = big.Width >= maxTrack.Width;
                    bool heightClamped = big.Height >= maxTrack.Height;
                    bool widthOk = widthClamped ? big.Width == maxTrack.Width : big.Width > normal.Width;
                    bool heightOk = heightClamped ? big.Height == maxTrack.Height : big.Height > normal.Height;
                    Check("ui3 dpi 150 larger", widthOk && heightOk &&
                        big.ContentHeight > normal.ContentHeight &&
                        big.MinimumSize.Width > normal.MinimumSize.Width && big.MinimumSize.Height > normal.MinimumSize.Height &&
                        big.Width >= normal.Width && big.Height >= normal.Height,
                        big.Width + "x" + big.Height + " / " + big.ContentHeight + " vs " + normal.Width + "x" + normal.Height + " / " + normal.ContentHeight +
                        " max=" + maxTrack.Width + "x" + maxTrack.Height + " clamped=" + widthClamped + "/" + heightClamped);
                    Check("ui3 dpi 150 state intact", big.VisibleCheckRowCount == 8 && big.AutostartCheck.Checked &&
                        big.AutostartStatusText == Strings.AutostartStateEnabled && big.UpdatesFlowsealText == normal.UpdatesFlowsealText &&
                        big.BannerTitleText == normal.BannerTitleText && AllButtonsHaveAccessibleName(big), big.AutostartStatusText);
                }
                finally
                {
                    normal.Dispose();
                    big.Dispose();
                }

                // --- UpdateDialog: Flowseal plan.
                FlowsealUpdatePlan fp = new FlowsealUpdatePlan();
                fp.Kind = FlowsealPlanKind.UpdateAvailable;
                fp.InstalledVersion = "2.0.0";
                fp.LatestVersion = "2.4.0";
                fp.AssetName = "Flowseal-2.4.0.zip";
                fp.Size = 1795254;
                fp.SourceUrl = "https://github.com/Flowseal/zapret-discord-youtube/releases/tag/v2.4.0";
                fp.DownloadUrl = "https://github.com/Flowseal/zapret-discord-youtube/releases/download/v2.4.0/Flowseal-2.4.0.zip";
                fp.Digest = "sha256:" + new string('a', 64);
                using (UpdateDialog d = UpdateDialog.ForFlowseal(fp, appIcon, 1.0f))
                {
                    Check("ui3 dialog flowseal title", d.Text == Strings.DialogFlowsealUpdateTitle && d.HeaderText == Strings.DialogFlowsealHeader,
                        d.Text + "|" + d.HeaderText);
                    Check("ui3 dialog flowseal buttons", d.YesButton.Text == Strings.DialogButtonYes && d.NoButton.Text == Strings.DialogButtonNo &&
                        d.YesButton.DialogResult == DialogResult.Yes && d.NoButton.DialogResult == DialogResult.No &&
                        ReferenceEquals(d.AcceptButton, d.NoButton) && ReferenceEquals(d.CancelButton, d.NoButton) && d.DialogResult == DialogResult.No,
                        d.YesButton.Text + "|" + d.NoButton.Text + "|" + d.DialogResult);
                    EqInt("ui3 dialog flowseal yes tab", 0, d.YesButton.TabIndex);
                    EqInt("ui3 dialog flowseal no tab", 1, d.NoButton.TabIndex);
                    Check("ui3 dialog flowseal no default style", d.NoButton.StyleKind == FlatButtonStyle.Primary && d.YesButton.StyleKind == FlatButtonStyle.Secondary);
                    Eq("ui3 dialog flowseal plan", Strings.DialogFlowsealPlan, d.PlanText);
                    Check("ui3 dialog flowseal captions", AnyControlTextContains(d, Strings.DialogLabelCurrent) && AnyControlTextContains(d, Strings.DialogLabelNew) &&
                        AnyControlTextContains(d, Strings.DialogLabelFile) && AnyControlTextContains(d, Strings.DialogLabelSize) &&
                        AnyControlTextContains(d, Strings.DialogLabelSource) && AnyControlTextContains(d, Strings.DialogLabelDigest) &&
                        AnyControlTextContains(d, Strings.DialogLabelPlan) && AnyControlTextContains(d, Strings.DialogDefaultNoHint));
                    Check("ui3 dialog flowseal values", AnyControlTextContains(d, "2.0.0") && AnyControlTextContains(d, "2.4.0") &&
                        AnyControlTextContains(d, "Flowseal-2.4.0.zip") && AnyControlTextContains(d, fp.SourceUrl) &&
                        AnyControlTextContains(d, fp.Digest) && AnyControlTextContains(d, UpdateDialog.FormatSize(fp.Size)),
                        d.HeaderText + "|" + d.PlanText);
                    Check("ui3 dialog flowseal accessible", AllButtonsHaveAccessibleName(d) && d.BackColor == Theme.PageBackground);
                }
                using (UpdateDialog d = UpdateDialog.ForFlowseal(null, appIcon, 1.0f))
                {
                    Check("ui3 dialog flowseal null plan", d.HeaderText == Strings.DialogFlowsealHeader && d.PlanText == Strings.DialogFlowsealPlan &&
                        AnyControlTextContains(d, Strings.ValueNone) && AnyControlTextContains(d, Strings.UpdateSizeUnknown),
                        d.HeaderText + "|" + d.PlanText);
                }

                // --- UpdateDialog: self-update plan.
                TrayUpdatePlan tp = FakeSelfUpdateService.Available("0.4.0");
                tp.Digest = "sha256:" + new string('c', 64);
                tp.Size = 640512;
                tp.SourceUrl = "https://github.com/TestSoulja/zapret-tray/releases/tag/v0.4.0";
                using (UpdateDialog d = UpdateDialog.ForSelfUpdate(tp, appIcon, 1.0f))
                {
                    Check("ui3 dialog tray title", d.Text == Strings.DialogSelfUpdateTitle && d.HeaderText == Strings.DialogSelfUpdateHeader,
                        d.Text + "|" + d.HeaderText);
                    Check("ui3 dialog tray buttons", d.YesButton.Text == Strings.DialogButtonYes && d.NoButton.Text == Strings.DialogButtonNo &&
                        ReferenceEquals(d.AcceptButton, d.NoButton) && ReferenceEquals(d.CancelButton, d.NoButton) && d.DialogResult == DialogResult.No);
                    Eq("ui3 dialog tray plan", Strings.DialogSelfUpdatePlan, d.PlanText);
                    Check("ui3 dialog tray values", AnyControlTextContains(d, AppInfo.Version) && AnyControlTextContains(d, "0.4.0") &&
                        AnyControlTextContains(d, "ZapretTray.exe") && AnyControlTextContains(d, tp.SourceUrl) &&
                        AnyControlTextContains(d, tp.Digest) && AnyControlTextContains(d, UpdateDialog.FormatSize(tp.Size)) &&
                        AnyControlTextContains(d, Strings.DialogDefaultNoHint), d.HeaderText + "|" + d.PlanText);
                    Check("ui3 dialog tray accessible", AllButtonsHaveAccessibleName(d));
                }
                using (UpdateDialog d = UpdateDialog.ForSelfUpdate(null, appIcon, 1.0f))
                {
                    Check("ui3 dialog tray null plan", d.HeaderText == Strings.DialogSelfUpdateHeader && d.PlanText == Strings.DialogSelfUpdatePlan &&
                        AnyControlTextContains(d, Strings.UpdateSizeUnknown) && AnyControlTextContains(d, SelfUpdateService.ChecksumsAssetName),
                        d.HeaderText + "|" + d.PlanText);
                }

                // --- FormatSize.
                Eq("ui3 format size zero", Strings.UpdateSizeUnknown, UpdateDialog.FormatSize(0));
                Eq("ui3 format size negative", Strings.UpdateSizeUnknown, UpdateDialog.FormatSize(-1));
                string bytesText = UpdateDialog.FormatSize(512);
                Check("ui3 format size bytes", bytesText == string.Format(CultureInfo.CurrentCulture, Strings.UpdateSizeBytesFormat, 512) && bytesText.Contains("512") && bytesText.EndsWith("Б"),
                    bytesText);
                string mbText = UpdateDialog.FormatSize(1795254);
                Check("ui3 format size mb", mbText == string.Format(CultureInfo.CurrentCulture, Strings.UpdateSizeFormat, 1795254 / 1048576.0, 1795254) && mbText.Contains("МБ"),
                    mbText);

                // --- DPI 150% dialog and custom constructor.
                using (UpdateDialog small = UpdateDialog.ForFlowseal(fp, appIcon, 1.0f))
                using (UpdateDialog bigDialog = UpdateDialog.ForFlowseal(fp, appIcon, 1.5f))
                {
                    Check("ui3 dialog dpi 150 larger", bigDialog.Width > small.Width && bigDialog.Height > small.Height &&
                        bigDialog.PlanText == small.PlanText && bigDialog.HeaderText == small.HeaderText,
                        bigDialog.Width + "x" + bigDialog.Height + " vs " + small.Width + "x" + small.Height);
                    Check("ui3 dialog dpi 150 accessible", AllButtonsHaveAccessibleName(bigDialog) && bigDialog.YesButton.Width > small.YesButton.Width);
                }
                using (UpdateDialog custom = new UpdateDialog(appIcon, "Заголовок", "Вопрос?", "1.0", "2.0", "file.zip", "1,0 МБ", "https://example.test/",
                    "sha256:abc", "План действий", 1.0f))
                {
                    Check("ui3 dialog custom ctor", custom.Text == "Заголовок" && custom.HeaderText == "Вопрос?" && custom.PlanText == "План действий" &&
                        AnyControlTextContains(custom, "1.0") && AnyControlTextContains(custom, "2.0") && AnyControlTextContains(custom, "file.zip") &&
                        AnyControlTextContains(custom, "https://example.test/") && AnyControlTextContains(custom, "sha256:abc"));
                    custom.Dispose();
                    custom.Dispose();
                }
            }
        }

        // ================================================================ простой 10 минут

        private static void TestIdle(string tmp)
        {
            Harness h = new Harness(tmp, "idle-10min");
            h.SaveSettings("general (ALT 2).bat");
            FakeFlowsealUpdateService fs = new FakeFlowsealUpdateService();
            FakeSelfUpdateService su = new FakeSelfUpdateService();
            FakeAutostartManager am = new FakeAutostartManager();
            am.ExePath = Path.Combine(h.Root, "app", "ZapretTray.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(am.ExePath));
            File.WriteAllText(am.ExePath, "exe");
            h.Flowseal = fs;
            h.SelfUpdate = su;
            h.Autostart = am;
            h.AutoRunProbe = false;
            AppController c = h.MakeController();
            Check("idle after init no update calls", fs.CheckCalls == 0 && fs.InstallCalls == 0 && su.CheckCalls == 0 && su.InstallCalls == 0 &&
                h.Updates.Calls == 0 && h.Engine.Calls.Count == 0 && h.Probe.Calls == 0 && !c.State.IsBusy && c.State.CanRunChain &&
                c.State.CanCheckFlowseal && c.State.CanCheckTrayUpdate && c.State.AutostartEnabled && c.State.AutoConnectOnStart,
                "fs=" + fs.CheckCalls + " su=" + su.CheckCalls + " upd=" + h.Updates.Calls + " probe=" + h.Probe.Calls);
            Check("idle startup autostart auto-created", am.StatusCalls >= 2 && am.EnableCalls == 1 && am.DisableCalls == 0 &&
                am.Tasks.Exists && am.Tasks.Arguments == "--chain", am.StatusCalls + "|" + am.EnableCalls + "|" + am.DisableCalls);

            // Штатный старт трея: таймер через 2 с вызывает только TryAutoProbeOnStartup (без обновлений/GitHub).
            Check("idle startup probe runs", c.TryAutoProbeOnStartup() && h.WaitIdle());
            Check("idle startup probe only", h.Probe.Calls == 1 && fs.CheckCalls == 0 && fs.InstallCalls == 0 && su.CheckCalls == 0 &&
                su.InstallCalls == 0 && h.Updates.Calls == 0 && h.Engine.Calls.Count == 0 && !c.State.IsBusy && h.AutoProbeCount == 0,
                "probe=" + h.Probe.Calls + " fs=" + fs.CheckCalls + " su=" + su.CheckCalls + " eng=" + h.Engine.Calls.Count);
            // Повторный вызов (как будто таймер сработал ещё раз) тоже не запускает обновления.
            c.TryAutoProbeOnStartup();
            h.WaitIdle();
            Check("idle second probe no updates", h.Probe.Calls == 2 && fs.CheckCalls == 0 && su.CheckCalls == 0 && h.Updates.Calls == 0 &&
                h.Engine.Calls.Count == 0, "probe=" + h.Probe.Calls);

            // 10 минут простоя: 600 тиков RefreshLight (раз в секунду), периодические RefreshBeforeMenu/RefreshNow/RefreshConfigs/TickBusy.
            for (int i = 0; i < 600; i++)
            {
                c.RefreshLight();
                if (i % 30 == 0) c.RefreshBeforeMenu();
                if (i % 60 == 0) c.RefreshNow();
                if (i % 100 == 0)
                {
                    c.TickBusy();
                    c.RefreshConfigs();
                }
            }
            Check("idle 10 min no github or update calls", fs.CheckCalls == 0 && fs.InstallCalls == 0 && su.CheckCalls == 0 && su.InstallCalls == 0 &&
                h.Updates.Calls == 0 && h.Engine.Calls.Count == 0 && h.Probe.Calls == 2 && !c.State.IsBusy && !c.State.ChainRunning &&
                c.State.ChainSummary == "" && c.State.ChainProgressText == "" && c.State.Updates == null &&
                c.State.CanRunChain && c.State.CanCheckFlowseal && c.State.CanCheckTrayUpdate,
                "fs=" + fs.CheckCalls + " su=" + su.CheckCalls + " upd=" + h.Updates.Calls + " eng=" + h.Engine.Calls.Count +
                " updates=" + (c.State.Updates == null ? "null" : "set"));
            Check("idle 10 min autostart untouched", am.EnableCalls == 1 && am.DisableCalls == 0 && am.Tasks.Exists && am.StatusCalls > 1,
                am.StatusCalls + "|" + am.EnableCalls + "|" + am.DisableCalls);
            Check("idle 10 min no child processes or temporary files", h.Engine.Calls.Count == 0 && !new ChainStateStore(h.LocalAppData).Exists() &&
                !Directory.Exists(Path.Combine(h.LocalAppData, "ZapretTray", "updates")) && !Directory.Exists(Path.Combine(h.LocalAppData, "ZapretTray", "update")));
            string appLog = AppLogText(h.LogDir);
            int autoLogFirst = appLog.IndexOf("Автозапуск:", StringComparison.Ordinal);
            Check("idle 10 min log has no updates/chain entries", !appLog.Contains("Обновления:") && !appLog.Contains("Цепочка:") &&
                autoLogFirst >= 0 && autoLogFirst == appLog.LastIndexOf("Автозапуск:", StringComparison.Ordinal) &&
                appLog.Contains("создан автоматически"), appLog);

            // 0.6.0: фоновые тики скрытого окна — без WMI/hosts/обновлений/состояния, если ничего не изменилось.
            int bgChanged = h.StateChangedCount;
            int bgNet = h.Network.Calls;
            int bgHosts = h.Hosts.ReadCalls;
            int bgSvc = h.Services.Calls;
            for (int i = 0; i < 600; i++) c.RefreshLight(true);
            Check("idle background ticks quiet", h.StateChangedCount == bgChanged && h.Network.Calls == bgNet && h.Hosts.ReadCalls == bgHosts &&
                h.Services.Calls == bgSvc && h.Probe.Calls == 2 && fs.CheckCalls == 0 && su.CheckCalls == 0 && h.Updates.Calls == 0 &&
                h.Engine.Calls.Count == 0, "changed=" + (h.StateChangedCount - bgChanged) + " net=" + (h.Network.Calls - bgNet) +
                " hosts=" + (h.Hosts.ReadCalls - bgHosts) + " svc=" + (h.Services.Calls - bgSvc));

            // Источник: таймеры TrayIcon не вызывают проверки обновлений/цепочку сами по себе.
            string traySource = File.ReadAllText(Path.Combine(Path.Combine(Path.Combine(_root, "src"), "ZapretTray"), "UI", "TrayIcon.cs"), Encoding.UTF8);
            string[] timerBlocks = traySource.Split(new string[] { "_pollTimer.Tick", "_busyTimer.Tick", "_startupProbeTimer.Tick", "_readyTimer.Tick", "_chainTimer.Tick" }, StringSplitOptions.None);
            Check("idle tray source timers present", timerBlocks.Length == 6, timerBlocks.Length.ToString());
            string pollTick = timerBlocks.Length > 1 ? timerBlocks[1].Substring(0, Math.Min(400, timerBlocks[1].Length)) : "";
            Check("idle poll timer only refreshes light", pollTick.Contains("RefreshLight") && !pollTick.Contains("TryCheck") && !pollTick.Contains("TryRunChain") &&
                !pollTick.Contains("TryProbe") && !pollTick.Contains("TryAutoSelect") && !pollTick.Contains("TryStart"), pollTick);
            string startupTick = timerBlocks.Length > 3 ? timerBlocks[3].Substring(0, Math.Min(400, timerBlocks[3].Length)) : "";
            Check("idle startup timer only probes", startupTick.Contains("TryStartupAutoFlow") && !startupTick.Contains("TryCheck") &&
                !startupTick.Contains("TryRunChain") && !startupTick.Contains("TryAutoSelect") && !startupTick.Contains("TryProbe"), startupTick);
            string chainTick = timerBlocks.Length > 5 ? timerBlocks[5].Substring(0, Math.Min(500, timerBlocks[5].Length)) : "";
            Check("idle chain timer gated by startup args", chainTick.Contains("_startup.ResumeChain") && chainTick.Contains("_startup.Chain") &&
                chainTick.Contains("TryRunChain"), chainTick);

            // 0.6.0: фоновая политика опросов — 2 с в foreground (окно/операция/меню), 10 с в фоне.
            Check("background polling constants", BackgroundPolling.ForegroundIntervalMs == 2000 && BackgroundPolling.BackgroundIntervalMs == 10000);
            AppState idleState = new AppState();
            Check("background polling hidden idle uses 10s", !BackgroundPolling.IsForeground(false, idleState, false) &&
                BackgroundPolling.PollIntervalMs(false, idleState, false) == 10000 && !BackgroundPolling.IsOperationActive(idleState));
            Check("background polling visible uses 2s", BackgroundPolling.IsForeground(true, idleState, false) &&
                BackgroundPolling.PollIntervalMs(true, idleState, false) == 2000);
            AppState busyState = new AppState(); busyState.IsBusy = true;
            Check("background polling busy uses 2s", BackgroundPolling.IsForeground(false, busyState, false) &&
                BackgroundPolling.PollIntervalMs(false, busyState, false) == 2000);
            AppState chainState = new AppState(); chainState.ChainRunning = true;
            Check("background polling chain uses 2s", BackgroundPolling.IsOperationActive(chainState) &&
                BackgroundPolling.PollIntervalMs(false, chainState, false) == 2000);
            AppState autoState = new AppState(); autoState.AutoSelectRunning = true;
            Check("background polling autoselect uses 2s", BackgroundPolling.IsOperationActive(autoState) &&
                BackgroundPolling.PollIntervalMs(false, autoState, false) == 2000);
            AppState kindState = new AppState(); kindState.BusyKind = OperationKind.Autostart;
            Check("background polling busy kind uses 2s", BackgroundPolling.IsOperationActive(kindState));
            Check("background polling menu open uses 2s", BackgroundPolling.IsForeground(false, idleState, true) &&
                BackgroundPolling.PollIntervalMs(false, idleState, true) == 2000);

            // Источник TrayIcon: адаптивный интервал, Bind только для видимого окна, свежие данные при показе/меню, гейты автоподключения.
            Check("tray background polling constants used", traySource.Contains("BackgroundPolling.ForegroundIntervalMs") &&
                traySource.Contains("BackgroundPolling.BackgroundIntervalMs") && traySource.Contains("private bool IsForegroundPolling()") &&
                traySource.Contains("BackgroundPolling.IsForeground(_statusForm.Visible, _controller.State, _menu.Visible)") &&
                traySource.Contains("RefreshLight(!IsForegroundPolling())") &&
                traySource.Contains("_statusForm.VisibleChanged += delegate { UpdatePollInterval(); }") &&
                traySource.Contains("_menu.Closed += delegate { UpdatePollInterval(); }"));
            int applyIdx = traySource.IndexOf("private void ApplyState(AppState state)", StringComparison.Ordinal);
            string applyBlock = applyIdx >= 0 ? traySource.Substring(applyIdx, Math.Min(1400, traySource.Length - applyIdx)) : "";
            Check("tray apply state binds only visible", applyBlock.Contains("if (_statusForm.Visible) _statusForm.Bind(state);") &&
                applyBlock.Contains("if (!string.Equals(_lastTooltip, tooltip, StringComparison.Ordinal))") &&
                applyBlock.Contains("UpdatePollInterval();"), applyBlock);
            int showIdx2 = traySource.IndexOf("private void ShowStatus()", StringComparison.Ordinal);
            string showBlock = showIdx2 >= 0 ? traySource.Substring(showIdx2, Math.Min(700, traySource.Length - showIdx2)) : "";
            Check("tray show status binds and refreshes", showBlock.Contains("_statusForm.Bind(_controller.State);") &&
                showBlock.Contains("_controller.RefreshNow();") && showBlock.Contains("UpdatePollInterval();"), showBlock);
            int openIdx2 = traySource.IndexOf("_menu.Opening += delegate", StringComparison.Ordinal);
            string openBlock2 = openIdx2 >= 0 ? traySource.Substring(openIdx2, Math.Min(260, traySource.Length - openIdx2)) : "";
            Check("tray menu opening uses 2s interval", openBlock2.Contains("_pollTimer.Interval = PollIntervalMs;") &&
                openBlock2.Contains("_controller.RefreshBeforeMenu();"), openBlock2);
            Check("tray startup probe gated by autoconnect",
                traySource.Contains("if (!_startup.Chain && !_startup.ResumeChain && _controller.State.AutoConnectOnStart) _startupProbeTimer.Start();"));
            Check("tray chain timer gated by autoconnect",
                traySource.Contains("if (!resume && !_controller.State.AutoConnectOnStart) return;") &&
                traySource.Contains("if (_startup.ResumeChain || (_startup.Chain && _controller.State.AutoConnectOnStart)) _chainTimer.Start();"));
            Check("tray autoconnect toggle wired", traySource.Contains("_statusForm.AutoConnectToggleRequested += delegate (bool enabled) { ToggleAutoConnect(enabled); };") &&
                traySource.Contains("private void ToggleAutoConnect(bool enabled)") &&
                traySource.Contains("_controller.TrySetAutoConnectOnStart(enabled)"));

            // 0.6.0: контроллер в фоне — WMI-сеть не чаще 2 мин, service 60 с, hosts 2 мин; foreground — 15/30 с.
            Harness ht = new Harness(tmp, "idle-bg-ttl");
            ht.SaveSettings("general (ALT 2).bat");
            DateTime tnow = new DateTime(2026, 12, 21, 14, 0, 0, DateTimeKind.Utc);
            ht.Clock = delegate { return tnow; };
            AppController ct = ht.MakeController();
            int tSvc0 = ht.Services.Calls, tNet0 = ht.Network.Calls, tHosts0 = ht.Hosts.ReadCalls, tChanged0 = ht.StateChangedCount;
            for (int sec = 1; sec <= 130; sec++)
            {
                tnow = tnow.AddSeconds(1);
                ct.RefreshLight(true);
            }
            Check("idle bg ttl service 60s twice", ht.Services.Calls == tSvc0 + 2, "svc=" + (ht.Services.Calls - tSvc0));
            Check("idle bg ttl network 120s once", ht.Network.Calls == tNet0 + 1, "net=" + (ht.Network.Calls - tNet0));
            Check("idle bg ttl hosts 120s once", ht.Hosts.ReadCalls == tHosts0 + 1, "hosts=" + (ht.Hosts.ReadCalls - tHosts0));
            Check("idle bg ttl no state churn", ht.StateChangedCount == tChanged0 && ht.Engine.Calls.Count == 0 && ht.Updates.Calls == 0 &&
                ht.Probe.Calls == 0, "changed=" + (ht.StateChangedCount - tChanged0));
            int tSvc1 = ht.Services.Calls, tNet1 = ht.Network.Calls, tHosts1 = ht.Hosts.ReadCalls;
            tnow = tnow.AddSeconds(1);
            ct.RefreshLight(false);
            Check("idle fg ttl caches fresh enough", ht.Services.Calls == tSvc1 && ht.Network.Calls == tNet1 && ht.Hosts.ReadCalls == tHosts1,
                "svc=" + (ht.Services.Calls - tSvc1) + " net=" + (ht.Network.Calls - tNet1) + " hosts=" + (ht.Hosts.ReadCalls - tHosts1));
            tnow = tnow.AddSeconds(21);
            ct.RefreshLight(false);
            Check("idle fg ttl expires 15/30s", ht.Services.Calls == tSvc1 + 1 && ht.Network.Calls == tNet1 + 1 && ht.Hosts.ReadCalls == tHosts1 + 1,
                "svc=" + (ht.Services.Calls - tSvc1) + " net=" + (ht.Network.Calls - tNet1) + " hosts=" + (ht.Hosts.ReadCalls - tHosts1));
        }

        // 0.5.0: фейковый движок пишет last-config.txt (как настоящий Flowseal) для подтверждения применённого ALT.
        private static void WriteLastChoiceFile(Harness h, string config)
        {
            string dir = Path.Combine(h.LocalAppData, "discord-media-hosts-fix");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "last-config.txt"), config, Encoding.Default);
        }
    }
}
