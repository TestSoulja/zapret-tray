using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using ZapretTray.Core;
using ZapretTray.UI;

[assembly: AssemblyTitle("Zapret Tray")]
[assembly: AssemblyDescription("Zapret Tray — автоматический однокнопочный подбор конфига (Discord + YouTube) для Flowseal/zapret-discord-youtube 2.0.0")]
[assembly: AssemblyCompany("TestSoulja")]
[assembly: AssemblyProduct("Zapret Tray")]
[assembly: AssemblyCopyright("Copyright © 2026 TestSoulja")]
[assembly: ComVisible(false)]
[assembly: Guid("6b0f8e2c-5c1d-4a57-9d0e-7a1c2f3b4d5e")]
[assembly: AssemblyVersion("1.2.3.0")]
[assembly: AssemblyFileVersion("1.2.3.0")]
[assembly: AssemblyInformationalVersion("1.2.3")]

namespace ZapretTray
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            // --chain: однократная цепочка при старте (задача планировщика), --resume-chain: продолжение
            // после self-update с проверок, --self-update-ready <event>: сигнал готовности новому exe.
            StartupArguments startup = StartupArguments.Parse(args);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(localAppData))
                localAppData = Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? "";
            string logDir = Path.Combine(localAppData, "ZapretTray", "logs");

            using (SingleInstanceGuard guard = new SingleInstanceGuard())
            {
                if (!guard.IsOwner)
                {
                    using (MessageDialog dialog = MessageDialog.Info(Strings.AppTitle, Strings.AppTitle, Strings.AlreadyRunning))
                    {
                        DialogOnTop.ShowModal(dialog, null);
                    }
                    return 0;
                }

                Application.ThreadException += delegate (object sender, ThreadExceptionEventArgs e)
                {
                    LogFiles.AppendAppLog(logDir, string.Format(Strings.UnexpectedErrorFormat, e.Exception));
                    try
                    {
                        using (MessageDialog dialog = MessageDialog.Error(Strings.AppTitle, Strings.AppTitle,
                            string.Format(Strings.UnexpectedErrorFormat, e.Exception.Message)))
                        {
                            DialogOnTop.ShowModal(dialog, null);
                        }
                    }
                    catch (Exception) { }
                };
                AppDomain.CurrentDomain.UnhandledException += delegate (object sender, UnhandledExceptionEventArgs e)
                {
                    LogFiles.AppendAppLog(logDir, string.Format(Strings.UnexpectedErrorFormat, e.ExceptionObject));
                };

                try
                {
                    using (Control invoker = new Control())
                    {
                        IntPtr handle = invoker.Handle; // создаёт скрытое окно для маршалинга в UI-поток
                        ControlSynchronizationContext uiContext = new ControlSynchronizationContext(invoker);
                        SynchronizationContext.SetSynchronizationContext(uiContext);

                        SettingsStore settingsStore = new SettingsStore(localAppData);
                        ActiveRunStore activeStore = new ActiveRunStore(localAppData);
                        EngineHost engineHost = new EngineHost(localAppData);
                        IBypassProcessApi processApi = new BypassProcessApi();
                        IServiceProbe serviceProbe = new WmiServiceProbe();
                        BypassMonitor monitor = new BypassMonitor(
                            processApi, serviceProbe, new WmiNetworkSnapshotProvider());
                        BypassStopper stopper = new BypassStopper(processApi, serviceProbe);
                        HostsInspector hostsInspector = new HostsInspector(HostsInspector.SystemHostsPath());
                        DiscordController discord = new DiscordController(new DiscordEnvironment());

                        IGitHubReleaseSource releaseSource = new GitHubReleaseClient(null);
                        IHttpDownloader downloader = new HttpDownloader();
                        FlowsealUpdateService flowsealUpdate = new FlowsealUpdateService(
                            releaseSource, downloader, engineHost, stopper, processApi, serviceProbe,
                            localAppData, logDir);
                        SelfUpdateService selfUpdate = new SelfUpdateService(
                            releaseSource, downloader, new ProcessLauncher(), new EventReadySignalFactory(),
                            new UiThreadLease(guard, uiContext), localAppData, logDir,
                            delegate { return Application.ExecutablePath; });
                        AutostartManager autostart = new AutostartManager(
                            new SchTasksScheduledTaskManager(new SchTasksRunner()),
                            delegate { return Application.ExecutablePath; });

                        AppController controller = new AppController(
                            settingsStore, activeStore, engineHost, monitor, stopper, hostsInspector, discord,
                            localAppData, null, uiContext, null, null, flowsealUpdate, selfUpdate, autostart,
                            null, new ConsoleWindowHider());

                        bool settingsFileExisted = File.Exists(settingsStore.FilePath);
                        controller.Initialize();
                        bool firstRun = !settingsFileExisted || controller.SettingsWereCorrupt;

                        if (firstRun)
                        {
                            string detected = FlowsealConfigs.FindContainingBundle(Application.ExecutablePath);
                            using (Icon appIcon = IconFactory.CreateAppIcon(32))
                            using (FirstRunDialog dialog = new FirstRunDialog(
                                detected ?? "", detected != null, controller.SettingsLoadNotice,
                                controller.ConfigureFirstRun, appIcon, 0f))
                            {
                                if (DialogOnTop.ShowModal(dialog, null) != DialogResult.OK)
                                {
                                    LogFiles.AppendAppLog(logDir, "Первый запуск отменён пользователем.");
                                    return 0;
                                }
                            }
                            controller.RefreshNow();
                        }

                        TrayAppContext tray = new TrayAppContext(controller, startup);
                        Application.Run(tray);
                        return 0;
                    }
                }
                catch (Exception ex)
                {
                    LogFiles.AppendAppLog(logDir, string.Format(Strings.UnexpectedErrorFormat, ex));
                    try
                    {
                        using (MessageDialog dialog = MessageDialog.Error(Strings.AppTitle, Strings.AppTitle,
                            string.Format(Strings.UnexpectedErrorFormat, ex.Message)))
                        {
                            DialogOnTop.ShowModal(dialog, null);
                        }
                    }
                    catch (Exception) { }
                    return 1;
                }
            }
        }
    }
}
