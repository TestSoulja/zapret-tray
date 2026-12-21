using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using ZapretTray.Core;

namespace ZapretTray.UI
{
    /// <summary>
    /// Первый запуск: предлагает папку Flowseal, внутри которой лежит exe, либо ручной выбор.
    /// Произвольного поиска по диску не выполняет.
    /// </summary>
    public sealed class FirstRunDialog : Form
    {
        private readonly TextBox _pathBox;
        private readonly Func<string, string> _applyFolder;

        public string SelectedPath { get; private set; }

        public FirstRunDialog(string initialPath, bool detectedFromBundle, bool settingsCorrupt,
            Func<string, string> applyFolder, Icon appIcon)
        {
            if (applyFolder == null) throw new ArgumentNullException("applyFolder");
            _applyFolder = applyFolder;
            SelectedPath = "";
            Font = SystemFonts.MessageBoxFont;
            AutoScaleMode = AutoScaleMode.Font;
            Text = Strings.FirstRunTitle;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowIcon = true;
            if (appIcon != null) Icon = appIcon;
            ClientSize = new Size(600, 280);

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.Padding = new Padding(16, 14, 16, 12);
            root.ColumnCount = 1;
            root.RowCount = 6;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(root);

            Label header = new Label();
            header.Text = Strings.FirstRunHeader;
            header.Font = new Font(Font.FontFamily, 12f, FontStyle.Bold);
            header.AutoSize = true;
            header.Margin = new Padding(0, 0, 0, 6);
            root.Controls.Add(header, 0, 0);

            Label description = new Label();
            description.Text = Strings.FirstRunDescription;
            description.AutoSize = true;
            description.MaximumSize = new Size(570, 0);
            description.Margin = new Padding(0, 0, 0, 8);
            root.Controls.Add(description, 0, 1);

            string notice = "";
            if (detectedFromBundle) notice = Strings.FirstRunDetected;
            if (settingsCorrupt)
            {
                if (notice.Length > 0) notice += "\n";
                notice += Strings.FirstRunCorruptSettings;
            }
            Label noticeLabel = new Label();
            noticeLabel.Text = notice;
            noticeLabel.AutoSize = true;
            noticeLabel.MaximumSize = new Size(570, 0);
            noticeLabel.ForeColor = Color.FromArgb(30, 100, 60);
            noticeLabel.Margin = new Padding(0, 0, 0, 10);
            noticeLabel.Visible = notice.Length > 0;
            root.Controls.Add(noticeLabel, 0, 2);

            TableLayoutPanel folderRow = new TableLayoutPanel();
            folderRow.AutoSize = true;
            folderRow.Dock = DockStyle.Top;
            folderRow.ColumnCount = 3;
            folderRow.RowCount = 1;
            folderRow.Margin = new Padding(0, 0, 0, 8);
            folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Label folderLabel = new Label();
            folderLabel.Text = Strings.FirstRunFolderLabel;
            folderLabel.AutoSize = true;
            folderLabel.Anchor = AnchorStyles.Left;
            folderLabel.Margin = new Padding(0, 6, 6, 0);
            folderRow.Controls.Add(folderLabel, 0, 0);
            _pathBox = new TextBox();
            _pathBox.Text = initialPath ?? "";
            _pathBox.Dock = DockStyle.Fill;
            _pathBox.Margin = new Padding(0, 3, 6, 0);
            folderRow.Controls.Add(_pathBox, 1, 0);
            Button browse = new Button();
            browse.Text = Strings.ButtonBrowse;
            browse.AutoSize = true;
            browse.MinimumSize = new Size(92, 26);
            browse.Margin = new Padding(0, 0, 0, 0);
            browse.Click += delegate { BrowseForFolder(); };
            folderRow.Controls.Add(browse, 2, 0);
            root.Controls.Add(folderRow, 0, 3);

            Label spacer = new Label();
            spacer.Text = "";
            spacer.AutoSize = true;
            root.Controls.Add(spacer, 0, 4);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.Dock = DockStyle.Fill;
            buttons.AutoSize = true;
            buttons.WrapContents = false;
            buttons.Margin = new Padding(0, 4, 0, 0);
            Button ok = new Button();
            ok.Text = Strings.ButtonOk;
            ok.AutoSize = true;
            ok.MinimumSize = new Size(92, 28);
            ok.Margin = new Padding(6, 0, 0, 0);
            ok.Click += delegate { TryAccept(); };
            Button cancel = new Button();
            cancel.Text = Strings.ButtonCancel;
            cancel.AutoSize = true;
            cancel.MinimumSize = new Size(92, 28);
            cancel.DialogResult = DialogResult.Cancel;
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
