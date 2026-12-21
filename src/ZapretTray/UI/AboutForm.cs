using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using ZapretTray.Core;

namespace ZapretTray.UI
{
    public sealed class AboutForm : Form
    {
        public AboutForm(string appVersion, IAssetProvider assets)
        {
            if (assets == null) assets = new EmbeddedAssets();
            Font = SystemFonts.MessageBoxFont;
            AutoScaleMode = AutoScaleMode.Font;
            Text = Strings.AboutTitle;
            StartPosition = FormStartPosition.CenterScreen;
            ShowIcon = false;
            MinimizeBox = false;
            MaximizeBox = false;
            ClientSize = new Size(660, 580);
            MinimumSize = new Size(540, 420);

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.Padding = new Padding(14, 12, 14, 10);
            root.ColumnCount = 1;
            root.RowCount = 5;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38f));
            Controls.Add(root);

            Label header = new Label();
            header.Text = string.Format(Strings.AboutHeaderFormat, appVersion);
            header.Font = new Font(Font.FontFamily, 13f, FontStyle.Bold);
            header.AutoSize = true;
            header.Margin = new Padding(0, 0, 0, 8);
            root.Controls.Add(header, 0, 0);

            Label info = new Label();
            info.AutoSize = true;
            info.MaximumSize = new Size(620, 0);
            info.Text = Strings.AboutIndependent + "\n\n" + string.Format(
                Strings.AboutEngineFormat,
                EngineInfo.Version, EngineInfo.Tag, EngineInfo.CommitShort,
                EngineInfo.ScriptSha256.ToLowerInvariant());
            info.Margin = new Padding(0, 0, 0, 10);
            root.Controls.Add(info, 0, 1);

            Label licenseLabel = new Label();
            licenseLabel.AutoSize = true;
            licenseLabel.Text = Strings.AboutLicenseLabel;
            licenseLabel.Margin = new Padding(0, 0, 0, 4);
            root.Controls.Add(licenseLabel, 0, 2);

            TextBox text = new TextBox();
            text.Multiline = true;
            text.ReadOnly = true;
            text.TabStop = false;
            text.ScrollBars = ScrollBars.Both;
            text.WordWrap = true;
            text.Dock = DockStyle.Fill;
            text.BackColor = SystemColors.Window;
            text.Font = new Font("Consolas", 9f);
            text.Text = BuildLicenseText(assets);
            text.Margin = new Padding(0, 0, 0, 8);
            root.Controls.Add(text, 0, 3);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.Dock = DockStyle.Fill;
            buttons.AutoSize = false;
            buttons.WrapContents = false;
            buttons.Margin = new Padding(0);
            buttons.Padding = new Padding(0, 4, 0, 0);
            Button ok = new Button();
            ok.Text = Strings.ButtonOk;
            ok.DialogResult = DialogResult.OK;
            ok.AutoSize = true;
            ok.MinimumSize = new Size(92, 26);
            buttons.Controls.Add(ok);
            root.Controls.Add(buttons, 0, 4);

            AcceptButton = ok;
            CancelButton = ok;
            Shown += delegate { ok.Focus(); };
        }

        public static string BuildLicenseText(IAssetProvider assets)
        {
            try
            {
                string license = ReadText(assets, EngineInfo.LicenseResourceName);
                string notices = ReadText(assets, EngineInfo.NoticesResourceName);
                // Многострочный TextBox Windows понимает только CRLF: файлы в репозитории могут быть с LF.
                return NormalizeNewlines(license.Trim() + Strings.AboutCombinedSeparator + notices.Trim()) + "\r\n";
            }
            catch (Exception ex)
            {
                return string.Format(Strings.AboutResourceMissingFormat, ex.Message);
            }
        }

        private static string NormalizeNewlines(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n");
        }

        private static string ReadText(IAssetProvider assets, string resourceName)
        {
            EmbeddedAssets embedded = assets as EmbeddedAssets;
            if (embedded != null) return embedded.ReadText(resourceName);
            return Encoding.UTF8.GetString(assets.Read(resourceName)).TrimStart('\uFEFF');
        }
    }
}
