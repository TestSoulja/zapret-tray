using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using ZapretTray.Core;

namespace ZapretTray.UI
{
    /// <summary>
    /// Первый запуск в стиле 0.2.0: предлагает папку Flowseal, внутри которой лежит exe,
    /// либо ручной выбор. Произвольного поиска по диску не выполняет.
    /// </summary>
    public sealed class FirstRunDialog : Form
    {
        private readonly TextBox _pathBox;
        private readonly Func<string, string> _applyFolder;
        private readonly float _scale;
        private readonly float _fontSim;

        public string SelectedPath { get; private set; }

        public TextBox PathBox { get { return _pathBox; } }

        public FirstRunDialog(string initialPath, bool detectedFromBundle, bool settingsCorrupt,
            Func<string, string> applyFolder, Icon appIcon) : this(initialPath, detectedFromBundle, settingsCorrupt, applyFolder, appIcon, 0f)
        {
        }

        public FirstRunDialog(string initialPath, bool detectedFromBundle, bool settingsCorrupt,
            Func<string, string> applyFolder, Icon appIcon, float scaleOverride)
        {
            if (applyFolder == null) throw new ArgumentNullException("applyFolder");
            _applyFolder = applyFolder;
            SelectedPath = "";
            _scale = scaleOverride > 0f ? scaleOverride : DetectScale();
            _fontSim = scaleOverride > 0f ? scaleOverride : 1f;

            AutoScaleMode = AutoScaleMode.None;
            Font = Theme.Font(10f * _fontSim, FontStyle.Regular);
            Text = Strings.FirstRunTitle;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowIcon = true;
            BackColor = Theme.PageBackground;
            if (appIcon != null) Icon = appIcon;
            ClientSize = new Size(Px(680), Px(360));

            CardPanel card = new CardPanel();
            card.UiScale = _scale;
            card.LogicalRadius = 16;
            card.Dock = DockStyle.Fill;
            card.AccessibleName = Strings.FirstRunTitle;
            Controls.Add(card);

            Panel inner = new Panel();
            inner.Dock = DockStyle.Fill;
            inner.BackColor = Theme.CardBackground;
            inner.Padding = new Padding(Px(24), Px(20), Px(24), Px(20));
            card.Controls.Add(inner);

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.BackColor = Theme.CardBackground;
            root.ColumnCount = 1;
            root.RowCount = 6;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Margin = new Padding(0);
            root.Padding = new Padding(0);
            inner.Controls.Add(root);

            Label header = new Label();
            header.UseMnemonic = false;
            header.Text = Strings.FirstRunHeader;
            header.Font = Theme.Font(16f * _fontSim, FontStyle.Bold);
            header.ForeColor = Theme.TextPrimary;
            header.BackColor = Theme.CardBackground;
            header.AutoSize = true;
            header.Margin = new Padding(0, 0, 0, Px(8));
            header.AccessibleName = header.Text;
            root.Controls.Add(header, 0, 0);

            Label description = new Label();
            description.UseMnemonic = false;
            description.Text = Strings.FirstRunDescription;
            description.Font = Theme.Font(10f * _fontSim, FontStyle.Regular);
            description.ForeColor = Theme.TextSecondary;
            description.BackColor = Theme.CardBackground;
            description.AutoSize = true;
            description.MaximumSize = new Size(Px(610), 0);
            description.Margin = new Padding(0, 0, 0, Px(10));
            root.Controls.Add(description, 0, 1);

            string notice = "";
            if (detectedFromBundle) notice = Strings.FirstRunDetected;
            if (settingsCorrupt)
            {
                if (notice.Length > 0) notice += "\n";
                notice += Strings.FirstRunCorruptSettings;
            }
            Label noticeLabel = new Label();
            noticeLabel.UseMnemonic = false;
            noticeLabel.Text = notice;
            noticeLabel.Font = Theme.Font(10f * _fontSim, FontStyle.Bold);
            noticeLabel.ForeColor = Theme.PrimaryButton;
            noticeLabel.BackColor = Theme.CardBackground;
            noticeLabel.AutoSize = true;
            noticeLabel.MaximumSize = new Size(Px(610), 0);
            noticeLabel.Margin = new Padding(0, 0, 0, Px(12));
            noticeLabel.Visible = notice.Length > 0;
            root.Controls.Add(noticeLabel, 0, 2);

            TableLayoutPanel folderRow = new TableLayoutPanel();
            folderRow.AutoSize = true;
            folderRow.Dock = DockStyle.Top;
            folderRow.BackColor = Theme.CardBackground;
            folderRow.ColumnCount = 3;
            folderRow.RowCount = 1;
            folderRow.Margin = new Padding(0, 0, 0, Px(10));
            folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Label folderLabel = new Label();
            folderLabel.UseMnemonic = false;
            folderLabel.Text = Strings.FirstRunFolderLabel;
            folderLabel.Font = Theme.Font(10f * _fontSim, FontStyle.Bold);
            folderLabel.ForeColor = Theme.TextPrimary;
            folderLabel.BackColor = Theme.CardBackground;
            folderLabel.AutoSize = true;
            folderLabel.Anchor = AnchorStyles.Left;
            folderLabel.Margin = new Padding(0, 0, Px(10), 0);
            folderRow.Controls.Add(folderLabel, 0, 0);

            _pathBox = new TextBox();
            _pathBox.Text = initialPath ?? "";
            _pathBox.Dock = DockStyle.Fill;
            _pathBox.Font = Theme.Font(10f * _fontSim, FontStyle.Regular);
            _pathBox.BackColor = Color.White;
            _pathBox.ForeColor = Theme.TextPrimary;
            _pathBox.BorderStyle = BorderStyle.FixedSingle;
            _pathBox.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            _pathBox.Margin = new Padding(0, Px(4), Px(8), 0);
            _pathBox.AccessibleName = Strings.FirstRunFolderLabel;
            _pathBox.TabIndex = 0;
            folderRow.Controls.Add(_pathBox, 1, 0);

            FlatButton browse = new FlatButton();
            browse.StyleKind = FlatButtonStyle.Secondary;
            browse.Text = Strings.ButtonBrowse;
            browse.Font = Theme.Font(10f * _fontSim, FontStyle.Bold);
            browse.Size = new Size(Px(112), Px(38));
            browse.Margin = new Padding(0);
            browse.AccessibleName = "Обзор: выбрать папку Flowseal 2.0.0";
            browse.TabIndex = 1;
            browse.Click += delegate { BrowseForFolder(); };
            folderRow.Controls.Add(browse, 2, 0);
            root.Controls.Add(folderRow, 0, 3);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.Dock = DockStyle.Fill;
            buttons.AutoSize = true;
            buttons.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            buttons.WrapContents = false;
            buttons.BackColor = Theme.CardBackground;
            buttons.Margin = new Padding(0);
            buttons.Padding = new Padding(0);
            FlatButton cancel = new FlatButton();
            cancel.StyleKind = FlatButtonStyle.Secondary;
            cancel.Text = Strings.ButtonCancel;
            cancel.Font = Theme.Font(10f * _fontSim, FontStyle.Bold);
            cancel.Size = new Size(Px(112), Px(38));
            cancel.Margin = new Padding(0);
            cancel.DialogResult = DialogResult.Cancel;
            cancel.AccessibleName = Strings.ButtonCancel;
            cancel.TabIndex = 2;
            FlatButton ok = new FlatButton();
            ok.StyleKind = FlatButtonStyle.Primary;
            ok.Text = Strings.ButtonOk;
            ok.Font = Theme.Font(10f * _fontSim, FontStyle.Bold);
            ok.Size = new Size(Px(124), Px(38));
            ok.Margin = new Padding(0, 0, Px(8), 0);
            ok.AccessibleName = "OK: применить выбранную папку";
            ok.TabIndex = 3;
            ok.Click += delegate { TryAccept(); };
            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);
            root.Controls.Add(buttons, 0, 5);

            AcceptButton = ok;
            CancelButton = cancel;
            Shown += delegate
            {
                _pathBox.Focus();
                _pathBox.SelectAll();
            };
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

        private void BrowseForFolder()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = Strings.FolderBrowserDescription;
                dialog.ShowNewFolderButton = false;
                string current = _pathBox.Text.Trim().Trim('"');
                try
                {
                    if (current.Length > 0 && Directory.Exists(current)) dialog.SelectedPath = current;
                }
                catch (Exception) { }
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    _pathBox.Text = dialog.SelectedPath;
                }
            }
        }

        private void TryAccept()
        {
            string path = _pathBox.Text.Trim().Trim('"');
            string validation = FlowsealConfigs.ValidateFolder(path);
            if (validation != null)
            {
                MessageBox.Show(this, string.Format(Strings.FirstRunInvalidFormat, validation),
                    Strings.FirstRunInvalidTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string error = _applyFolder(path);
            if (error != null)
            {
                MessageBox.Show(this, error, Strings.FirstRunInvalidTitle,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            SelectedPath = path;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
