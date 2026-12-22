using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using ZapretTray.Core;

namespace ZapretTray.UI
{
    /// <summary>
    /// Окно статуса в тёмной теме 0.5.1: верхний баннер вердикта, далее по порядку карточки
    /// «Что проверено» → «Действия» → «Состояние» → «Обновления и запуск» (0.5.1: «Действия»
    /// подняты над «Состоянием»). Только отображает AppState (вердикт считает Core)
    /// и поднимает события действий; бизнес-логики и подтверждений здесь нет.
    /// </summary>
    public sealed class StatusForm : Form
    {
        private const int BaseWidth = 780;
        private const int BaseHeight = 860;
        private const int BaseMinWidth = 660;
        private const int BaseMinHeight = 560;
        private const int FooterLogicalHeight = 56;

        private sealed class CheckRowUi
        {
            public Label Mark;
            public Label Title;
            public Label Status;
            public Label Time;
            public Panel Separator;
        }

        private sealed class DetailRowUi
        {
            public Label Caption;
            public Label Value;
            public ComboBox Combo;
            public bool BusyOnly;
            public bool HasCombo;
            public bool Shown;
        }

        private sealed class ButtonRow
        {
            public FlatButton[] Buttons;
            public ButtonRow(params FlatButton[] buttons) { Buttons = buttons; }
        }

        private readonly float _scale;
        private readonly float _fontSim;
        private readonly ToolTip _tips = new ToolTip();

        private readonly Panel _scroll;
        private readonly Panel _content;
        private readonly Panel _footer;
        private readonly Label _footerLabel;
        private readonly FlatButton _closeButton;

        private readonly BannerPanel _banner;

        private readonly CardPanel _checksCard;
        private readonly Label _checksHeader;
        private readonly Label _checksTime;
        private readonly List<CheckRowUi> _checkRows = new List<CheckRowUi>();

        private readonly CardPanel _detailsCard;
        private readonly Label _detailsHeader;
        private readonly List<DetailRowUi> _detailRows = new List<DetailRowUi>();
        private readonly FlatCheckBox _pinCheck;
        private readonly Label _pinLabel;
        private DetailRowUi _processesRow;
        private DetailRowUi _controlRow;
        private DetailRowUi _activeConfigRow;
        private DetailRowUi _selectedConfigRow;
        private DetailRowUi _vpnRow;
        private DetailRowUi _serviceRow;
        private DetailRowUi _hostsRow;
        private DetailRowUi _lastRunRow;
        private DetailRowUi _operationRow;
        private DetailRowUi _lastLineRow;

        private readonly CardPanel _updatesCard;
        private readonly Label _updatesHeader;
        private readonly Label _updatesTime;
        private readonly Label _updatesFlowseal;
        private readonly Label _updatesTray;
        private readonly Label _updatesHint;
        private readonly FlatButton _checkUpdatesButton;
        private readonly FlatButton _checkTrayUpdateButton;
        private readonly FlatButton _runChainButton;
        private readonly FlatButton _cancelChainButton;
        private readonly FlatButton _cancelAutoSelectButton;
        private readonly FlatButton _repairAutostartButton;
        private readonly FlatCheckBox _autostartCheck;
        private readonly FlatCheckBox _autoConnectCheck;
        private readonly FlatCheckBox _discordWatchdogCheck;
        // 1.1.0: настройка «больше не напоминать о hosts» и ручные действия с hosts.
        private readonly FlatCheckBox _hostsReminderCheck;
        private readonly FlatCheckBox _youtubeCheck;
        private readonly Label _youtubeError;
        private readonly Label _hostsReminderError;
        private readonly Label _launchNotice;
        private readonly Label _autostartStatus;
        private readonly Label _chainProgress;
        private readonly Label _autoSelectProgress;

        private readonly CardPanel _actionsCard;
        private readonly Label _actionsHeader;
        private readonly FlatButton _autoSelectButton;
        private readonly FlatButton _startButton;
        private readonly FlatButton _stopButton;
        private readonly FlatButton _probeButton;
        private readonly FlatButton _restartDiscordButton;
        private readonly FlatButton _removePinsButton;
        private readonly FlatButton _chooseFolderButton;
        private readonly FlatButton _openFolderButton;
        private readonly FlatButton _openLogButton;
        private readonly FlatButton _fixHostsButton;
        private readonly FlatButton _restoreHostsButton;
        private readonly FlatButton _updateHostsButton;
        // 1.2.0 (S14): экспорт текстовой диагностики (без сети, только по явному действию).
        private readonly FlatButton _saveDiagnosticsButton;
        private readonly FlatButton _copyDiagnosticsButton;

        private readonly Font _cardTitleFont;
        private readonly Font _bodyFont;
        private readonly Font _bodyBoldFont;
        private readonly Font _smallFont;
        private readonly Font _markFont;
        private readonly Font _bannerSmallFont;

        private bool _updating;
        private bool _inLayout;
        private bool _updatesHintShown;
        private AppState _state;
        private int _contentHeight;
        private int _contentWidth;
        private int _bannerHeight;

        public bool AllowClose { get; set; }

        public event EventHandler StartRequested;
        public event EventHandler StopRequested;
        public event EventHandler AutoSelectRequested;
        public event EventHandler ProbeRequested;
        public event EventHandler CheckUpdatesRequested;
        public event EventHandler CheckFlowsealRequested;
        public event EventHandler CheckTrayUpdateRequested;
        public event EventHandler RunChainRequested;
        public event EventHandler CancelChainRequested;
        public event EventHandler CancelAutoSelectRequested;
        public event EventHandler RepairAutostartRequested;
        public Action<bool> AutostartToggleRequested;
        public Action<bool> AutoConnectToggleRequested;
        public Action<bool> DiscordWatchdogToggleRequested;
        public Action<bool> HostsReminderToggleRequested;
        public Action<bool> AutoSelectYoutubeToggleRequested;
        public FlatCheckBox AutoSelectYoutubeCheck { get { return _youtubeCheck; } }
        public event EventHandler FixHostsRequested;
        public event EventHandler RestoreHostsRequested;
        public event EventHandler UpdateHostsRequested;
        public event EventHandler SaveDiagnosticsRequested;
        public event EventHandler CopyDiagnosticsRequested;
        public event EventHandler RestartDiscordRequested;
        public event EventHandler RemovePinsRequested;
        public event EventHandler ChooseFolderRequested;
        public event EventHandler OpenFolderRequested;
        public event EventHandler OpenLogRequested;
        public event EventHandler RefreshRequested;
        public event EventHandler PinToggleRequested;
        public Action<string> ConfigSelected;

        // --- Свойства для тестов и скринридера ---
        public FlatButton AutoSelectButton { get { return _autoSelectButton; } }
        public FlatButton StartButton { get { return _startButton; } }
        public FlatButton StopButton { get { return _stopButton; } }
        public FlatButton ProbeButton { get { return _probeButton; } }
        public FlatButton RestartDiscordButton { get { return _restartDiscordButton; } }
        public FlatButton RemovePinsButton { get { return _removePinsButton; } }
        public FlatButton ChooseFolderButton { get { return _chooseFolderButton; } }
        public FlatButton OpenFolderButton { get { return _openFolderButton; } }
        public FlatButton OpenLogButton { get { return _openLogButton; } }
        public FlatButton CheckUpdatesButton { get { return _checkUpdatesButton; } }
        public FlatButton CheckFlowsealButton { get { return _checkUpdatesButton; } }
        public FlatButton CheckTrayUpdateButton { get { return _checkTrayUpdateButton; } }
        public FlatButton RunChainButton { get { return _runChainButton; } }
        public FlatButton CancelChainButton { get { return _cancelChainButton; } }
        public FlatButton CancelAutoSelectButton { get { return _cancelAutoSelectButton; } }
        public string AutoSelectProgressText { get { return _autoSelectProgress.Visible ? _autoSelectProgress.Text : ""; } }
        public bool AutoSelectProgressVisible { get { return _autoSelectProgress.Visible; } }
        public FlatButton RepairAutostartButton { get { return _repairAutostartButton; } }
        public FlatCheckBox AutostartCheck { get { return _autostartCheck; } }
        public FlatCheckBox AutostartCheckBox { get { return _autostartCheck; } }
        public FlatCheckBox AutoConnectCheck { get { return _autoConnectCheck; } }
        public FlatCheckBox AutoConnectCheckBox { get { return _autoConnectCheck; } }
        public FlatCheckBox DiscordWatchdogCheck { get { return _discordWatchdogCheck; } }
        public FlatCheckBox DiscordWatchdogCheckBox { get { return _discordWatchdogCheck; } }
        public FlatCheckBox HostsReminderCheck { get { return _hostsReminderCheck; } }
        public FlatCheckBox HostsReminderCheckBox { get { return _hostsReminderCheck; } }
        public string HostsReminderErrorText { get { return _hostsReminderError.Text ?? ""; } }
        public FlatButton FixHostsButton { get { return _fixHostsButton; } }
        public FlatButton RestoreHostsButton { get { return _restoreHostsButton; } }
        public FlatButton UpdateHostsButton { get { return _updateHostsButton; } }
        public FlatButton SaveDiagnosticsButton { get { return _saveDiagnosticsButton; } }
        public FlatButton CopyDiagnosticsButton { get { return _copyDiagnosticsButton; } }
        public string AutostartStatusText { get { return _autostartStatus.Text; } }
        public string LaunchNoticeText { get { return _launchNotice.Visible ? _launchNotice.Text : ""; } }
        public string ChainProgressText { get { return _chainProgress.Visible ? _chainProgress.Text : ""; } }
        public bool ChainProgressVisible { get { return _chainProgress.Visible; } }
        public FlatButton CloseButton { get { return _closeButton; } }
        public ComboBox ConfigCombo { get { return _selectedConfigRow.Combo; } }
        public FlatCheckBox PinCheck { get { return _pinCheck; } }
        public string PinnedText { get { return _pinLabel.Visible ? _pinLabel.Text : ""; } }
        public int VisibleCheckRowCount { get { return _checkRows.Count; } }
        public string BannerTitleText { get { return _banner.TitleText; } }
        public string BannerDescriptionText { get { return _banner.DescriptionText; } }
        public StatusColor BannerColor { get { return _banner.ColorKind; } }
        public string UpdatesHintText { get { return _updatesHintShown ? _updatesHint.Text : ""; } }
        public string UpdatesFlowsealText { get { return _updatesFlowseal.Text; } }
        public string UpdatesTrayText { get { return _updatesTray.Text; } }
        public int ContentHeight { get { return _contentHeight; } }
        public int ViewportHeight { get { return _scroll.ClientSize.Height; } }
        /// <summary>Текущее смещение прокрутки по вертикали (0 — верх). Для тестов и скриншотов.</summary>
        public int ScrollY
        {
            get { return Math.Max(0, -_scroll.AutoScrollPosition.Y); }
            set
            {
                int max = MaxScrollY;
                if (value < 0) value = 0;
                if (value > max) value = max;
                _scroll.AutoScrollPosition = new Point(0, value);
            }
        }
        public int MaxScrollY { get { return Math.Max(0, _contentHeight - _scroll.ClientSize.Height); } }

        public string CheckTitleAt(int index)
        {
            return index >= 0 && index < _checkRows.Count ? _checkRows[index].Title.Text : "";
        }

        public string CheckStatusAt(int index)
        {
            return index >= 0 && index < _checkRows.Count ? _checkRows[index].Status.Text : "";
        }

        public string CheckTimeAt(int index)
        {
            return index >= 0 && index < _checkRows.Count ? _checkRows[index].Time.Text : "";
        }

        public string CheckMarkAt(int index)
        {
            return index >= 0 && index < _checkRows.Count ? _checkRows[index].Mark.Text : "";
        }

        /// <summary>0.6.1: текст-подсказка строки «Что проверено» (для предупреждения VPN).</summary>
        public string CheckHintAt(int index)
        {
            return index >= 0 && index < _checkRows.Count ? _tips.GetToolTip(_checkRows[index].Status) : "";
        }

        public string DetailHint(string id)
        {
            foreach (DetailRowUi row in _detailRows)
            {
                if (row.Value == null) continue;
                if (row == _vpnRow && id == "vpn") return _tips.GetToolTip(row.Value);
            }
            return "";
        }

        /// <summary>0.6.1: цвет значения строки «VPN/TUN» (жёлтая пометка предупреждения).</summary>
        public Color VpnValueColor { get { return _vpnRow.Value.ForeColor; } }

        public string DetailValue(string id)
        {
            foreach (DetailRowUi row in _detailRows)
            {
                if (row.Value == null) continue;
                if (row == _processesRow && id == "processes") return row.Value.Text;
                if (row == _controlRow && id == "control") return row.Value.Text;
                if (row == _activeConfigRow && id == "activeConfig") return row.Value.Text;
                if (row == _vpnRow && id == "vpn") return row.Value.Text;
                if (row == _serviceRow && id == "service") return row.Value.Text;
                if (row == _hostsRow && id == "hosts") return row.Value.Text;
                if (row == _lastRunRow && id == "lastRun") return row.Value.Text;
                if (row == _operationRow && id == "operation") return row.Shown ? row.Value.Text : "";
                if (row == _lastLineRow && id == "lastLine") return row.Shown ? row.Value.Text : "";
            }
            return "";
        }

        /// <summary>Скрыть окно (Esc, кнопка «Закрыть», крестик).</summary>
        public void Dismiss()
        {
            Hide();
        }

        public StatusForm(Icon appIcon) : this(appIcon, 0f, 0f)
        {
        }

        /// <summary>
        /// scaleOverride &gt; 0 — принудительный масштаб вёрстки и шрифтов (для снимков 125/150% DPI);
        /// 0 — реальный DPI экрана (DeviceDpi / 96).
        /// </summary>
        public StatusForm(Icon appIcon, float scaleOverride, float fontSimOverride)
        {
            _scale = scaleOverride > 0f ? scaleOverride : DetectScale();
            _fontSim = scaleOverride > 0f ? (fontSimOverride > 0f ? fontSimOverride : scaleOverride) : 1f;

            AutoScaleMode = AutoScaleMode.None;
            Font = Theme.Font(10f * _fontSim, FontStyle.Regular);
            Text = string.Format(Strings.StatusWindowTitleFormat, AppInfo.Version);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.PageBackground;
            ShowInTaskbar = true;
            KeyPreview = true;
            DoubleBuffered = true;
            if (appIcon != null) Icon = appIcon;

            _cardTitleFont = Theme.Font(11f * _fontSim, FontStyle.Bold);
            _bodyFont = Theme.Font(10f * _fontSim, FontStyle.Regular);
            _bodyBoldFont = Theme.Font(10f * _fontSim, FontStyle.Bold);
            _smallFont = Theme.Font(9.5f * _fontSim, FontStyle.Regular);
            _markFont = Theme.Font(11.5f * _fontSim, FontStyle.Bold);
            _bannerSmallFont = Theme.Font(9.5f * _fontSim, FontStyle.Regular);

            _tips.AutoPopDelay = 20000;
            _tips.InitialDelay = 250;
            _tips.ReshowDelay = 100;

            _footer = new Panel();
            _footer.Dock = DockStyle.Bottom;
            _footer.BackColor = Theme.PageBackground;
            _footer.AccessibleName = Strings.CardActionsTitle;
            _footer.Paint += delegate (object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Theme.CardBorder, 1f))
                    e.Graphics.DrawLine(pen, 0, 0, Math.Max(0, _footer.Width - 1), 0);
            };

            _footerLabel = NewLabel("", _bannerSmallFont, Theme.TextMuted, ContentAlignment.MiddleLeft, false);
            _footerLabel.BackColor = Theme.PageBackground;
            _footerLabel.Text = string.Format(Strings.StatusFooterFormat, AppInfo.Version, EngineInfo.Version);
            _footer.Controls.Add(_footerLabel);

            _closeButton = NewButton(Strings.ButtonClose, FlatButtonStyle.Secondary);
            _closeButton.AccessibleName = Strings.ButtonClose;
            _closeButton.Click += delegate { Dismiss(); };
            _footer.Controls.Add(_closeButton);
            _footer.Resize += delegate { LayoutFooter(); };

            _scroll = new Panel();
            _scroll.Dock = DockStyle.Fill;
            _scroll.AutoScroll = true;
            _scroll.BackColor = Theme.PageBackground;
            _scroll.AccessibleName = Strings.AccessibleBackdrop;
            _scroll.Resize += delegate { LayoutContent(); };
            _scroll.HandleCreated += delegate { Theme.ApplyDarkExplorerTheme(_scroll); };

            _content = new Panel();
            _content.BackColor = Theme.PageBackground;

            // ---------------- Баннер ----------------
            _banner = new BannerPanel(_scale, _fontSim);
            _banner.AccessibleName = Strings.AppTitle;
            _content.Controls.Add(_banner);

            // ---------------- Карточка «Что проверено» ----------------
            _checksCard = NewCard(Strings.CardChecksTitle);
            _checksHeader = NewCardTitle(Strings.CardChecksTitle);
            _checksTime = NewLabel("", _smallFont, Theme.TextMuted, ContentAlignment.MiddleRight, true);
            _checksCard.Controls.Add(_checksHeader);
            _checksCard.Controls.Add(_checksTime);
            for (int i = 0; i < 8; i++)
            {
                CheckRowUi row = new CheckRowUi();
                row.Mark = NewLabel("", _markFont, Theme.TextMuted, ContentAlignment.MiddleLeft, false);
                row.Title = NewLabel("", _bodyFont, Theme.TextPrimary, ContentAlignment.MiddleLeft, true);
                row.Status = NewLabel("", _bodyFont, Theme.TextSecondary, ContentAlignment.MiddleLeft, false);
                row.Time = NewLabel("", _smallFont, Theme.TextMuted, ContentAlignment.MiddleRight, true);
                row.Separator = new Panel();
                row.Separator.BackColor = Theme.Separator;
                row.Separator.Height = 1;
                _checksCard.Controls.Add(row.Mark);
                _checksCard.Controls.Add(row.Title);
                _checksCard.Controls.Add(row.Status);
                _checksCard.Controls.Add(row.Time);
                _checksCard.Controls.Add(row.Separator);
                _checkRows.Add(row);
            }
            _content.Controls.Add(_checksCard);

            // ---------------- Карточка «Состояние» ----------------
            _detailsCard = NewCard(Strings.GroupState);
            _detailsHeader = NewCardTitle(Strings.GroupState);
            _detailsCard.Controls.Add(_detailsHeader);
            _processesRow = AddDetailRow(Strings.LabelProcesses, false, false);
            _controlRow = AddDetailRow(Strings.LabelControl, false, false);
            _activeConfigRow = AddDetailRow(Strings.LabelActiveConfig, false, false);
            _selectedConfigRow = AddDetailRow(Strings.LabelSelectedConfig, false, true);
            // 0.5.0: ручная фиксация ALT — переключатель рядом с выбором ALT и строка «Закреплён: …».
            _pinCheck = new FlatCheckBox();
            _pinCheck.Text = Strings.PinCheckBox;
            _pinCheck.Font = _bodyFont;
            _pinCheck.AccessibleName = Strings.AccessiblePinCheck;
            _pinCheck.BackColor = Theme.CardBackground;
            _pinCheck.CheckedChanged += delegate
            {
                if (_updating) return;
                Raise(PinToggleRequested);
            };
            _detailsCard.Controls.Add(_pinCheck);
            _pinLabel = NewLabel("", _smallFont, Theme.NoticeAmberText, ContentAlignment.MiddleLeft, true);
            _pinLabel.BackColor = Theme.CardBackground;
            _pinLabel.Visible = false;
            _detailsCard.Controls.Add(_pinLabel);
            _vpnRow = AddDetailRow(Strings.LabelVpn, false, false);
            _serviceRow = AddDetailRow(Strings.LabelService, false, false);
            _hostsRow = AddDetailRow(Strings.LabelHosts, false, false);
            _lastRunRow = AddDetailRow(Strings.LabelLastRun, false, false);
            _operationRow = AddDetailRow(Strings.LabelOperation, true, false);
            _lastLineRow = AddDetailRow(Strings.LabelLastLine, true, false);
            _content.Controls.Add(_detailsCard);

            // ---------------- Карточка «Обновления и запуск» ----------------
            _updatesCard = NewCard(Strings.CardUpdatesTitle);
            _updatesHeader = NewCardTitle(Strings.CardUpdatesTitle);
            _updatesTime = NewLabel("", _smallFont, Theme.TextMuted, ContentAlignment.MiddleRight, true);
            _updatesFlowseal = NewLabel("", _bodyFont, Theme.TextPrimary, ContentAlignment.TopLeft, false);
            _updatesTray = NewLabel("", _bodyFont, Theme.TextPrimary, ContentAlignment.TopLeft, false);
            _updatesHint = NewLabel(Strings.HintUpdateInstallNextStep, _bodyBoldFont, Theme.NoticeAmberText, ContentAlignment.MiddleLeft, false);
            _updatesHint.Visible = false;
            _checkUpdatesButton = NewButton(Strings.ButtonCheckFlowseal, FlatButtonStyle.Secondary);
            _checkUpdatesButton.AccessibleName = Strings.ButtonCheckFlowseal;
            _checkUpdatesButton.Click += delegate
            {
                Raise(CheckFlowsealRequested);
                Raise(CheckUpdatesRequested);
            };
            _checkTrayUpdateButton = NewButton(Strings.ButtonCheckTrayUpdate, FlatButtonStyle.Secondary);
            _checkTrayUpdateButton.Click += delegate { Raise(CheckTrayUpdateRequested); };
            _runChainButton = NewButton(Strings.ButtonRunChain, FlatButtonStyle.Primary);
            _runChainButton.Click += delegate { Raise(RunChainRequested); };
            _cancelChainButton = NewButton(Strings.ButtonCancelChain, FlatButtonStyle.Danger);
            _cancelChainButton.Click += delegate { Raise(CancelChainRequested); };
            _cancelChainButton.Visible = false;
            _cancelAutoSelectButton = NewButton(Strings.ButtonCancelAutoSelect, FlatButtonStyle.Danger);
            _cancelAutoSelectButton.Click += delegate { Raise(CancelAutoSelectRequested); };
            _cancelAutoSelectButton.Visible = false;
            _repairAutostartButton = NewButton(Strings.AutostartRepairButton, FlatButtonStyle.Secondary);
            _repairAutostartButton.Click += delegate { Raise(RepairAutostartRequested); };
            _repairAutostartButton.Visible = false;

            _autostartCheck = new FlatCheckBox();
            _autostartCheck.Text = Strings.AutostartCheckBox;
            _autostartCheck.Font = _bodyFont;
            _autostartCheck.BackColor = Theme.CardBackground;
            _autostartCheck.AccessibleName = Strings.AccessibleAutostartCheck;
            _autostartCheck.CheckedChanged += delegate
            {
                if (_updating) return;
                if (AutostartToggleRequested != null) AutostartToggleRequested(_autostartCheck.Checked);
            };
            _autoConnectCheck = new FlatCheckBox();
            _autoConnectCheck.Text = Strings.AutoConnectCheckBox;
            _autoConnectCheck.Font = _bodyFont;
            _autoConnectCheck.BackColor = Theme.CardBackground;
            _autoConnectCheck.AccessibleName = Strings.AccessibleAutoConnectCheck;
            _autoConnectCheck.WrapText = true;
            _autoConnectCheck.CheckedChanged += delegate
            {
                if (_updating) return;
                if (AutoConnectToggleRequested != null) AutoConnectToggleRequested(_autoConnectCheck.Checked);
            };
            // 1.1.0: opt-in watchdog обрывов Discord; по умолчанию выключен.
            _discordWatchdogCheck = new FlatCheckBox();
            _discordWatchdogCheck.Text = Strings.DiscordWatchdogCheckBox;
            _discordWatchdogCheck.Font = _bodyFont;
            _discordWatchdogCheck.BackColor = Theme.CardBackground;
            _discordWatchdogCheck.AccessibleName = Strings.AccessibleDiscordWatchdogCheck;
            _discordWatchdogCheck.WrapText = true;
            _discordWatchdogCheck.CheckedChanged += delegate
            {
                if (_updating) return;
                if (DiscordWatchdogToggleRequested != null) DiscordWatchdogToggleRequested(_discordWatchdogCheck.Checked);
            };
            // 1.1.0: «Больше не напоминать о hosts» (хранится в settings.json, schema 1).
            _youtubeCheck = new FlatCheckBox();
            _youtubeCheck.Text = Strings.AutoSelectYoutubeCheck;
            _youtubeCheck.AccessibleName = _youtubeCheck.Text;
            _youtubeCheck.Font = _bodyFont;
            _youtubeCheck.BackColor = Theme.CardBackground;
            _youtubeCheck.WrapText = true;
            _youtubeCheck.CheckedChanged += delegate
            {
                if (!_updating && AutoSelectYoutubeToggleRequested != null)
                    AutoSelectYoutubeToggleRequested(_youtubeCheck.Checked);
            };
            _youtubeError = NewLabel("", _smallFont, Theme.ErrorText, ContentAlignment.TopLeft, false);
            _youtubeError.Visible = false;
            _hostsReminderCheck = new FlatCheckBox();
            _hostsReminderCheck.Text = Strings.HostsReminderCheckBox;
            _hostsReminderCheck.Font = _bodyFont;
            _hostsReminderCheck.BackColor = Theme.CardBackground;
            _hostsReminderCheck.AccessibleName = Strings.AccessibleHostsReminderCheck;
            _hostsReminderCheck.WrapText = true;
            _hostsReminderCheck.CheckedChanged += delegate
            {
                if (_updating) return;
                if (HostsReminderToggleRequested != null) HostsReminderToggleRequested(_hostsReminderCheck.Checked);
            };
            _hostsReminderError = NewLabel("", _smallFont, Theme.ErrorText, ContentAlignment.TopLeft, false);
            _hostsReminderError.Visible = false;
            _launchNotice = NewLabel("", _smallFont, Theme.NoticeAmberText, ContentAlignment.TopLeft, false);
            _launchNotice.Visible = false;
            _autostartStatus = NewLabel("", _smallFont, Theme.TextSecondary, ContentAlignment.TopLeft, false);
            _autostartStatus.Visible = false;
            _chainProgress = NewLabel("", _bodyBoldFont, Theme.AccentButton, ContentAlignment.MiddleLeft, true);
            _chainProgress.Visible = false;
            _autoSelectProgress = NewLabel("", _bodyBoldFont, Theme.AccentButton, ContentAlignment.MiddleLeft, true);
            _autoSelectProgress.Visible = false;

            _updatesCard.Controls.Add(_updatesHeader);
            _updatesCard.Controls.Add(_updatesTime);
            _updatesCard.Controls.Add(_updatesFlowseal);
            _updatesCard.Controls.Add(_updatesTray);
            _updatesCard.Controls.Add(_updatesHint);
            _updatesCard.Controls.Add(_autostartCheck);
            _updatesCard.Controls.Add(_autoConnectCheck);
            _updatesCard.Controls.Add(_discordWatchdogCheck);
            _updatesCard.Controls.Add(_youtubeCheck);
            _updatesCard.Controls.Add(_youtubeError);
            _updatesCard.Controls.Add(_hostsReminderCheck);
            _updatesCard.Controls.Add(_hostsReminderError);
            _updatesCard.Controls.Add(_launchNotice);
            _updatesCard.Controls.Add(_autostartStatus);
            _updatesCard.Controls.Add(_repairAutostartButton);
            _updatesCard.Controls.Add(_autoSelectProgress);
            _updatesCard.Controls.Add(_chainProgress);
            _updatesCard.Controls.Add(_checkUpdatesButton);
            _updatesCard.Controls.Add(_checkTrayUpdateButton);
            _updatesCard.Controls.Add(_runChainButton);
            _updatesCard.Controls.Add(_cancelChainButton);
            _content.Controls.Add(_updatesCard);

            // ---------------- Карточка «Действия» ----------------
            _actionsCard = NewCard(Strings.CardActionsTitle);
            _actionsHeader = NewCardTitle(Strings.CardActionsTitle);

            _autoSelectButton = NewButton(Strings.ButtonAutoSelect, FlatButtonStyle.Primary);
            _autoSelectButton.Click += delegate { Raise(AutoSelectRequested); };
            _startButton = NewButton(Strings.ButtonStart, FlatButtonStyle.Accent);
            _startButton.Click += delegate { Raise(StartRequested); };
            _stopButton = NewButton(Strings.ButtonStop, FlatButtonStyle.Danger);
            _stopButton.Click += delegate { Raise(StopRequested); };
            _probeButton = NewButton(Strings.ButtonProbe, FlatButtonStyle.Secondary);
            _probeButton.Click += delegate { Raise(ProbeRequested); };
            _restartDiscordButton = NewButton(Strings.ButtonRestartDiscord, FlatButtonStyle.Secondary);
            _restartDiscordButton.Click += delegate { Raise(RestartDiscordRequested); };
            _removePinsButton = NewButton(Strings.ButtonRemovePins, FlatButtonStyle.Secondary);
            _removePinsButton.Click += delegate { Raise(RemovePinsRequested); };
            _chooseFolderButton = NewButton(Strings.ButtonChooseFolder, FlatButtonStyle.Secondary);
            _chooseFolderButton.Click += delegate { Raise(ChooseFolderRequested); };
            _openFolderButton = NewButton(Strings.ButtonOpenFolder, FlatButtonStyle.Secondary);
            _openFolderButton.Click += delegate { Raise(OpenFolderRequested); };
            _openLogButton = NewButton(Strings.ButtonOpenLog, FlatButtonStyle.Secondary);
            _openLogButton.Click += delegate { Raise(OpenLogRequested); };
            // 1.1.0: ручные действия с hosts — исправить, вернуть из копии, обновить штатным движком.
            _fixHostsButton = NewButton(Strings.ButtonFixHosts, FlatButtonStyle.Secondary);
            _fixHostsButton.Click += delegate { Raise(FixHostsRequested); };
            _restoreHostsButton = NewButton(Strings.ButtonRestoreHosts, FlatButtonStyle.Secondary);
            _restoreHostsButton.Click += delegate { Raise(RestoreHostsRequested); };
            _updateHostsButton = NewButton(Strings.ButtonUpdateHostsFlowseal, FlatButtonStyle.Secondary);
            _updateHostsButton.Click += delegate { Raise(UpdateHostsRequested); };
            // 1.2.0 (S14): сохранить/скопировать один текстовый файл диагностики.
            _saveDiagnosticsButton = NewButton(Strings.ButtonSaveDiagnostics, FlatButtonStyle.Secondary);
            _saveDiagnosticsButton.AccessibleName = Strings.AccessibleSaveDiagnostics;
            _saveDiagnosticsButton.Click += delegate { Raise(SaveDiagnosticsRequested); };
            _copyDiagnosticsButton = NewButton(Strings.ButtonCopyDiagnostics, FlatButtonStyle.Secondary);
            _copyDiagnosticsButton.AccessibleName = Strings.AccessibleCopyDiagnostics;
            _copyDiagnosticsButton.Click += delegate { Raise(CopyDiagnosticsRequested); };

            _actionsCard.Controls.Add(_actionsHeader);
            FlatButton[] allButtons = new FlatButton[]
            {
                _autoSelectButton, _startButton, _stopButton, _probeButton,
                _restartDiscordButton, _removePinsButton, _chooseFolderButton,
                _openFolderButton, _openLogButton,
                _fixHostsButton, _restoreHostsButton, _updateHostsButton,
                _saveDiagnosticsButton, _copyDiagnosticsButton
            };
            foreach (FlatButton b in allButtons) _actionsCard.Controls.Add(b);
            _actionsCard.Controls.Add(_cancelAutoSelectButton);
            _content.Controls.Add(_actionsCard);

            // 0.5.1: порядок блоков «Что проверено» → «Действия» → «Состояние» → «Обновления и запуск».
            // Карточки созданы в порядке checks/details/updates/actions; переставляем «Действия» третьими
            // (после «Что проверено»), чтобы z-порядок и обход по Tab совпадали с визуальным порядком.
            _content.Controls.SetChildIndex(_actionsCard, 2);
            _checksCard.TabIndex = 0;
            _actionsCard.TabIndex = 1;
            _detailsCard.TabIndex = 2;
            _updatesCard.TabIndex = 3;

            _scroll.Controls.Add(_content);

            // Порядок добавления: Fill-панель первой, нижняя панель — последней.
            // Шаг 4: без BringToFront у футера — иначе Fill-панель занимает всю высоту и низ
            // содержимого уезжает под футер (порядок добавления задаёт порядок докинга).
            Controls.Add(_scroll);
            Controls.Add(_footer);

            // Размеры окна зависят от DPI (масштаб уже известен).
            _footer.Height = Px(FooterLogicalHeight);
            ClientSize = new Size(Px(BaseWidth), Px(BaseHeight) + Px(FooterLogicalHeight));
            int borderW = Math.Max(0, Width - ClientSize.Width);
            int borderH = Math.Max(0, Height - ClientSize.Height);
            MinimumSize = new Size(Px(BaseMinWidth) + borderW, Px(BaseMinHeight) + Px(FooterLogicalHeight) + borderH);

            // ---------------- Tab-порядок ----------------
            _selectedConfigRow.Combo.TabIndex = 0;
            _pinCheck.TabIndex = 19;
            _autoSelectButton.TabIndex = 1;
            _startButton.TabIndex = 2;
            _stopButton.TabIndex = 3;
            _probeButton.TabIndex = 4;
            _restartDiscordButton.TabIndex = 5;
            _removePinsButton.TabIndex = 6;
            _chooseFolderButton.TabIndex = 7;
            _openFolderButton.TabIndex = 8;
            _openLogButton.TabIndex = 9;
            _checkUpdatesButton.TabIndex = 10;
            _closeButton.TabIndex = 11;
            _checkTrayUpdateButton.TabIndex = 12;
            _runChainButton.TabIndex = 13;
            _autostartCheck.TabIndex = 14;
            _autoConnectCheck.TabIndex = 15;
            _cancelChainButton.TabIndex = 16;
            _repairAutostartButton.TabIndex = 17;
            _cancelAutoSelectButton.TabIndex = 18;
            _youtubeCheck.TabIndex = 19;
            _discordWatchdogCheck.TabIndex = 20;
            _hostsReminderCheck.TabIndex = 21;
            _fixHostsButton.TabIndex = 22;
            _restoreHostsButton.TabIndex = 23;
            _updateHostsButton.TabIndex = 24;
            _saveDiagnosticsButton.TabIndex = 25;
            _copyDiagnosticsButton.TabIndex = 26;

            _selectedConfigRow.Combo.SelectedIndexChanged += delegate
            {
                if (_updating) return;
                string name = _selectedConfigRow.Combo.SelectedItem as string;
                if (name != null && ConfigSelected != null) ConfigSelected(name);
            };

            KeyDown += delegate (object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    Dismiss();
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    return;
                }
                if (e.KeyCode != Keys.Enter) return;
                Control focused = FindFocusedControl(this);
                if (focused is ComboBox) return;
                Button focusedButton = focused as Button;
                if (focusedButton != null)
                {
                    if (focusedButton.Enabled) focusedButton.PerformClick();
                }
                else if (_probeButton.Enabled)
                {
                    Raise(ProbeRequested);
                }
                else if (_closeButton.Enabled)
                {
                    Dismiss();
                }
                e.Handled = true;
                e.SuppressKeyPress = true;
            };
            FormClosing += delegate (object sender, FormClosingEventArgs e)
            {
                if (!AllowClose && e.CloseReason == CloseReason.UserClosing)
                {
                    e.Cancel = true;
                    Dismiss();
                }
            };
            VisibleChanged += delegate
            {
                if (Visible) Theme.ApplyDarkTitleBar(this);
                if (Visible && RefreshRequested != null) RefreshRequested(this, EventArgs.Empty);
                if (Visible) { PerformLayout(); LayoutContent(); }
            };
            Shown += delegate { Theme.ApplyDarkTitleBar(this); LayoutContent(); };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyDarkTitleBar(this);
            Theme.ApplyDarkExplorerTheme(_scroll);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Theme.ApplyDarkTitleBar(this);
            Theme.ApplyDarkExplorerTheme(_scroll);
        }

        private static Control FindFocusedControl(Control root)
        {
            foreach (Control child in root.Controls)
            {
                if (child.Focused) return child;
                Control nested = FindFocusedControl(child);
                if (nested != null) return nested;
            }
            return null;
        }

        private float DetectScale()
        {
            try
            {
                using (Graphics g = CreateGraphics())
                {
                    float s = g.DpiY / 96f;
                    if (s < 1f) s = 1f;
                    if (s > 3f) s = 3f;
                    return s;
                }
            }
            catch (Exception)
            {
                return 1f;
            }
        }

        private int Px(int logical)
        {
            return (int)Math.Round(logical * _scale);
        }

        private float PxF(float logical)
        {
            return logical * _scale;
        }

        private void Raise(EventHandler handler)
        {
            if (handler != null) handler(this, EventArgs.Empty);
        }

        private CardPanel NewCard(string accessibleName)
        {
            CardPanel card = new CardPanel();
            card.UiScale = _scale;
            card.AccessibleName = accessibleName;
            return card;
        }

        private FlatButton NewButton(string text, FlatButtonStyle style)
        {
            FlatButton b = new FlatButton();
            b.StyleKind = style;
            b.Text = text;
            b.Font = Theme.Font(10f * _fontSim, FontStyle.Bold);
            b.AccessibleName = text;
            return b;
        }

        private Label NewLabel(string text, Font font, Color fore, ContentAlignment align, bool autoEllipsis)
        {
            Label l = new Label();
            l.UseMnemonic = false;
            l.AutoSize = false;
            l.Text = text ?? "";
            l.Font = font;
            l.ForeColor = fore;
            l.TextAlign = align;
            l.AutoEllipsis = autoEllipsis;
            l.Margin = new Padding(0);
            l.Padding = new Padding(0);
            l.BackColor = Theme.CardBackground;
            return l;
        }

        private Label NewCardTitle(string text)
        {
            return NewLabel(text, _cardTitleFont, Theme.TextPrimary, ContentAlignment.MiddleLeft, true);
        }

        private DetailRowUi AddDetailRow(string caption, bool busyOnly, bool hasCombo)
        {
            DetailRowUi row = new DetailRowUi();
            row.BusyOnly = busyOnly;
            row.HasCombo = hasCombo;
            row.Caption = NewLabel(caption, _bodyFont, Theme.TextMuted, ContentAlignment.TopLeft, false);
            row.Caption.BackColor = Theme.CardBackground;
            row.Value = NewLabel("", _bodyFont, Theme.TextPrimary, ContentAlignment.TopLeft, false);
            _detailsCard.Controls.Add(row.Caption);
            _detailsCard.Controls.Add(row.Value);
            if (hasCombo)
            {
                DarkComboBox combo = new DarkComboBox();
                combo.Font = _bodyFont;
                combo.ItemHeight = Math.Max(Px(24), (int)Math.Round(28f * _fontSim));
                combo.AccessibleName = Strings.AccessibleConfigCombo;
                row.Value.Visible = false;
                row.Combo = combo;
                _detailsCard.Controls.Add(combo);
            }
            _detailRows.Add(row);
            return row;
        }

        private void LayoutFooter()
        {
            int pad = Px(16);
            int btnW = Math.Max(Px(104), ButtonWidth(_closeButton));
            int btnH = Px(Theme.ButtonHeight);
            int h = _footer.ClientSize.Height;
            _closeButton.SetBounds(Math.Max(0, _footer.ClientSize.Width - pad - btnW), (h - btnH) / 2, btnW, btnH);
            int labelW = Math.Max(0, _footer.ClientSize.Width - pad * 3 - btnW);
            _footerLabel.SetBounds(pad, (h - Px(24)) / 2, labelW, Px(24));
        }

        private int ButtonWidth(FlatButton b)
        {
            Size text = TextRenderer.MeasureText(b.Text ?? "", b.Font, new Size(int.MaxValue, Px(40)),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            return Math.Max(Px(92), text.Width + Px(34));
        }

        private int MeasureTextHeight(string text, Font font, int width)
        {
            string value = string.IsNullOrEmpty(text) ? " " : text;
            Size size = TextRenderer.MeasureText(value, font, new Size(Math.Max(1, width), 0),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            return size.Height;
        }

        // 0.6.0: высота чекбокса с учётом переноса длинной подписи (WrapText).
        private int CheckBoxHeight(FlatCheckBox check, int width)
        {
            int textW = Math.Max(1, width - Px(36));
            int textH = check.WrapText ? MeasureTextHeight(check.Text, check.Font, textW) : check.Font.Height;
            return Math.Max(Px(28), textH + Px(4));
        }

        private int LayoutButtonRows(int x0, int y0, int width, params ButtonRow[] rows)
        {
            int gapX = Px(8);
            int gapY = Px(8);
            int btnH = Px(Theme.ButtonHeight);
            int y = y0;
            foreach (ButtonRow row in rows)
            {
                int x = x0;
                int rowH = 0;
                foreach (FlatButton b in row.Buttons)
                {
                    int w = ButtonWidth(b);
                    if (x > x0 && x + w > x0 + width)
                    {
                        x = x0;
                        y += Math.Max(rowH, btnH) + gapY;
                        rowH = 0;
                    }
                    b.SetBounds(x, y, w, btnH);
                    x += w + gapX;
                    rowH = Math.Max(rowH, btnH);
                }
                y += Math.Max(rowH, btnH) + gapY;
            }
            return Math.Max(0, y - gapY - y0);
        }

        private void LayoutContent()
        {
            if (_inLayout) return;
            _inLayout = true;
            try
            {
                // Шаг 4: запоминаем позицию прокрутки до пересборки — иначе каждые 2 с она прыгает вверх.
                Point savedScroll = _scroll.AutoScrollPosition;
                int formW = _scroll.ClientSize.Width;
                if (formW < Px(320)) formW = Px(BaseWidth);
                int pad = Px(16);
                int gap = Px(12);
                int cardPad = Px(16);
                int headerH = Px(24);
                int innerLeftPad = cardPad;
                int innerW = Math.Max(Px(200), formW - 2 * pad - 2 * cardPad);
                int cardX = pad;
                int cardW = formW - 2 * pad;
                int y = 0;

                // ---------- Баннер: прямоугольная полоса во всю ширину (0 px), акцент слева 4 px ----------
                _bannerHeight = _banner.MeasureHeight(formW);
                _banner.SetBounds(0, 0, formW, _bannerHeight);
                y = _bannerHeight + gap;

                // ---------- «Что проверено» ----------
                int markW = Px(26);
                int titleW = Px(172);
                int timeW = Px(158);
                int colGap = Px(8);
                int statusW = Math.Max(Px(80), innerW - markW - titleW - timeW - colGap * 2);
                int rowBase = Px(32);
                int rowPad = Px(8);
                int comboRowH = Px(32);
                int rowHeights = 0;
                for (int i = 0; i < _checkRows.Count; i++)
                {
                    int statusH = MeasureTextHeight(_checkRows[i].Status.Text, _bodyFont, statusW);
                    int titleH = MeasureTextHeight(_checkRows[i].Title.Text, _bodyFont, titleW);
                    int rowH = Math.Max(rowBase, Math.Max(statusH, titleH) + rowPad);
                    rowHeights += rowH;
                }
                int checksH = cardPad + headerH + Px(6) + rowHeights + cardPad - Px(4);
                _checksCard.SetBounds(cardX, y, cardW, checksH);
                _checksHeader.SetBounds(innerLeftPad, cardPad, Math.Max(0, innerW - timeW - colGap), headerH);
                _checksTime.SetBounds(innerLeftPad + innerW - timeW, cardPad + Px(2), timeW, headerH - Px(2));
                int ry = cardPad + headerH + Px(6);
                for (int i = 0; i < _checkRows.Count; i++)
                {
                    CheckRowUi row = _checkRows[i];
                    int statusH = MeasureTextHeight(row.Status.Text, _bodyFont, statusW);
                    int titleH = MeasureTextHeight(row.Title.Text, _bodyFont, titleW);
                    int rowH = Math.Max(rowBase, Math.Max(statusH, titleH) + rowPad);
                    int xMark = innerLeftPad;
                    int xTitle = xMark + markW;
                    int xStatus = xTitle + titleW + colGap;
                    int xTime = innerLeftPad + innerW - timeW;
                    row.Mark.SetBounds(xMark, ry, markW, rowH);
                    row.Title.SetBounds(xTitle, ry, titleW, rowH);
                    row.Status.SetBounds(xStatus, ry, statusW, rowH);
                    row.Time.SetBounds(xTime, ry, timeW, rowH);
                    row.Separator.Visible = i < _checkRows.Count - 1;
                    row.Separator.SetBounds(innerLeftPad, ry + rowH - 1, innerW, 1);
                    row.Mark.AccessibleName = row.Title.Text + ": " + row.Mark.Text + " " + row.Status.Text;
                    ry += rowH;
                }
                y += checksH + gap;

                // ---------- «Действия» (0.5.1: над «Состоянием») ----------
                int actionsPadTop = cardPad + headerH + Px(4);
                _actionsHeader.SetBounds(innerLeftPad, cardPad, innerW, headerH);
                List<ButtonRow> actionRows = new List<ButtonRow>();
                actionRows.Add(new ButtonRow(_autoSelectButton, _startButton, _stopButton, _probeButton));
                actionRows.Add(new ButtonRow(_restartDiscordButton, _removePinsButton, _chooseFolderButton));
                actionRows.Add(new ButtonRow(_fixHostsButton, _restoreHostsButton, _updateHostsButton));
                actionRows.Add(new ButtonRow(_openFolderButton, _openLogButton));
                actionRows.Add(new ButtonRow(_saveDiagnosticsButton, _copyDiagnosticsButton));
                if (_cancelAutoSelectButton.Visible) actionRows.Add(new ButtonRow(_cancelAutoSelectButton));
                int buttonsH = LayoutButtonRows(innerLeftPad, actionsPadTop, innerW, actionRows.ToArray());
                int actionsH = actionsPadTop + buttonsH + cardPad;
                _actionsCard.SetBounds(cardX, y, cardW, actionsH);
                y += actionsH + gap;

                // ---------- «Состояние» (бывшие «Подробности») ----------
                int captionW = Px(208);
                int valueX = innerLeftPad + captionW + Px(8);
                int valueW = Math.Max(Px(120), innerW - captionW - Px(8));
                int detailTop = cardPad + headerH + Px(4);
                int detailRowsH = 0;
                int rowGap = Px(6);
                for (int i = 0; i < _detailRows.Count; i++)
                {
                    DetailRowUi row = _detailRows[i];
                    bool visible = !row.BusyOnly || (_state != null && _state.IsBusy);
                    row.Shown = visible;
                    row.Caption.Visible = visible;
                    row.Value.Visible = visible && !row.HasCombo;
                    if (row.Combo != null) row.Combo.Visible = visible;
                    if (!visible) continue;
                    int h;
                    if (row.HasCombo)
                    {
                        h = Px(32);
                    }
                    else
                    {
                        int textH = Math.Max(MeasureTextHeight(row.Value.Text, _bodyFont, valueW),
                            MeasureTextHeight(row.Caption.Text, _bodyFont, captionW));
                        h = Math.Max(Px(24), textH + Px(4));
                    }
                    // Высота строки выбора ALT увеличивается ниже (переключатель фиксации и подпись).
                    int rowTop = detailTop + detailRowsH;
                    if (row.HasCombo)
                    {
                        int comboW = Math.Min(Px(320), valueW);
                        int comboH = row.Combo.PreferredHeight;
                        row.Combo.SetBounds(valueX, rowTop + Math.Max(0, (comboRowH - comboH) / 2), comboW, comboH);
                        if (row == _selectedConfigRow)
                        {
                            // 0.5.0: переключатель «Закрепить этот ALT» и строка «Закреплён: …» под списком ALT.
                            bool showPinLabel = visible && _state != null && _state.IsPinned;
                            _pinCheck.Visible = visible;
                            _pinCheck.SetBounds(valueX, rowTop + comboRowH + Px(8), valueW, Px(28));
                            _pinLabel.Visible = showPinLabel;
                            if (showPinLabel)
                                _pinLabel.SetBounds(valueX, rowTop + comboRowH + Px(8) + Px(28) + Px(4), valueW, Px(20));
                            h = comboRowH + Px(8) + Px(28) + (showPinLabel ? Px(4) + Px(20) : 0);
                        }
                        row.Caption.SetBounds(innerLeftPad, rowTop, captionW, h);
                    }
                    else
                    {
                        row.Caption.SetBounds(innerLeftPad, rowTop, captionW, h);
                        row.Value.SetBounds(valueX, rowTop, valueW, h);
                    }
                    detailRowsH += h + rowGap;
                }
                if (detailRowsH > 0) detailRowsH -= rowGap;
                int detailsH = cardPad + headerH + Px(4) + detailRowsH + cardPad;
                _detailsCard.SetBounds(cardX, y, cardW, detailsH);
                _detailsHeader.SetBounds(innerLeftPad, cardPad, innerW, headerH);
                y += detailsH + gap;

                // ---------- «Обновления и запуск» ----------
                int updTextH1 = MeasureTextHeight(_updatesFlowseal.Text, _bodyFont, innerW);
                int updTextH2 = MeasureTextHeight(_updatesTray.Text, _bodyFont, innerW);
                int updLineGap = Px(4);
                int hintH = _updatesHintShown ? MeasureTextHeight(_updatesHint.Text, _bodyBoldFont, innerW) + Px(2) : 0;
                int autoCheckH = CheckBoxHeight(_autostartCheck, innerW);
                int autoConnectCheckH = CheckBoxHeight(_autoConnectCheck, innerW);
                int watchdogCheckH = CheckBoxHeight(_discordWatchdogCheck, innerW);
                int hostsReminderCheckH = CheckBoxHeight(_hostsReminderCheck, innerW);
                int hostsReminderErrorH = _hostsReminderError.Visible
                    ? MeasureTextHeight(_hostsReminderError.Text, _smallFont, Math.Max(1, innerW - Px(4))) + Px(2) : 0;
                int noticeH = _launchNotice.Visible
                    ? MeasureTextHeight(_launchNotice.Text, _smallFont, Math.Max(1, innerW - Px(4))) + Px(2) : 0;
                int autoStatusH = _autostartStatus.Visible
                    ? MeasureTextHeight(_autostartStatus.Text, _smallFont, Math.Max(1, innerW - Px(4))) + Px(2) : 0;
                int repairH = _repairAutostartButton.Visible ? Px(Theme.ButtonHeight) + Px(8) : 0;
                int autoProgressH = _autoSelectProgress.Visible ? Px(26) + Px(2) : 0;
                int chainH = _chainProgress.Visible ? Px(26) + Px(2) : 0;
                int updTop = cardPad + headerH + Px(4);
                int uy = updTop;
                _updatesFlowseal.SetBounds(innerLeftPad, uy, innerW, updTextH1);
                uy += updTextH1 + updLineGap;
                _updatesTray.SetBounds(innerLeftPad, uy, innerW, updTextH2);
                uy += updTextH2 + Px(8);
                if (_updatesHintShown)
                {
                    _updatesHint.SetBounds(innerLeftPad, uy, innerW, hintH);
                    uy += hintH + Px(6);
                }
                _autostartCheck.SetBounds(innerLeftPad, uy, innerW, autoCheckH);
                uy += autoCheckH;
                _autoConnectCheck.SetBounds(innerLeftPad, uy, innerW, autoConnectCheckH);
                uy += autoConnectCheckH;
                int youtubeH = CheckBoxHeight(_youtubeCheck, innerW);
                _youtubeCheck.SetBounds(innerLeftPad, uy, innerW, youtubeH);
                uy += youtubeH;
                if (_youtubeError.Visible)
                {
                    int width = Math.Max(1, innerW - Px(4));
                    int height = MeasureTextHeight(_youtubeError.Text, _smallFont, width) + Px(2);
                    _youtubeError.SetBounds(innerLeftPad + Px(4), uy, width, height);
                    uy += height + Px(4);
                }
                _discordWatchdogCheck.SetBounds(innerLeftPad, uy, innerW, watchdogCheckH);
                uy += watchdogCheckH;
                _hostsReminderCheck.SetBounds(innerLeftPad, uy, innerW, hostsReminderCheckH);
                uy += hostsReminderCheckH;
                if (_hostsReminderError.Visible)
                {
                    _hostsReminderError.SetBounds(innerLeftPad + Px(4), uy, Math.Max(1, innerW - Px(4)), hostsReminderErrorH);
                    uy += hostsReminderErrorH + Px(4);
                }
                if (_launchNotice.Visible)
                {
                    _launchNotice.SetBounds(innerLeftPad + Px(4), uy, Math.Max(1, innerW - Px(4)), noticeH);
                    uy += noticeH + Px(4);
                }
                if (_autostartStatus.Visible)
                {
                    _autostartStatus.SetBounds(innerLeftPad + Px(4), uy, Math.Max(1, innerW - Px(4)), autoStatusH);
                    uy += autoStatusH + Px(6);
                }
                if (_repairAutostartButton.Visible)
                {
                    int repairW = Math.Max(Px(170), ButtonWidth(_repairAutostartButton));
                    _repairAutostartButton.SetBounds(innerLeftPad, uy, repairW, Px(Theme.ButtonHeight));
                    uy += repairH;
                }
                if (_autoSelectProgress.Visible)
                {
                    _autoSelectProgress.SetBounds(innerLeftPad, uy, innerW, Px(24));
                    uy += autoProgressH + Px(4);
                }
                if (_chainProgress.Visible)
                {
                    _chainProgress.SetBounds(innerLeftPad, uy, innerW, Px(24));
                    uy += chainH + Px(4);
                }
                List<ButtonRow> updRows = new List<ButtonRow>();
                updRows.Add(new ButtonRow(_checkUpdatesButton, _checkTrayUpdateButton, _runChainButton));
                if (_cancelChainButton.Visible) updRows.Add(new ButtonRow(_cancelChainButton));
                int updButtonsH = LayoutButtonRows(innerLeftPad, uy, innerW, updRows.ToArray());
                uy += updButtonsH;
                int updatesH = uy + cardPad;
                _updatesCard.SetBounds(cardX, y, cardW, updatesH);
                _updatesHeader.SetBounds(innerLeftPad, cardPad, Math.Max(0, innerW - timeW - colGap), headerH);
                _updatesTime.SetBounds(innerLeftPad + innerW - timeW, cardPad + Px(2), timeW, headerH - Px(2));
                y += updatesH + pad;

                int newW = formW;
                int newH = y;
                Size wantedMin = new Size(0, Math.Max(0, newH));
                bool sizeChanged = newW != _contentWidth || newH != _contentHeight;
                _contentHeight = newH;
                _contentWidth = newW;
                // Восстанавливаем сохранённую позицию прокрутки (и ограничиваем её новым низом).
                int targetX = Math.Max(0, -savedScroll.X);
                int targetY = Math.Max(0, -savedScroll.Y);
                int maxY = Math.Max(0, newH - _scroll.ClientSize.Height);
                if (targetY > maxY) targetY = maxY;
                // Если размеры не изменились — не трогаем bounds вовсе (иначе AutoScrollPosition сбрасывается).
                if (sizeChanged || _content.Width != newW || _content.Height != newH
                    || _scroll.AutoScrollMinSize != wantedMin)
                {
                    // Ребёнок AutoScroll-панели должен стоять в прокрученных координатах:
                    // SetBounds(0, 0, …) при ненулевом скролле раздувает DisplayRectangle на величину скролла.
                    _content.SetBounds(-targetX, -targetY, newW, newH);
                    _scroll.AutoScrollMinSize = wantedMin;
                }
                Point current = _scroll.AutoScrollPosition;
                int currentX = Math.Max(0, -current.X);
                int currentY = Math.Max(0, -current.Y);
                if (currentX != targetX || currentY != targetY)
                    _scroll.AutoScrollPosition = new Point(targetX, targetY);
                _content.Invalidate(true);
            }
            finally
            {
                _inLayout = false;
            }
        }

        private void SetButton(FlatButton button, bool enabled, string hint)
        {
            button.Enabled = enabled;
            button.Hint = hint ?? "";
            _tips.SetToolTip(button, button.Hint);
        }

        public void Bind(AppState s)
        {
            if (s == null) return;
            _state = s;
            _updating = true;
            try
            {
                StatusVerdict v = s.Verdict ?? new StatusVerdict();

                // ---------- Баннер ----------
                _banner.SetContent(v.Color, v.IconKind, v.Title, v.Description);
                _banner.AccessibleName = string.IsNullOrEmpty(v.Title) ? Strings.AppTitle : (v.Title + ". " + (v.Description ?? ""));

                // ---------- «Что проверено» ----------
                List<CheckRow> checks = v.Checks ?? new List<CheckRow>();
                for (int i = 0; i < _checkRows.Count; i++)
                {
                    CheckRowUi ui = _checkRows[i];
                    if (i < checks.Count)
                    {
                        CheckRow c = checks[i];
                        ui.Mark.Text = c.MarkText;
                        ui.Mark.ForeColor = Theme.MarkColor(c.Mark);
                        ui.Title.Text = c.Title ?? "";
                        ui.Status.Text = c.Status ?? "";
                        ui.Time.Text = c.Time ?? "";
                        // 0.6.1: у строки VPN с предупреждением — отдельная нейтральная подсказка.
                        string rowHint = string.IsNullOrEmpty(c.Hint) ? ui.Status.Text : c.Hint;
                        _tips.SetToolTip(ui.Status, rowHint);
                        _tips.SetToolTip(ui.Title, rowHint);
                        _tips.SetToolTip(ui.Mark, rowHint);
                    }
                    else
                    {
                        ui.Mark.Text = Strings.MarkNone;
                        ui.Mark.ForeColor = Theme.MarkNone;
                        ui.Title.Text = "";
                        ui.Status.Text = "";
                        ui.Time.Text = "";
                    }
                }
                DateTime evaluated = s.EvaluatedAtLocal == default(DateTime) ? DateTime.Now : s.EvaluatedAtLocal;
                _checksTime.Text = string.Format(Strings.CheckTimeCheckedFormat, evaluated);

                // ---------- «Подробности» ----------
                if (s.Processes == null || s.Processes.Count == 0)
                {
                    _processesRow.Value.Text = Strings.ValueNotRunning;
                }
                else
                {
                    List<string> lines = new List<string>();
                    foreach (BypassProcessInfo p in s.Processes)
                        lines.Add(string.Format(Strings.ValueProcessFormat, p.Name, p.Pid, p.StartTimeUtc.ToLocalTime()));
                    _processesRow.Value.Text = string.Join("\n", lines.ToArray());
                }

                switch (s.BypassKind)
                {
                    case BypassKind.NotRunning:
                        _controlRow.Value.Text = Strings.ValueNotRunning;
                        break;
                    case BypassKind.RunningManual:
                        _controlRow.Value.Text = Strings.ValueManual;
                        break;
                    case BypassKind.ServiceManaged:
                        _controlRow.Value.Text = string.Format(Strings.ValueServiceFormat,
                            string.IsNullOrEmpty(s.RunningServiceName) ? "zapret" : s.RunningServiceName);
                        break;
                    default:
                        if (s.AnyServiceOwned)
                            _controlRow.Value.Text = string.Format(Strings.ValueConflictWithServiceFormat,
                                string.IsNullOrEmpty(s.RunningServiceName) ? "zapret" : s.RunningServiceName);
                        else
                            _controlRow.Value.Text = Strings.ValueConflict;
                        break;
                }

                bool hasProcesses = s.Processes != null && s.Processes.Count > 0;
                if (!hasProcesses)
                    _activeConfigRow.Value.Text = Strings.ValueNone;
                else if (s.ConfigKnown)
                    _activeConfigRow.Value.Text = string.Format(Strings.ValueConfigManualFormat, s.ClaimedConfig);
                else if (s.BypassKind == BypassKind.Conflict || s.BypassKind == BypassKind.ServiceManaged || s.AnyServiceOwned)
                    _activeConfigRow.Value.Text = Strings.ValueConfigUndefined;
                else
                    _activeConfigRow.Value.Text = Strings.ValueExternalUnknown;

                ComboBox combo = _selectedConfigRow.Combo;
                combo.Items.Clear();
                if (s.Configs != null)
                {
                    foreach (string config in s.Configs) combo.Items.Add(config);
                }
                if (!string.IsNullOrEmpty(s.SelectedConfig) && combo.Items.Contains(s.SelectedConfig))
                    combo.SelectedItem = s.SelectedConfig;
                combo.Enabled = s.CanSelectConfig;
                _tips.SetToolTip(combo, s.CanSelectConfig ? "" : (s.SelectConfigBlockedReason ?? ""));

                // 0.5.0: ручная фиксация ALT.
                string pinnedText = "";
                if (s.IsPinned)
                {
                    pinnedText = !string.IsNullOrEmpty(s.PinnedLine)
                        ? s.PinnedLine : StatusEvaluator.PinnedLine(s.PinnedConfig);
                }
                _pinCheck.Checked = s.IsPinned;
                _pinCheck.Enabled = s.CanSelectConfig && !string.IsNullOrEmpty(s.SelectedConfig);
                _pinCheck.Hint = _pinCheck.Enabled
                    ? (s.IsPinned ? Strings.MenuUnpinAlt : Strings.PinCheckBox)
                    : (s.SelectConfigBlockedReason ?? "");
                _pinCheck.AccessibleName = s.IsPinned
                    ? Strings.MenuUnpinAlt + ": " + StatusEvaluator.ShortConfigName(s.PinnedConfig ?? "")
                    : Strings.AccessiblePinCheck;
                _tips.SetToolTip(_pinCheck, _pinCheck.Hint);
                _pinLabel.Text = pinnedText;
                _pinLabel.Visible = s.IsPinned;
                _tips.SetToolTip(_pinLabel, pinnedText);

                NetworkStatus network = s.Network ?? new NetworkStatus();
                _vpnRow.Value.ForeColor = Theme.TextPrimary;
                _tips.SetToolTip(_vpnRow.Value, "");
                _tips.SetToolTip(_vpnRow.Caption, "");
                switch (network.Kind)
                {
                    case NetworkStatusKind.Normal:
                        _vpnRow.Value.Text = Strings.VpnNone;
                        break;
                    case NetworkStatusKind.VpnIdle:
                        _vpnRow.Value.Text = string.Format(Strings.VpnIdleFormat,
                            string.IsNullOrEmpty(network.AdapterNames) ? "—" : network.AdapterNames);
                        break;
                    case NetworkStatusKind.VpnDefault:
                        {
                            // 0.6.1: VPN — только предупреждение: жёлтая пометка «!» и нейтральная подсказка.
                            string adapter = string.IsNullOrEmpty(network.AdapterNames) ? "VPN/TUN" : network.AdapterNames;
                            _vpnRow.Value.Text = string.Format(Strings.VpnDefaultWarnFormat, adapter);
                            _vpnRow.Value.ForeColor = Theme.NoticeAmberText;
                            string hint = string.Format(Strings.VpnWarningHintFormat, adapter);
                            _tips.SetToolTip(_vpnRow.Value, hint);
                            _tips.SetToolTip(_vpnRow.Caption, hint);
                            break;
                        }
                    default:
                        _vpnRow.Value.Text = Strings.VpnUnknown;
                        break;
                }

                if (!s.InstalledZapretService)
                    _serviceRow.Value.Text = Strings.ServiceNotInstalled;
                else if (string.Equals(s.ZapretServiceState, "Running", StringComparison.OrdinalIgnoreCase))
                    _serviceRow.Value.Text = string.Format(Strings.ServiceInstalledRunningFormat, s.ZapretServiceProcessId);
                else
                    _serviceRow.Value.Text = Strings.ServiceInstalledStopped;

                HostsBlockStatus hosts = s.Hosts ?? new HostsBlockStatus();
                _hostsRow.Value.ForeColor = Theme.TextPrimary;
                if (!hosts.Available)
                {
                    _hostsRow.Value.Text = string.Format(Strings.HostsErrorFormat, hosts.Error ?? "");
                }
                else
                {
                    string blockText;
                    if (!hosts.HasBlock)
                    {
                        blockText = Strings.HostsNotFound;
                    }
                    else
                    {
                        string multiple = hosts.BlockCount > 1
                            ? string.Format(Strings.HostsMultipleFormat, hosts.BlockCount) : "";
                        string names = hosts.HostNames != null && hosts.HostNames.Count > 0
                            ? string.Format(Strings.HostsNamesFormat, string.Join(", ", hosts.HostNames.ToArray())) : "";
                        blockText = string.Format(Strings.HostsFoundFormat,
                            hosts.HostLineCount, hosts.Addresses == null ? 0 : hosts.Addresses.Count, multiple) + names;
                    }
                    if (hosts.HasProblems)
                    {
                        // 1.1.0: предупреждение в окне; данные hosts не меняются до «Да» или кнопки.
                        string problems = string.Format(Strings.HostsProblemsDetailFormat, hosts.RawGithubCount, hosts.YtimgPinCount);
                        _hostsRow.Value.Text = string.Format(Strings.HostsBlockAndProblemsFormat, blockText, problems);
                        _hostsRow.Value.ForeColor = Theme.NoticeAmberText;
                        _tips.SetToolTip(_hostsRow.Value, Strings.HostsProblemsHint);
                        _tips.SetToolTip(_hostsRow.Caption, Strings.HostsProblemsHint);
                    }
                    else
                    {
                        _hostsRow.Value.Text = blockText;
                    }
                }

                LastEngineInfo last = s.LastEngine;
                if (last == null)
                    _lastRunRow.Value.Text = Strings.LastRunNone;
                else if (!last.Started)
                    _lastRunRow.Value.Text = string.Format(Strings.LastRunNotStartedFormat, last.DisplayName, last.AtLocal);
                else
                    _lastRunRow.Value.Text = string.Format(Strings.LastRunFormat, last.DisplayName, last.AtLocal, last.ExitCode ?? -1);

                if (s.IsBusy)
                {
                    _operationRow.Value.Text = string.Format(Strings.OperationElapsedFormat, s.BusyTitle,
                        StatusEvaluator.FormatElapsed(s.BusyElapsed));
                    _lastLineRow.Value.Text = string.IsNullOrEmpty(s.LastEngineLine) ? Strings.NoEngineLine : s.LastEngineLine;
                }
                else
                {
                    _operationRow.Value.Text = "";
                    _lastLineRow.Value.Text = "";
                }

                // ---------- «Обновления» ----------
                UpdateCheckResult updates = s.Updates;
                if (updates == null)
                {
                    _updatesFlowseal.Text = Strings.UpdateFlowsealNotChecked;
                    _updatesFlowseal.ForeColor = Theme.TextSecondary;
                    _updatesTray.Text = Strings.UpdateTrayNotChecked;
                    _updatesTray.ForeColor = Theme.TextSecondary;
                    _updatesTime.Text = Strings.UpdateTimeNotChecked;
                    _updatesHintShown = false;
                    _updatesHint.Visible = false;
                }
                else
                {
                    UpdateCheckItem fs = updates.Flowseal ?? new UpdateCheckItem();
                    UpdateCheckItem tr = updates.ZapretTray ?? new UpdateCheckItem();
                    _updatesFlowseal.Text = string.IsNullOrEmpty(fs.Message) ? Strings.UpdateFlowsealNotChecked : fs.Message;
                    _updatesFlowseal.ForeColor = fs.State == UpdateState.Error ? Theme.ErrorText : Theme.TextPrimary;
                    _updatesTray.Text = string.IsNullOrEmpty(tr.Message) ? Strings.UpdateTrayNotChecked : tr.Message;
                    _updatesTray.ForeColor = tr.State == UpdateState.Error ? Theme.ErrorText : Theme.TextPrimary;
                    _updatesTime.Text = string.Format(Strings.UpdateTimeCheckedFormat, updates.CheckedAtUtc.ToLocalTime());
                    _updatesHintShown = updates.AnyUpdate;
                    _updatesHint.Visible = _updatesHintShown;
                    _updatesHint.Text = Strings.HintUpdateInstallNextStep;
                }

                // ---------- Запуск: автозапуск и автоподключение ----------
                _autostartCheck.Checked = s.AutostartEnabled;
                _autostartCheck.Enabled = s.CanToggleAutostart;
                _autostartCheck.Hint = s.CanToggleAutostart ? "" : (s.AutostartBlockedReason ?? "");
                _tips.SetToolTip(_autostartCheck, _autostartCheck.Hint);
                _autoConnectCheck.Checked = s.AutoConnectOnStart;
                _autoConnectCheck.Enabled = s.CanToggleAutostart;
                _autoConnectCheck.Hint = s.CanToggleAutostart ? "" : (s.AutostartBlockedReason ?? "");
                _tips.SetToolTip(_autoConnectCheck, _autoConnectCheck.Hint);
                _discordWatchdogCheck.Checked = s.DiscordWatchdogEnabled;
                _discordWatchdogCheck.Enabled = s.CanToggleDiscordWatchdog;
                _discordWatchdogCheck.Hint = s.CanToggleDiscordWatchdog ? "" : (s.DiscordWatchdogBlockedReason ?? "");
                _tips.SetToolTip(_discordWatchdogCheck, _discordWatchdogCheck.Hint);
                _youtubeCheck.Checked = s.AutoSelectIncludeYoutube;
                _youtubeCheck.Enabled = !s.IsBusy;
                _youtubeCheck.Hint = s.IsBusy ? Strings.ReasonBusy : "";
                _tips.SetToolTip(_youtubeCheck, _youtubeCheck.Hint);
                _youtubeError.Text = s.AutoSelectYoutubeError ?? "";
                _youtubeError.Visible = _youtubeError.Text.Length > 0;
                _hostsReminderCheck.Checked = s.HostsReminderDisabled;
                _hostsReminderCheck.Enabled = s.CanToggleHostsReminder;
                _hostsReminderCheck.Hint = s.CanToggleHostsReminder ? "" : (s.HostsReminderBlockedReason ?? "");
                _tips.SetToolTip(_hostsReminderCheck, _hostsReminderCheck.Hint);
                _hostsReminderError.Text = s.HostsReminderErrorText ?? "";
                _hostsReminderError.Visible = _hostsReminderError.Text.Length > 0;
                _launchNotice.Text = s.LaunchNotice ?? "";
                _launchNotice.Visible = _launchNotice.Text.Length > 0;
                string autostartError = s.AutostartErrorText ?? "";
                _autostartStatus.Text = autostartError.Length > 0 ? autostartError : (s.AutostartStatusText ?? "");
                _autostartStatus.Visible = _autostartStatus.Text.Length > 0;
                _autostartStatus.ForeColor = autostartError.Length > 0 ? Theme.ErrorText
                    : ((s.AutostartOtherPath || s.AutostartUnknown) ? Theme.NoticeAmberText : Theme.TextMuted);
                _repairAutostartButton.Visible = s.AutostartOtherPath;
                SetButton(_repairAutostartButton, s.CanToggleAutostart,
                    s.CanToggleAutostart ? Strings.AutostartRepairHint : (s.AutostartBlockedReason ?? ""));

                // ---------- Ход цепочки ----------
                _chainProgress.Visible = s.ChainRunning;
                _chainProgress.Text = s.ChainRunning ? (s.ChainProgressText ?? "") : "";
                _cancelChainButton.Visible = s.ChainRunning;
                bool cancelEnabled = s.ChainRunning && s.CanCancelChain;
                SetButton(_cancelChainButton, cancelEnabled,
                    cancelEnabled ? "" : (s.CancelChainBlockedReason ?? ""));

                // ---------- Ход комбинированного автоподбора ----------
                _autoSelectProgress.Visible = s.AutoSelectRunning;
                _autoSelectProgress.Text = s.AutoSelectRunning ? (s.AutoSelectProgressText ?? "") : "";
                _cancelAutoSelectButton.Visible = s.AutoSelectRunning;
                bool cancelAutoEnabled = s.AutoSelectRunning && s.CanCancelAutoSelect;
                SetButton(_cancelAutoSelectButton, cancelAutoEnabled,
                    cancelAutoEnabled ? "" : (s.CancelAutoSelectBlockedReason ?? ""));

                // ---------- Кнопки ----------
                string selectedDisplay = string.IsNullOrEmpty(s.SelectedConfig) ? "—" : s.SelectedConfig;
                string startHint = s.CanStart
                    ? (hasProcesses ? string.Format(Strings.HintStartSwitchFormat, selectedDisplay) : "")
                    : (s.StartBlockedReason ?? "");
                SetButton(_startButton, s.CanStart, startHint);
                SetButton(_stopButton, s.CanStop, s.CanStop ? "" : (s.StopBlockedReason ?? ""));
                SetButton(_autoSelectButton, s.CanAutoSelect,
                    s.CanAutoSelect ? (s.AutoSelectIncludeYoutube ? Strings.HintAutoSelect : Strings.DiscordHint) : (s.AutoSelectBlockedReason ?? ""));
                SetButton(_probeButton, s.CanProbe, s.CanProbe ? "" : (s.ProbeBlockedReason ?? ""));
                SetButton(_restartDiscordButton, s.CanRestartDiscord,
                    s.CanRestartDiscord ? "" : (s.RestartDiscordBlockedReason ?? ""));
                SetButton(_removePinsButton, s.CanRemovePins,
                    s.CanRemovePins ? "" : (s.RemovePinsBlockedReason ?? ""));
                SetButton(_fixHostsButton, s.CanFixHosts,
                    s.CanFixHosts ? Strings.HostsProblemsHint : (s.FixHostsBlockedReason ?? ""));
                string restoreHint = s.CanRestoreHosts
                    ? string.Format("Последняя копия: {0}", string.IsNullOrEmpty(s.HostsBackupName) ? "hosts.bak-*" : s.HostsBackupName)
                    : (s.RestoreHostsBlockedReason ?? "");
                SetButton(_restoreHostsButton, s.CanRestoreHosts, restoreHint);
                SetButton(_updateHostsButton, s.CanUpdateHostsFlowseal,
                    s.CanUpdateHostsFlowseal ? "Штатный движок Flowseal обновит пины в hosts; обход и Discord не перезапускаются."
                    : (s.UpdateHostsFlowsealBlockedReason ?? ""));
                SetButton(_chooseFolderButton, s.CanChooseFolder,
                    s.CanChooseFolder ? "" : (s.ChooseFolderBlockedReason ?? ""));
                SetButton(_openFolderButton, s.CanOpenZapretFolder,
                    s.CanOpenZapretFolder ? "" : Strings.OpenFolderMissing);
                SetButton(_openLogButton, true, Strings.AccessibleOpenLog);
                SetButton(_saveDiagnosticsButton, true, Strings.HintSaveDiagnostics);
                SetButton(_copyDiagnosticsButton, true, Strings.HintCopyDiagnostics);
                bool flowEnabled = s.CanCheckFlowseal || s.CanCheckUpdates;
                string flowBlocked = !string.IsNullOrEmpty(s.CheckFlowsealBlockedReason)
                    ? s.CheckFlowsealBlockedReason : (s.CheckUpdatesBlockedReason ?? "");
                string updateHint = flowEnabled
                    ? (updates != null && updates.AnyUpdate ? Strings.HintUpdateInstallNextStep : "")
                    : flowBlocked;
                SetButton(_checkUpdatesButton, flowEnabled, updateHint);
                SetButton(_checkTrayUpdateButton, s.CanCheckTrayUpdate,
                    s.CanCheckTrayUpdate ? "" : (s.CheckTrayUpdateBlockedReason ?? ""));
                SetButton(_runChainButton, s.CanRunChain,
                    s.CanRunChain ? "" : (s.RunChainBlockedReason ?? ""));

                _detailsCard.AccessibleName = Strings.GroupState;
                _updatesCard.AccessibleName = Strings.CardUpdatesTitle;
                _actionsCard.AccessibleName = Strings.CardActionsTitle;
            }
            finally
            {
                _updating = false;
            }
            LayoutContent();
            Invalidate(true);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (IsHandleCreated) LayoutContent();
        }

        protected override void Dispose(bool disposing)
        {
            // 0.6.6: сначала base.Dispose (дочерние контролы ещё держат _bodyFont/_smallFont и могут
            // вызвать LayoutContent при разрушении окна), и только потом освобождаем свои шрифты.
            base.Dispose(disposing);
            if (disposing)
            {
                try { _tips.Dispose(); } catch (Exception) { }
                try { _cardTitleFont.Dispose(); } catch (Exception) { }
                try { _bodyFont.Dispose(); } catch (Exception) { }
                try { _bodyBoldFont.Dispose(); } catch (Exception) { }
                try { _smallFont.Dispose(); } catch (Exception) { }
                try { _markFont.Dispose(); } catch (Exception) { }
                try { _bannerSmallFont.Dispose(); } catch (Exception) { }
            }
        }
    }
}
