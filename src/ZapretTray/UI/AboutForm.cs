using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using ZapretTray.Core;

namespace ZapretTray.UI
{
    /// <summary>О программе в тёмной теме 0.5.0: прямоугольная карточка 0 px на фоне #0E131B, Segoe UI.</summary>
    public sealed class AboutForm : Form
    {
        private readonly float _scale;
        private readonly float _fontSim;
        private Icon _appIcon;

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
            Text = string.Format(Strings.AboutTitleFormat, appVersion);
            StartPosition = FormStartPosition.CenterScreen;
            // 0.6.5: в заголовке «О программе» — иконка приложения (зелёный ASCII-енот).
            try
            {
                _appIcon = IconFactory.LoadAppIcon(32, assets);
                Icon = _appIcon;
                ShowIcon = true;
            }
            catch (Exception)
            {
                ShowIcon = false;
            }
            MinimizeBox = false;
            MaximizeBox = false;
            BackColor = Theme.PageBackground;
            ClientSize = new Size(Px(760), Px(700));
            MinimumSize = new Size(Px(620), Px(520));

            CardPanel card = new CardPanel();
            card.UiScale = _scale;
            card.Padding = new Padding(Px(8));
            card.Dock = DockStyle.Fill;
            card.AccessibleName = Strings.AboutTitle;
            Controls.Add(card);

            Panel inner = new Panel();
            inner.Dock = DockStyle.Fill;
            inner.BackColor = Theme.CardBackground;
            inner.Padding = new Padding(Px(16), Px(16), Px(16), Px(16));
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

            // 0.6.5: слева описание и движок, справа — логотип (зелёный ASCII-енот на #121821).
            TableLayoutPanel top = new TableLayoutPanel();
            top.Dock = DockStyle.Fill;
            top.AutoSize = true;
            top.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            top.BackColor = Theme.CardBackground;
            top.ColumnCount = 2;
            top.RowCount = 1;
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Px(286)));
            top.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            top.Margin = new Padding(0, 0, 0, Px(12));
            top.Padding = new Padding(0);

            Label info = new Label();
            info.UseMnemonic = false;
            info.AutoSize = true;
            info.MaximumSize = new Size(Px(420), 0);
            info.Font = Theme.Font(10f * _fontSim, FontStyle.Regular);
            info.ForeColor = Theme.TextSecondary;
            info.BackColor = Theme.CardBackground;
            info.Text = Strings.AboutIndependent + "\n\n" + string.Format(
                Strings.AboutEngineFormat,
                EngineInfo.Version, EngineInfo.Tag, EngineInfo.CommitShort,
                EngineInfo.ScriptSha256.ToLowerInvariant());
            info.Margin = new Padding(0, 0, Px(12), 0);
            top.Controls.Add(info, 0, 0);

            AsciiLogoPanel logo = new AsciiLogoPanel();
            logo.Size = new Size(Px(274), Px(232));
            logo.Margin = new Padding(0, Px(2), 0, 0);
            logo.AccessibleName = "Логотип Zapret Tray — зелёный ASCII-енот";
            top.Controls.Add(logo, 1, 0);
            root.Controls.Add(top, 0, 1);

            Label licenseLabel = new Label();
            licenseLabel.UseMnemonic = false;
            licenseLabel.AutoSize = true;
            licenseLabel.Text = Strings.AboutLicenseLabel;
            licenseLabel.Font = Theme.Font(10f * _fontSim, FontStyle.Bold);
            licenseLabel.ForeColor = Theme.TextPrimary;
            licenseLabel.BackColor = Theme.CardBackground;
            licenseLabel.Margin = new Padding(0, 0, 0, Px(8));
            root.Controls.Add(licenseLabel, 0, 2);

            InputHostPanel textHost = new InputHostPanel();
            textHost.Dock = DockStyle.Fill;
            textHost.Padding = new Padding(Px(8));
            textHost.Margin = new Padding(0, 0, 0, Px(12));
            DarkTextBox text = new DarkTextBox();
            text.Multiline = true;
            text.ReadOnly = true;
            text.TabStop = true;
            text.ScrollBars = ScrollBars.Both;
            text.WordWrap = true;
            text.Dock = DockStyle.Fill;
            text.Font = new Font("Consolas", 9.5f * _fontSim, FontStyle.Regular, GraphicsUnit.Point);
            text.Text = BuildLicenseText(assets);
            text.AccessibleName = Strings.AccessibleLicenseText;
            textHost.Attach(text);
            textHost.Controls.Add(text);
            root.Controls.Add(textHost, 0, 3);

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
            ok.Size = new Size(Px(104), Px(Theme.ButtonHeight));
            ok.Margin = new Padding(0);
            ok.AccessibleName = Strings.ButtonOk;
            ok.TabIndex = 0;
            text.TabIndex = 1;
            buttons.Controls.Add(ok);
            root.Controls.Add(buttons, 0, 4);

            AcceptButton = ok;
            CancelButton = ok;
            Shown += delegate { Theme.ApplyDarkTitleBar(this); ok.Focus(); };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyDarkTitleBar(this);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Theme.ApplyDarkTitleBar(this);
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

        protected override void Dispose(bool disposing)
        {
            if (disposing && _appIcon != null)
            {
                try { _appIcon.Dispose(); } catch (Exception) { }
                _appIcon = null;
            }
            base.Dispose(disposing);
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

    /// <summary>0.6.5: логотип «зелёный ASCII-енот» — тёмная подложка #121821, прямые углы, рамка 1 px.</summary>
    internal sealed class AsciiLogoPanel : Control
    {
        public AsciiLogoPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            BackColor = RaccoonArt.TrayBackColor;
            AccessibleRole = AccessibleRole.Graphic;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            RaccoonArt.DrawAsciiLogo(e.Graphics, ClientRectangle,
                RaccoonArt.TrayBackColor, RaccoonArt.LogoBorderColor, RaccoonArt.LogoGreen);
        }
    }
}
