using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using ZapretTray.Core;

namespace ZapretTray.UI
{
    /// <summary>О программе в стиле 0.2.0: карточка на фоне #F4F6FA, плоские кнопки, Segoe UI.</summary>
    public sealed class AboutForm : Form
    {
        private readonly float _scale;
        private readonly float _fontSim;

        public AboutForm(string appVersion, IAssetProvider assets) : this(appVersion, assets, 0f)
        {
        }

        public AboutForm(string appVersion, IAssetProvider assets, float scaleOverride)
        {
            if (assets == null) assets = new EmbeddedAssets();
            _scale = scaleOverride > 0f ? scaleOverride : DetectScale();
            _fontSim = scaleOverride > 0f ? scaleOverride : 1f;

            AutoScaleMode = AutoScaleMode.None;
            Font = Theme.Font(10f * _fontSim, FontStyle.Regular);
            Text = Strings.AboutTitle;
            StartPosition = FormStartPosition.CenterScreen;
            ShowIcon = false;
            MinimizeBox = false;
            MaximizeBox = false;
            BackColor = Theme.PageBackground;
            ClientSize = new Size(Px(700), Px(620));
            MinimumSize = new Size(Px(580), Px(440));

            CardPanel card = new CardPanel();
            card.UiScale = _scale;
            card.LogicalRadius = 16;
            card.Dock = DockStyle.Fill;
            card.AccessibleName = Strings.AboutTitle;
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
            root.RowCount = 5;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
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
            header.Text = string.Format(Strings.AboutHeaderFormat, appVersion);
            header.Font = Theme.Font(16f * _fontSim, FontStyle.Bold);
            header.ForeColor = Theme.TextPrimary;
            header.BackColor = Theme.CardBackground;
            header.AutoSize = true;
            header.Margin = new Padding(0, 0, 0, Px(8));
            header.AccessibleName = header.Text;
            root.Controls.Add(header, 0, 0);

            Label info = new Label();
            info.UseMnemonic = false;
            info.AutoSize = true;
            info.MaximumSize = new Size(Px(620), 0);
            info.Font = Theme.Font(10f * _fontSim, FontStyle.Regular);
            info.ForeColor = Theme.TextSecondary;
            info.BackColor = Theme.CardBackground;
            info.Text = Strings.AboutIndependent + "\n\n" + string.Format(
                Strings.AboutEngineFormat,
                EngineInfo.Version, EngineInfo.Tag, EngineInfo.CommitShort,
                EngineInfo.ScriptSha256.ToLowerInvariant());
            info.Margin = new Padding(0, 0, 0, Px(12));
            root.Controls.Add(info, 0, 1);

            Label licenseLabel = new Label();
            licenseLabel.UseMnemonic = false;
            licenseLabel.AutoSize = true;
            licenseLabel.Text = Strings.AboutLicenseLabel;
            licenseLabel.Font = Theme.Font(10f * _fontSim, FontStyle.Bold);
            licenseLabel.ForeColor = Theme.TextPrimary;
            licenseLabel.BackColor = Theme.CardBackground;
            licenseLabel.Margin = new Padding(0, 0, 0, Px(6));
            root.Controls.Add(licenseLabel, 0, 2);

            TextBox text = new TextBox();
            text.Multiline = true;
            text.ReadOnly = true;
            text.TabStop = true;
            text.ScrollBars = ScrollBars.Both;
            text.WordWrap = true;
            text.Dock = DockStyle.Fill;
            text.BackColor = Color.FromArgb(248, 250, 252);
            text.ForeColor = Theme.TextPrimary;
            text.BorderStyle = BorderStyle.FixedSingle;
            text.Font = new Font("Consolas", 9.5f * _fontSim, FontStyle.Regular, GraphicsUnit.Point);
            text.Text = BuildLicenseText(assets);
            text.Margin = new Padding(0, 0, 0, Px(12));
            text.AccessibleName = Strings.AccessibleLicenseText;
            root.Controls.Add(text, 0, 3);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.Dock = DockStyle.Fill;
            buttons.AutoSize = true;
            buttons.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            buttons.WrapContents = false;
            buttons.BackColor = Theme.CardBackground;
            buttons.Margin = new Padding(0);
            buttons.Padding = new Padding(0);
            FlatButton ok = new FlatButton();
            ok.StyleKind = FlatButtonStyle.Primary;
            ok.Text = Strings.ButtonOk;
            ok.Font = Theme.Font(10f * _fontSim, FontStyle.Bold);
            ok.DialogResult = DialogResult.OK;
            ok.Size = new Size(Px(104), Px(38));
            ok.Margin = new Padding(0);
            ok.AccessibleName = Strings.ButtonOk;
            ok.TabIndex = 0;
            text.TabIndex = 1;
            buttons.Controls.Add(ok);
            root.Controls.Add(buttons, 0, 4);

            AcceptButton = ok;
            CancelButton = ok;
            Shown += delegate { ok.Focus(); };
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
