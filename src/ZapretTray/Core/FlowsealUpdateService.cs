using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace ZapretTray.Core
{
    public enum FlowsealPlanKind
    {
        UpdateAvailable,
        UpToDate,
        InstalledUnknown,
        NoReleases,
        Error
    }

    public sealed class FlowsealUpdatePlan
    {
        public FlowsealPlanKind Kind { get; set; }
        public string InstalledVersion { get; set; }
        public string LatestVersion { get; set; }
        public string Message { get; set; }
        public string Error { get; set; }
        public string SourceUrl { get; set; }
        public string DownloadUrl { get; set; }
        public string AssetName { get; set; }
        public long Size { get; set; }
        public string Digest { get; set; }
        public bool Cancelled { get; set; }
        public GitHubRelease Release { get; set; }
        public GitHubAsset ZipAsset { get; set; }

        public bool CanInstall
        {
            get { return Kind == FlowsealPlanKind.UpdateAvailable && ZipAsset != null && !string.IsNullOrEmpty(DownloadUrl); }
        }

        public FlowsealUpdatePlan()
        {
            InstalledVersion = "";
            LatestVersion = "";
            Message = "";
            Error = "";
            SourceUrl = "";
            DownloadUrl = "";
            AssetName = "";
            Digest = "";
            Kind = FlowsealPlanKind.Error;
        }

        public static FlowsealUpdatePlan FromError(string message)
        {
            FlowsealUpdatePlan plan = new FlowsealUpdatePlan();
            plan.Kind = FlowsealPlanKind.Error;
            plan.Error = string.IsNullOrEmpty(message) ? "неизвестная ошибка" : message;
            plan.Message = string.Format(Strings.UpdateCheckErrorFormat, Strings.UpdatesFlowsealName, plan.Error);
            return plan;
        }
    }

    public enum FlowsealInstallKind
    {
        Installed,
        InstalledWithWarning,
        Declined,
        Cancelled,
        ServiceManagedBlocked,
        RolledBack,
        RollbackFailed,
        Error
    }

    public sealed class FlowsealInstallResult
    {
        public FlowsealInstallKind Kind { get; set; }
        public string OldVersion { get; set; }
        public string NewVersion { get; set; }
        public string BackupPath { get; set; }
        public string Error { get; set; }
        public string Warning { get; set; }
        public string Message { get; set; }
        public bool ManualWasRunning { get; set; }
        public bool RestartAttempted { get; set; }
        public bool RestartOk { get; set; }
        public bool RestartFallback { get; set; }
        public string RestartAlt { get; set; }
        public string RestartError { get; set; }
        public EngineRunResult RestartResult { get; set; }
        public string LogPath { get; set; }

        public bool Updated
        {
            get { return Kind == FlowsealInstallKind.Installed || Kind == FlowsealInstallKind.InstalledWithWarning; }
        }

        public FlowsealInstallResult()
        {
            OldVersion = "";
            NewVersion = "";
            BackupPath = "";
            Error = "";
            Warning = "";
            Message = "";
            RestartAlt = "";
            RestartError = "";
            Kind = FlowsealInstallKind.Error;
        }

        public static FlowsealInstallResult FromError(string message)
        {
            FlowsealInstallResult result = new FlowsealInstallResult();
            result.Kind = FlowsealInstallKind.Error;
            result.Error = string.IsNullOrEmpty(message) ? "неизвестная ошибка" : message;
            return result;
        }
    }

    public interface IFlowsealUpdateService
    {
        FlowsealUpdatePlan Check(string zapretDir, Func<bool> isCancelled);
        /// <summary>
        /// Установка уже подтверждённого обновления: скачивание → проверка → бэкап → остановка ручного bypass →
        /// замена с сохранением пользовательских файлов → (при restartIfRunning) перезапуск выбранного ALT.
        /// </summary>
        FlowsealInstallResult Install(string zapretDir, FlowsealUpdatePlan plan, bool restartIfRunning, string preferredConfig, Func<bool> isCancelled);
    }

    /// <summary>
    /// Обновление Flowseal 2.0.0 из официального GitHub Releases: staging, бэкап, сохранение
    /// lists\*user*.txt, last-config.txt и собственных ZapretTray.exe / ZapretTray.exe.old,
    /// полный откат при любой ошибке замены.
    /// </summary>
    public sealed class FlowsealUpdateService : IFlowsealUpdateService
    {
        public const int DefaultDownloadTimeoutMs = 60000;
        public const long MaxArchiveBytes = 256L * 1024 * 1024;
        public const long MaxExtractedBytes = 512L * 1024 * 1024;
        public const int MaxArchiveEntries = 10000;

        private static readonly string[] UserFiles = new string[]
        {
            "last-config.txt",
            Path.Combine("lists", "list-general-user.txt"),
            Path.Combine("lists", "list-exclude-user.txt")
        };

        /// <summary>Собственные файлы Zapret Tray в папке Flowseal (основной сценарий — exe лежит рядом с general.bat).</summary>
        private static readonly string[] OwnFiles = new string[]
        {
            "ZapretTray.exe",
            "ZapretTray.exe.old"
        };

        private static readonly uint[] CrcTable = BuildCrcTable();

        private readonly IGitHubReleaseSource _releases;
        private readonly IHttpDownloader _downloader;
        private readonly IEngineHost _engine;
        private readonly BypassStopper _stopper;
        private readonly IBypassProcessApi _processApi;
        private readonly IServiceProbe _serviceProbe;
        private readonly string _localAppData;
        private readonly string _logDirectory;
        private readonly Func<DateTime> _utcNow;
        private readonly Func<DateTime> _localNow;
        private readonly int _downloadTimeoutMs;

        /// <summary>Тестовые хуки для искусственной ошибки на этапе замены (в продакшне null).</summary>
        public Action<string> BeforeSwapHook { get; set; }
        public Action<string> AfterCopyHook { get; set; }

        public FlowsealUpdateService(IGitHubReleaseSource releases, IHttpDownloader downloader, IEngineHost engine,
            BypassStopper stopper, IBypassProcessApi processApi, IServiceProbe serviceProbe,
            string localAppData, string logDirectory, Func<DateTime> utcNow = null, Func<DateTime> localNow = null,
            int downloadTimeoutMs = DefaultDownloadTimeoutMs)
        {
            if (releases == null) throw new ArgumentNullException("releases");
            if (downloader == null) throw new ArgumentNullException("downloader");
            if (engine == null) throw new ArgumentNullException("engine");
            if (stopper == null) throw new ArgumentNullException("stopper");
            if (processApi == null) throw new ArgumentNullException("processApi");
            if (serviceProbe == null) throw new ArgumentNullException("serviceProbe");
            if (string.IsNullOrEmpty(localAppData)) throw new ArgumentException("localAppData");
            _releases = releases;
            _downloader = downloader;
            _engine = engine;
            _stopper = stopper;
            _processApi = processApi;
            _serviceProbe = serviceProbe;
            _localAppData = localAppData;
            _logDirectory = logDirectory ?? "";
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            _localNow = localNow ?? (() => DateTime.Now);
            _downloadTimeoutMs = downloadTimeoutMs > 0 ? downloadTimeoutMs : DefaultDownloadTimeoutMs;
        }

        public string UpdatesRoot { get { return Path.Combine(Path.Combine(_localAppData, "ZapretTray"), "updates"); } }
        public string BackupsRoot { get { return Path.Combine(Path.Combine(_localAppData, "ZapretTray"), "backups"); } }

        // ------------------------------------------------------------------ Проверка

        public FlowsealUpdatePlan Check(string zapretDir, Func<bool> isCancelled)
        {
            FlowsealUpdatePlan plan = new FlowsealUpdatePlan();
            string installedRaw = UpdateCheckService.ReadFlowsealVersion(zapretDir);
            Version installed = UpdateCheckService.ParseVersion(installedRaw);
            if (installed != null) plan.InstalledVersion = UpdateCheckService.FormatVersion(installed);
            if (Cancelled(isCancelled))
            {
                plan.Cancelled = true;
                plan.Kind = FlowsealPlanKind.Error;
                plan.Error = Strings.UpdateDownloadCancelled;
                plan.Message = string.Format(Strings.UpdateCheckErrorFormat, Strings.UpdatesFlowsealName, plan.Error);
                return plan;
            }

            GitHubLookupResult lookup;
            try { lookup = _releases.GetLatestStableRelease(UpdateCheckService.FlowsealRepo, isCancelled); }
            catch (Exception ex) { lookup = new GitHubLookupResult { Status = GitHubLookupStatus.Error, Error = ex.Message ?? "" }; }
            if (lookup == null) lookup = new GitHubLookupResult { Status = GitHubLookupStatus.Error, Error = "нет ответа" };

            if (lookup.Status == GitHubLookupStatus.Error)
            {
                if (Cancelled(isCancelled) || string.Equals(lookup.Error, Strings.UpdateDownloadCancelled, StringComparison.Ordinal))
                    plan.Cancelled = true;
                plan.Kind = FlowsealPlanKind.Error;
                plan.Error = string.IsNullOrEmpty(lookup.Error) ? "неизвестная ошибка" : lookup.Error;
                plan.Message = string.Format(Strings.UpdateCheckErrorFormat, Strings.UpdatesFlowsealName, plan.Error);
                return plan;
            }
            if (lookup.Status == GitHubLookupStatus.NoReleases)
            {
                plan.Kind = FlowsealPlanKind.NoReleases;
                plan.Message = installed == null
                    ? string.Format(Strings.UpdateInstalledUnknownNoReleaseFormat, Strings.UpdatesFlowsealName)
                    : string.Format(Strings.UpdateNoReleasesFormat, Strings.UpdatesFlowsealName);
                return plan;
            }

            GitHubRelease release = lookup.Release;
            string tag = release == null ? "" : release.TagName;
            Version latest = UpdateCheckService.ParseVersion(tag);
            if (latest == null && release != null) latest = UpdateCheckService.ParseVersion(release.Name);
            if (release == null || latest == null)
            {
                plan.Kind = FlowsealPlanKind.Error;
                plan.Error = Strings.UpdateVersionUnparseable;
                plan.Message = string.Format(Strings.UpdateCheckErrorFormat, Strings.UpdatesFlowsealName, plan.Error);
                return plan;
            }

            plan.Release = release;
            plan.LatestVersion = UpdateCheckService.FormatVersion(latest);
            if (installed == null)
            {
                plan.Kind = FlowsealPlanKind.InstalledUnknown;
                plan.Message = string.Format(Strings.UpdateInstalledUnknownFormat, Strings.UpdatesFlowsealName, plan.LatestVersion);
                return plan;
            }
            if (UpdateCheckService.CompareVersions(latest, installed) <= 0)
            {
                plan.Kind = FlowsealPlanKind.UpToDate;
                plan.Message = string.Format(Strings.UpdateUpToDateFormat, Strings.UpdatesFlowsealName, plan.InstalledVersion, plan.LatestVersion);
                return plan;
            }

            List<GitHubAsset> zips = new List<GitHubAsset>();
            if (release.Assets != null)
            {
                foreach (GitHubAsset asset in release.Assets)
                {
                    if (asset == null || string.IsNullOrEmpty(asset.Name)) continue;
                    if (!asset.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;
                    zips.Add(asset);
                }
            }
            if (zips.Count == 0)
            {
                plan.Kind = FlowsealPlanKind.Error;
                plan.Error = Strings.UpdateFlowsealNoZip;
                plan.Message = string.Format(Strings.UpdateCheckErrorFormat, Strings.UpdatesFlowsealName, plan.Error);
                return plan;
            }
            if (zips.Count > 1)
            {
                plan.Kind = FlowsealPlanKind.Error;
                plan.Error = string.Format(Strings.UpdateFlowsealManyZipsFormat,
                    string.Join(", ", zips.Select(a => a.Name).ToArray()));
                plan.Message = string.Format(Strings.UpdateCheckErrorFormat, Strings.UpdatesFlowsealName, plan.Error);
                return plan;
            }

            GitHubAsset zip = zips[0];
            string urlError;
            if (!GitHubHosts.IsAllowedUrl(zip.DownloadUrl, out urlError))
            {
                plan.Kind = FlowsealPlanKind.Error;
                plan.Error = string.Format(Strings.UpdateAssetUrlNotAllowedFormat, zip.DownloadUrl ?? "");
                plan.Message = string.Format(Strings.UpdateCheckErrorFormat, Strings.UpdatesFlowsealName, plan.Error);
                return plan;
            }

            plan.Kind = FlowsealPlanKind.UpdateAvailable;
            plan.ZipAsset = zip;
            plan.AssetName = zip.Name;
            plan.Size = zip.Size;
            plan.Digest = zip.Digest ?? "";
            plan.DownloadUrl = zip.DownloadUrl;
            plan.SourceUrl = string.IsNullOrEmpty(release.HtmlUrl) ? zip.DownloadUrl : release.HtmlUrl;
            plan.Message = string.Format(Strings.UpdateAvailableFormat, Strings.UpdatesFlowsealName, plan.InstalledVersion, plan.LatestVersion);
            return plan;
        }

        // ------------------------------------------------------------------ Установка

        public FlowsealInstallResult Install(string zapretDir, FlowsealUpdatePlan plan, bool restartIfRunning,
            string preferredConfig, Func<bool> isCancelled)
        {
            FlowsealInstallResult result = new FlowsealInstallResult();
            if (plan == null || !plan.CanInstall)
            {
                result.Kind = FlowsealInstallKind.Error;
                result.Error = Strings.UpdateFlowsealNotConfigured;
                return result;
            }
            result.OldVersion = plan.InstalledVersion;
            result.NewVersion = plan.LatestVersion;

            string tempDir = null;
            UpdateLogFile log = new UpdateLogFile(_logDirectory, _localNow());
            result.LogPath = log.Path;
            try
            {
                log.Write(string.Format(Strings.UpdateLogFlowsealInstallFormat,
                    plan.InstalledVersion + " -> " + plan.LatestVersion + " (" + plan.AssetName + ", " + plan.Size + " B)"));
                if (string.IsNullOrEmpty(zapretDir) || FlowsealConfigs.ValidateFolder(zapretDir) != null)
                {
                    return Fail(result, log, FlowsealInstallKind.Error, Strings.UpdateFlowsealNotConfigured);
                }
                if (Cancelled(isCancelled))
                {
                    result.Kind = FlowsealInstallKind.Cancelled;
                    result.Error = Strings.UpdateDownloadCancelled;
                    log.Write("Отменено до скачивания.");
                    return result;
                }

                AppendLog(log, "Проверка процессов и службы перед скачиванием.");
                BypassSnapshot snapshot = TakeSnapshot();
                if (snapshot.AnyServiceOwned || snapshot.Kind == BypassKind.ServiceManaged)
                {
                    string service = string.IsNullOrEmpty(snapshot.RunningServiceName) ? "zapret" : snapshot.RunningServiceName;
                    result.Kind = FlowsealInstallKind.ServiceManagedBlocked;
                    result.Error = string.Format(Strings.UpdateFlowsealServiceRunningFormat, service);
                    log.Write(result.Error);
                    return result;
                }
                bool serviceInstalledWarning = snapshot.InstalledZapretService
                    && !string.Equals(snapshot.ZapretServiceState, "Running", StringComparison.OrdinalIgnoreCase);
                if (serviceInstalledWarning)
                {
                    result.Warning = Strings.UpdateFlowsealServiceInstalledWarning;
                    log.Write(result.Warning);
                }

                // 1. Скачивание во временную папку updates\flowseal-<версия>-<время>.
                tempDir = CreateUniqueDirectory(UpdatesRoot, "flowseal-" + SafeToken(plan.LatestVersion) + "-" + _localNow().ToString("yyyyMMdd-HHmmss"));
                string zipPath = Path.Combine(tempDir, UpdateFiles.SafeFileName(plan.AssetName));
                log.Write("Скачивание: " + plan.DownloadUrl);
                DownloadResult download = _downloader.Download(plan.DownloadUrl, zipPath, MaxArchiveBytes, _downloadTimeoutMs, isCancelled, null);
                if (download == null)
                {
                    return Fail(result, log, FlowsealInstallKind.Error, "нет результата загрузки");
                }
                if (!download.Success)
                {
                    if (download.Cancelled || Cancelled(isCancelled))
                    {
                        result.Kind = FlowsealInstallKind.Cancelled;
                        result.Error = Strings.UpdateDownloadCancelled;
                        log.Write("Загрузка отменена.");
                        return result;
                    }
                    return Fail(result, log, FlowsealInstallKind.Error, download.Error ?? "ошибка загрузки");
                }
                log.Write("Скачано байт: " + download.Bytes);

                long actualSize = UpdateFiles.FileLength(zipPath);
                if (plan.Size > 0 && actualSize != plan.Size)
                {
                    return Fail(result, log, FlowsealInstallKind.Error,
                        string.Format(Strings.UpdateFileSizeMismatchFormat, actualSize, plan.Size));
                }

                string actualHash = UpdateFiles.Sha256File(zipPath);
                log.Write("SHA-256 архива: " + actualHash);
                if (!string.IsNullOrEmpty(plan.Digest))
                {
                    string expectedDigest;
                    if (!TryParseDigest(plan.Digest, out expectedDigest))
                        return Fail(result, log, FlowsealInstallKind.Error, string.Format(Strings.UpdateDigestInvalidFormat, plan.Digest));
                    if (!string.Equals(expectedDigest, actualHash, StringComparison.OrdinalIgnoreCase))
                        return Fail(result, log, FlowsealInstallKind.Error, string.Format(Strings.UpdateDigestMismatchFormat, expectedDigest, actualHash));
                    log.Write("Digest GitHub подтверждён.");
                }

                // 2. Распаковка и проверка структуры/версии в staging до остановки bypass.
                if (Cancelled(isCancelled))
                {
                    result.Kind = FlowsealInstallKind.Cancelled;
                    result.Error = Strings.UpdateDownloadCancelled;
                    return result;
                }
                string stagingDir = Path.Combine(tempDir, "staging");
                string flowsealRoot;
                string extractError;
                if (!TryExtractAndValidate(zipPath, stagingDir, plan.LatestVersion, out flowsealRoot, out extractError))
                {
                    return Fail(result, log, FlowsealInstallKind.Error, extractError);
                }
                log.Write("Архив распакован и проверен в staging: " + flowsealRoot);

                // Повторная проверка службы непосредственно перед изменениями.
                snapshot = TakeSnapshot();
                if (snapshot.AnyServiceOwned || snapshot.Kind == BypassKind.ServiceManaged)
                {
                    string service = string.IsNullOrEmpty(snapshot.RunningServiceName) ? "zapret" : snapshot.RunningServiceName;
                    result.Kind = FlowsealInstallKind.ServiceManagedBlocked;
                    result.Error = string.Format(Strings.UpdateFlowsealServiceRunningFormat, service);
                    log.Write(result.Error);
                    return result;
                }
                if (snapshot.InstalledZapretService
                    && !string.Equals(snapshot.ZapretServiceState, "Running", StringComparison.OrdinalIgnoreCase))
                {
                    serviceInstalledWarning = true;
                    result.Warning = Strings.UpdateFlowsealServiceInstalledWarning;
                }

                try { UpdateFiles.EnsureNoReparsePoints(zapretDir); }
                catch (Exception ex)
                {
                    return Fail(result, log, FlowsealInstallKind.Error, ex.Message);
                }

                // 3. Полный бэкап папки Flowseal.
                string backupDir = CreateUniqueDirectory(BackupsRoot, "flowseal-" + SafeToken(plan.InstalledVersion) + "-" + _localNow().ToString("yyyyMMdd-HHmmss"));
                try
                {
                    UpdateFiles.CopyDirectory(zapretDir, backupDir);
                    if (!UpdateFiles.TreesHaveSameFiles(zapretDir, backupDir)
                        || !File.Exists(Path.Combine(Path.Combine(backupDir, "bin"), "winws2.exe"))
                        || !File.Exists(Path.Combine(backupDir, "service.bat")))
                        throw new IOException(Strings.UpdateFlowsealZipStructure);
                }
                catch (Exception ex)
                {
                    UpdateFiles.TryDeleteDirectory(backupDir);
                    return Fail(result, log, FlowsealInstallKind.Error, string.Format(Strings.UpdateFlowsealBackupFailedFormat, ex.Message));
                }
                result.BackupPath = backupDir;
                log.Write("Бэкап папки: " + backupDir);

                // 4. Пользовательские файлы имеют приоритет над архивом.
                List<string> userFilesPresent = new List<string>();
                foreach (string relative in UserFiles)
                {
                    string oldPath = UpdateFiles.ResolveUnderRoot(zapretDir, relative);
                    if (!File.Exists(oldPath)) continue;
                    string newPath = UpdateFiles.ResolveUnderRoot(flowsealRoot, relative);
                    string parent = Path.GetDirectoryName(newPath);
                    if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                    File.Copy(oldPath, newPath, true);
                    userFilesPresent.Add(relative);
                    log.Write("Сохранён пользовательский файл: " + relative);
                }

                // 4b. Собственные файлы Zapret Tray (exe рядом с Flowseal): копия во временную папку,
                // при замене не удаляются и возвращаются в zapretDir, даже если exe запущен из этой папки.
                string ownDir = Path.Combine(tempDir, "own");
                List<string> ownFilesPresent = new List<string>();
                foreach (string relative in OwnFiles)
                {
                    string oldPath = UpdateFiles.ResolveUnderRoot(zapretDir, relative);
                    if (!File.Exists(oldPath)) continue;
                    Directory.CreateDirectory(ownDir);
                    File.Copy(oldPath, Path.Combine(ownDir, relative), true);
                    ownFilesPresent.Add(relative);
                    log.Write("Сохранён собственный файл: " + relative);
                }

                // 5. Остановка только ручного bypass (служба не трогается).
                bool manualWasRunning = snapshot.Kind == BypassKind.RunningManual;
                result.ManualWasRunning = manualWasRunning;
                if (Cancelled(isCancelled))
                {
                    result.Kind = FlowsealInstallKind.Cancelled;
                    result.Error = Strings.UpdateDownloadCancelled;
                    log.Write("Отменено до остановки bypass.");
                    return result;
                }
                if (snapshot.Processes.Count > 0)
                {
                    log.Write("Остановка ручного bypass: PID " + string.Join(",", snapshot.Processes.Select(p => p.Pid.ToString()).ToArray()));
                    StopResult stop = _stopper.StopManual();
                    if (stop == null) stop = new StopResult { Kind = StopResultKind.Error, Error = "нет результата" };
                    if (stop.Kind == StopResultKind.RefusedService)
                    {
                        string service = string.IsNullOrEmpty(stop.ServiceName) ? "zapret" : stop.ServiceName;
                        result.Kind = FlowsealInstallKind.ServiceManagedBlocked;
                        result.Error = string.Format(Strings.UpdateFlowsealServiceRunningFormat, service);
                        log.Write(result.Error);
                        return result;
                    }
                    if (stop.Kind != StopResultKind.Stopped && stop.Kind != StopResultKind.NotRunning)
                    {
                        string detail = stop.Kind == StopResultKind.StillRunning
                            ? "процессы не завершились за 5 с"
                            : (string.IsNullOrEmpty(stop.Error) ? "ошибка остановки" : stop.Error);
                        return Fail(result, log, FlowsealInstallKind.Error, string.Format(Strings.UpdateFlowsealStopFailedFormat, detail));
                    }
                    log.Write("Ручной bypass остановлен.");
                }

                // 6. Замена содержимого папки строго внутри zapretDir; при любой ошибке — полный откат.
                try
                {
                    if (BeforeSwapHook != null) BeforeSwapHook(zapretDir);
                    UpdateFiles.DeleteDirectoryContents(zapretDir, OwnFiles);
                    UpdateFiles.CopyDirectory(flowsealRoot, zapretDir, OwnFiles);
                    if (AfterCopyHook != null) AfterCopyHook(zapretDir);
                    RestoreOwnFiles(zapretDir, ownDir, ownFilesPresent, log);
                    VerifyInstalled(zapretDir, flowsealRoot, plan.LatestVersion, ownFilesPresent.ToArray());
                }
                catch (Exception ex)
                {
                    log.Write("Ошибка замены: " + ex.Message);
                    string rollbackError;
                    bool rollbackOk = TryRollback(zapretDir, backupDir, plan.InstalledVersion, out rollbackError);
                    if (rollbackOk)
                    {
                        result.Kind = FlowsealInstallKind.RolledBack;
                        result.Error = ex.Message;
                        result.Message = string.Format(Strings.UpdateFlowsealRolledBackFormat, result.Error, backupDir);
                        log.Write("Выполнен полный откат из бэкапа: " + backupDir);
                    }
                    else
                    {
                        result.Kind = FlowsealInstallKind.RollbackFailed;
                        result.Error = ex.Message + " (" + string.Format(Strings.UpdateFlowsealRollbackFailedDetailFormat, rollbackError) + ")";
                        result.Message = string.Format(Strings.UpdateFlowsealRollbackFailedFormat, ex.Message, backupDir);
                        log.Write("ОТКАТ НЕ УДАЛСЯ: " + rollbackError + "; бэкап: " + backupDir);
                    }
                    LogFiles.AppendAppLog(_logDirectory, string.Format(Strings.UpdateLogFlowsealInstallFormat,
                        result.Kind + ": " + result.Error + "; backup=" + backupDir));
                    return result;
                }

                log.Write("Папка заменена и проверена. Версия: " + plan.LatestVersion);
                result.Kind = serviceInstalledWarning ? FlowsealInstallKind.InstalledWithWarning : FlowsealInstallKind.Installed;
                if (serviceInstalledWarning && string.IsNullOrEmpty(result.Warning)) result.Warning = Strings.UpdateFlowsealServiceInstalledWarning;
                result.Message = string.Format(Strings.UpdateFlowsealUpdatedMessageFormat, plan.InstalledVersion, plan.LatestVersion, backupDir);

                // 7. Перезапуск обхода (только при отдельном обновлении по кнопке).
                if (restartIfRunning && manualWasRunning)
                {
                    RestartBypass(result, zapretDir, preferredConfig, log);
                }
                LogFiles.AppendAppLog(_logDirectory, string.Format(Strings.UpdateLogFlowsealInstallFormat,
                    plan.InstalledVersion + " -> " + plan.LatestVersion + " ok; backup=" + backupDir +
                    (result.RestartAttempted ? "; restart=" + (result.RestartOk ? "ok" : "fail:" + result.RestartError) + " alt=" + result.RestartAlt : "")));
                return result;
            }
            catch (Exception ex)
            {
                if (result.Kind == FlowsealInstallKind.Error || result.Kind == FlowsealInstallKind.Installed || result.Kind == FlowsealInstallKind.InstalledWithWarning)
                {
                    result.Kind = FlowsealInstallKind.Error;
                    result.Error = string.IsNullOrEmpty(ex.Message) ? "неизвестная ошибка" : ex.Message;
                }
                log.Write("Исключение: " + ex);
                return result;
            }
            finally
            {
                if (!string.IsNullOrEmpty(tempDir)) UpdateFiles.TryDeleteDirectory(tempDir);
                log.Dispose();
            }
        }

        private static FlowsealInstallResult Fail(FlowsealInstallResult result, UpdateLogFile log, FlowsealInstallKind kind, string error)
        {
            result.Kind = kind;
            result.Error = string.IsNullOrEmpty(error) ? "неизвестная ошибка" : error;
            log.Write("Ошибка: " + result.Error);
            return result;
        }

        private void AppendLog(UpdateLogFile log, string message)
        {
            log.Write(message);
        }

        private BypassSnapshot TakeSnapshot()
        {
            List<BypassProcessInfo> processes;
            try { processes = _processApi.List() ?? new List<BypassProcessInfo>(); }
            catch (Exception) { processes = new List<BypassProcessInfo>(); }
            ServiceSnapshot services;
            try { services = _serviceProbe.Query() ?? new ServiceSnapshot { Available = false, Error = "empty" }; }
            catch (Exception ex) { services = new ServiceSnapshot { Available = false, Error = ex.Message }; }
            return BypassMonitor.Evaluate(processes, services);
        }

        private void RestartBypass(FlowsealInstallResult result, string zapretDir, string preferredConfig, UpdateLogFile log)
        {
            result.RestartAttempted = true;
            try
            {
                List<string> configs = FlowsealConfigs.List(zapretDir);
                string alt = FlowsealConfigs.FindIgnoreCase(configs, preferredConfig);
                if (alt == null)
                {
                    alt = FlowsealConfigs.ResolveDefault(configs, FlowsealConfigs.ReadLastChoice(_localAppData));
                    if (!string.IsNullOrEmpty(alt) && !string.Equals(alt, preferredConfig, StringComparison.OrdinalIgnoreCase))
                    {
                        result.RestartFallback = true;
                        log.Write(string.Format(Strings.UpdateFlowsealRestartFallbackFormat, alt));
                    }
                }
                if (string.IsNullOrEmpty(alt))
                {
                    result.RestartOk = false;
                    result.RestartAlt = "";
                    result.RestartError = Strings.UpdateFlowsealRestartNoConfigs;
                    log.Write("Перезапуск невозможен: " + result.RestartError);
                    return;
                }
                result.RestartAlt = alt;
                log.Write("Перезапуск bypass: ALT «" + alt + "»");
                EngineRunResult run;
                try { run = _engine.Run(EngineCommands.LaunchAlt(zapretDir, alt), null); }
                catch (Exception ex)
                {
                    run = new EngineRunResult();
                    run.Started = false;
                    run.ExitCode = -1;
                    run.LaunchError = ex.Message;
                }
                result.RestartResult = run;
                result.RestartOk = run != null && run.Started && run.ExitCode == 0;
                if (result.RestartOk)
                {
                    result.RestartError = "";
                }
                else if (run == null)
                {
                    result.RestartError = "нет результата";
                }
                else if (!run.Started)
                {
                    result.RestartError = string.Format(Strings.UpdateFlowsealRestartNotStartedFormat,
                        string.IsNullOrEmpty(run.LaunchError) ? "неизвестная ошибка" : run.LaunchError);
                }
                else
                {
                    result.RestartError = string.Format(Strings.UpdateFlowsealRestartCodeFormat, run.ExitCode);
                }
                LogFiles.AppendAppLog(_logDirectory, string.Format(Strings.UpdateFlowsealRestartLogFormat,
                    alt, run != null && run.Started, run != null && run.Started ? run.ExitCode : -1, result.RestartError));
                log.Write("Перезапуск bypass: " + (result.RestartOk ? "ok" : "ошибка: " + result.RestartError));
            }
            catch (Exception ex)
            {
                result.RestartOk = false;
                result.RestartError = ex.Message ?? "ошибка";
                log.Write("Перезапуск bypass: исключение " + ex.Message);
            }
        }

        private static void RestoreOwnFiles(string zapretDir, string ownDir, List<string> ownFiles, UpdateLogFile log)
        {
            foreach (string relative in ownFiles)
            {
                string saved = Path.Combine(ownDir, relative);
                if (!File.Exists(saved)) continue;
                string target = UpdateFiles.ResolveUnderRoot(zapretDir, relative);
                if (UpdateFiles.FilesEqual(saved, target)) continue;
                File.Copy(saved, target, true);
                log.Write("Возвращён собственный файл: " + relative);
            }
        }

        private static void VerifyInstalled(string zapretDir, string flowsealRoot, string expectedVersion, string[] allowedOwnFiles)
        {
            // В zapretDir допустимы только собственные файлы Zapret Tray (exe/.old), произвольный чужой файл — ошибка.
            if (!UpdateFiles.TreesHaveSameFiles(flowsealRoot, zapretDir, allowedOwnFiles))
                throw new IOException(string.Format(Strings.UpdateFlowsealVerifyFailedFormat, "состав файлов не совпадает"));
            if (!File.Exists(Path.Combine(Path.Combine(zapretDir, "bin"), "winws2.exe")))
                throw new IOException(string.Format(Strings.UpdateFlowsealVerifyFailedFormat, "нет bin\\winws2.exe"));
            if (!File.Exists(Path.Combine(zapretDir, "service.bat")))
                throw new IOException(string.Format(Strings.UpdateFlowsealVerifyFailedFormat, "нет service.bat"));
            if (FlowsealConfigs.List(zapretDir).Count == 0)
                throw new IOException(string.Format(Strings.UpdateFlowsealVerifyFailedFormat, "нет general*.bat"));
            string actual = UpdateCheckService.ReadFlowsealVersion(zapretDir);
            Version actualVersion = UpdateCheckService.ParseVersion(actual);
            Version expected = UpdateCheckService.ParseVersion(expectedVersion);
            if (actualVersion == null || expected == null || UpdateCheckService.CompareVersions(actualVersion, expected) != 0)
                throw new IOException(string.Format(Strings.UpdateFlowsealVerifyFailedFormat,
                    string.Format(Strings.UpdateFlowsealZipVersionFormat, string.IsNullOrEmpty(actual) ? Strings.ValueNone : actual, expectedVersion)));
        }

        private static bool TryRollback(string zapretDir, string backupDir, string oldVersion, out string error)
        {
            error = "";
            try
            {
                // Собственные файлы, уже совпадающие с бэкапом (в т.ч. запущенный exe), не удаляем и не перезаписываем.
                List<string> ownKeep = new List<string>();
                foreach (string relative in OwnFiles)
                {
                    string current = UpdateFiles.ResolveUnderRoot(zapretDir, relative);
                    string saved = UpdateFiles.ResolveUnderRoot(backupDir, relative);
                    if (UpdateFiles.FilesEqual(saved, current)) ownKeep.Add(relative);
                }
                string[] keep = ownKeep.ToArray();
                UpdateFiles.DeleteDirectoryContents(zapretDir, keep);
                UpdateFiles.CopyDirectory(backupDir, zapretDir, keep);
                if (!UpdateFiles.TreesHaveSameFiles(backupDir, zapretDir))
                {
                    error = "состав файлов не совпадает с бэкапом";
                    return false;
                }
                if (!File.Exists(Path.Combine(Path.Combine(zapretDir, "bin"), "winws2.exe")))
                {
                    error = "нет bin\\winws2.exe";
                    return false;
                }
                if (!File.Exists(Path.Combine(zapretDir, "service.bat")))
                {
                    error = "нет service.bat";
                    return false;
                }
                Version expected = UpdateCheckService.ParseVersion(oldVersion);
                if (expected != null)
                {
                    Version actual = UpdateCheckService.ParseVersion(UpdateCheckService.ReadFlowsealVersion(zapretDir));
                    if (actual == null || UpdateCheckService.CompareVersions(actual, expected) != 0)
                    {
                        error = "версия восстановленной папки не совпадает с прежней";
                        return false;
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message ?? "ошибка";
                return false;
            }
        }

        // ------------------------------------------------------------------ ZIP

        public static bool TryParseDigest(string digest, out string sha256Hex)
        {
            sha256Hex = "";
            if (string.IsNullOrEmpty(digest)) return false;
            string text = digest.Trim();
            if (!text.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) return false;
            string hex = text.Substring("sha256:".Length).Trim();
            if (hex.Length != 64) return false;
            for (int i = 0; i < hex.Length; i++)
            {
                char c = hex[i];
                bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!ok) return false;
            }
            sha256Hex = hex.ToUpperInvariant();
            return true;
        }

        /// <summary>Распаковка с защитой от zip-slip, проверкой CRC/размера, структуры Flowseal и версии.</summary>
        public static bool TryExtractAndValidate(string zipPath, string stagingDir, string expectedVersion,
            out string flowsealRoot, out string error)
        {
            flowsealRoot = "";
            error = "";
            try
            {
                List<uint> centralCrcs = ReadCentralDirectoryCrcs(zipPath);
                if (centralCrcs == null)
                {
                    error = string.Format(Strings.UpdateFlowsealZipInvalidFormat, "не удалось прочитать центральный каталог");
                    return false;
                }
                Directory.CreateDirectory(stagingDir);
                long total = 0;
                int count = 0;
                int entryIndex = 0;
                using (FileStream file = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (ZipArchive archive = new ZipArchive(file, ZipArchiveMode.Read))
                {
                    if (archive.Entries.Count != centralCrcs.Count)
                    {
                        error = string.Format(Strings.UpdateFlowsealZipInvalidFormat, "число записей не совпадает с центральным каталогом");
                        return false;
                    }
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        uint expectedCrc = centralCrcs[entryIndex];
                        entryIndex++;
                        count++;
                        if (count > MaxArchiveEntries)
                        {
                            error = Strings.UpdateFlowsealZipTooBig;
                            return false;
                        }
                        string raw = (entry.FullName ?? "").Replace('\\', '/');
                        if (raw.Length == 0) continue;

                        string target;
                        try { target = UpdateFiles.ResolveUnderRoot(stagingDir, raw); }
                        catch (Exception ex)
                        {
                            error = "опасный путь в архиве «" + entry.FullName + "»: " + ex.Message;
                            return false;
                        }

                        bool isDirectory = raw.EndsWith("/", StringComparison.Ordinal) || string.IsNullOrEmpty(entry.Name);
                        if (isDirectory)
                        {
                            Directory.CreateDirectory(target);
                            continue;
                        }

                        total += entry.Length;
                        if (total > MaxExtractedBytes || entry.Length < 0)
                        {
                            error = Strings.UpdateFlowsealZipTooBig;
                            return false;
                        }
                        string parent = Path.GetDirectoryName(target);
                        if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                        uint crc = 0xFFFFFFFFu;
                        long written = 0;
                        try
                        {
                            using (Stream input = entry.Open())
                            using (FileStream output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None))
                            {
                                byte[] buffer = new byte[65536];
                                while (true)
                                {
                                    int read = input.Read(buffer, 0, buffer.Length);
                                    if (read <= 0) break;
                                    written += read;
                                    if (written > MaxExtractedBytes)
                                    {
                                        error = Strings.UpdateFlowsealZipTooBig;
                                        return false;
                                    }
                                    for (int i = 0; i < read; i++)
                                        crc = CrcTable[(crc ^ buffer[i]) & 0xFF] ^ (crc >> 8);
                                    output.Write(buffer, 0, read);
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            error = string.Format(Strings.UpdateFlowsealZipInvalidFormat, ex.Message);
                            return false;
                        }
                        crc ^= 0xFFFFFFFFu;
                        if (written != entry.Length || crc != expectedCrc)
                        {
                            error = string.Format(Strings.UpdateFlowsealZipInvalidFormat,
                                "не совпала контрольная сумма или размер «" + entry.FullName + "»");
                            return false;
                        }
                    }
                }

                string[] topDirs = Directory.GetDirectories(stagingDir);
                string[] topFiles = Directory.GetFiles(stagingDir);
                string root = (topFiles.Length == 0 && topDirs.Length == 1) ? topDirs[0] : stagingDir;
                if (!File.Exists(Path.Combine(Path.Combine(root, "bin"), "winws2.exe"))
                    || !File.Exists(Path.Combine(root, "service.bat"))
                    || FlowsealConfigs.List(root).Count == 0)
                {
                    error = Strings.UpdateFlowsealZipStructure;
                    return false;
                }
                string actual = UpdateCheckService.ReadFlowsealVersion(root);
                Version actualVersion = UpdateCheckService.ParseVersion(actual);
                Version expected = UpdateCheckService.ParseVersion(expectedVersion);
                if (actualVersion == null || expected == null || UpdateCheckService.CompareVersions(actualVersion, expected) != 0)
                {
                    error = string.Format(Strings.UpdateFlowsealZipVersionFormat,
                        string.IsNullOrEmpty(actual) ? Strings.ValueNone : actual, expectedVersion ?? "");
                    return false;
                }
                flowsealRoot = root;
                return true;
            }
            catch (Exception ex)
            {
                error = string.Format(Strings.UpdateFlowsealZipInvalidFormat, ex.Message);
                return false;
            }
        }

        /// <summary>CRC32 всех записей из центрального каталога ZIP (в порядке следования). null — каталог повреждён.</summary>
        private static List<uint> ReadCentralDirectoryCrcs(string zipPath)
        {
            try
            {
                using (FileStream stream = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (BinaryReader reader = new BinaryReader(stream))
                {
                    long length = stream.Length;
                    if (length < 22) return null;
                    int tailLength = (int)Math.Min(length, 65557);
                    byte[] tail = new byte[tailLength];
                    stream.Position = length - tailLength;
                    int read = stream.Read(tail, 0, tailLength);
                    if (read != tailLength) return null;
                    int eocd = -1;
                    for (int i = tailLength - 22; i >= 0; i--)
                    {
                        if (tail[i] == 0x50 && tail[i + 1] == 0x4B && tail[i + 2] == 0x05 && tail[i + 3] == 0x06)
                        {
                            eocd = i;
                            break;
                        }
                    }
                    if (eocd < 0) return null;
                    int totalEntries = BitConverter.ToUInt16(tail, eocd + 10);
                    uint cdSize = BitConverter.ToUInt32(tail, eocd + 12);
                    uint cdOffset = BitConverter.ToUInt32(tail, eocd + 16);
                    if (cdOffset == 0xFFFFFFFFu || totalEntries == 0xFFFF) return null; // ZIP64 не поддерживается
                    if ((long)cdOffset + cdSize > length) return null;
                    stream.Position = cdOffset;
                    List<uint> result = new List<uint>(totalEntries);
                    for (int i = 0; i < totalEntries; i++)
                    {
                        if (stream.Position + 46 > length) return null;
                        uint sig = reader.ReadUInt32();
                        if (sig != 0x02014B50u) return null;
                        reader.ReadUInt16(); // version made by
                        reader.ReadUInt16(); // version needed
                        reader.ReadUInt16(); // flags
                        reader.ReadUInt16(); // method
                        reader.ReadUInt16(); // time
                        reader.ReadUInt16(); // date
                        uint crc = reader.ReadUInt32();
                        reader.ReadUInt32(); // compressed
                        reader.ReadUInt32(); // uncompressed
                        int nameLen = reader.ReadUInt16();
                        int extraLen = reader.ReadUInt16();
                        int commentLen = reader.ReadUInt16();
                        stream.Position += 12 + nameLen + extraLen + commentLen;
                        if (stream.Position > length) return null;
                        result.Add(crc);
                    }
                    return result;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static uint[] BuildCrcTable()
        {
            uint[] table = new uint[256];
            for (uint i = 0; i < 256; i++)
            {
                uint c = i;
                for (int k = 0; k < 8; k++)
                    c = ((c & 1) != 0) ? (0xEDB88320u ^ (c >> 1)) : (c >> 1);
                table[i] = c;
            }
            return table;
        }

        public static string SafeToken(string value)
        {
            if (string.IsNullOrEmpty(value)) return "x";
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            foreach (char c in value.Trim())
            {
                bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || c == '.' || c == '-' || c == '_';
                sb.Append(ok ? c : '_');
            }
            string result = sb.ToString().Trim('.', '_', '-');
            return result.Length == 0 ? "x" : result;
        }

        public static string CreateUniqueDirectory(string parent, string prefix)
        {
            Directory.CreateDirectory(parent);
            string basePath = Path.Combine(parent, prefix);
            string path = basePath;
            int suffix = 2;
            while (Directory.Exists(path))
            {
                path = basePath + "-" + suffix.ToString();
                suffix++;
            }
            Directory.CreateDirectory(path);
            return path;
        }

        private static bool Cancelled(Func<bool> isCancelled)
        {
            try { return isCancelled != null && isCancelled(); }
            catch (Exception) { return false; }
        }
    }
}
