using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using ZapretTray.Core;

namespace ZapretTray.UI
{
    /// <summary>
    /// Подтверждение обновления Flowseal или Zapret Tray: текущая/новая версии, файл, размер,
    /// источник, SHA-256 и план действий. Кнопка по умолчанию — «Нет».
    /// </summary>
    public sealed class UpdateDialog : Form
    {
        private readonly float _scale;
        private readonly float _fontSim;
        private readonly FlatButton _yesButton;
        private readonly FlatButton _noButton;
        private readonly Label _planLabel;

        public FlatButton YesButton { get { return _yesButton; } }
        public FlatButton NoButton { get { return _noButton; } }
        public string HeaderText { get; private set; }
        public string PlanText { get { return _planLabel.Text; } }

        public static string FormatSize(long bytes)
        {
            if (bytes <= 0) return Strings.UpdateSizeUnknown;
            if (bytes >= 1024L * 1024L)
                return string.Format(CultureInfo.CurrentCulture, Strings.UpdateSizeFormat, bytes / 1048576.0, bytes);
            return string.Format(CultureInfo.CurrentCulture, Strings.UpdateSizeBytesFormat, bytes);
        }

        public static UpdateDialog ForFlowseal(FlowsealUpdatePlan plan, Icon appIcon, float scaleOverride = 0f)
        {
            if (plan == null) plan = FlowsealUpdatePlan.FromError("нет плана");
            string source = string.IsNullOrEmpty(plan.SourceUrl) ? plan.DownloadUrl : plan.SourceUrl;
            string digest = string.IsNullOrEmpty(plan.Digest) ? Strings.ValueNone : plan.Digest;
            return new UpdateDialog(appIcon, Strings.DialogFlowsealUpdateTitle, Strings.DialogFlowsealHeader,
                plan.InstalledVersion, plan.LatestVersion, plan.AssetName, FormatSize(plan.Size),
                source, digest, Strings.DialogFlowsealPlan, scaleOverride);
        }

        public static UpdateDialog ForSelfUpdate(TrayUpdatePlan plan, Icon appIcon, float scaleOverride = 0f)
        {
            if (plan == null) plan = new TrayUpdatePlan();
            string source = string.IsNullOrEmpty(plan.SourceUrl)
                ? (plan.Release == null ? plan.DownloadUrl : plan.Release.HtmlUrl) : plan.SourceUrl;
            if (string.IsNullOrEmpty(source)) source = plan.DownloadUrl;
            string digest = string.IsNullOrEmpty(plan.Digest) ? SelfUpdateService.ChecksumsAssetName : plan.Digest;
            return new UpdateDialog(appIcon, Strings.DialogSelfUpdateTitle, Strings.DialogSelfUpdateHeader,
                plan.InstalledVersion, plan.LatestVersion, plan.AssetName, FormatSize(plan.Size),
                source, digest, Strings.DialogSelfUpdatePlan, scaleOverride);
        }

        public UpdateDialog(Icon appIcon, string title, string header, string currentVersion, string newVersion,
            string fileName, string sizeText, string sourceUrl, string digestText, string planText,
            float scaleOverride = 0f)
        {
            _scale = scaleOverride > 0f ? scaleOverride : DetectScale();
            _fontSim = scaleOverride > 0f ? scaleOverride : 1f;
            HeaderText = header ?? "";

            AutoScaleMode = AutoScaleMode.None;
            Font = Theme.Font(10f * _fontSim, FontStyle.Regular);
            Text = title ?? "";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowIcon = true;
            BackColor = Theme.PageBackground;
            if (appIcon != null) Icon = appIcon;
            ClientSize = new Size(Px(720), Px(610));

            CardPanel card = new CardPanel();
            card.UiScale = _scale;
            card.Padding = new Padding(Px(8));
            card.Dock = DockStyle.Fill;
            card.AccessibleName = title ?? "";
            Controls.Add(card);

            Panel inner = new Panel();
            inner.Dock = DockStyle.Fill;
            inner.BackColor = Theme.CardBackground;
            inner.Padding = new Padding(Px(16), Px(16), Px(16), Px(16));
            card.Controls.Add(inner);

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Top;
            root.AutoSize = true;
            root.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            root.BackColor = Theme.CardBackground;
            root.ColumnCount = 1;
            root.RowCount = 5;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int i = 0; i < 5; i++) root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Margin = new Padding(0);
            root.Padding = new Padding(0);
            Body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.CardBackground, AutoScroll = true };
            Body.Controls.Add(root);
            // Reflow after the vertical scrollbar appears can add another line.
            root.SizeChanged += delegate { Body.AutoScrollMinSize = new Size(0, root.Height); };
            inner.Controls.Add(Body);

            Label headerLabel = new Label();
            headerLabel.UseMnemonic = false;
            headerLabel.Text = HeaderText;
            headerLabel.Font = Theme.Font(15f * _fontSim, FontStyle.Bold);
            headerLabel.ForeColor = Theme.TextPrimary;
            headerLabel.BackColor = Theme.CardBackground;
            headerLabel.AutoSize = true;
            headerLabel.Margin = new Padding(0, 0, 0, Px(10));
            headerLabel.AccessibleName = headerLabel.Text;
            root.Controls.Add(headerLabel, 0, 0);

            TableLayoutPanel grid = new TableLayoutPanel();
            grid.AutoSize = true;
            grid.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            grid.Dock = DockStyle.Top;
            grid.BackColor = Theme.CardBackground;
            grid.ColumnCount = 2;
            grid.RowCount = 6;
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            grid.Margin = new Padding(0, 0, 0, Px(10));
            grid.Padding = new Padding(0);
            int valueWidth = Px(520);
            AddInfoRow(grid, 0, Strings.DialogLabelCurrent, currentVersion ?? "", valueWidth);
            AddInfoRow(grid, 1, Strings.DialogLabelNew, newVersion ?? "", valueWidth);
            AddInfoRow(grid, 2, Strings.DialogLabelFile, fileName ?? "", valueWidth);
            AddInfoRow(grid, 3, Strings.DialogLabelSize, sizeText ?? "", valueWidth);
            AddInfoRow(grid, 4, Strings.DialogLabelSource, sourceUrl ?? "", valueWidth);
            AddInfoRow(grid, 5, Strings.DialogLabelDigest, digestText ?? "", valueWidth);
            root.Controls.Add(grid, 0, 1);
            grid.SizeChanged += delegate
            {
                int width = Math.Max(Px(100), grid.ClientSize.Width - Px(145));
                foreach (Control item in grid.Controls)
                    if (grid.GetColumn(item) == 1) item.MaximumSize = new Size(width, 0);
            };

            Label planCaption = new Label();
            planCaption.UseMnemonic = false;
            planCaption.Text = Strings.DialogLabelPlan;
            planCaption.Font = Theme.Font(10f * _fontSim, FontStyle.Bold);
            planCaption.ForeColor = Theme.TextPrimary;
            planCaption.BackColor = Theme.CardBackground;
            planCaption.AutoSize = true;
            planCaption.Margin = new Padding(0, 0, 0, Px(4));
            root.Controls.Add(planCaption, 0, 2);

            _planLabel = new Label();
            _planLabel.UseMnemonic = false;
            _planLabel.Text = planText ?? "";
            _planLabel.Font = Theme.Font(10f * _fontSim, FontStyle.Regular);
            _planLabel.ForeColor = Theme.TextPrimary;
            _planLabel.BackColor = Theme.CardBackground;
            _planLabel.AutoSize = true;
            _planLabel.MaximumSize = new Size(Px(650), 0);
            _planLabel.Margin = new Padding(0, 0, 0, Px(10));
            root.Controls.Add(_planLabel, 0, 3);

            Label hint = new Label();
            hint.UseMnemonic = false;
            hint.Text = Strings.DialogDefaultNoHint;
            hint.Font = Theme.Font(9.5f * _fontSim, FontStyle.Bold);
            hint.ForeColor = Theme.NoticeAmberText;
            hint.BackColor = Theme.CardBackground;
            hint.AutoSize = true;
            hint.MaximumSize = new Size(Px(650), 0);
            hint.Margin = new Padding(0, 0, 0, Px(8));
            root.Controls.Add(hint, 0, 4);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.Dock = DockStyle.Bottom;
            buttons.AutoSize = true;
            buttons.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            buttons.WrapContents = false;
            buttons.BackColor = Theme.CardBackground;
            buttons.Margin = new Padding(0);
            buttons.Padding = new Padding(0);

            _noButton = new FlatButton();
            _noButton.StyleKind = FlatButtonStyle.Primary;
            _noButton.Text = Strings.DialogButtonNo;
            _noButton.Font = Theme.Font(10f * _fontSim, FontStyle.Bold);
            _noButton.Size = new Size(Px(112), Px(Theme.ButtonHeight));
            _noButton.Margin = new Padding(0);
            _noButton.AccessibleName = Strings.DialogButtonNo;
            _noButton.DialogResult = DialogResult.No;
            _noButton.TabIndex = 0;

            _yesButton = new FlatButton();
            _yesButton.StyleKind = FlatButtonStyle.Secondary;
            _yesButton.Text = Strings.DialogButtonYes;
            _yesButton.Font = Theme.Font(10f * _fontSim, FontStyle.Bold);
            _yesButton.Size = new Size(Px(112), Px(Theme.ButtonHeight));
            _yesButton.Margin = new Padding(0, 0, Px(8), 0);
            _yesButton.AccessibleName = Strings.DialogButtonYes;
            _yesButton.DialogResult = DialogResult.Yes;
            _yesButton.TabIndex = 1;

            buttons.Controls.Add(_noButton);
            buttons.Controls.Add(_yesButton);
            buttons.TabIndex = 1;
            inner.Controls.Add(buttons);
            Body.BringToFront();

            AcceptButton = _noButton;
            CancelButton = _noButton;
            DialogResult = DialogResult.No;
            FormClosing += delegate (object sender, FormClosingEventArgs e)
            {
                if (e.CloseReason == CloseReason.UserClosing) DialogResult = DialogResult.No;
            };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyDarkTitleBar(this);
        }

        internal Panel Body { get; private set; }

        internal void FitTo(Rectangle area)
        {
            Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
            if (StartPosition != FormStartPosition.Manual)
                Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + (area.Height - Height) / 2);
            PerformLayout();
            Body.PerformLayout();
        }

        protected override void OnShown(EventArgs e)
        {
            FitTo(Screen.FromControl(Owner ?? this).WorkingArea);
            ActiveControl = _noButton;
            base.OnShown(e);
            _noButton.Focus();
            Theme.ApplyDarkTitleBar(this);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (Body != null && (keyData == Keys.PageDown || keyData == Keys.PageUp))
            {
                int delta = Body.ClientSize.Height * (keyData == Keys.PageDown ? 1 : -1);
                Body.AutoScrollPosition = new Point(0, Math.Max(0, -Body.AutoScrollPosition.Y + delta));
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void AddInfoRow(TableLayoutPanel grid, int row, string caption, string value, int valueWidth)
        {
            Label captionLabel = new Label();
            captionLabel.UseMnemonic = false;
            captionLabel.Text = caption;
            captionLabel.Font = Theme.Font(9.5f * _fontSim, FontStyle.Regular);
            captionLabel.ForeColor = Theme.TextMuted;
            captionLabel.BackColor = Theme.CardBackground;
            captionLabel.AutoSize = true;
            captionLabel.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            captionLabel.Margin = new Padding(0, Px(3), Px(12), Px(3));
            grid.Controls.Add(captionLabel, 0, row);

            Label valueLabel = new Label();
            valueLabel.UseMnemonic = false;
            valueLabel.Text = string.IsNullOrEmpty(value) ? Strings.ValueNone : value;
            valueLabel.Font = Theme.Font(9.5f * _fontSim, FontStyle.Bold);
            valueLabel.ForeColor = Theme.TextPrimary;
            valueLabel.BackColor = Theme.CardBackground;
            valueLabel.AutoSize = true;
            valueLabel.MaximumSize = new Size(valueWidth, 0);
            valueLabel.Margin = new Padding(0, Px(3), 0, Px(3));
            valueLabel.AccessibleName = caption + " " + valueLabel.Text;
            grid.Controls.Add(valueLabel, 1, row);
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
    }
}
