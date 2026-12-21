using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace ZapretTray.Core
{
    // ------------------------------------------------------------------ Контракты запуска/сигнала (для тестов)

    public interface ILaunchedProcess : IDisposable
    {
        bool HasExited { get; }
        bool WaitForExit(int milliseconds);
        void Kill();
    }

    public interface IProcessLauncher
    {
        ILaunchedProcess Start(string fileName, string arguments);
    }

    public interface IReadySignal : IDisposable
    {
        string Name { get; }
        void Signal();
        bool WaitOne(int milliseconds);
    }

    public interface IReadySignalFactory
    {
        IReadySignal Create(string name);
    }

    /// <summary>Запуск нового процесса ZapretTray.exe без shell.</summary>
    public sealed class ProcessLauncher : IProcessLauncher
    {
        public ILaunchedProcess Start(string fileName, string arguments)
        {
            ProcessStartInfo info = new ProcessStartInfo();
            info.FileName = fileName;
            info.Arguments = arguments ?? "";
            info.UseShellExecute = false;
            Process process = Process.Start(info);
            if (process == null) throw new InvalidOperationException("процесс не запущен");
            return new SystemProcess(process);
        }

        private sealed class SystemProcess : ILaunchedProcess
        {
            private readonly Process _process;
            public SystemProcess(Process process) { _process = process; }
            public bool HasExited
            {
                get { try { return _process.HasExited; } catch (Exception) { return true; } }
            }
            public bool WaitForExit(int milliseconds)
            {
                try { return _process.WaitForExit(milliseconds); }
                catch (Exception) { return true; }
            }
            public void Kill()
            {
                try { if (!_process.HasExited) _process.Kill(); }
                catch (Exception) { }
                try { _process.WaitForExit(3000); }
                catch (Exception) { }
            }
            public void Dispose()
            {
                try { _process.Dispose(); }
                catch (Exception) { }
            }
        }
    }

    /// <summary>Именованное событие готовности нового процесса (Local-сессия пользователя).</summary>
    public sealed class EventReadySignal : IReadySignal
    {
        private readonly EventWaitHandle _handle;
        public string Name { get; private set; }

        public EventReadySignal(string name)
        {
            Name = name;
            _handle = new EventWaitHandle(false, EventResetMode.ManualReset, name);
        }

        public void Signal()
        {
            _handle.Set();
        }

        public bool WaitOne(int milliseconds)
        {
            try { return _handle.WaitOne(milliseconds < 0 ? 0 : milliseconds); }
            catch (Exception) { return false; }
        }

        public void Dispose()
        {
            try { _handle.Dispose(); } catch (Exception) { }
        }
    }

    public sealed class EventReadySignalFactory : IReadySignalFactory
    {
        public IReadySignal Create(string name)
        {
            return new EventReadySignal(name);
        }
    }

    /// <summary>Действия нового процесса после инициализации: подать сигнал готовности и удалить .old.</summary>
    public static class SelfUpdateReady
    {
        public static bool TrySignal(string eventName)
        {
            if (string.IsNullOrEmpty(eventName)) return false;
            try
            {
                using (EventWaitHandle handle = EventWaitHandle.OpenExisting(eventName))
                {
                    return handle.Set();
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool TryDeleteOld(string exePath)
        {
            if (string.IsNullOrEmpty(exePath)) return false;
            try
            {
                string old = exePath + ".old";
                if (!File.Exists(old)) return true;
                FileAttributes attrs = File.GetAttributes(old);
                if ((attrs & FileAttributes.ReadOnly) != 0) File.SetAttributes(old, attrs & ~FileAttributes.ReadOnly);
                File.Delete(old);
                return !File.Exists(old);
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static void SignalAndCleanup(string eventName, string exePath, string logDirectory)
        {
            bool signaled = TrySignal(eventName);
            bool cleaned = TryDeleteOld(exePath);
            if (!string.IsNullOrEmpty(logDirectory) && (signaled || cleaned))
                LogFiles.AppendAppLog(logDirectory, Strings.UpdateLogReadySignaled + " event=" + signaled + "; old=" + cleaned);
        }
    }

    // ------------------------------------------------------------------ Планы и результаты

    public enum TrayPlanKind
    {
        UpdateAvailable,
        UpToDate,
        NoReleases,
        Error
    }

    public sealed class TrayUpdatePlan
    {
        public TrayPlanKind Kind { get; set; }
        public string InstalledVersion { get; set; }
        public string LatestVersion { get; set; }
        public string Message { get; set; }
        public string Error { get; set; }
        public string SourceUrl { get; set; }
        public string DownloadUrl { get; set; }
        public string ChecksumUrl { get; set; }
        public string AssetName { get; set; }
        public string ChecksumName { get; set; }
        public long Size { get; set; }
        public string Digest { get; set; }
        public GitHubRelease Release { get; set; }
        public GitHubAsset ExeAsset { get; set; }
        public GitHubAsset SumsAsset { get; set; }
        public bool Cancelled { get; set; }

        public bool CanInstall
        {
            get
            {
                return Kind == TrayPlanKind.UpdateAvailable && ExeAsset != null && SumsAsset != null
                    && !string.IsNullOrEmpty(DownloadUrl) && !string.IsNullOrEmpty(ChecksumUrl);
            }
        }

        public TrayUpdatePlan()
        {
            InstalledVersion = "";
            LatestVersion = "";
            Message = "";
            Error = "";
            SourceUrl = "";
            DownloadUrl = "";
            ChecksumUrl = "";
            AssetName = "";
            ChecksumName = "";
            Digest = "";
            Kind = TrayPlanKind.Error;
        }
    }

    public enum TrayInstallKind
    {
        HandedOff,
        Cancelled,
        Error,
        RolledBack,
        RollbackFailed
    }

    public sealed class TrayInstallResult
    {
        public TrayInstallKind Kind { get; set; }
        public string OldVersion { get; set; }
        public string NewVersion { get; set; }
        public string Error { get; set; }
        public string Message { get; set; }
        public string LogPath { get; set; }
        public bool HandedOff { get { return Kind == TrayInstallKind.HandedOff; } }

        public TrayInstallResult()
        {
            OldVersion = "";
            NewVersion = "";
            Error = "";
            Message = "";
            LogPath = "";
            Kind = TrayInstallKind.Error;
        }
    }

    public interface ISelfUpdateService
    {
        TrayUpdatePlan Check(Func<bool> isCancelled);
        TrayInstallResult Install(TrayUpdatePlan plan, bool inChain, Func<bool> isCancelled, Action beforeHandoff);
    }

    // ------------------------------------------------------------------ Сервис

    /// <summary>
    /// Self-update Zapret Tray из официального TestSoulja/zapret-tray:
    /// SHA256SUMS.txt обязателен, замена exe через .old и временный файл в той же папке,
    /// передача управления новому процессу с ожиданием сигнала готовности и откатом при неудаче.
    /// </summary>
    public sealed class SelfUpdateService : ISelfUpdateService
    {
        public const string ExeAssetName = "ZapretTray.exe";
        public const string ChecksumsAssetName = "SHA256SUMS.txt";
        public const int DefaultReadyTimeoutMs = 20000;
        public const int DefaultDownloadTimeoutMs = 60000;
        public const long MaxExeBytes = 200L * 1024 * 1024;
        public const long MaxChecksumsBytes = 1024L * 1024;

        private readonly IGitHubReleaseSource _releases;
        private readonly IHttpDownloader _downloader;
        private readonly IProcessLauncher _launcher;
        private readonly IReadySignalFactory _signals;
        private readonly ISingleInstanceLease _lease;
        private readonly string _localAppData;
        private readonly string _logDirectory;
        private readonly Func<string> _exePathProvider;
        private readonly string _currentVersion;
        private readonly Func<DateTime> _utcNow;
        private readonly Func<DateTime> _localNow;
        private readonly int _readyTimeoutMs;
        private readonly int _downloadTimeoutMs;

        public SelfUpdateService(IGitHubReleaseSource releases, IHttpDownloader downloader, IProcessLauncher launcher,
            IReadySignalFactory signals, ISingleInstanceLease lease, string localAppData, string logDirectory,
            Func<string> exePathProvider = null, string currentVersion = null, Func<DateTime> utcNow = null,
            Func<DateTime> localNow = null, int readyTimeoutMs = DefaultReadyTimeoutMs,
            int downloadTimeoutMs = DefaultDownloadTimeoutMs)
        {
            if (releases == null) throw new ArgumentNullException("releases");
            if (downloader == null) throw new ArgumentNullException("downloader");
            if (launcher == null) throw new ArgumentNullException("launcher");
            if (signals == null) throw new ArgumentNullException("signals");
            if (string.IsNullOrEmpty(localAppData)) throw new ArgumentException("localAppData");
            _releases = releases;
            _downloader = downloader;
            _launcher = launcher;
            _signals = signals;
            _lease = lease;
            _localAppData = localAppData;
            _logDirectory = logDirectory ?? "";
            _exePathProvider = exePathProvider ?? (() => Process.GetCurrentProcess().MainModule.FileName);
            _currentVersion = string.IsNullOrEmpty(currentVersion) ? AppInfo.Version : currentVersion;
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            _localNow = localNow ?? (() => DateTime.Now);
            _readyTimeoutMs = readyTimeoutMs > 0 ? readyTimeoutMs : DefaultReadyTimeoutMs;
            _downloadTimeoutMs = downloadTimeoutMs > 0 ? downloadTimeoutMs : DefaultDownloadTimeoutMs;
        }

        public string UpdateRoot { get { return Path.Combine(Path.Combine(_localAppData, "ZapretTray"), "update"); } }

        // ------------------------------------------------------------------ Проверка

        public TrayUpdatePlan Check(Func<bool> isCancelled)
        {
            TrayUpdatePlan plan = new TrayUpdatePlan();
            Version current = UpdateCheckService.ParseVersion(_currentVersion);
            plan.InstalledVersion = current != null ? UpdateCheckService.FormatVersion(current) : _currentVersion;
            if (Cancelled(isCancelled))
            {
                plan.Cancelled = true;
                plan.Kind = TrayPlanKind.Error;
                plan.Error = Strings.UpdateDownloadCancelled;
                plan.Message = string.Format(Strings.UpdateCheckErrorFormat, Strings.UpdatesTrayName, plan.Error);
                return plan;
            }

            GitHubLookupResult lookup;
            try { lookup = _releases.GetLatestStableRelease(UpdateCheckService.TrayRepo, isCancelled); }
            catch (Exception ex) { lookup = new GitHubLookupResult { Status = GitHubLookupStatus.Error, Error = ex.Message ?? "" }; }
            if (lookup == null) lookup = new GitHubLookupResult { Status = GitHubLookupStatus.Error, Error = "нет ответа" };

            if (lookup.Status == GitHubLookupStatus.Error)
            {
                if (Cancelled(isCancelled) || string.Equals(lookup.Error, Strings.UpdateDownloadCancelled, StringComparison.Ordinal))
                    plan.Cancelled = true;
                plan.Kind = TrayPlanKind.Error;
                plan.Error = string.IsNullOrEmpty(lookup.Error) ? "неизвестная ошибка" : lookup.Error;
                plan.Message = string.Format(Strings.UpdateCheckErrorFormat, Strings.UpdatesTrayName, plan.Error);
                return plan;
            }
            if (lookup.Status == GitHubLookupStatus.NoReleases)
            {
                plan.Kind = TrayPlanKind.NoReleases;
                plan.Message = Strings.UpdateNoReleasesFormatTray;
                return plan;
            }

            GitHubRelease release = lookup.Release;
            string tag = release == null ? "" : release.TagName;
            Version latest = UpdateCheckService.ParseVersion(tag);
            if (latest == null && release != null) latest = UpdateCheckService.ParseVersion(release.Name);
            if (release == null || latest == null)
            {
                plan.Kind = TrayPlanKind.Error;
                plan.Error = Strings.UpdateVersionUnparseable;
                plan.Message = string.Format(Strings.UpdateCheckErrorFormat, Strings.UpdatesTrayName, plan.Error);
                return plan;
            }
            plan.Release = release;
            plan.LatestVersion = UpdateCheckService.FormatVersion(latest);

            if (current == null)
            {
                plan.Kind = TrayPlanKind.Error;
                plan.Error = Strings.UpdateVersionUnparseable;
                plan.Message = string.Format(Strings.UpdateCheckErrorFormat, Strings.UpdatesTrayName, plan.Error);
                return plan;
            }
            if (UpdateCheckService.CompareVersions(latest, current) <= 0)
            {
                plan.Kind = TrayPlanKind.UpToDate;
                plan.Message = string.Format(Strings.UpdateUpToDateFormat, Strings.UpdatesTrayName, plan.InstalledVersion, plan.LatestVersion);
                return plan;
            }

            GitHubAsset exe = FindAsset(release, ExeAssetName);
            if (exe == null)
            {
                plan.Kind = TrayPlanKind.Error;
                plan.Error = Strings.UpdateNoTrayExeAsset;
                plan.Message = string.Format(Strings.UpdateCheckErrorFormat, Strings.UpdatesTrayName, plan.Error);
                return plan;
            }
            GitHubAsset sums = FindAsset(release, ChecksumsAssetName);
            if (sums == null)
            {
                plan.Kind = TrayPlanKind.Error;
                plan.Error = Strings.UpdateNoChecksums;
                plan.Message = string.Format(Strings.UpdateTrayNoChecksumsFormat, plan.InstalledVersion, plan.LatestVersion);
                return plan;
            }

            string urlError;
            if (!GitHubHosts.IsAllowedUrl(exe.DownloadUrl, out urlError))
            {
                plan.Kind = TrayPlanKind.Error;
                plan.Error = string.Format(Strings.UpdateAssetUrlNotAllowedFormat, exe.DownloadUrl ?? "");
                plan.Message = string.Format(Strings.UpdateCheckErrorFormat, Strings.UpdatesTrayName, plan.Error);
                return plan;
            }
            if (!GitHubHosts.IsAllowedUrl(sums.DownloadUrl, out urlError))
            {
                plan.Kind = TrayPlanKind.Error;
                plan.Error = string.Format(Strings.UpdateAssetUrlNotAllowedFormat, sums.DownloadUrl ?? "");
                plan.Message = string.Format(Strings.UpdateCheckErrorFormat, Strings.UpdatesTrayName, plan.Error);
                return plan;
            }

            plan.Kind = TrayPlanKind.UpdateAvailable;
            plan.ExeAsset = exe;
            plan.SumsAsset = sums;
            plan.AssetName = exe.Name;
            plan.ChecksumName = sums.Name;
            plan.Size = exe.Size;
            plan.Digest = exe.Digest ?? "";
            plan.DownloadUrl = exe.DownloadUrl;
            plan.ChecksumUrl = sums.DownloadUrl;
            plan.SourceUrl = string.IsNullOrEmpty(release.HtmlUrl) ? exe.DownloadUrl : release.HtmlUrl;
            plan.Message = string.Format(Strings.UpdateAvailableFormat, Strings.UpdatesTrayName, plan.InstalledVersion, plan.LatestVersion);
            return plan;
        }

        private static GitHubAsset FindAsset(GitHubRelease release, string name)
        {
            if (release == null || release.Assets == null) return null;
            foreach (GitHubAsset asset in release.Assets)
            {
                if (asset == null || string.IsNullOrEmpty(asset.Name)) continue;
                if (string.Equals(asset.Name, name, StringComparison.OrdinalIgnoreCase)) return asset;
            }
            return null;
        }

        /// <summary>Разбор SHA256SUMS.txt: hex (64) и имя файла (возможно с ведущей *). null — строки нет.</summary>
        public static string ParseExpectedSha256(string sumsText, string fileName)
        {
            if (string.IsNullOrEmpty(sumsText) || string.IsNullOrEmpty(fileName)) return null;
            string[] lines = sumsText.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            foreach (string rawLine in lines)
            {
                string line = rawLine.Trim().Trim('\uFEFF');
                if (line.Length == 0) continue;
                int split = line.IndexOfAny(new[] { ' ', '\t' });
                if (split <= 0) continue;
                string hex = line.Substring(0, split).Trim();
                string rest = line.Substring(split).Trim();
                if (rest.StartsWith("*", StringComparison.Ordinal)) rest = rest.Substring(1).Trim();
                if (!string.Equals(rest, fileName, StringComparison.OrdinalIgnoreCase)) continue;
                if (hex.Length != 64) return null;
                for (int i = 0; i < hex.Length; i++)
                {
                    char c = hex[i];
                    bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                    if (!ok) return null;
                }
                return hex.ToUpperInvariant();
            }
            return null;
        }

        // ------------------------------------------------------------------ Установка

        public TrayInstallResult Install(TrayUpdatePlan plan, bool inChain, Func<bool> isCancelled, Action beforeHandoff)
        {
            TrayInstallResult result = new TrayInstallResult();
            if (plan == null || !plan.CanInstall)
            {
                result.Kind = TrayInstallKind.Error;
                result.Error = Strings.UpdateTrayPlanMissing;
                return result;
            }
            result.OldVersion = plan.InstalledVersion;
            result.NewVersion = plan.LatestVersion;
            UpdateLogFile log = new UpdateLogFile(_logDirectory, _localNow());
            result.LogPath = log.Path;
            string downloadDir = Path.Combine(UpdateRoot, FlowsealUpdateService.SafeToken(plan.LatestVersion));
            string exePath = Path.Combine(downloadDir, ExeAssetName);
            string sumsPath = Path.Combine(downloadDir, ChecksumAssetNameFor(plan));
            try
            {
                log.Write(string.Format(Strings.UpdateLogSelfInstallFormat,
                    plan.InstalledVersion + " -> " + plan.LatestVersion + " (" + plan.AssetName + ", " + plan.Size + " B)"));
                if (Cancelled(isCancelled))
                {
                    result.Kind = TrayInstallKind.Cancelled;
                    result.Error = Strings.UpdateDownloadCancelled;
                    return result;
                }

                try
                {
                    if (Directory.Exists(downloadDir)) Directory.Delete(downloadDir, true);
                    Directory.CreateDirectory(downloadDir);
                }
                catch (Exception ex)
                {
                    return Fail(result, log, TrayInstallKind.Error, string.Format(Strings.UpdateTrayFolderNotWritableFormat, ex.Message));
                }

                log.Write(string.Format(Strings.UpdateDownloadingFormat, plan.DownloadUrl));
                DownloadResult dlExe = _downloader.Download(plan.DownloadUrl, exePath, MaxExeBytes, _downloadTimeoutMs, isCancelled, null);
                if (!CheckDownload(dlExe, isCancelled, result, log)) return result;
                log.Write(string.Format(Strings.UpdateDownloadedFormat, ExeAssetName, dlExe.Bytes));

                log.Write(string.Format(Strings.UpdateDownloadingFormat, plan.ChecksumUrl));
                DownloadResult dlSums = _downloader.Download(plan.ChecksumUrl, sumsPath, MaxChecksumsBytes, _downloadTimeoutMs, isCancelled, null);
                if (!CheckDownload(dlSums, isCancelled, result, log)) return result;

                string sumsText;
                try { sumsText = File.ReadAllText(sumsPath, System.Text.Encoding.UTF8); }
                catch (Exception ex) { return Fail(result, log, TrayInstallKind.Error, ex.Message); }
                string expected = ParseExpectedSha256(sumsText, plan.AssetName);
                if (string.IsNullOrEmpty(expected))
                {
                    expected = ParseExpectedSha256(sumsText, ExeAssetName);
                    if (string.IsNullOrEmpty(expected))
                        return Fail(result, log, TrayInstallKind.Error, string.Format(Strings.UpdateChecksumMissingFormat, plan.AssetName ?? ExeAssetName));
                }

                long length = UpdateFiles.FileLength(exePath);
                if (length <= 0)
                    return Fail(result, log, TrayInstallKind.Error, Strings.UpdateExeEmpty);
                if (plan.Size > 0 && length != plan.Size)
                    return Fail(result, log, TrayInstallKind.Error, string.Format(Strings.UpdateFileSizeMismatchFormat, length, plan.Size));
                if (!UpdateFiles.IsValidPeFile(exePath))
                    return Fail(result, log, TrayInstallKind.Error, Strings.UpdateExeNotPe);

                string actual = UpdateFiles.Sha256File(exePath);
                if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
                    return Fail(result, log, TrayInstallKind.Error, string.Format(Strings.UpdateChecksumMismatchFormat, plan.AssetName ?? ExeAssetName, expected, actual));
                log.Write(string.Format(Strings.UpdateChecksumVerifiedFormat, plan.AssetName ?? ExeAssetName, actual));

                if (Cancelled(isCancelled))
                {
                    result.Kind = TrayInstallKind.Cancelled;
                    result.Error = Strings.UpdateDownloadCancelled;
                    log.Write("Отменено до замены exe.");
                    return result;
                }

                string currentExe;
                try { currentExe = Path.GetFullPath((_exePathProvider() ?? "").Trim().Trim('"')); }
                catch (Exception) { currentExe = ""; }
                if (string.IsNullOrEmpty(currentExe) || !File.Exists(currentExe))
                    return Fail(result, log, TrayInstallKind.Error, string.Format(Strings.UpdateTrayExeMissingFormat, currentExe ?? ""));
                string exeDir = Path.GetDirectoryName(currentExe);
                string oldPath = currentExe + ".old";
                string tmpPath = Path.Combine(exeDir, "ZapretTray.exe.new-" + Guid.NewGuid().ToString("N") + ".tmp");

                // Чужая/старая .old не должна мешать замене; если занята — ошибка до замены.
                if (File.Exists(oldPath))
                {
                    try
                    {
                        FileAttributes attrs = File.GetAttributes(oldPath);
                        if ((attrs & FileAttributes.ReadOnly) != 0) File.SetAttributes(oldPath, attrs & ~FileAttributes.ReadOnly);
                        File.Delete(oldPath);
                    }
                    catch (Exception ex)
                    {
                        return Fail(result, log, TrayInstallKind.Error, string.Format(Strings.UpdateTrayOldDeleteFailedFormat, ex.Message));
                    }
                }

                // Проверка записи в папку exe до переименования: копия нового файла рядом.
                try
                {
                    File.Copy(exePath, tmpPath, true);
                }
                catch (Exception ex)
                {
                    TryDelete(tmpPath);
                    return Fail(result, log, TrayInstallKind.Error, string.Format(Strings.UpdateTrayFolderNotWritableFormat, ex.Message));
                }

                try
                {
                    File.Move(currentExe, oldPath);
                }
                catch (Exception ex)
                {
                    TryDelete(tmpPath);
                    return Fail(result, log, TrayInstallKind.Error, string.Format(Strings.UpdateTrayRenameOldFailedFormat, ex.Message));
                }

                try
                {
                    File.Move(tmpPath, currentExe);
                }
                catch (Exception ex)
                {
                    TryDelete(tmpPath);
                    string restoreError;
                    bool restored = TryRestoreOld(oldPath, currentExe, out restoreError);
                    if (!restored)
                    {
                        result.Kind = TrayInstallKind.RollbackFailed;
                        result.Error = string.Format(Strings.UpdateTraySwapFailedFormat, ex.Message);
                        result.Message = string.Format(Strings.UpdateTrayRollbackFailedFormat, result.Error, oldPath);
                        log.Write("ОТКАТ НЕ УДАЛСЯ: " + restoreError);
                        return result;
                    }
                    result.Kind = TrayInstallKind.RolledBack;
                    result.Error = string.Format(Strings.UpdateTraySwapFailedFormat, ex.Message);
                    result.Message = string.Format(Strings.UpdateTrayRolledBackFormat, result.Error, plan.InstalledVersion);
                    log.Write("Замена не удалась, прежний exe возвращён.");
                    return result;
                }
                log.Write(string.Format(Strings.UpdateExeSwapFormat, Path.GetFileName(oldPath), Path.GetFileName(tmpPath), Path.GetFileName(currentExe)));

                // Передача управления новому процессу.
                string eventName = @"Local\ZapretTray.SelfUpdate.Ready." + Guid.NewGuid().ToString("N");
                string args = (inChain ? StartupArguments.ResumeChainArg + " " : "") +
                    StartupArguments.SelfUpdateReadyArg + " " + ArgumentQuoter.Quote(eventName);
                bool leaseReleased = false;
                IReadySignal signal = null;
                ILaunchedProcess process = null;
                string handoffFailure = "";
                try
                {
                    signal = _signals.Create(eventName);
                    if (_lease == null)
                    {
                        handoffFailure = Strings.UpdateTrayLeaseMissing;
                        throw new InvalidOperationException(handoffFailure);
                    }
                    try { _lease.Release(); }
                    catch (Exception ex)
                    {
                        handoffFailure = ex.Message ?? "lease";
                        throw new InvalidOperationException(handoffFailure);
                    }
                    leaseReleased = true;
                    log.Write(Strings.UpdateLogLeaseReleased);
                    if (beforeHandoff != null) beforeHandoff();
                    log.Write(string.Format(Strings.UpdateLaunchNewFormat, currentExe, args));
                    try
                    {
                        process = _launcher.Start(currentExe, args);
                    }
                    catch (Exception ex)
                    {
                        handoffFailure = string.Format(Strings.UpdateTrayHandoffStartFailedFormat, ex.Message ?? "");
                        throw new InvalidOperationException(handoffFailure);
                    }

                    Stopwatch watch = Stopwatch.StartNew();
                    bool ready = false;
                    bool exited = false;
                    int timeout = _readyTimeoutMs;
                    while (watch.ElapsedMilliseconds < timeout)
                    {
                        if (signal.WaitOne(25))
                        {
                            ready = true;
                            break;
                        }
                        if (process.HasExited)
                        {
                            exited = true;
                            break;
                        }
                    }
                    if (ready)
                    {
                        log.Write(string.Format(Strings.UpdateHandoffOkFormat, watch.ElapsedMilliseconds));
                        result.Kind = TrayInstallKind.HandedOff;
                        result.Message = string.Format(Strings.UpdateTrayHandoffBalloonFormat, plan.LatestVersion);
                        LogFiles.AppendAppLog(_logDirectory, string.Format(Strings.UpdateLogSelfInstallFormat,
                            plan.InstalledVersion + " -> " + plan.LatestVersion + " handoff ok"));
                        return result;
                    }

                    handoffFailure = exited ? Strings.UpdateTrayHandoffExited : Strings.UpdateTrayHandoffTimeout;
                    log.Write("Передача управления не удалась: " + handoffFailure);
                }
                catch (Exception ex)
                {
                    if (string.IsNullOrEmpty(handoffFailure)) handoffFailure = ex.Message ?? "ошибка передачи управления";
                }
                finally
                {
                    if (signal != null) signal.Dispose();
                }

                // Откат после неудачной передачи управления.
                if (process != null)
                {
                    try { if (!process.HasExited) process.Kill(); } catch (Exception) { }
                    try { process.Dispose(); } catch (Exception) { }
                }
                string rollbackError;
                bool rolledBack = RollbackHandoff(oldPath, currentExe, out rollbackError);
                bool leaseBack = true;
                if (rolledBack && _lease != null && leaseReleased)
                {
                    try { leaseBack = _lease.Reacquire(); }
                    catch (Exception) { leaseBack = false; }
                    if (leaseBack) log.Write(Strings.UpdateLogLeaseReacquired);
                }
                if (rolledBack)
                {
                    result.Kind = TrayInstallKind.RolledBack;
                    result.Error = handoffFailure;
                    result.Message = string.Format(Strings.UpdateTrayRolledBackFormat, handoffFailure, plan.InstalledVersion)
                        + (leaseBack ? "" : "\n" + Strings.UpdateTrayLeaseReacquireFailed);
                    log.Write(string.Format(Strings.UpdateLogRollbackFormat, handoffFailure));
                    LogFiles.AppendAppLog(_logDirectory, string.Format(Strings.UpdateLogSelfInstallFormat,
                        plan.InstalledVersion + " -> " + plan.LatestVersion + " handoff failed, rolled back: " + handoffFailure));
                    return result;
                }
                result.Kind = TrayInstallKind.RollbackFailed;
                result.Error = handoffFailure + " (" + rollbackError + ")";
                result.Message = string.Format(Strings.UpdateTrayRollbackFailedFormat, handoffFailure, oldPath);
                log.Write("ОТКАТ НЕ УДАЛСЯ: " + rollbackError + "; старый файл: " + oldPath);
                LogFiles.AppendAppLog(_logDirectory, string.Format(Strings.UpdateLogSelfInstallFormat,
                    plan.InstalledVersion + " -> " + plan.LatestVersion + " handoff failed; rollback failed: " + rollbackError));
                return result;
            }
            catch (Exception ex)
            {
                if (result.Kind == TrayInstallKind.Error || result.Kind == TrayInstallKind.HandedOff)
                {
                    result.Kind = TrayInstallKind.Error;
                    result.Error = string.IsNullOrEmpty(ex.Message) ? "неизвестная ошибка" : ex.Message;
                }
                log.Write("Исключение: " + ex);
                return result;
            }
            finally
            {
                UpdateFiles.TryDeleteDirectory(downloadDir);
                log.Dispose();
            }
        }

        private string ChecksumAssetNameFor(TrayUpdatePlan plan)
        {
            return string.IsNullOrEmpty(plan.ChecksumName) ? ChecksumsAssetName : UpdateFiles.SafeFileName(plan.ChecksumName);
        }

        private static bool CheckDownload(DownloadResult download, Func<bool> isCancelled, TrayInstallResult result, UpdateLogFile log)
        {
            if (download == null)
            {
                result.Kind = TrayInstallKind.Error;
                result.Error = "нет результата загрузки";
                log.Write(result.Error);
                return false;
            }
            if (download.Success) return true;
            if (download.Cancelled || Cancelled(isCancelled))
            {
                result.Kind = TrayInstallKind.Cancelled;
                result.Error = Strings.UpdateDownloadCancelled;
                log.Write("Загрузка отменена.");
                return false;
            }
            result.Kind = TrayInstallKind.Error;
            result.Error = string.IsNullOrEmpty(download.Error) ? "ошибка загрузки" : download.Error;
            log.Write("Ошибка загрузки: " + result.Error);
            return false;
        }

        private static TrayInstallResult Fail(TrayInstallResult result, UpdateLogFile log, TrayInstallKind kind, string error)
        {
            result.Kind = kind;
            result.Error = string.IsNullOrEmpty(error) ? "неизвестная ошибка" : error;
            log.Write("Ошибка: " + result.Error);
            return result;
        }

        private static bool TryRestoreOld(string oldPath, string currentExe, out string error)
        {
            error = "";
            try
            {
                if (File.Exists(currentExe)) File.Delete(currentExe);
                if (File.Exists(oldPath)) File.Move(oldPath, currentExe);
                return File.Exists(currentExe) && !File.Exists(oldPath);
            }
            catch (Exception ex)
            {
                error = ex.Message ?? "ошибка";
                return false;
            }
        }

        private static bool RollbackHandoff(string oldPath, string currentExe, out string error)
        {
            error = "";
            try
            {
                if (!File.Exists(oldPath))
                {
                    error = "нет файла .old";
                    return false;
                }
                for (int attempt = 0; attempt < 10; attempt++)
                {
                    try
                    {
                        if (File.Exists(currentExe)) File.Delete(currentExe);
                        break;
                    }
                    catch (IOException)
                    {
                        Thread.Sleep(100);
                    }
                    catch (UnauthorizedAccessException)
                    {
                        Thread.Sleep(100);
                    }
                }
                if (File.Exists(currentExe))
                {
                    error = "не удалось удалить новый exe";
                    return false;
                }
                File.Move(oldPath, currentExe);
                return File.Exists(currentExe);
            }
            catch (Exception ex)
            {
                error = ex.Message ?? "ошибка";
                return false;
            }
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch (Exception) { }
        }

        private static bool Cancelled(Func<bool> isCancelled)
        {
            try { return isCancelled != null && isCancelled(); }
            catch (Exception) { return false; }
        }
    }
}
