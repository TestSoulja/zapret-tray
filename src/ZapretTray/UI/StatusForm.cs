using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ZapretTray.Core;

namespace ZapretTray.UI
{
    /// <summary>
    /// Окно статуса. Только отображает AppState и поднимает события действий;
    /// бизнес-логики и подтверждений здесь нет.
    /// Секции «Проверки» и «Обновления и запуск» уже встроены в каркас (скрыты до шагов 2–3).
    /// </summary>
    public sealed class StatusForm : Form
    {
        private readonly Label _titleLabel;
        private readonly Label _descriptionLabel;
        private readonly Label _hintLabel;
        private readonly Label _processesValue;
        private readonly Label _controlValue;
        private readonly Label _activeConfigValue;
        private readonly ComboBox _configCombo;
        private readonly Label _vpnValue;
        private readonly Label _serviceValue;
        private readonly Label _hostsValue;
        private readonly Label _lastRunValue;
        private readonly Label _operationLabel;
        private readonly Label _operationValue;
        private readonly Label _lastLineLabel;
        private readonly Label _lastLineValue;
        private readonly Button _startButton;
        private readonly Button _stopButton;
        private readonly Button _restartDiscordButton;
        private readonly Button _removePinsButton;
        private readonly Button _chooseFolderButton;
        private readonly Button _openFolderButton;
        private readonly Button _openLogButton;
        private readonly GroupBox _checksGroup;
        private readonly GroupBox _updatesGroup;
        private readonly ToolTip _tips;
        private bool _updating;

        public bool AllowClose { get; set; }

        public event EventHandler StartRequested;
        public event EventHandler StopRequested;
        public event EventHandler RestartDiscordRequested;
        public event EventHandler RemovePinsRequested;
        public event EventHandler ChooseFolderRequested;
        public event EventHandler OpenFolderRequested;
        public event EventHandler OpenLogRequested;
        public event EventHandler RefreshRequested;
        public event Action<string> ConfigSelected;

        public StatusForm(Icon appIcon)
        {
            Font = SystemFonts.MessageBoxFont;
            AutoScaleMode = AutoScaleMode.Font;
            Text = Strings.StatusWindowTitle;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(800, 700);
            MinimumSize = new Size(660, 520);
            ShowInTaskbar = true;
            if (appIcon != null) Icon = appIcon;

            _tips = new ToolTip();
            _tips.AutoPopDelay = 15000;
            _tips.InitialDelay = 300;
            _tips.ReshowDelay = 100;

            TableLayoutPanel outer = new TableLayoutPanel();
            outer.Dock = DockStyle.Fill;
            outer.ColumnCount = 1;
            outer.RowCount = 2;
            outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            outer.RowStyles.Add(new RowStyle(SizeType.Absolute, 40f));
            outer.Padding = new Padding(8, 8, 8, 6);
            Controls.Add(outer);

            Panel scroll = new Panel();
            scroll.Dock = DockStyle.Fill;
            scroll.AutoScroll = true;
            outer.Controls.Add(scroll, 0, 0);

            TableLayoutPanel content = new TableLayoutPanel();
            content.Dock = DockStyle.Top;
            content.AutoSize = true;
            content.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            content.ColumnCount = 1;
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            content.Margin = new Padding(0);
            content.Padding = new Padding(0, 0, 4, 0);
            scroll.Controls.Add(content);

            // --- Секция «Состояние» ---
            TableLayoutPanel stateGrid = new TableLayoutPanel();
            stateGrid.Dock = DockStyle.Fill;
            stateGrid.AutoSize = true;
            stateGrid.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            stateGrid.ColumnCount = 2;
            stateGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            stateGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            stateGrid.Padding = new Padding(8, 4, 8, 8);

            _titleLabel = new Label();
            _titleLabel.AutoSize = true;
            _titleLabel.Font = new Font(Font.FontFamily, 11f, FontStyle.Bold);
            _titleLabel.Margin = new Padding(0, 2, 0, 2);
            stateGrid.Controls.Add(_titleLabel, 0, 0);
            stateGrid.SetColumnSpan(_titleLabel, 2);

            _descriptionLabel = new Label();
            _descriptionLabel.AutoSize = true;
            _descriptionLabel.Dock = DockStyle.Fill;
            _descriptionLabel.Margin = new Padding(0, 0, 0, 6);
            stateGrid.Controls.Add(_descriptionLabel, 0, 1);
            stateGrid.SetColumnSpan(_descriptionLabel, 2);

            _hintLabel = new Label();
            _hintLabel.AutoSize = true;
            _hintLabel.Dock = DockStyle.Fill;
            _hintLabel.ForeColor = Color.FromArgb(120, 70, 0);
            _hintLabel.Margin = new Padding(0, 0, 0, 6);
            stateGrid.Controls.Add(_hintLabel, 0, 2);
            stateGrid.SetColumnSpan(_hintLabel, 2);

            int row = 3;
            _processesValue = AddValueRow(stateGrid, Strings.LabelProcesses, ref row);
            _controlValue = AddValueRow(stateGrid, Strings.LabelControl, ref row);

            _activeConfigValue = AddValueRow(stateGrid, Strings.LabelActiveConfig, ref row);
            _configCombo = new ComboBox();
            _configCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _configCombo.Dock = DockStyle.Fill;
            _configCombo.Margin = new Padding(0, 1, 0, 1);
            _configCombo.SelectedIndexChanged += delegate
            {
                if (_updating) return;
                string name = _configCombo.SelectedItem as string;
                if (name != null && ConfigSelected != null) ConfigSelected(name);
            };
            AddRow(stateGrid, Strings.LabelSelectedConfig, _configCombo, ref row);

            _vpnValue = AddValueRow(stateGrid, Strings.LabelVpn, ref row);
            _serviceValue = AddValueRow(stateGrid, Strings.LabelService, ref row);
            _hostsValue = AddValueRow(stateGrid, Strings.LabelHosts, ref row);
            _lastRunValue = AddValueRow(stateGrid, Strings.LabelLastRun, ref row);

            _operationLabel = AddCaptionAndValueRow(stateGrid, Strings.LabelOperation, ref row, out _operationValue);
            _lastLineLabel = AddCaptionAndValueRow(stateGrid, Strings.LabelLastLine, ref row, out _lastLineValue);
            _operationLabel.Visible = false;
            _operationValue.Visible = false;
            _lastLineLabel.Visible = false;
            _lastLineValue.Visible = false;

            content.Controls.Add(MakeGroup(Strings.GroupState, stateGrid));

            // --- Секции шагов 2–3: каркас уже на месте, на шаге 1 скрыты ---
            _checksGroup = MakeGroup(Strings.GroupChecks, MakePlaceholder(Strings.GroupChecksPlaceholder));
            _checksGroup.Visible = false;
            content.Controls.Add(_checksGroup);

            _updatesGroup = MakeGroup(Strings.GroupUpdatesAndStartup, MakePlaceholder(Strings.GroupUpdatesPlaceholder));
            _updatesGroup.Visible = false;
            content.Controls.Add(_updatesGroup);

            // --- Секция «Действия» ---
            // Два не переносящихся ряда кнопок: перенос внутри AutoSize-панели
            // Windows Forms считает высоту по одной строке и обрезает второй ряд.
            TableLayoutPanel actions = new TableLayoutPanel();
            actions.Dock = DockStyle.Fill;
            actions.AutoSize = true;
            actions.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            actions.ColumnCount = 1;
            actions.RowCount = 2;
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            actions.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            actions.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            actions.Margin = new Padding(0);
            actions.Padding = new Padding(0);

            FlowLayoutPanel actionRow1 = MakeActionRow(6, 0);
            FlowLayoutPanel actionRow2 = MakeActionRow(0, 8);

            _startButton = MakeButton(Strings.ButtonStart, 120);
            _startButton.Click += delegate { Raise(StartRequested); };
            actionRow1.Controls.Add(_startButton);

            _stopButton = MakeButton(Strings.ButtonStop, 120);
            _stopButton.Click += delegate { Raise(StopRequested); };
            actionRow1.Controls.Add(_stopButton);

            _restartDiscordButton = MakeButton(Strings.ButtonRestartDiscord, 170);
            _restartDiscordButton.Click += delegate { Raise(RestartDiscordRequested); };
            actionRow1.Controls.Add(_restartDiscordButton);

            _removePinsButton = MakeButton(Strings.ButtonRemovePins, 170);
            _removePinsButton.Click += delegate { Raise(RemovePinsRequested); };
            actionRow1.Controls.Add(_removePinsButton);

            _chooseFolderButton = MakeButton(Strings.ButtonChooseFolder, 140);
            _chooseFolderButton.Click += delegate { Raise(ChooseFolderRequested); };
            actionRow2.Controls.Add(_chooseFolderButton);

            _openFolderButton = MakeButton(Strings.ButtonOpenFolder, 130);
            _openFolderButton.Click += delegate { Raise(OpenFolderRequested); };
            actionRow2.Controls.Add(_openFolderButton);

            _openLogButton = MakeButton(Strings.ButtonOpenLog, 120);
            _openLogButton.Click += delegate { Raise(OpenLogRequested); };
            actionRow2.Controls.Add(_openLogButton);

            actions.Controls.Add(actionRow1, 0, 0);
            actions.Controls.Add(actionRow2, 0, 1);
            content.Controls.Add(MakeGroup(Strings.GroupActions, actions));

            // --- Нижняя панель ---
            FlowLayoutPanel bottom = new FlowLayoutPanel();
            bottom.FlowDirection = FlowDirection.RightToLeft;
            bottom.Dock = DockStyle.Fill;
            bottom.AutoSize = false;
            bottom.WrapContents = false;
            bottom.Padding = new Padding(0, 4, 0, 0);
            bottom.Margin = new Padding(0);
            Button close = new Button();
            close.Text = Strings.ButtonClose;
            close.AutoSize = true;
            close.MinimumSize = new Size(100, 28);
            close.Click += delegate { Hide(); };
            bottom.Controls.Add(close);
            outer.Controls.Add(bottom, 0, 1);
            CancelButton = close;

            KeyPreview = true;
            KeyDown += delegate (object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { Hide(); e.Handled = true; }
            };
            FormClosing += delegate (object sender, FormClosingEventArgs e)
            {
                if (!AllowClose && e.CloseReason == CloseReason.UserClosing)
                {
                    e.Cancel = true;
                    Hide();
                }
            };
            VisibleChanged += delegate
            {
                if (Visible && RefreshRequested != null) RefreshRequested(this, EventArgs.Empty);
            };
        }

        private void Raise(EventHandler handler)
        {
            if (handler != null) handler(this, EventArgs.Empty);
        }

        private static Button MakeButton(string text, int minWidth)
        {
            Button button = new Button();
            button.Text = text;
            button.AutoSize = true;
            button.MinimumSize = new Size(minWidth, 30);
            button.Margin = new Padding(0, 0, 6, 6);
            button.UseVisualStyleBackColor = true;
            return button;
        }

        private static FlowLayoutPanel MakeActionRow(int topPadding, int bottomPadding)
        {
            FlowLayoutPanel row = new FlowLayoutPanel();
            row.Dock = DockStyle.Fill;
            row.AutoSize = true;
            row.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            row.WrapContents = false;
            row.Margin = new Padding(0);
            row.Padding = new Padding(8, topPadding, 8, bottomPadding);
            return row;
        }

        private static GroupBox MakeGroup(string title, Control content)
        {
            GroupBox group = new GroupBox();
            group.Text = title;
            group.Dock = DockStyle.Top;
            group.AutoSize = true;
            group.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            group.Margin = new Padding(0, 0, 0, 8);
            group.Padding = new Padding(6, 4, 6, 6);
            content.Dock = DockStyle.Fill;
            group.Controls.Add(content);
            return group;
        }

        private static Label MakePlaceholder(string text)
        {
            Label label = new Label();
            label.Text = text;
            label.AutoSize = true;
            label.ForeColor = SystemColors.GrayText;
            label.Padding = new Padding(8, 6, 8, 8);
            return label;
        }

        private static Label AddValueRow(TableLayoutPanel grid, string caption, ref int row)
        {
            Label value;
            return AddValueRow(grid, caption, ref row, out value);
        }

        private static Label AddValueRow(TableLayoutPanel grid, string caption, ref int row, out Label value)
        {
            value = new Label();
            value.AutoSize = true;
            value.Dock = DockStyle.Fill;
            value.Margin = new Padding(0, 1, 0, 1);
            AddRow(grid, caption, value, ref row);
            return value;
        }

        /// <summary>Строка «подпись + значение»; возвращает подпись, чтобы её можно было скрыть вместе со значением.</summary>
        private static Label AddCaptionAndValueRow(TableLayoutPanel grid, string caption, ref int row, out Label value)
        {
            value = new Label();
            value.AutoSize = true;
            value.Dock = DockStyle.Fill;
            value.Margin = new Padding(0, 1, 0, 1);
            Label captionLabel;
            AddRow(grid, caption, value, ref row, out captionLabel);
            return captionLabel;
        }

        private static void AddRow(TableLayoutPanel grid, string caption, Control value, ref int row)
        {
            Label ignored;
            AddRow(grid, caption, value, ref row, out ignored);
        }

        private static void AddRow(TableLayoutPanel grid, string caption, Control value, ref int row, out Label label)
        {
            label = new Label();
            label.Text = caption;
            label.AutoSize = true;
            label.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            label.ForeColor = SystemColors.GrayText;
            label.Margin = new Padding(0, 1, 10, 1);
            grid.Controls.Add(label, 0, row);
            grid.Controls.Add(value, 1, row);
            row++;
        }

        private static void SetText(Label label, string text)
        {
            label.Text = text ?? "";
        }

        public void Bind(AppState s)
        {
            if (s == null) return;
            _updating = true;
            try
            {
                SetText(_titleLabel, s.StatusTitle);
                SetText(_descriptionLabel, s.StatusDescription);
                SetText(_hintLabel, BuildHint(s));

                if (s.Processes == null || s.Processes.Count == 0)
                {
                    SetText(_processesValue, Strings.ValueNotRunning);
                }
                else
                {
                    List<string> lines = new List<string>();
                    foreach (BypassProcessInfo p in s.Processes)
                    {
                        lines.Add(string.Format(Strings.ValueProcessFormat, p.Name, p.Pid, p.StartTimeUtc.ToLocalTime()));
                    }
                    SetText(_processesValue, string.Join("\n", lines.ToArray()));
                }

                switch (s.BypassKind)
                {
                    case BypassKind.NotRunning:
                        SetText(_controlValue, Strings.ValueNotRunning);
                        break;
                    case BypassKind.RunningManual:
                        SetText(_controlValue, Strings.ValueManual);
                        break;
                    case BypassKind.ServiceManaged:
                        SetText(_controlValue, string.Format(Strings.ValueServiceFormat,
                            string.IsNullOrEmpty(s.RunningServiceName) ? "zapret" : s.RunningServiceName));
                        break;
                    default:
                        if (s.AnyServiceOwned)
                            SetText(_controlValue, string.Format(Strings.ValueConflictWithServiceFormat,
                                string.IsNullOrEmpty(s.RunningServiceName) ? "zapret" : s.RunningServiceName));
                        else
                            SetText(_controlValue, Strings.ValueConflict);
                        break;
                }

                bool hasProcesses = s.Processes != null && s.Processes.Count > 0;
                if (!hasProcesses)
                    SetText(_activeConfigValue, Strings.ValueNone);
                else if (s.ConfigKnown)
                    SetText(_activeConfigValue, string.Format(Strings.ValueConfigManualFormat, s.ClaimedConfig));
                else if (s.BypassKind == BypassKind.Conflict || s.BypassKind == BypassKind.ServiceManaged || s.AnyServiceOwned)
                    SetText(_activeConfigValue, Strings.ValueConfigUndefined);
                else
                    SetText(_activeConfigValue, Strings.ValueExternalUnknown);

                _configCombo.Items.Clear();
                if (s.Configs != null)
                {
                    foreach (string config in s.Configs) _configCombo.Items.Add(config);
                }
                if (!string.IsNullOrEmpty(s.SelectedConfig) && _configCombo.Items.Contains(s.SelectedConfig))
                    _configCombo.SelectedItem = s.SelectedConfig;
                _configCombo.Enabled = s.CanSelectConfig;
                _tips.SetToolTip(_configCombo, s.CanSelectConfig ? "" : (s.SelectConfigBlockedReason ?? ""));

                NetworkStatus network = s.Network ?? new NetworkStatus();
                switch (network.Kind)
                {
                    case NetworkStatusKind.Normal:
                        SetText(_vpnValue, Strings.VpnNone);
                        break;
                    case NetworkStatusKind.VpnIdle:
                        SetText(_vpnValue, string.Format(Strings.VpnIdleFormat,
                            string.IsNullOrEmpty(network.AdapterNames) ? "—" : network.AdapterNames));
                        break;
                    case NetworkStatusKind.VpnDefault:
                        SetText(_vpnValue, string.Format(Strings.VpnDefaultFormat,
                            string.IsNullOrEmpty(network.AdapterNames) ? "VPN/TUN" : network.AdapterNames));
                        break;
                    default:
                        SetText(_vpnValue, Strings.VpnUnknown);
                        break;
                }

                if (!s.InstalledZapretService)
                {
                    SetText(_serviceValue, Strings.ServiceNotInstalled);
                }
                else if (string.Equals(s.ZapretServiceState, "Running", StringComparison.OrdinalIgnoreCase))
                {
                    SetText(_serviceValue, string.Format(Strings.ServiceInstalledRunningFormat, s.ZapretServiceProcessId));
                }
                else
                {
                    SetText(_serviceValue, Strings.ServiceInstalledStopped);
                }

                HostsBlockStatus hosts = s.Hosts ?? new HostsBlockStatus();
                if (!hosts.Available)
                {
                    SetText(_hostsValue, string.Format(Strings.HostsErrorFormat, hosts.Error ?? ""));
                }
                else if (!hosts.HasBlock)
                {
                    SetText(_hostsValue, Strings.HostsNotFound);
                }
                else
                {
                    string multiple = hosts.BlockCount > 1
                        ? string.Format(Strings.HostsMultipleFormat, hosts.BlockCount) : "";
                    string names = hosts.HostNames != null && hosts.HostNames.Count > 0
                        ? string.Format(Strings.HostsNamesFormat, string.Join(", ", hosts.HostNames.ToArray())) : "";
                    SetText(_hostsValue, string.Format(Strings.HostsFoundFormat,
                        hosts.HostLineCount, hosts.Addresses == null ? 0 : hosts.Addresses.Count, multiple) + names);
                }

                LastEngineInfo last = s.LastEngine;
                if (last == null)
                {
                    SetText(_lastRunValue, Strings.LastRunNone);
                }
                else if (!last.Started)
                {
                    SetText(_lastRunValue, string.Format(Strings.LastRunNotStartedFormat, last.DisplayName, last.AtLocal));
                }
                else
                {
                    SetText(_lastRunValue, string.Format(Strings.LastRunFormat, last.DisplayName, last.AtLocal, last.ExitCode ?? -1));
                }

                _operationLabel.Visible = s.IsBusy;
                _operationValue.Visible = s.IsBusy;
                _lastLineLabel.Visible = s.IsBusy;
                _lastLineValue.Visible = s.IsBusy;
                if (s.IsBusy)
                {
                    SetText(_operationValue, string.Format(Strings.OperationElapsedFormat, s.BusyTitle,
                        TrayStatusEvaluator.FormatElapsed(s.BusyElapsed)));
                    SetText(_lastLineValue, string.IsNullOrEmpty(s.LastEngineLine) ? Strings.NoEngineLine : s.LastEngineLine);
                }

                SetButton(_startButton, s.CanStart, s.StartBlockedReason);
                SetButton(_stopButton, s.CanStop, s.StopBlockedReason);
                SetButton(_restartDiscordButton, s.CanRestartDiscord, s.RestartDiscordBlockedReason);
                SetButton(_removePinsButton, s.CanRemovePins, s.RemovePinsBlockedReason);
                SetButton(_chooseFolderButton, s.CanChooseFolder, s.ChooseFolderBlockedReason);
                SetButton(_openFolderButton, s.CanOpenZapretFolder, s.CanOpenZapretFolder ? "" : Strings.OpenFolderMissing);
                SetButton(_openLogButton, true, "");
            }
            finally
            {
                _updating = false;
            }
        }

        private void SetButton(Button button, bool enabled, string reason)
        {
            button.Enabled = enabled;
            _tips.SetToolTip(button, enabled ? "" : (reason ?? ""));
        }

        private static string BuildHint(AppState s)
        {
            if (s.IsBusy) return string.Format(Strings.StatusHintBusyFormat, s.BusyTitle);
            if (!s.Configured) return Strings.StatusHintNotConfigured;
            if (s.BypassKind == BypassKind.ServiceManaged)
            {
                return string.Format(Strings.StatusHintServiceFormat,
                    string.IsNullOrEmpty(s.RunningServiceName) ? "zapret" : s.RunningServiceName);
            }
            if (s.BypassKind == BypassKind.Conflict) return Strings.StatusHintConflict;
            if (s.Processes != null && s.Processes.Count > 0 && s.CanStart)
            {
                return string.Format(Strings.StatusHintSwitchFormat,
                    string.IsNullOrEmpty(s.SelectedConfig) ? "—" : s.SelectedConfig);
            }
            if (s.InstalledZapretService)
            {
                return string.Format(Strings.StatusHintServiceInstalledFormat, "zapret");
            }
            return Strings.StatusHintReady;
        }
    }
}
