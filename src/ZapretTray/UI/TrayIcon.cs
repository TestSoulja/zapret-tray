using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using ZapretTray.Core;

namespace ZapretTray.UI
{
    /// <summary>Синхронизация колбэков фоновых операций с UI-потоком через скрытый Control.</summary>
    public sealed class ControlSynchronizationContext : SynchronizationContext
    {
        private readonly Control _control;

        public ControlSynchronizationContext(Control control)
        {
            if (control == null) throw new ArgumentNullException("control");
            _control = control;
        }

        public override void Post(SendOrPostCallback d, object state)
        {
            try
            {
                if (_control != null && !_control.IsDisposed && _control.IsHandleCreated)
                    _control.BeginInvoke(d, new object[] { state });
            }
            catch (Exception)
            {
                // Приложение уже завершается.
            }
        }

        public override void Send(SendOrPostCallback d, object state)
        {
            if (_control != null && !_control.IsDisposed && _control.IsHandleCreated && _control.InvokeRequired)
                _control.Invoke(d, new object[] { state });
            else
                d(state);
        }

        public override SynchronizationContext CreateCopy()
        {
            return this;
        }
    }

    /// <summary>Трей: иконка, меню, окно статуса, подтверждения и уведомления.</summary>
    public sealed class TrayAppContext : ApplicationContext
    {
        private const int PollIntervalMs = 2000;
        private const int BusyTickMs = 500;
        private const int StartupProbeDelayMs = 2000;
        private const int BalloonTimeoutMs = 3000;
        private const int BalloonTextMax = 250;
        private const int BalloonTitleMax = 60;

        private readonly AppController _controller;
        private readonly NotifyIcon _notifyIcon;
        private readonly ContextMenuStrip _menu;
        private readonly StatusForm _statusForm;
        private readonly System.Windows.Forms.Timer _pollTimer;
        private readonly System.Windows.Forms.Timer _busyTimer;
        private readonly System.Windows.Forms.Timer _startupProbeTimer;
        private readonly Dictionary<TrayIconKind, Icon> _statusIcons;
        private readonly Icon _appIcon;
        private TrayIconKind? _currentIconKind;
        private bool _exiting;
        private bool _cleanedUp;

        public TrayAppContext(AppController controller)
        {
            if (controller == null) throw new ArgumentNullException("controller");
            _controller = controller;
            _statusIcons = new Dictionary<TrayIconKind, Icon>();
            _appIcon = IconFactory.CreateAppIcon(32);

            _statusForm = new StatusForm(_appIcon);
            _statusForm.StartRequested += delegate { ConfirmAndStart(); };
            _statusForm.StopRequested += delegate { if (!_exiting) _controller.TryStopBypass(); };
            _statusForm.AutoSelectRequested += delegate { ConfirmAndAutoSelect(); };
            _statusForm.ProbeRequested += delegate { if (!_exiting) _controller.TryProbe(); };
            _statusForm.CheckUpdatesRequested += delegate { CheckUpdates(); };
            _statusForm.RestartDiscordRequested += delegate { ConfirmAndRestartDiscord(); };
            _statusForm.RemovePinsRequested += delegate { ConfirmAndRemovePins(); };
            _statusForm.ChooseFolderRequested += delegate { ChooseFolder(); };
            _statusForm.OpenFolderRequested += delegate { OpenZapretFolder(); };
            _statusForm.OpenLogRequested += delegate { OpenLog(); };
            _statusForm.RefreshRequested += delegate { if (!_exiting) _controller.RefreshNow(); };
            _statusForm.ConfigSelected += delegate (string name) { _controller.SelectConfig(name); };

            _menu = new ContextMenuStrip();
            _menu.ShowItemToolTips = true;
            _menu.Renderer = new TrayMenuRenderer();
            _menu.Font = Theme.Font(10f, FontStyle.Regular);
            _menu.Opening += delegate
            {
                if (_exiting) return;
                _controller.RefreshBeforeMenu();
                BuildMenu();
            };

            _notifyIcon = new NotifyIcon();
            _notifyIcon.Icon = GetStatusIcon(TrayIconKind.NotConfigured);
            _currentIconKind = TrayIconKind.NotConfigured;
            _notifyIcon.Text = TrayStatusEvaluator.ClampTooltip(Strings.TooltipNotConfigured);
            _notifyIcon.ContextMenuStrip = _menu;
            _notifyIcon.Visible = true;
            _notifyIcon.MouseClick += delegate (object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) ShowStatus();
            };
            _notifyIcon.BalloonTipClicked += delegate { ShowStatus(); };

            _pollTimer = new System.Windows.Forms.Timer();
            _pollTimer.Interval = PollIntervalMs;
            _pollTimer.Tick += delegate
            {
                if (_exiting) return;
                if (!_controller.State.IsBusy) _controller.RefreshLight();
            };
            _pollTimer.Start();

            _busyTimer = new System.Windows.Forms.Timer();
            _busyTimer.Interval = BusyTickMs;
            _busyTimer.Tick += delegate
            {
                if (_exiting) return;
                if (_controller.State.IsBusy) _controller.TickBusy();
                else _busyTimer.Stop();
            };

            // Автопроверка Discord/YouTube через 2 с после старта трея (один раз, не по таймеру).
            _startupProbeTimer = new System.Windows.Forms.Timer();
            _startupProbeTimer.Interval = StartupProbeDelayMs;
            _startupProbeTimer.Tick += delegate
            {
                _startupProbeTimer.Stop();
                if (_exiting) return;
                _controller.TryAutoProbeOnStartup();
            };
            _startupProbeTimer.Start();

            _controller.StateChanged += OnStateChanged;
            _controller.OperationCompleted += OnOperationCompleted;
            _controller.AutoProbeRequested += OnAutoProbeRequested;

            ApplyState(_controller.State);
        }

        private void OnAutoProbeRequested(object sender, EventArgs e)
        {
            if (_exiting) return;
            _controller.TryProbe();
        }

        private void OnStateChanged(object sender, EventArgs e)
        {
            if (_exiting) return;
            ApplyState(_controller.State);
        }

        private void ApplyState(AppState state)
        {
            if (state == null) return;
            UpdateIcon(state.IconKind);
            string tooltip = TrayStatusEvaluator.ClampTooltip(state.Tooltip);
            _notifyIcon.Text = tooltip;
            _statusForm.Bind(state);
            if (state.IsBusy)
            {
                if (!_busyTimer.Enabled) _busyTimer.Start();
            }
            else if (_busyTimer.Enabled)
            {
                _busyTimer.Stop();
            }
        }

        private Icon GetStatusIcon(TrayIconKind kind)
        {
            Icon icon;
            if (_statusIcons.TryGetValue(kind, out icon)) return icon;
            icon = IconFactory.CreateStatusIcon(kind, IconFactory.DefaultTraySize);
            _statusIcons[kind] = icon;
            return icon;
        }

        private void UpdateIcon(TrayIconKind kind)
        {
            if (_currentIconKind.HasValue && _currentIconKind.Value == kind) return;
            _currentIconKind = kind;
            _notifyIcon.Icon = GetStatusIcon(kind);
        }

        private void OnOperationCompleted(object sender, OperationOutcomeEventArgs e)
        {
            if (_exiting || e == null || e.Outcome == null) return;
            OperationOutcome outcome = e.Outcome;
            if (outcome.IsSuccess)
            {
                string title = Clamp(outcome.Title, BalloonTitleMax);
                string text = Clamp(outcome.Message, BalloonTextMax);
                // Один balloon без звука на успешную операцию; ошибки и оговорки — одним MessageBox.
                _notifyIcon.ShowBalloonTip(BalloonTimeoutMs, title, text, ToolTipIcon.None);
            }
            else
            {
                MessageBoxIcon icon = outcome.IsError ? MessageBoxIcon.Error : MessageBoxIcon.Warning;
                MessageBox.Show(OwnerWindow(), outcome.Message, outcome.Title, MessageBoxButtons.OK, icon);
            }
        }

        private static string Clamp(string text, int max)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string oneLine = text.Replace("\r", " ").Replace("\n", " ").Trim();
            if (oneLine.Length <= max) return oneLine;
            return oneLine.Substring(0, max - 1).TrimEnd() + "…";
        }

        private IWin32Window OwnerWindow()
        {
            return _statusForm.Visible ? (IWin32Window)_statusForm : null;
        }

        private void ShowStatus()
        {
            if (_exiting) return;
            if (!_statusForm.Visible) _statusForm.Show();
            if (_statusForm.WindowState == FormWindowState.Minimized) _statusForm.WindowState = FormWindowState.Normal;
            _statusForm.Activate();
            _controller.RefreshNow();
            _statusForm.BringToFront();
        }

        private void BuildMenu()
        {
            _menu.Items.Clear();
            AppState s = _controller.State;

            // Группа 1: статус и управление
            ToolStripMenuItem open = new ToolStripMenuItem(Strings.MenuOpenStatus);
            open.Font = new Font(open.Font, FontStyle.Bold);
            open.Click += delegate { ShowStatus(); };
            _menu.Items.Add(open);
            _menu.Items.Add(new ToolStripSeparator());

            AddAction(Strings.MenuStart, s.CanStart, s.StartBlockedReason, delegate { ConfirmAndStart(); });
            AddAction(Strings.MenuStop, s.CanStop, s.StopBlockedReason, delegate { _controller.TryStopBypass(); });
            _menu.Items.Add(BuildConfigMenu(s));
            _menu.Items.Add(new ToolStripSeparator());

            // Группа 2: Discord и hosts
            AddAction(Strings.MenuRestartDiscord, s.CanRestartDiscord, s.RestartDiscordBlockedReason,
                delegate { ConfirmAndRestartDiscord(); });
            AddAction(Strings.MenuRemovePins, s.CanRemovePins, s.RemovePinsBlockedReason,
                delegate { ConfirmAndRemovePins(); });
            _menu.Items.Add(new ToolStripSeparator());

            // Группа 2 (шаг 2): автоподбор и проверка Discord/YouTube
            ToolStripMenuItem autoItem = AddAction(Strings.MenuAutoSelect, s.CanAutoSelect, s.AutoSelectBlockedReason,
                delegate { ConfirmAndAutoSelect(); });
            autoItem.ToolTipText = s.CanAutoSelect ? Strings.HintAutoSelect : (s.AutoSelectBlockedReason ?? "");
            AddAction(Strings.MenuProbe, s.CanProbe, s.CanProbe ? "" : s.ProbeBlockedReason,
                delegate { CheckProbe(); });
            _menu.Items.Add(new ToolStripSeparator());

            // Группа 3: папка, лог, обновления, справка
            AddAction(Strings.MenuOpenFolder, s.CanOpenZapretFolder,
                s.CanOpenZapretFolder ? "" : Strings.OpenFolderMissing, delegate { OpenZapretFolder(); });
            AddAction(Strings.MenuOpenLog, true, "", delegate { OpenLog(); });
            ToolStripMenuItem updatesItem = AddAction(Strings.MenuCheckUpdates, s.CanCheckUpdates,
                s.CanCheckUpdates ? "" : s.CheckUpdatesBlockedReason, delegate { CheckUpdates(); });
            if (s.CanCheckUpdates && s.Updates != null && s.Updates.AnyUpdate)
                updatesItem.ToolTipText = Strings.HintUpdateInstallNextStep;

            AddAction(Strings.MenuChooseFolder, s.CanChooseFolder, s.ChooseFolderBlockedReason,
                delegate { ChooseFolder(); });
            AddAction(Strings.MenuAbout, true, "", delegate { ShowAbout(); });
            _menu.Items.Add(new ToolStripSeparator());
            AddAction(Strings.MenuExit, s.CanExit, s.ExitBlockedReason, delegate { ExitApplication(); });
        }

        private ToolStripMenuItem AddAction(string text, bool enabled, string blockedReason, EventHandler click)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text);
            item.Enabled = enabled;
            if (!enabled && !string.IsNullOrEmpty(blockedReason)) item.ToolTipText = blockedReason;
            if (click != null) item.Click += click;
            _menu.Items.Add(item);
            return item;
        }

        private ToolStripMenuItem BuildConfigMenu(AppState s)
        {
            ToolStripMenuItem root = new ToolStripMenuItem(Strings.MenuConfig);
            root.Enabled = s.CanSelectConfig;
            if (!s.CanSelectConfig && !string.IsNullOrEmpty(s.SelectConfigBlockedReason))
                root.ToolTipText = s.SelectConfigBlockedReason;

            if (s.Configs == null || s.Configs.Count == 0)
            {
                ToolStripMenuItem none = new ToolStripMenuItem(Strings.MenuNoConfigs);
                none.Enabled = false;
                root.DropDownItems.Add(none);
                return root;
            }

            foreach (string config in s.Configs)
            {
                string name = config;
                ToolStripMenuItem item = new ToolStripMenuItem(name);
                item.Checked = string.Equals(name, s.SelectedConfig, StringComparison.OrdinalIgnoreCase);
                item.Enabled = s.CanSelectConfig;
                if (!s.CanSelectConfig && !string.IsNullOrEmpty(s.SelectConfigBlockedReason))
                    item.ToolTipText = s.SelectConfigBlockedReason;
                item.Click += delegate { _controller.SelectConfig(name); };
                root.DropDownItems.Add(item);
            }
            return root;
        }

        private bool AnyDiscordRunning()
        {
            try
            {
                IList<string> channels = _controller.GetRunningDiscordChannels();
                return channels != null && channels.Count > 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private bool Confirm(string text)
        {
            DialogResult result = MessageBox.Show(OwnerWindow(), text, Strings.ConfirmTitle,
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            return result == DialogResult.Yes;
        }

        private void ShowInfo(string title, string text)
        {
            MessageBox.Show(OwnerWindow(), text, title, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void ShowWarning(string title, string text)
        {
            MessageBox.Show(OwnerWindow(), text, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void ConfirmAndStart()
        {
            if (_exiting || !_controller.State.CanStart) return;
            if (AnyDiscordRunning() && !Confirm(Strings.ConfirmDiscordRestart)) return;
            _controller.TryStartLaunchAlt();
        }

        private void ConfirmAndAutoSelect()
        {
            if (_exiting || !_controller.State.CanAutoSelect) return;
            string text = AnyDiscordRunning() ? Strings.ConfirmAutoSelectDiscord : Strings.ConfirmAutoSelect;
            if (!Confirm(text)) return;
            _controller.TryAutoSelect();
        }

        private void CheckProbe()
        {
            if (_exiting) return;
            _controller.TryProbe();
        }

        private void CheckUpdates()
        {
            if (_exiting || !_controller.State.CanCheckUpdates) return;
            _controller.TryCheckUpdates();
        }

        private void ConfirmAndRestartDiscord()
        {
            if (_exiting || !_controller.State.CanRestartDiscord) return;
            if (!AnyDiscordRunning())
            {
                ShowInfo(Strings.DiscordNotRunningTitle, Strings.DiscordNotRunningMessage);
                return;
            }
            if (!Confirm(Strings.ConfirmRestartDiscordButton)) return;
            _controller.TryRestartDiscord();
        }

        private void ConfirmAndRemovePins()
        {
            if (_exiting || !_controller.State.CanRemovePins) return;
            bool discord = AnyDiscordRunning();
            string text = discord ? Strings.ConfirmRemovePins : Strings.ConfirmRemovePinsNoDiscord;
            if (!Confirm(text)) return;
            _controller.TryRemovePins();
        }

        private void ChooseFolder()
        {
            if (_exiting || !_controller.State.CanChooseFolder) return;
            string current = _controller.State.ZapretDir ?? "";
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = Strings.FolderBrowserDescription;
                dialog.ShowNewFolderButton = false;
                try
                {
                    if (current.Length > 0 && Directory.Exists(current)) dialog.SelectedPath = current;
                }
                catch (Exception) { }
                if (dialog.ShowDialog(OwnerWindow()) != DialogResult.OK) return;
                string path = dialog.SelectedPath;
                string validation = FlowsealConfigs.ValidateFolder(path);
                if (validation != null)
                {
                    ShowWarning(Strings.FirstRunInvalidTitle, string.Format(Strings.FirstRunInvalidFormat, validation));
                    return;
                }
                string error = _controller.SetZapretDirectory(path);
                if (error != null)
                {
                    ShowWarning(Strings.FirstRunInvalidTitle, error);
                    return;
                }
                _controller.RefreshNow();
            }
        }

        private void OpenZapretFolder()
        {
            if (_exiting) return;
            string dir = _controller.State.ZapretDir ?? "";
            bool exists = false;
            try { exists = dir.Length > 0 && Directory.Exists(dir); }
            catch (Exception) { }
            if (!exists)
            {
                ShowInfo(Strings.ShellErrorTitle, Strings.OpenFolderMissing);
                return;
            }
            try
            {
                ProcessStartInfo info = new ProcessStartInfo("explorer.exe", ArgumentQuoter.Quote(dir));
                info.UseShellExecute = false;
                Process.Start(info);
            }
            catch (Exception ex)
            {
                ShowWarning(Strings.ShellErrorTitle, string.Format(Strings.ShellErrorFormat, ex.Message));
            }
        }

        private void OpenLog()
        {
            if (_exiting) return;
            string path = _controller.GetLatestEngineLogPath();
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                ShowInfo(Strings.ShellErrorTitle, Strings.OpenLogMissing);
                return;
            }
            try
            {
                ProcessStartInfo info = new ProcessStartInfo("notepad.exe", ArgumentQuoter.Quote(path));
                info.UseShellExecute = false;
                Process.Start(info);
            }
            catch (Exception)
            {
                try
                {
                    Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    ShowWarning(Strings.ShellErrorTitle, string.Format(Strings.ShellErrorFormat, ex.Message));
                }
            }
        }

        private void ShowAbout()
        {
            using (AboutForm form = new AboutForm(AppInfo.Version, new EmbeddedAssets()))
            {
                IWin32Window owner = OwnerWindow();
                if (owner != null) form.ShowDialog(owner);
                else form.ShowDialog();
            }
        }

        private void ExitApplication()
        {
            if (_controller.State == null || !_controller.State.CanExit) return;
            _exiting = true;
            Cleanup();
            ExitThread();
        }

        private void Cleanup()
        {
            if (_cleanedUp) return;
            _cleanedUp = true;
            try { _pollTimer.Stop(); _pollTimer.Dispose(); } catch (Exception) { }
            try { _busyTimer.Stop(); _busyTimer.Dispose(); } catch (Exception) { }
            try { _startupProbeTimer.Stop(); _startupProbeTimer.Dispose(); } catch (Exception) { }
            try
            {
                _controller.StateChanged -= OnStateChanged;
                _controller.OperationCompleted -= OnOperationCompleted;
                _controller.AutoProbeRequested -= OnAutoProbeRequested;
            }
            catch (Exception) { }
            try
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
            }
            catch (Exception) { }
            try
            {
                _statusForm.AllowClose = true;
                _statusForm.Close();
                _statusForm.Dispose();
            }
            catch (Exception) { }
            foreach (Icon icon in _statusIcons.Values)
            {
                try { icon.Dispose(); } catch (Exception) { }
            }
            _statusIcons.Clear();
            try { if (_appIcon != null) _appIcon.Dispose(); } catch (Exception) { }
        }

        protected override void ExitThreadCore()
        {
            _exiting = true;
            Cleanup();
            base.ExitThreadCore();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _exiting = true;
                Cleanup();
                try { _menu.Dispose(); } catch (Exception) { }
            }
            base.Dispose(disposing);
        }
    }
}
