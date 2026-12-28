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
        // 0.6.0: 2 с при открытом окне/операции/меню, 10 с в фоне (скрытое окно без операции).
        private const int PollIntervalMs = BackgroundPolling.ForegroundIntervalMs;
        private const int BackgroundPollIntervalMs = BackgroundPolling.BackgroundIntervalMs;
        private const int BusyTickMs = 500;
        private const int StartupProbeDelayMs = 2000;
        private const int BalloonTimeoutMs = 3000;
        private const int BalloonTextMax = 250;
        private const int BalloonTitleMax = 60;

        private readonly AppController _controller;
        private readonly StartupArguments _startup;
        private readonly NotifyIcon _notifyIcon;
        private readonly ContextMenuStrip _menu;
        private readonly StatusForm _statusForm;
        private readonly System.Windows.Forms.Timer _pollTimer;
        private readonly System.Windows.Forms.Timer _busyTimer;
        private readonly System.Windows.Forms.Timer _startupProbeTimer;
        private readonly System.Windows.Forms.Timer _readyTimer;
        private readonly System.Windows.Forms.Timer _chainTimer;
        // 1.1.0: одноразовая проверка hosts после старта (напоминание показывается один раз до следующей проверки).
        private readonly System.Windows.Forms.Timer _startupHostsTimer;
        private readonly Dictionary<TrayIconKind, Icon> _statusIcons;
        private readonly Icon _appIcon;
        private TrayIconKind? _currentIconKind;
        private string _lastTooltip = "";
        private bool _exiting;
        private bool _cleanedUp;
        // Шаг 4: пункты меню создаются один раз и обновляются на месте — без Clear() при Opening (без мигания).
        private ToolStripMenuItem _menuOpen;
        private ToolStripMenuItem _menuStart;
        private ToolStripMenuItem _menuStop;
        private ToolStripMenuItem _menuConfig;
        private ToolStripMenuItem _menuPin;
        private ToolStripMenuItem _menuNoConfigs;
        private ToolStripMenuItem _menuRestartDiscord;
        private ToolStripMenuItem _menuRemovePins;
        private ToolStripMenuItem _menuFixHosts;
        private ToolStripMenuItem _menuRestoreHosts;
        private ToolStripMenuItem _menuUpdateHosts;
        private ToolStripMenuItem _menuAutoSelect;
        private ToolStripMenuItem _menuProbe;
        private ToolStripMenuItem _menuOpenFolder;
        private ToolStripMenuItem _menuOpenLog;
        private ToolStripMenuItem _menuAutostart;
        private ToolStripMenuItem _menuCheckFlowseal;
        private ToolStripMenuItem _menuCheckTrayUpdate;
        private ToolStripMenuItem _menuRunChain;
        private ToolStripMenuItem _menuCancelChain;
        private ToolStripMenuItem _menuCancelAutoSelect;
        private ToolStripMenuItem _menuChooseFolder;
        // 1.2.0 (S14): экспорт текстовой диагностики из меню трея.
        private ToolStripMenuItem _menuSaveDiagnostics;
        private ToolStripMenuItem _menuCopyDiagnostics;
        private ToolStripMenuItem _menuAbout;
        private ToolStripMenuItem _menuExit;
        private string _configMenuSignature = "";

        public TrayAppContext(AppController controller) : this(controller, null)
        {
        }

        public TrayAppContext(AppController controller, StartupArguments startup)
        {
            if (controller == null) throw new ArgumentNullException("controller");
            _controller = controller;
            _startup = startup ?? new StartupArguments();
            _statusIcons = new Dictionary<TrayIconKind, Icon>();
            _appIcon = IconFactory.CreateAppIcon(32);

            _controller.FlowsealUpdateConfirmation = ConfirmFlowsealUpdate;
            _controller.TrayUpdateConfirmation = ConfirmTrayUpdate;
            _controller.ChainDiscordRestartConfirmation = ConfirmChainDiscordRestart;
            // 0.5.0: автозапуск при старте и ручная фиксация ALT.
            _controller.StartupDiscordRestartConfirmation = ConfirmStartupDiscordRestart;
            _controller.PinnedChangeConfirmation = ConfirmPinnedChange;
            _controller.PinnedAutoSelectConfirmation = ConfirmPinnedAutoSelect;
            _controller.HandoffRequested += OnHandoffRequested;

            _statusForm = new StatusForm(_appIcon);
            _statusForm.StartRequested += delegate { ConfirmAndStart(); };
            _statusForm.StopRequested += delegate { if (!_exiting) _controller.TryStopBypass(); };
            _statusForm.AutoSelectRequested += delegate { ConfirmAndAutoSelect(); };
            _statusForm.ProbeRequested += delegate { if (!_exiting) _controller.TryProbe(); };
            _statusForm.CheckFlowsealRequested += delegate { CheckFlowseal(); };
            _statusForm.CheckTrayUpdateRequested += delegate { CheckTrayUpdate(); };
            _statusForm.RunChainRequested += delegate { RunChain(false); };
            _statusForm.CancelChainRequested += delegate { if (!_exiting) _controller.TryCancelChain(); };
            _statusForm.CancelAutoSelectRequested += delegate { if (!_exiting) _controller.TryCancelAutoSelect(); };
            _statusForm.AutostartToggleRequested += delegate (bool enabled) { ToggleAutostart(enabled); };
            _statusForm.AutoConnectToggleRequested += delegate (bool enabled) { ToggleAutoConnect(enabled); };
            _statusForm.DiscordWatchdogToggleRequested += delegate (bool enabled) { ToggleDiscordWatchdog(enabled); };
            _statusForm.HostsReminderToggleRequested += delegate (bool disabled) { ToggleHostsReminder(disabled); };
            _statusForm.AutoSelectYoutubeToggleRequested += delegate (bool enabled)
            {
                if (!_exiting && !_controller.TrySetAutoSelectIncludeYoutube(enabled))
                    _statusForm.Bind(_controller.State);
            };
            _statusForm.FixHostsRequested += delegate { ConfirmAndFixHosts(); };
            _statusForm.RestoreHostsRequested += delegate { ConfirmAndRestoreHosts(); };
            _statusForm.UpdateHostsRequested += delegate { ConfirmAndUpdateHosts(); };
            _statusForm.SaveDiagnosticsRequested += delegate { SaveDiagnostics(); };
            _statusForm.CopyDiagnosticsRequested += delegate { CopyDiagnostics(); };
            _statusForm.RepairAutostartRequested += delegate { ToggleAutostart(true); };
            _statusForm.VisibleChanged += delegate { UpdatePollInterval(); };
            _statusForm.RestartDiscordRequested += delegate { ConfirmAndRestartDiscord(); };
            _statusForm.RemovePinsRequested += delegate { ConfirmAndRemovePins(); };
            _statusForm.ChooseFolderRequested += delegate { ChooseFolder(); };
            _statusForm.OpenFolderRequested += delegate { OpenZapretFolder(); };
            _statusForm.OpenLogRequested += delegate { OpenLog(); };
            _statusForm.RefreshRequested += delegate { if (!_exiting) _controller.RefreshNow(); };
            _statusForm.ConfigSelected += SelectConfig;
            _statusForm.PinToggleRequested += delegate { TogglePin(); };

            _menu = new ContextMenuStrip();
            _menu.ShowItemToolTips = true;
            _menu.Renderer = new TrayMenuRenderer();
            _menu.BackColor = Theme.MenuBackground;
            _menu.ForeColor = Theme.TextPrimary;
            _menu.Font = Theme.Font(10f, FontStyle.Regular);
            InitializeMenu();
            _menu.Opening += delegate
            {
                if (_exiting) return;
                _pollTimer.Interval = PollIntervalMs;
                _controller.RefreshBeforeMenu();
                UpdateMenu(_controller.State);
            };
            _menu.Closed += delegate { UpdatePollInterval(); };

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
                UpdatePollInterval();
                if (!_controller.State.IsBusy)
                {
                    _controller.RefreshLight(!IsForegroundPolling());
                    // 1.1.0: opt-in watchdog обрывов Discord (сам тик ничего не делает, пока выключен).
                    _controller.TickDiscordWatchdog();
                    // 1.1.0: напоминание о проблемных записях hosts (один раз до следующей проверки).
                    PromptHostsIfNeeded();
                }
            };
            _pollTimer.Start();
            UpdatePollInterval();

            _busyTimer = new System.Windows.Forms.Timer();
            _busyTimer.Interval = BusyTickMs;
            _busyTimer.Tick += delegate
            {
                if (_exiting) return;
                if (_controller.State.IsBusy) _controller.TickBusy();
                else _busyTimer.Stop();
            };

            // 0.5.0: автозапуск при старте трея через 2 с (один раз за запуск, не по таймеру):
            // закреплённый ALT → сохранённый → автоподбор; без фоновых повторов.
            // При запуске цепочки (--chain/--resume-chain) шаг 3 выполняет тот же StartupAutoFlow.
            _startupProbeTimer = new System.Windows.Forms.Timer();
            _startupProbeTimer.Interval = StartupProbeDelayMs;
            _startupProbeTimer.Tick += delegate
            {
                _startupProbeTimer.Stop();
                if (_exiting) return;
                _controller.TryStartupAutoFlow();
            };
            if (!_startup.Chain && !_startup.ResumeChain && _controller.State.AutoConnectOnStart) _startupProbeTimer.Start();

            // 1.1.0: напоминание о проблемных записях hosts при старте (после появления цикла сообщений).
            _startupHostsTimer = new System.Windows.Forms.Timer();
            _startupHostsTimer.Interval = 900;
            _startupHostsTimer.Tick += delegate
            {
                _startupHostsTimer.Stop();
                if (_exiting) return;
                PromptHostsIfNeeded();
            };
            _startupHostsTimer.Start();

            // Сигнал готовности новому процессу после self-update: трей уже создан, настройки и мьютекс на месте.
            _readyTimer = new System.Windows.Forms.Timer();
            _readyTimer.Interval = 120;
            _readyTimer.Tick += delegate
            {
                _readyTimer.Stop();
                if (_exiting) return;
                string eventName = _startup.ReadyEventName ?? "";
                if (eventName.Length == 0) return;
                SelfUpdateReady.SignalAndCleanup(eventName, Application.ExecutablePath, _controller.LogDirectory);
                if (!_startup.ResumeChain)
                {
                    try
                    {
                        _notifyIcon.ShowBalloonTip(BalloonTimeoutMs, Strings.UpdateTrayUpdatedTitle,
                            string.Format(Strings.UpdateTrayHandoffBalloonFormat, AppInfo.Version), ToolTipIcon.None);
                    }
                    catch (Exception) { }
                }
            };
            if (!string.IsNullOrEmpty(_startup.ReadyEventName)) _readyTimer.Start();

            // Однократная цепочка при старте с --chain / --resume-chain (после старта трея).
            _chainTimer = new System.Windows.Forms.Timer();
            _chainTimer.Interval = 700;
            _chainTimer.Tick += delegate
            {
                _chainTimer.Stop();
                if (_exiting) return;
                bool resume = _startup.ResumeChain;
                if (!resume && !_startup.Chain) return;
                // 0.6.0: автоматическая цепочка при входе — только если включено автоподключение при старте.
                if (!resume && !_controller.State.AutoConnectOnStart) return;
                if (!_controller.TryRunChain(resume))
                {
                    // Не настроено/занято — цепочка не повторяется.
                }
            };
            if (_startup.ResumeChain || (_startup.Chain && _controller.State.AutoConnectOnStart)) _chainTimer.Start();

            _controller.StateChanged += OnStateChanged;
            _controller.OperationCompleted += OnOperationCompleted;
            _controller.AutoProbeRequested += OnAutoProbeRequested;
            _controller.DiscordWatchdogAlert += OnDiscordWatchdogAlert;

            ApplyState(_controller.State);
            UpdateMenu(_controller.State);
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

        private bool IsForegroundPolling()
        {
            return BackgroundPolling.IsForeground(_statusForm.Visible, _controller.State, _menu.Visible);
        }

        private void UpdatePollInterval()
        {
            if (_pollTimer == null) return;
            int interval = IsForegroundPolling() ? PollIntervalMs : BackgroundPollIntervalMs;
            if (_pollTimer.Interval != interval) _pollTimer.Interval = interval;
        }

        private void ApplyState(AppState state)
        {
            if (state == null) return;
            UpdateIcon(state.IconKind);
            string tooltip = TrayStatusEvaluator.ClampTooltip(state.Tooltip);
            if (!string.Equals(_lastTooltip, tooltip, StringComparison.Ordinal))
            {
                _lastTooltip = tooltip;
                _notifyIcon.Text = tooltip;
            }
            // 0.6.0: скрытое окно не перерисовываем на фоновых тиках — только иконка/тултип.
            if (_statusForm.Visible) _statusForm.Bind(state);
            if (state.IsBusy)
            {
                if (!_busyTimer.Enabled) _busyTimer.Start();
            }
            else if (_busyTimer.Enabled)
            {
                _busyTimer.Stop();
            }
            UpdatePollInterval();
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

        private void OnHandoffRequested(object sender, EventArgs e)
        {
            if (_exiting) return;
            // Self-update передал управление новому процессу: старый завершается без подтверждений и без уведомления.
            _exiting = true;
            Cleanup();
            ExitThread();
        }

        private bool ConfirmFlowsealUpdate(FlowsealUpdatePlan plan)
        {
            if (_exiting) return false;
            using (UpdateDialog dialog = UpdateDialog.ForFlowseal(plan, _appIcon))
            {
                return DialogOnTop.ShowModal(dialog, OwnerWindow()) == DialogResult.Yes;
            }
        }

        private bool ConfirmTrayUpdate(TrayUpdatePlan plan)
        {
            if (_exiting) return false;
            using (UpdateDialog dialog = UpdateDialog.ForSelfUpdate(plan, _appIcon))
            {
                return DialogOnTop.ShowModal(dialog, OwnerWindow()) == DialogResult.Yes;
            }
        }

        // 0.5.0: StartupAutoFlow — перезапуск открытого Discord подтверждается тёмным диалогом (дефолт «Нет»).
        private bool ConfirmStartupDiscordRestart(string purpose)
        {
            if (_exiting) return false;
            using (ConfirmDialog dialog = new ConfirmDialog(Strings.StartupDiscordRestartTitle,
                Strings.StartupDiscordRestartHeader, Strings.StartupDiscordRestartQuestion))
            {
                return DialogOnTop.ShowModal(dialog, OwnerWindow()) == DialogResult.Yes;
            }
        }

        // 0.5.0: смена закреплённого ALT при ручном выборе/запуске другого (дефолт «Нет»).
        private bool ConfirmPinnedChange(string newConfig)
        {
            if (_exiting) return false;
            string name = StatusEvaluator.ShortConfigName(newConfig ?? "");
            using (ConfirmDialog dialog = new ConfirmDialog(Strings.PinnedDialogTitle,
                Strings.PinnedQuestionChangeHeader, string.Format(Strings.PinnedQuestionChangeFormat, name)))
            {
                return DialogOnTop.ShowModal(dialog, OwnerWindow()) == DialogResult.Yes;
            }
        }

        // 0.5.0: явный автоподбор при закреплённом ALT (дефолт «Нет»).
        private bool ConfirmPinnedAutoSelect(string pinnedConfig)
        {
            if (_exiting) return false;
            string name = StatusEvaluator.ShortConfigName(pinnedConfig ?? "");
            using (ConfirmDialog dialog = new ConfirmDialog(Strings.PinnedDialogTitle,
                Strings.PinnedQuestionAutoSelectHeader, string.Format(Strings.PinnedQuestionAutoSelectFormat, name)))
            {
                return DialogOnTop.ShowModal(dialog, OwnerWindow()) == DialogResult.Yes;
            }
        }

        private bool ConfirmChainDiscordRestart(string config)
        {
            if (_exiting) return false;
            string text = AnyDiscordRunning()
                ? string.Format(Strings.ChainDiscordRestartConfirmFormat, config)
                : string.Format(Strings.ChainLaunchConfirmFormat, config);
            return Confirm(text);
        }

        private void ToggleAutostart(bool enable)
        {
            if (_exiting)
            {
                _statusForm.Bind(_controller.State);
                return;
            }
            if (!_controller.State.CanToggleAutostart || !_controller.TrySetAutostart(enable))
                _statusForm.Bind(_controller.State);
        }

        private void ToggleAutoConnect(bool enabled)
        {
            if (_exiting)
            {
                _statusForm.Bind(_controller.State);
                return;
            }
            if (!_controller.State.CanToggleAutostart || !_controller.TrySetAutoConnectOnStart(enabled))
                _statusForm.Bind(_controller.State);
        }

        private void ToggleDiscordWatchdog(bool enabled)
        {
            if (_exiting)
            {
                _statusForm.Bind(_controller.State);
                return;
            }
            if (!_controller.State.CanToggleDiscordWatchdog || !_controller.TrySetDiscordWatchdog(enabled))
                _statusForm.Bind(_controller.State);
        }

        private void OnDiscordWatchdogAlert(object sender, DiscordWatchdogAlertEventArgs e)
        {
            if (_exiting || e == null) return;
            try
            {
                string text = string.Format(Strings.DiscordWatchdogAlertTextFormat, e.Reason ?? "", e.AtLocal);
                _notifyIcon.ShowBalloonTip(BalloonTimeoutMs, Strings.DiscordWatchdogAlertTitle,
                    Clamp(text, BalloonTextMax), ToolTipIcon.Warning);
            }
            catch (Exception) { }
        }

        // ======================= 1.1.0: hosts — напоминание и ручные действия =======================

        private void ToggleHostsReminder(bool disabled)
        {
            if (_exiting)
            {
                _statusForm.Bind(_controller.State);
                return;
            }
            if (!_controller.State.CanToggleHostsReminder || !_controller.TrySetHostsReminderDisabled(disabled))
                _statusForm.Bind(_controller.State);
        }

        private void PromptHostsIfNeeded()
        {
            if (_exiting) return;
            if (!_controller.IsHostsPromptPending) return;
            ShowHostsFixDialog();
        }

        private void ConfirmAndFixHosts()
        {
            if (_exiting || _controller.State.IsBusy) return;
            HostsBlockStatus hosts = _controller.State.Hosts;
            if (hosts == null || !hosts.Available || !hosts.HasProblems) return;
            ShowHostsFixDialog();
        }

        // Диалог «Найдены записи в hosts… Исправить?» с галочкой «Больше не напоминать о hosts».
        // «Нет» ничего не меняет; «Да» запускает починку с резервной копией.
        private void ShowHostsFixDialog()
        {
            if (_exiting) return;
            HostsBlockStatus hosts = _controller.State.Hosts;
            if (hosts == null || !hosts.Available || !hosts.HasProblems) return;
            string message = string.Format(Strings.HostsFixDialogMessageFormat, hosts.RawGithubCount, hosts.YtimgPinCount);
            bool fix;
            bool mute;
            using (HostsFixDialog dialog = new HostsFixDialog(Strings.HostsFixDialogHeading, message,
                _controller.State.HostsReminderDisabled))
            {
                DialogResult result = DialogOnTop.ShowModal(dialog, OwnerWindow());
                fix = result == DialogResult.Yes;
                mute = dialog.DisableReminders;
            }
            if (_exiting) return;
            _controller.AnswerHostsPrompt(fix, mute);
            if (fix) _controller.TryFixHosts();
        }

        private void ConfirmAndRestoreHosts()
        {
            if (_exiting || !_controller.State.CanRestoreHosts) return;
            string backup = _controller.State.HostsBackupName ?? "";
            if (backup.Length == 0) backup = "hosts.bak-*";
            string question = string.Format(Strings.ConfirmRestoreHostsQuestionFormat, backup);
            using (ConfirmDialog dialog = new ConfirmDialog(Strings.ConfirmRestoreHostsTitle,
                Strings.ConfirmRestoreHostsTitle, question))
            {
                if (DialogOnTop.ShowModal(dialog, OwnerWindow()) != DialogResult.Yes) return;
            }
            _controller.TryRestoreHostsBackup();
        }

        private void ConfirmAndUpdateHosts()
        {
            if (_exiting || !_controller.State.CanUpdateHostsFlowseal) return;
            using (ConfirmDialog dialog = new ConfirmDialog(Strings.ConfirmUpdateHostsTitle,
                Strings.ConfirmUpdateHostsTitle, Strings.ConfirmUpdateHostsQuestion))
            {
                if (DialogOnTop.ShowModal(dialog, OwnerWindow()) != DialogResult.Yes) return;
            }
            _controller.TryRefreshFlowsealHosts();
        }

        // ======================= 1.2.0: экспорт диагностики (без сети) =======================

        private void SaveDiagnostics()
        {
            if (_exiting) return;
            DiagnosticsReport report;
            try { report = _controller.BuildDiagnosticsReport(); }
            catch (Exception ex)
            {
                ShowWarning(Strings.DiagnosticsSaveErrorTitle, string.Format(Strings.DiagnosticsSaveErrorFormat, ex.Message));
                return;
            }
            string chosenPath = null;
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Title = Strings.DiagnosticsSaveDialogTitle;
                dialog.Filter = Strings.DiagnosticsFileFilter;
                dialog.DefaultExt = "txt";
                dialog.AddExtension = true;
                dialog.OverwritePrompt = true;
                dialog.FileName = report.SuggestedFileName ?? "zapret-tray-diagnostics.txt";
                try
                {
                    if (!string.IsNullOrEmpty(report.DefaultDirectory))
                    {
                        if (!Directory.Exists(report.DefaultDirectory)) Directory.CreateDirectory(report.DefaultDirectory);
                        dialog.InitialDirectory = report.DefaultDirectory;
                    }
                }
                catch (Exception) { }
                if (DialogOnTop.ShowSaveFile(dialog, OwnerWindow()) != DialogResult.OK) return;
                chosenPath = dialog.FileName;
            }
            if (string.IsNullOrEmpty(chosenPath)) return;
            try
            {
                DiagnosticsExporter.Save(chosenPath, report.Text);
                ShowInfo(Strings.DiagnosticsSavedTitle, string.Format(Strings.DiagnosticsSavedFormat, chosenPath));
            }
            catch (Exception ex)
            {
                ShowWarning(Strings.DiagnosticsSaveErrorTitle, string.Format(Strings.DiagnosticsSaveErrorFormat, ex.Message));
            }
        }

        private void CopyDiagnostics()
        {
            if (_exiting) return;
            DiagnosticsReport report;
            try { report = _controller.BuildDiagnosticsReport(); }
            catch (Exception ex)
            {
                ShowWarning(Strings.DiagnosticsCopyErrorTitle, string.Format(Strings.DiagnosticsCopyErrorFormat, ex.Message));
                return;
            }
            try
            {
                Clipboard.SetText(report.Text ?? "");
                ShowInfo(Strings.DiagnosticsCopiedTitle, string.Format(Strings.DiagnosticsCopiedBalloonFormat, (report.Text ?? "").Length));
            }
            catch (Exception ex)
            {
                ShowWarning(Strings.DiagnosticsCopyErrorTitle, string.Format(Strings.DiagnosticsCopyErrorFormat, ex.Message));
            }
        }

        private void CheckFlowseal()
        {
            if (_exiting || !_controller.State.CanCheckFlowseal) return;
            _controller.TryCheckFlowseal();
        }

        private void CheckTrayUpdate()
        {
            if (_exiting || !_controller.State.CanCheckTrayUpdate) return;
            _controller.TryCheckTrayUpdate();
        }

        private void RunChain(bool resume)
        {
            if (_exiting || !_controller.State.CanRunChain) return;
            _controller.TryRunChain(resume);
        }

        private void OnOperationCompleted(object sender, OperationOutcomeEventArgs e)
        {
            if (_exiting || e == null || e.Outcome == null) return;
            OperationOutcome outcome = e.Outcome;
            if (outcome.IsHandoff) return;
            if (outcome.IsSuccess)
            {
                string title = Clamp(outcome.Title, BalloonTitleMax);
                string text = Clamp(outcome.Message, BalloonTextMax);
                // Один balloon без звука на успешную операцию; ошибки и оговорки — тёмным диалогом поверх всех окон.
                _notifyIcon.ShowBalloonTip(BalloonTimeoutMs, title, text, ToolTipIcon.None);
            }
            else
            {
                using (MessageDialog dialog = outcome.IsError
                    ? MessageDialog.Error(outcome.Title, outcome.Title, outcome.Message)
                    : MessageDialog.Warning(outcome.Title, outcome.Title, outcome.Message))
                {
                    DialogOnTop.ShowModal(dialog, OwnerWindow());
                }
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
            _statusForm.Bind(_controller.State);
            _statusForm.Activate();
            _controller.RefreshNow();
            UpdatePollInterval();
            _statusForm.BringToFront();
        }

        private ToolStripMenuItem CreateAction(string text, EventHandler click)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text);
            if (click != null) item.Click += click;
            return item;
        }

        private void InitializeMenu()
        {
            // Группа 1: статус и управление
            _menuOpen = CreateAction(Strings.MenuOpenStatus, delegate { ShowStatus(); });
            _menuOpen.Font = new Font(_menuOpen.Font, FontStyle.Bold);
            _menuStart = CreateAction(Strings.MenuStart, delegate { ConfirmAndStart(); });
            _menuStop = CreateAction(Strings.MenuStop, delegate { _controller.TryStopBypass(); });
            _menuConfig = new ToolStripMenuItem(Strings.MenuConfig);
            _menuPin = CreateAction(Strings.MenuUnpinAlt, delegate { TogglePin(); });
            _menuNoConfigs = new ToolStripMenuItem(Strings.MenuNoConfigs);
            _menuNoConfigs.Enabled = false;

            // Группа 2: Discord и hosts
            _menuRestartDiscord = CreateAction(Strings.MenuRestartDiscord, delegate { ConfirmAndRestartDiscord(); });
            _menuRemovePins = CreateAction(Strings.MenuRemovePins, delegate { ConfirmAndRemovePins(); });
            _menuFixHosts = CreateAction(Strings.MenuFixHosts, delegate { ConfirmAndFixHosts(); });
            _menuRestoreHosts = CreateAction(Strings.MenuRestoreHosts, delegate { ConfirmAndRestoreHosts(); });
            _menuUpdateHosts = CreateAction(Strings.MenuUpdateHostsFlowseal, delegate { ConfirmAndUpdateHosts(); });

            // Группа 2 (шаг 2): автоподбор и проверка Discord/YouTube
            _menuAutoSelect = CreateAction(Strings.MenuAutoSelect, delegate { ConfirmAndAutoSelect(); });
            _menuProbe = CreateAction(Strings.MenuProbe, delegate { CheckProbe(); });

            // Группа 3: папка, лог, обновления, справка
            _menuOpenFolder = CreateAction(Strings.MenuOpenFolder, delegate { OpenZapretFolder(); });
            _menuOpenLog = CreateAction(Strings.MenuOpenLog, delegate { OpenLog(); });
            _menuSaveDiagnostics = CreateAction(Strings.MenuSaveDiagnostics, delegate { SaveDiagnostics(); });
            _menuCopyDiagnostics = CreateAction(Strings.MenuCopyDiagnostics, delegate { CopyDiagnostics(); });
            _menuAutostart = CreateAction(Strings.MenuAutostart, delegate { ToggleAutostart(!_controller.State.AutostartEnabled); });
            _menuCheckFlowseal = CreateAction(Strings.MenuCheckFlowseal, delegate { CheckFlowseal(); });
            _menuCheckTrayUpdate = CreateAction(Strings.MenuCheckTrayUpdate, delegate { CheckTrayUpdate(); });
            _menuRunChain = CreateAction(Strings.MenuRunChain, delegate { RunChain(false); });
            _menuCancelChain = CreateAction(Strings.ButtonCancelChain, delegate { _controller.TryCancelChain(); });
            _menuCancelChain.Visible = false;
            _menuCancelAutoSelect = CreateAction(Strings.ButtonCancelAutoSelect, delegate { _controller.TryCancelAutoSelect(); });
            _menuCancelAutoSelect.Visible = false;
            _menuChooseFolder = CreateAction(Strings.MenuChooseFolder, delegate { ChooseFolder(); });
            _menuAbout = CreateAction(Strings.MenuAbout, delegate { ShowAbout(); });
            _menuExit = CreateAction(Strings.MenuExit, delegate { ExitApplication(); });

            _menu.Items.Add(_menuOpen);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_menuStart);
            _menu.Items.Add(_menuStop);
            _menu.Items.Add(_menuConfig);
            _menu.Items.Add(_menuPin);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_menuRestartDiscord);
            _menu.Items.Add(_menuRemovePins);
            _menu.Items.Add(_menuFixHosts);
            _menu.Items.Add(_menuRestoreHosts);
            _menu.Items.Add(_menuUpdateHosts);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_menuAutoSelect);
            _menu.Items.Add(_menuProbe);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_menuOpenFolder);
            _menu.Items.Add(_menuOpenLog);
            _menu.Items.Add(_menuSaveDiagnostics);
            _menu.Items.Add(_menuCopyDiagnostics);
            _menu.Items.Add(_menuAutostart);
            _menu.Items.Add(_menuCheckFlowseal);
            _menu.Items.Add(_menuCheckTrayUpdate);
            _menu.Items.Add(_menuRunChain);
            _menu.Items.Add(_menuCancelChain);
            _menu.Items.Add(_menuCancelAutoSelect);
            _menu.Items.Add(_menuChooseFolder);
            _menu.Items.Add(_menuAbout);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_menuExit);
        }

        private static void ApplyMenuAction(ToolStripMenuItem item, bool enabled, string blockedReason)
        {
            item.Enabled = enabled;
            item.ToolTipText = !enabled && !string.IsNullOrEmpty(blockedReason) ? blockedReason : "";
        }

        /// <summary>Обновляет существующие пункты меню на месте (без Clear и скачка/мигания при Opening).</summary>
        private void UpdateMenu(AppState s)
        {
            if (s == null) return;
            _menu.SuspendLayout();
            try
            {
                ApplyMenuAction(_menuStart, s.CanStart, s.StartBlockedReason);
                ApplyMenuAction(_menuStop, s.CanStop, s.StopBlockedReason);
                UpdateConfigMenu(s);
                UpdatePinMenu(s);
                ApplyMenuAction(_menuRestartDiscord, s.CanRestartDiscord, s.RestartDiscordBlockedReason);
                ApplyMenuAction(_menuRemovePins, s.CanRemovePins, s.RemovePinsBlockedReason);
                ApplyMenuAction(_menuFixHosts, s.CanFixHosts, s.CanFixHosts ? "" : s.FixHostsBlockedReason);
                ApplyMenuAction(_menuRestoreHosts, s.CanRestoreHosts, s.CanRestoreHosts ? "" : s.RestoreHostsBlockedReason);
                _menuRestoreHosts.ToolTipText = s.CanRestoreHosts && !string.IsNullOrEmpty(s.HostsBackupName)
                    ? "Последняя копия: " + s.HostsBackupName : (!s.CanRestoreHosts ? (s.RestoreHostsBlockedReason ?? "") : "");
                ApplyMenuAction(_menuUpdateHosts, s.CanUpdateHostsFlowseal,
                    s.CanUpdateHostsFlowseal ? "" : s.UpdateHostsFlowsealBlockedReason);
                ApplyMenuAction(_menuAutoSelect, s.CanAutoSelect, s.AutoSelectBlockedReason);
                _menuAutoSelect.ToolTipText = s.CanAutoSelect ? (s.AutoSelectIncludeYoutube ? Strings.HintAutoSelect : Strings.DiscordHint) : (s.AutoSelectBlockedReason ?? "");
                ApplyMenuAction(_menuProbe, s.CanProbe, s.CanProbe ? "" : s.ProbeBlockedReason);
                ApplyMenuAction(_menuOpenFolder, s.CanOpenZapretFolder,
                    s.CanOpenZapretFolder ? "" : Strings.OpenFolderMissing);
                ApplyMenuAction(_menuOpenLog, true, "");
                ApplyMenuAction(_menuSaveDiagnostics, true, Strings.HintSaveDiagnostics);
                _menuSaveDiagnostics.ToolTipText = Strings.HintSaveDiagnostics;
                ApplyMenuAction(_menuCopyDiagnostics, true, Strings.HintCopyDiagnostics);
                _menuCopyDiagnostics.ToolTipText = Strings.HintCopyDiagnostics;
                ApplyMenuAction(_menuAutostart, s.CanToggleAutostart, s.AutostartBlockedReason);
                _menuAutostart.Checked = s.AutostartEnabled;
                if (!s.CanToggleAutostart && !string.IsNullOrEmpty(s.AutostartBlockedReason))
                    _menuAutostart.ToolTipText = s.AutostartBlockedReason;
                else if (s.AutostartEnabled)
                    _menuAutostart.ToolTipText = s.AutostartStatusText ?? "";
                else
                    _menuAutostart.ToolTipText = "";

                bool flowEnabled = s.CanCheckFlowseal || s.CanCheckUpdates;
                string flowBlocked = !string.IsNullOrEmpty(s.CheckFlowsealBlockedReason)
                    ? s.CheckFlowsealBlockedReason : (s.CheckUpdatesBlockedReason ?? "");
                ApplyMenuAction(_menuCheckFlowseal, flowEnabled, flowEnabled ? "" : flowBlocked);
                if (flowEnabled && s.Updates != null && s.Updates.AnyUpdate)
                    _menuCheckFlowseal.ToolTipText = Strings.HintUpdateInstallNextStep;
                ApplyMenuAction(_menuCheckTrayUpdate, s.CanCheckTrayUpdate,
                    s.CanCheckTrayUpdate ? "" : s.CheckTrayUpdateBlockedReason);
                ApplyMenuAction(_menuRunChain, s.CanRunChain, s.CanRunChain ? "" : s.RunChainBlockedReason);
                _menuCancelChain.Visible = s.ChainRunning;
                ApplyMenuAction(_menuCancelChain, s.CanCancelChain, s.CancelChainBlockedReason);
                _menuCancelAutoSelect.Visible = s.AutoSelectRunning;
                ApplyMenuAction(_menuCancelAutoSelect, s.CanCancelAutoSelect, s.CancelAutoSelectBlockedReason);
                ApplyMenuAction(_menuChooseFolder, s.CanChooseFolder, s.ChooseFolderBlockedReason);
                ApplyMenuAction(_menuAbout, true, "");
                ApplyMenuAction(_menuExit, s.CanExit, s.ExitBlockedReason);
            }
            finally
            {
                _menu.ResumeLayout();
            }
        }

        // 0.5.0: пункт меню «Закрепить ALT "<имя>"» / «Снять закрепление».
        private void UpdatePinMenu(AppState s)
        {
            if (s.IsPinned)
            {
                _menuPin.Text = Strings.MenuUnpinAlt;
                _menuPin.ToolTipText = s.PinnedLine ?? "";
            }
            else
            {
                string shortName = StatusEvaluator.ShortConfigName(s.SelectedConfig ?? "");
                if (shortName.Length == 0) shortName = "ALT";
                _menuPin.Text = string.Format(Strings.MenuPinAltFormat, shortName);
                _menuPin.ToolTipText = Strings.HintAutoSelect;
            }
            ApplyMenuAction(_menuPin, s.CanSelectConfig, s.SelectConfigBlockedReason);
        }

        private void SelectConfig(string name)
        {
            if (_controller.SelectConfig(name)) return;
            _statusForm.Bind(_controller.State);
            if (!string.IsNullOrEmpty(_controller.SettingsWriteError))
                ShowWarning(Strings.SettingsWriteFailedTitle, _controller.SettingsWriteError);
        }

        private void TogglePin()
        {
            if (_exiting) return;
            if (_controller.State == null) return;
            if (_controller.State.IsPinned)
            {
                if (!_controller.ClearPinnedConfig() && !string.IsNullOrEmpty(_controller.SettingsWriteError))
                    ShowWarning(Strings.SettingsWriteFailedTitle, _controller.SettingsWriteError);
            }
            else
            {
                string selected = _controller.State.SelectedConfig ?? "";
                if (selected.Length == 0) return;
                if (!_controller.SetPinnedConfig(selected))
                    ShowWarning(Strings.PinnedDialogTitle, !string.IsNullOrEmpty(_controller.SettingsWriteError)
                        ? _controller.SettingsWriteError : string.Format(Strings.PinNotFoundFormat, StatusEvaluator.ShortConfigName(selected)));
            }
            _statusForm.Bind(_controller.State);
        }

        private void UpdateConfigMenu(AppState s)
        {
            _menuConfig.Enabled = s.CanSelectConfig;
            _menuConfig.ToolTipText = !s.CanSelectConfig && !string.IsNullOrEmpty(s.SelectConfigBlockedReason)
                ? s.SelectConfigBlockedReason : "";

            string sig = (s.CanSelectConfig ? "1" : "0") + "|" + (s.SelectedConfig ?? "") + "|" +
                (s.SelectConfigBlockedReason ?? "") + "|";
            if (s.Configs != null) sig += string.Join("|", s.Configs.ToArray());
            if (string.Equals(sig, _configMenuSignature, StringComparison.Ordinal)) return;
            _configMenuSignature = sig;

            _menuConfig.DropDownItems.Clear();
            if (s.Configs == null || s.Configs.Count == 0)
            {
                _menuConfig.DropDownItems.Add(_menuNoConfigs);
                return;
            }
            foreach (string config in s.Configs)
            {
                string name = config;
                ToolStripMenuItem item = new ToolStripMenuItem(name);
                item.Checked = string.Equals(name, s.SelectedConfig, StringComparison.OrdinalIgnoreCase);
                item.Enabled = s.CanSelectConfig;
                if (!s.CanSelectConfig && !string.IsNullOrEmpty(s.SelectConfigBlockedReason))
                    item.ToolTipText = s.SelectConfigBlockedReason;
                item.Click += delegate { SelectConfig(name); };
                _menuConfig.DropDownItems.Add(item);
            }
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

        // 0.5.0: все подтверждения и сообщения — собственные тёмные модальные диалоги поверх всех окон.
        private bool Confirm(string text)
        {
            using (ConfirmDialog dialog = new ConfirmDialog(Strings.ConfirmTitle, Strings.DialogConfirmTitle, text))
            {
                return DialogOnTop.ShowModal(dialog, OwnerWindow()) == DialogResult.Yes;
            }
        }

        private void ShowInfo(string title, string text)
        {
            using (MessageDialog dialog = MessageDialog.Info(title, title, text))
            {
                DialogOnTop.ShowModal(dialog, OwnerWindow());
            }
        }

        private void ShowWarning(string title, string text)
        {
            using (MessageDialog dialog = MessageDialog.Warning(title, title, text))
            {
                DialogOnTop.ShowModal(dialog, OwnerWindow());
            }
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
            bool discord = AnyDiscordRunning();
            string text = _controller.State.AutoSelectIncludeYoutube
                ? (discord ? Strings.ConfirmAutoSelectDiscord : Strings.ConfirmAutoSelect)
                : (discord ? Strings.DiscordConfirmRestart : Strings.DiscordConfirm);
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

        // Оставлено для совместимости: старые тесты вызывают CheckUpdates через TryCheckUpdates.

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
                if (DialogOnTop.ShowFolder(dialog, OwnerWindow()) != DialogResult.OK) return;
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
                DialogOnTop.ShowModal(form, OwnerWindow());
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
            try { _readyTimer.Stop(); _readyTimer.Dispose(); } catch (Exception) { }
            try { _chainTimer.Stop(); _chainTimer.Dispose(); } catch (Exception) { }
            try { _startupHostsTimer.Stop(); _startupHostsTimer.Dispose(); } catch (Exception) { }
            try
            {
                _controller.StateChanged -= OnStateChanged;
                _controller.OperationCompleted -= OnOperationCompleted;
                _controller.AutoProbeRequested -= OnAutoProbeRequested;
                _controller.DiscordWatchdogAlert -= OnDiscordWatchdogAlert;
                _controller.HandoffRequested -= OnHandoffRequested;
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
