using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ZapretTray.Core;

namespace ZapretTray.UI
{
    public enum MessageDialogKind
    {
        Info,
        Warning,
        Error,
        Question
    }

    /// <summary>
    /// 0.5.0: показ модальных окон поверх всех приложений (даже если окно статуса скрыто).
    /// TopMost ставится на время показа и снимается после закрытия.
    /// </summary>
    public static class DialogOnTop
    {
        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool BringWindowToTop(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        public static void BringOnTop(Form form)
        {
            if (form == null) return;
            try
            {
                form.TopMost = true;
                form.BringToFront();
                if (form.IsHandleCreated && form.Visible)
                {
                    BringWindowToTop(form.Handle);
                    SetForegroundWindow(form.Handle);
                }
                form.Activate();
                if (form.IsHandleCreated && form.Visible) SetForegroundWindow(form.Handle);
            }
            catch (Exception)
            {
                // Окно уже закрывается или рабочий стол недоступен (например, сессия без входа).
            }
        }

        /// <summary>Показывает модальное окно поверх всех окон; owner используется, только если он видим.</summary>
        public static DialogResult ShowModal(Form dialog, IWin32Window owner)
        {
            if (dialog == null) return DialogResult.None;
            dialog.ShowInTaskbar = true;
            dialog.TopMost = true;
            FormClosedEventHandler onClosed = delegate
            {
                try { dialog.TopMost = false; } catch (Exception) { }
            };
            dialog.FormClosed += onClosed;
            try
            {
                IWin32Window visibleOwner = VisibleOwner(owner);
                DialogResult result = visibleOwner != null ? dialog.ShowDialog(visibleOwner) : dialog.ShowDialog();
                return result;
            }
            finally
            {
                try { dialog.FormClosed -= onClosed; } catch (Exception) { }
                try { dialog.TopMost = false; } catch (Exception) { }
            }
        }

        /// <summary>Выбор папки: поверх активного окна; при скрытом владельце — через временное TopMost-окно.</summary>
        public static DialogResult ShowFolder(FolderBrowserDialog dialog, IWin32Window owner)
        {
            if (dialog == null) return DialogResult.Cancel;
            IWin32Window visibleOwner = VisibleOwner(owner);
            if (visibleOwner != null) return dialog.ShowDialog(visibleOwner);
            using (TopMostOwner top = new TopMostOwner())
            {
                top.Show();
                top.Activate();
                try { return dialog.ShowDialog(top); }
                finally
                {
                    try { top.Close(); } catch (Exception) { }
                }
            }
        }

        /// <summary>1.2.0: выбор файла для сохранения диагностики поверх активного окна.</summary>
        public static DialogResult ShowSaveFile(SaveFileDialog dialog, IWin32Window owner)
        {
            if (dialog == null) return DialogResult.Cancel;
            IWin32Window visibleOwner = VisibleOwner(owner);
            if (visibleOwner != null) return dialog.ShowDialog(visibleOwner);
            using (TopMostOwner top = new TopMostOwner())
            {
                top.Show();
                top.Activate();
                try { return dialog.ShowDialog(top); }
                finally
                {
                    try { top.Close(); } catch (Exception) { }
                }
            }
        }

        private static IWin32Window VisibleOwner(IWin32Window owner)
        {
            if (owner == null) return null;
            Control control = owner as Control;
            if (control != null) return control.Visible && !control.IsDisposed ? owner : null;
            Form form = owner as Form;
            if (form != null) return form.Visible && !form.IsDisposed ? owner : null;
            return owner;
        }

        /// <summary>Невидимый владелец для FolderBrowserDialog, когда окно статуса скрыто.</summary>
        private sealed class TopMostOwner : Form
        {
            public TopMostOwner()
            {
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                TopMost = true;
                Opacity = 0.01;
                Width = 2;
                Height = 2;
                Rectangle area;
                try
                {
                    IntPtr fg = GetForegroundWindow();
                    Screen screen = fg != IntPtr.Zero ? Screen.FromHandle(fg) : Screen.PrimaryScreen;
                    area = screen != null ? screen.WorkingArea : new Rectangle(0, 0, 2, 2);
                }
                catch (Exception)
                {
                    area = new Rectangle(0, 0, 2, 2);
                }
                Location = new Point(area.Left + area.Width / 2, area.Top + area.Height / 2);
            }
        }
    }

    /// <summary>Прямоугольный значок-акцент 0 px для тёмных диалогов: «!», «i» или «?».</summary>
    public sealed class DialogGlyph : Control
    {
        private MessageDialogKind _kind = MessageDialogKind.Info;

        public MessageDialogKind Kind
        {
            get { return _kind; }
            set { _kind = value; Invalidate(); }
        }

        public DialogGlyph()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBackground;
            TabStop = false;
            AccessibleName = Strings.AccessibleDialogIconInfo;
        }

        public static Color AccentFor(MessageDialogKind kind)
        {
            switch (kind)
            {
                case MessageDialogKind.Error: return Theme.AccentRed;
                case MessageDialogKind.Warning:
                case MessageDialogKind.Question: return Theme.AccentYellow;
                default: return Theme.AccentBlue;
            }
        }

        public static string AccessibleFor(MessageDialogKind kind)
        {
            switch (kind)
            {
                case MessageDialogKind.Error: return Strings.AccessibleDialogIconError;
                case MessageDialogKind.Warning: return Strings.AccessibleDialogIconWarning;
                case MessageDialogKind.Question: return Strings.AccessibleDialogIconQuestion;
                default: return Strings.AccessibleDialogIconInfo;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.None;
            g.Clear(BackColor);
            if (Width <= 1 || Height <= 1) return;
            Color accent = AccentFor(_kind);
            // Значок-акцент: прямоугольная плашка 0 px с рамкой 1 px (без скруглений).
            using (SolidBrush fill = new SolidBrush(Theme.InputBackground))
                g.FillRectangle(fill, 0, 0, Width, Height);
            using (Pen rim = new Pen(accent, 1f))
                g.DrawRectangle(rim, 0, 0, Width - 1, Height - 1);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color fore = accent;
            using (Font font = new Font("Segoe UI", Math.Max(10f, Math.Min(Width, Height) * 0.50f), FontStyle.Bold, GraphicsUnit.Pixel))
            {
                string glyph = _kind == MessageDialogKind.Question ? "?" : (_kind == MessageDialogKind.Info ? "i" : "!");
                RectangleF textRect = new RectangleF(0, 0, Width, Height);
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    using (SolidBrush brush = new SolidBrush(fore)) g.DrawString(glyph, font, brush, textRect, sf);
                }
            }
        }
    }

    /// <summary>Базовое тёмное модальное окно: карточка, крупный заголовок, текст, кнопки.</summary>
    public abstract class DarkDialogBase : Form
    {
        protected readonly float _scale;
        protected readonly float _fontSim;
        private readonly Label _headingLabel;
        private readonly Label _messageLabel;
        private readonly DialogGlyph _glyph;
        private readonly Icon _dialogIcon;
        // 1.1.0: необязательная галочка в диалоге (например, «Больше не напоминать о hosts»).
        private readonly FlatCheckBox _optionCheck;

        public Label HeadingLabel { get { return _headingLabel; } }
        public Label MessageLabel { get { return _messageLabel; } }
        public DialogGlyph Glyph { get { return _glyph; } }
        public FlatCheckBox OptionCheckBox { get { return _optionCheck; } }
        public string HeadingText { get { return _headingLabel.Text; } }
        public string MessageText { get { return _messageLabel.Text; } }

        protected DarkDialogBase(string title, string heading, string message, MessageDialogKind kind,
            float scaleOverride, string hintText, string checkBoxText = null)
        {
            _scale = scaleOverride > 0f ? scaleOverride : DetectScale();
            _fontSim = scaleOverride > 0f ? scaleOverride : 1f;

            AutoScaleMode = AutoScaleMode.None;
            Font = Theme.Font(10f * _fontSim, FontStyle.Regular);
            Text = title ?? Strings.DialogConfirmTitle;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowIcon = true;
            ShowInTaskbar = true;
            TopMost = true;
            BackColor = Theme.PageBackground;
            try
            {
                _dialogIcon = IconFactory.CreateAppIcon(32);
                if (_dialogIcon != null) Icon = _dialogIcon;
            }
            catch (Exception) { _dialogIcon = null; }

            int cardPad = Px(8);
            int innerPadH = Px(16);
            int innerPadV = Px(16);
            int glyphSize = Px(40);
            int glyphGap = Px(12);
            int textWidth = Px(430);
            Font headingFont = Theme.Font(15f * _fontSim, FontStyle.Bold);
            Font messageFont = Theme.Font(10f * _fontSim, FontStyle.Regular);
            string headingTextSafe = heading ?? "";
            string messageTextSafe = message ?? "";

            Size headingSize = TextRenderer.MeasureText(string.IsNullOrEmpty(headingTextSafe) ? " " : headingTextSafe,
                headingFont, new Size(textWidth, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            Size messageSize = TextRenderer.MeasureText(string.IsNullOrEmpty(messageTextSafe) ? " " : messageTextSafe,
                messageFont, new Size(textWidth, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int hintHeight = string.IsNullOrEmpty(hintText) ? 0 : Px(24);
            int checkHeight = string.IsNullOrEmpty(checkBoxText) ? 0 : Px(56);
            int bodyHeight = Math.Max(glyphSize, headingSize.Height + Px(8) + messageSize.Height) + hintHeight;
            int height = cardPad * 2 + innerPadV * 2 + bodyHeight + checkHeight + Px(16) + Px(Theme.ButtonHeight);
            ClientSize = new Size(Px(540), Math.Max(Px(192), height));

            CardPanel card = new CardPanel();
            card.UiScale = _scale;
            card.Padding = new Padding(cardPad);
            card.Dock = DockStyle.Fill;
            card.AccessibleName = title ?? "";
            Controls.Add(card);

            Panel inner = new Panel();
            inner.Dock = DockStyle.Fill;
            inner.BackColor = Theme.CardBackground;
            inner.Padding = new Padding(innerPadH, innerPadV, innerPadH, innerPadV);
            card.Controls.Add(inner);

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.BackColor = Theme.CardBackground;
            root.ColumnCount = 1;
            root.RowCount = 3;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Margin = new Padding(0);
            root.Padding = new Padding(0);
            inner.Controls.Add(root);

            TableLayoutPanel body = new TableLayoutPanel();
            body.AutoSize = true;
            body.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            body.Dock = DockStyle.Top;
            body.BackColor = Theme.CardBackground;
            body.ColumnCount = 2;
            body.RowCount = 1;
            body.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            body.Margin = new Padding(0);
            body.Padding = new Padding(0);
            root.Controls.Add(body, 0, 0);

            _glyph = new DialogGlyph();
            _glyph.Kind = kind;
            _glyph.BackColor = Theme.CardBackground;
            _glyph.Size = new Size(glyphSize, glyphSize);
            _glyph.Margin = new Padding(0, Px(2), glyphGap, 0);
            _glyph.AccessibleName = DialogGlyph.AccessibleFor(_glyph.Kind);
            body.Controls.Add(_glyph, 0, 0);

            TableLayoutPanel textStack = new TableLayoutPanel();
            textStack.AutoSize = true;
            textStack.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            textStack.Dock = DockStyle.Top;
            textStack.BackColor = Theme.CardBackground;
            textStack.ColumnCount = 1;
            textStack.RowCount = 2;
            textStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            textStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            textStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            textStack.Margin = new Padding(0);
            textStack.Padding = new Padding(0);
            body.Controls.Add(textStack, 1, 0);

            _headingLabel = new Label();
            _headingLabel.UseMnemonic = false;
            _headingLabel.Text = headingTextSafe;
            _headingLabel.Font = headingFont;
            _headingLabel.ForeColor = Theme.TextPrimary;
            _headingLabel.BackColor = Theme.CardBackground;
            _headingLabel.AutoSize = true;
            _headingLabel.MaximumSize = new Size(textWidth, 0);
            _headingLabel.Margin = new Padding(0, 0, 0, Px(8));
            _headingLabel.AccessibleName = Strings.AccessibleDialogHeading;
            textStack.Controls.Add(_headingLabel, 0, 0);

            _messageLabel = new Label();
            _messageLabel.UseMnemonic = false;
            _messageLabel.Text = messageTextSafe;
            _messageLabel.Font = messageFont;
            _messageLabel.ForeColor = Theme.TextPrimary;
            _messageLabel.BackColor = Theme.CardBackground;
            _messageLabel.AutoSize = true;
            _messageLabel.MaximumSize = new Size(textWidth, 0);
            _messageLabel.Margin = new Padding(0);
            _messageLabel.AccessibleName = Strings.AccessibleDialogMessage;
            textStack.Controls.Add(_messageLabel, 0, 1);

            if (!string.IsNullOrEmpty(hintText))
            {
                Label hint = new Label();
                hint.UseMnemonic = false;
                hint.Text = hintText;
                hint.Font = Theme.Font(9.5f * _fontSim, FontStyle.Bold);
                hint.ForeColor = Theme.NoticeAmberText;
                hint.BackColor = Theme.CardBackground;
                hint.AutoSize = true;
                hint.MaximumSize = new Size(Px(470), 0);
                hint.Margin = new Padding(0, Px(8), 0, 0);
                root.Controls.Add(hint, 0, 1);
            }

            if (!string.IsNullOrEmpty(checkBoxText))
            {
                _optionCheck = new FlatCheckBox();
                _optionCheck.Text = checkBoxText;
                _optionCheck.Font = Theme.Font(10f * _fontSim, FontStyle.Regular);
                _optionCheck.ForeColor = Theme.TextPrimary;
                _optionCheck.BackColor = Theme.CardBackground;
                _optionCheck.AccessibleName = checkBoxText;
                _optionCheck.WrapText = true;
                _optionCheck.Dock = DockStyle.Top;
                _optionCheck.Margin = new Padding(0, Px(12), 0, 0);
                root.Controls.Add(_optionCheck, 0, 1);
            }

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.Dock = DockStyle.Fill;
            buttons.AutoSize = true;
            buttons.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            buttons.WrapContents = false;
            buttons.BackColor = Theme.CardBackground;
            buttons.Margin = new Padding(0);
            buttons.Padding = new Padding(0);
            root.Controls.Add(buttons, 0, 2);
        }

        protected FlatButton CreateButton(string text, FlatButtonStyle style, DialogResult result, int tabIndex, Padding margin)
        {
            FlatButton button = new FlatButton();
            button.StyleKind = style;
            button.Text = text ?? "";
            button.Font = Theme.Font(10f * _fontSim, FontStyle.Bold);
            button.Size = new Size(Px(112), Px(Theme.ButtonHeight));
            button.Margin = margin;
            button.AccessibleName = button.Text;
            button.DialogResult = result;
            button.TabIndex = tabIndex;
            return button;
        }

        protected float DetectScale()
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

        protected int Px(int logical)
        {
            return (int)Math.Round(logical * _scale);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyDarkExplorerTheme(this);
            Theme.ApplyDarkTitleBar(this);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Theme.ApplyDarkTitleBar(this);
            DialogOnTop.BringOnTop(this);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible)
            {
                try { TopMost = false; } catch (Exception) { }
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            try { TopMost = false; } catch (Exception) { }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _dialogIcon != null)
            {
                try { _dialogIcon.Dispose(); } catch (Exception) { }
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// 0.5.0: тёмное подтверждение Да/Нет вместо MessageBox. По умолчанию выбрано «Нет»
    /// (Enter и Esc — «Нет»); TopMost на время показа, ShowInTaskbar, окно поверх активного приложения.
    /// </summary>
    public sealed class ConfirmDialog : DarkDialogBase
    {
        private readonly FlatButton _yesButton;
        private readonly FlatButton _noButton;

        public FlatButton YesButton { get { return _yesButton; } }
        public FlatButton NoButton { get { return _noButton; } }

        public ConfirmDialog(string title, string heading, string message, float scaleOverride = 0f)
            : base(title, heading, message, MessageDialogKind.Question, scaleOverride, Strings.DialogDefaultNoConfirmHint)
        {
            FlowLayoutPanel buttons = FindButtonsPanel();
            _noButton = CreateButton(Strings.DialogButtonNo, FlatButtonStyle.Primary, DialogResult.No, 1, new Padding(0));
            _yesButton = CreateButton(Strings.DialogButtonYes, FlatButtonStyle.Secondary, DialogResult.Yes, 0, new Padding(0, 0, Px(8), 0));
            if (buttons != null)
            {
                buttons.Controls.Add(_noButton);
                buttons.Controls.Add(_yesButton);
            }
            AcceptButton = _noButton;
            CancelButton = _noButton;
            DialogResult = DialogResult.No;
            FormClosing += delegate (object sender, FormClosingEventArgs e)
            {
                if (e.CloseReason == CloseReason.UserClosing) DialogResult = DialogResult.No;
            };
            Shown += delegate { try { _noButton.Focus(); } catch (Exception) { } };
        }

        private FlowLayoutPanel FindButtonsPanel()
        {
            foreach (Control c in Controls)
            {
                FlowLayoutPanel found = FindButtons(c);
                if (found != null) return found;
            }
            return null;
        }

        private static FlowLayoutPanel FindButtons(Control root)
        {
            foreach (Control c in root.Controls)
            {
                FlowLayoutPanel flow = c as FlowLayoutPanel;
                if (flow != null) return flow;
                FlowLayoutPanel nested = FindButtons(c);
                if (nested != null) return nested;
            }
            return null;
        }
    }

    /// <summary>
    /// 1.1.0: Да/Нет с галочкой «Больше не напоминать о hosts». По умолчанию «Нет»; TopMost на время показа.
    /// </summary>
    public sealed class HostsFixDialog : DarkDialogBase
    {
        private readonly FlatButton _yesButton;
        private readonly FlatButton _noButton;

        public FlatButton YesButton { get { return _yesButton; } }
        public FlatButton NoButton { get { return _noButton; } }
        public FlatCheckBox ReminderCheck { get { return OptionCheckBox; } }
        public bool DisableReminders { get { return OptionCheckBox != null && OptionCheckBox.Checked; } }

        public HostsFixDialog(string heading, string message, bool reminderAlreadyDisabled, float scaleOverride = 0f)
            : base(Strings.HostsFixDialogTitle, heading, message, MessageDialogKind.Warning, scaleOverride,
                null, Strings.HostsReminderCheckBox)
        {
            if (OptionCheckBox != null)
            {
                OptionCheckBox.Checked = reminderAlreadyDisabled;
                OptionCheckBox.Enabled = !reminderAlreadyDisabled;
            }
            FlowLayoutPanel buttons = FindButtonsPanel();
            _noButton = CreateButton(Strings.DialogButtonNo, FlatButtonStyle.Primary, DialogResult.No, 1, new Padding(0));
            _yesButton = CreateButton(Strings.DialogButtonYes, FlatButtonStyle.Secondary, DialogResult.Yes, 0, new Padding(0, 0, Px(8), 0));
            if (buttons != null)
            {
                buttons.Controls.Add(_noButton);
                buttons.Controls.Add(_yesButton);
            }
            AcceptButton = _noButton;
            CancelButton = _noButton;
            DialogResult = DialogResult.No;
            FormClosing += delegate (object sender, FormClosingEventArgs e)
            {
                if (e.CloseReason == CloseReason.UserClosing) DialogResult = DialogResult.No;
            };
            Shown += delegate { try { _noButton.Focus(); } catch (Exception) { } };
        }

        private FlowLayoutPanel FindButtonsPanel()
        {
            foreach (Control c in Controls)
            {
                FlowLayoutPanel found = FindButtons(c);
                if (found != null) return found;
            }
            return null;
        }

        private static FlowLayoutPanel FindButtons(Control root)
        {
            foreach (Control c in root.Controls)
            {
                FlowLayoutPanel flow = c as FlowLayoutPanel;
                if (flow != null) return flow;
                FlowLayoutPanel nested = FindButtons(c);
                if (nested != null) return nested;
            }
            return null;
        }
    }

    /// <summary>
    /// 0.5.0: тёмное информационное/предупреждающее/ошибочное окно с кнопкой «OK» вместо MessageBox.
    /// </summary>
    public sealed class MessageDialog : DarkDialogBase
    {
        private readonly FlatButton _okButton;

        public FlatButton OkButton { get { return _okButton; } }
        public MessageDialogKind Kind { get; private set; }

        public static MessageDialog Info(string title, string heading, string message, float scaleOverride = 0f)
        {
            return new MessageDialog(title, heading, message, MessageDialogKind.Info, scaleOverride);
        }

        public static MessageDialog Warning(string title, string heading, string message, float scaleOverride = 0f)
        {
            return new MessageDialog(title, heading, message, MessageDialogKind.Warning, scaleOverride);
        }

        public static MessageDialog Error(string title, string heading, string message, float scaleOverride = 0f)
        {
            return new MessageDialog(title, heading, message, MessageDialogKind.Error, scaleOverride);
        }

        public MessageDialog(string title, string heading, string message, MessageDialogKind kind, float scaleOverride = 0f)
            : base(title, heading, message, kind, scaleOverride, Strings.DialogDefaultOkHint)
        {
            Kind = kind;
            _okButton = CreateButton(Strings.DialogButtonOk, FlatButtonStyle.Primary, DialogResult.OK, 0, new Padding(0));
            FlowLayoutPanel buttons = FindButtonsPanel();
            if (buttons != null) buttons.Controls.Add(_okButton);
            AcceptButton = _okButton;
            CancelButton = _okButton;
            DialogResult = DialogResult.OK;
            FormClosing += delegate (object sender, FormClosingEventArgs e)
            {
                if (e.CloseReason == CloseReason.UserClosing) DialogResult = DialogResult.OK;
            };
            Shown += delegate { try { _okButton.Focus(); } catch (Exception) { } };
        }

        private FlowLayoutPanel FindButtonsPanel()
        {
            foreach (Control c in Controls)
            {
                FlowLayoutPanel found = FindButtons(c);
                if (found != null) return found;
            }
            return null;
        }

        private static FlowLayoutPanel FindButtons(Control root)
        {
            foreach (Control c in root.Controls)
            {
                FlowLayoutPanel flow = c as FlowLayoutPanel;
                if (flow != null) return flow;
                FlowLayoutPanel nested = FindButtons(c);
                if (nested != null) return nested;
            }
            return null;
        }
    }
}
