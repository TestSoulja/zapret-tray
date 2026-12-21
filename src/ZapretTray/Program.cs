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
[assembly: AssemblyDescription("Zapret Tray — независимый трей-менеджер для Flowseal/zapret-discord-youtube 2.0.0")]
[assembly: AssemblyCompany("TestSoulja")]
[assembly: AssemblyProduct("Zapret Tray")]
[assembly: AssemblyCopyright("Copyright © 2026 TestSoulja")]
[assembly: ComVisible(false)]
[assembly: Guid("6b0f8e2c-5c1d-4a57-9d0e-7a1c2f3b4d5e")]
[assembly: AssemblyVersion("0.2.0.0")]
[assembly: AssemblyFileVersion("0.2.0.0")]
[assembly: AssemblyInformationalVersion("0.2.0")]

namespace ZapretTray
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            // Аргументы --chain / --resume-chain зарезервированы под шаг 3 (автозапуск и цепочка);
            // на шаге 1 они игнорируются.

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
                    MessageBox.Show(Strings.AlreadyRunning, Strings.AppTitle,
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return 0;
                }

                Application.ThreadException += delegate (object sender, ThreadExceptionEventArgs e)
                {
                    LogFiles.AppendAppLog(logDir, string.Format(Strings.UnexpectedErrorFormat, e.Exception));
                    try
                    {
                        MessageBox.Show(string.Format(Strings.UnexpectedErrorFormat, e.Exception.Message),
                            Strings.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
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
                        BypassMonitor monitor = new BypassMonitor(
                            new BypassProcessApi(), new WmiServiceProbe(), new WmiNetworkSnapshotProvider());
                        BypassStopper stopper = new BypassStopper(new BypassProcessApi(), new WmiServiceProbe());
                        HostsInspector hostsInspector = new HostsInspector(HostsInspector.SystemHostsPath());
                        DiscordController discord = new DiscordController(new DiscordEnvironment());

                        AppController controller = new AppController(
                            settingsStore, activeStore, engineHost, monitor, stopper, hostsInspector, discord,
                            localAppData, null, uiContext);

                        bool settingsFileExisted = File.Exists(settingsStore.FilePath);
                        controller.Initialize();
                        bool firstRun = !settingsFileExisted || controller.SettingsWereCorrupt;

                        if (firstRun)
                        {
                            string detected = FlowsealConfigs.FindContainingBundle(Application.ExecutablePath);
                            using (Icon appIcon = IconFactory.CreateAppIcon(32))
                            using (FirstRunDialog dialog = new FirstRunDialog(
                                detected ?? "", detected != null, controller.SettingsWereCorrupt,
                                controller.SetZapretDirectory, appIcon))
                            {
                                if (dialog.ShowDialog() != DialogResult.OK)
                                {
                                    LogFiles.AppendAppLog(logDir, "Первый запуск отменён пользователем.");
                                    return 0;
                                }
                            }
                            controller.RefreshNow();
                        }

                        TrayAppContext tray = new TrayAppContext(controller);
                        Application.Run(tray);
                        return 0;
                    }
                }
                catch (Exception ex)
                {
                    LogFiles.AppendAppLog(logDir, string.Format(Strings.UnexpectedErrorFormat, ex));
                    MessageBox.Show(string.Format(Strings.UnexpectedErrorFormat, ex.Message),
                        Strings.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return 1;
                }
            }
        }
    }
}
