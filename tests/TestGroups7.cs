using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using ZapretTray.Core;
using ZapretTray.UI;

namespace ZapretTray.Tests
{
    internal static partial class TestMain
    {
        // ================================================================ тёмная тема 0.5.0

        private static string DarkHex(Color c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        }

        private static void DarkColorEq(string name, string hex, Color actual)
        {
            int r = Convert.ToInt32(hex.Substring(1, 2), 16);
            int g = Convert.ToInt32(hex.Substring(3, 2), 16);
            int b = Convert.ToInt32(hex.Substring(5, 2), 16);
            Check("dark color " + name, actual.ToArgb() == Color.FromArgb(r, g, b).ToArgb(),
                "expected " + hex + " got " + DarkHex(actual));
        }

        private static void DarkContrastPair(string name, Color fore, Color back, double min)
        {
            double cr = Theme.ContrastRatio(fore, back);
            Check("dark contrast " + name, cr >= min,
                DarkHex(fore) + " on " + DarkHex(back) + " = " + cr.ToString("0.00") + " (< " + min.ToString("0.0") + ")");
        }

        private static Bitmap DarkShot(Control control, int width, int height)
        {
            Bitmap bmp = new Bitmap(Math.Max(1, width), Math.Max(1, height), PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp)) g.Clear(Color.Magenta);
            control.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
            return bmp;
        }

        private static Color DarkPixel(Bitmap bmp, int x, int y)
        {
            int px = Math.Max(0, Math.Min(bmp.Width - 1, x));
            int py = Math.Max(0, Math.Min(bmp.Height - 1, y));
            return bmp.GetPixel(px, py);
        }

        private static double DarkMeanLuma(Bitmap bmp)
        {
            double sum = 0;
            int n = 0;
            for (int y = 0; y < bmp.Height; y += 5)
            {
                for (int x = 0; x < bmp.Width; x += 5)
                {
                    Color c = bmp.GetPixel(x, y);
                    sum += 0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B;
                    n++;
                }
            }
            return n > 0 ? sum / n : 0;
        }

        private static int DarkCountClose(Bitmap bmp, Color target, int tol)
        {
            int count = 0;
            for (int y = 0; y < bmp.Height; y += 2)
            {
                for (int x = 0; x < bmp.Width; x += 2)
                {
                    Color c = bmp.GetPixel(x, y);
                    if (Math.Abs(c.R - target.R) <= tol && Math.Abs(c.G - target.G) <= tol &&
                        Math.Abs(c.B - target.B) <= tol) count++;
                }
            }
            return count;
        }

        private static bool DarkNear(Color a, Color b, int tol)
        {
            return Math.Abs(a.R - b.R) <= tol && Math.Abs(a.G - b.G) <= tol && Math.Abs(a.B - b.B) <= tol;
        }

        private static void TestUiDark(string tmp)
        {
            // ---------------- 1. Палитра по умолчанию тёмная (единый источник Theme).
            DarkColorEq("page", "#0E131B", Theme.PageBackground);
            DarkColorEq("page alt", "#121A25", Theme.PageBackgroundAlt);
            DarkColorEq("card", "#161E29", Theme.CardBackground);
            DarkColorEq("card top", "#1A2330", Theme.CardBackgroundTop);
            DarkColorEq("card elevated", "#1D2735", Theme.CardElevated);
            DarkColorEq("card border", "#243040", Theme.CardBorder);
            DarkColorEq("card border strong", "#2A3749", Theme.CardBorderStrong);
            DarkColorEq("separator", "#243040", Theme.Separator);
            DarkColorEq("input", "#111923", Theme.InputBackground);
            DarkColorEq("input border", "#2A3749", Theme.InputBorder);
            DarkColorEq("badge", "#111923", Theme.BadgeBackground);
            DarkColorEq("badge border", "#283445", Theme.BadgeBorder);
            DarkColorEq("text primary", "#EAF0F8", Theme.TextPrimary);
            DarkColorEq("text secondary", "#95A6BC", Theme.TextSecondary);
            DarkColorEq("text muted", "#7F93B0", Theme.TextMuted);
            DarkColorEq("text on color", "#FFFFFF", Theme.TextOnColor);
            DarkColorEq("accent green", "#36CC86", Theme.AccentGreen);
            DarkColorEq("accent yellow", "#F5B942", Theme.AccentYellow);
            DarkColorEq("accent red", "#F06565", Theme.AccentRed);
            DarkColorEq("accent blue", "#5A9BFF", Theme.AccentBlue);
            DarkColorEq("accent neutral", "#7F93B0", Theme.AccentNeutral);
            DarkColorEq("mark ok", "#36CC86", Theme.MarkOk);
            DarkColorEq("mark info", "#5A9BFF", Theme.MarkInfo);
            DarkColorEq("mark warn", "#F5B942", Theme.MarkWarn);
            DarkColorEq("mark fail", "#F06565", Theme.MarkFail);
            DarkColorEq("mark none", "#7F93B0", Theme.MarkNone);
            DarkColorEq("notice amber", "#FFD587", Theme.NoticeAmberText);
            DarkColorEq("error text", "#FF9B9B", Theme.ErrorText);
            DarkColorEq("focus ring", "#5A9BFF", Theme.FocusRing);
            DarkColorEq("primary button", "#188457", Theme.PrimaryButton);
            DarkColorEq("accent button", "#2F6FE0", Theme.AccentButton);
            DarkColorEq("danger button", "#C9484D", Theme.DangerButton);
            DarkColorEq("secondary button", "#1E2836", Theme.SecondaryButton);
            DarkColorEq("secondary border", "#2E3B4E", Theme.SecondaryBorder);
            DarkColorEq("disabled text", "#6F8096", Theme.DisabledText);
            DarkColorEq("menu background", "#18212D", Theme.MenuBackground);
            DarkColorEq("menu border", "#2A3749", Theme.MenuBorder);
            DarkColorEq("menu hover", "#243247", Theme.MenuHover);
            DarkColorEq("menu pressed", "#2D3F58", Theme.MenuPressed);
            DarkColorEq("menu disabled", "#6F8096", Theme.MenuDisabledText);

            Check("dark theme defaults are dark", Theme.ContrastRatio(Theme.TextPrimary, Theme.PageBackground) > 7.0 &&
                Theme.RelativeLuminance(Theme.PageBackground) < 0.02 && Theme.RelativeLuminance(Theme.CardBackground) < 0.03,
                Theme.RelativeLuminance(Theme.PageBackground).ToString("0.0000"));

            // Баннеры: фон/рамка/акцент/текст для всех вердиктов.
            Theme.BannerPalette g = Theme.BannerPaletteFor(StatusColor.Green);
            DarkColorEq("banner green bg", "#12291F", g.Background);
            DarkColorEq("banner green border", "#1F5138", g.Border);
            DarkColorEq("banner green title", "#7BE3AE", g.Title);
            Theme.BannerPalette y = Theme.BannerPaletteFor(StatusColor.Yellow);
            DarkColorEq("banner yellow bg", "#2A2313", y.Background);
            DarkColorEq("banner yellow border", "#5C4A1F", y.Border);
            DarkColorEq("banner yellow title", "#FFD587", y.Title);
            Theme.BannerPalette r = Theme.BannerPaletteFor(StatusColor.Red);
            DarkColorEq("banner red bg", "#2C1618", r.Background);
            DarkColorEq("banner red border", "#5C2A2E", r.Border);
            DarkColorEq("banner red title", "#FF9B9B", r.Title);
            Theme.BannerPalette b = Theme.BannerPaletteFor(StatusColor.Blue);
            DarkColorEq("banner blue bg", "#16243D", b.Background);
            DarkColorEq("banner blue border", "#2C4A80", b.Border);
            DarkColorEq("banner blue title", "#9CC2FF", b.Title);
            Theme.BannerPalette gray = Theme.BannerPaletteFor(StatusColor.Gray);
            Check("banner gray dark neutral", Theme.RelativeLuminance(gray.Background) < 0.05 &&
                Theme.ContrastRatio(gray.Title, gray.Background) >= 4.5, DarkHex(gray.Background));

            // ---------------- 2. Контраст WCAG AA ≥ 4.5:1 для ключевых пар текста.
            Check("dark contrast sanity black white", Math.Abs(Theme.ContrastRatio(Color.Black, Color.White) - 21.0) < 0.01 &&
                Math.Abs(Theme.ContrastRatio(Theme.TextPrimary, Theme.TextPrimary) - 1.0) < 0.001);
            DarkContrastPair("primary on page", Theme.TextPrimary, Theme.PageBackground, 4.5);
            DarkContrastPair("primary on page alt", Theme.TextPrimary, Theme.PageBackgroundAlt, 4.5);
            DarkContrastPair("primary on card", Theme.TextPrimary, Theme.CardBackground, 4.5);
            DarkContrastPair("primary on card top", Theme.TextPrimary, Theme.CardBackgroundTop, 4.5);
            DarkContrastPair("primary on card elevated", Theme.TextPrimary, Theme.CardElevated, 4.5);
            DarkContrastPair("primary on input", Theme.TextPrimary, Theme.InputBackground, 4.5);
            DarkContrastPair("primary on badge", Theme.TextPrimary, Theme.BadgeBackground, 4.5);
            DarkContrastPair("secondary on card", Theme.TextSecondary, Theme.CardBackground, 4.5);
            DarkContrastPair("secondary on page", Theme.TextSecondary, Theme.PageBackground, 4.5);
            DarkContrastPair("secondary on card top", Theme.TextSecondary, Theme.CardBackgroundTop, 4.5);
            DarkContrastPair("secondary on input", Theme.TextSecondary, Theme.InputBackground, 4.5);
            DarkContrastPair("muted on card", Theme.TextMuted, Theme.CardBackground, 4.5);
            DarkContrastPair("muted on page", Theme.TextMuted, Theme.PageBackground, 4.5);
            DarkContrastPair("muted on input", Theme.TextMuted, Theme.InputBackground, 4.5);
            DarkContrastPair("amber on card", Theme.NoticeAmberText, Theme.CardBackground, 4.5);
            DarkContrastPair("error on card", Theme.ErrorText, Theme.CardBackground, 4.5);
            DarkContrastPair("error on red banner", Theme.ErrorText, r.Background, 4.5);

            // Кнопки: белый текст на всех состояниях (normal/hover/pressed) ≥ 4.5.
            DarkContrastPair("white on primary", Theme.TextOnColor, Theme.PrimaryButton, 4.5);
            DarkContrastPair("white on primary hover", Theme.TextOnColor, Theme.PrimaryButtonHover, 4.5);
            DarkContrastPair("white on primary pressed", Theme.TextOnColor, Theme.PrimaryButtonPressed, 4.5);
            DarkContrastPair("white on accent", Theme.TextOnColor, Theme.AccentButton, 4.5);
            DarkContrastPair("white on accent hover", Theme.TextOnColor, Theme.AccentButtonHover, 4.5);
            DarkContrastPair("white on accent pressed", Theme.TextOnColor, Theme.AccentButtonPressed, 4.5);
            DarkContrastPair("white on danger", Theme.TextOnColor, Theme.DangerButton, 4.5);
            DarkContrastPair("white on danger hover", Theme.TextOnColor, Theme.DangerButtonHover, 4.5);
            DarkContrastPair("white on danger pressed", Theme.TextOnColor, Theme.DangerButtonPressed, 4.5);
            DarkContrastPair("primary on secondary", Theme.TextPrimary, Theme.SecondaryButton, 4.5);
            DarkContrastPair("primary on secondary hover", Theme.TextPrimary, Theme.SecondaryButtonHover, 4.5);
            DarkContrastPair("primary on secondary pressed", Theme.TextPrimary, Theme.SecondaryButtonPressed, 4.5);
            Check("dark button states distinguishable",
                Theme.PrimaryButton.ToArgb() != Theme.PrimaryButtonHover.ToArgb() &&
                Theme.PrimaryButtonHover.ToArgb() != Theme.PrimaryButtonPressed.ToArgb() &&
                Theme.AccentButton.ToArgb() != Theme.AccentButtonHover.ToArgb() &&
                Theme.AccentButtonHover.ToArgb() != Theme.AccentButtonPressed.ToArgb() &&
                Theme.DangerButton.ToArgb() != Theme.DangerButtonHover.ToArgb() &&
                Theme.DangerButtonHover.ToArgb() != Theme.DangerButtonPressed.ToArgb() &&
                Theme.SecondaryButton.ToArgb() != Theme.SecondaryButtonHover.ToArgb() &&
                Theme.SecondaryButtonHover.ToArgb() != Theme.SecondaryButtonPressed.ToArgb());
            Check("dark accent green kept for checkbox", Theme.AccentGreen.ToArgb() == Color.FromArgb(0x36, 0xCC, 0x86).ToArgb());
            // Недоступные элементы: WCAG не требует 4.5 для disabled, но текст должен читаться (≥ 3.0).
            DarkContrastPair("disabled button text", Theme.DisabledText, Theme.DisabledBackground, 3.0);
            DarkContrastPair("menu disabled text", Theme.MenuDisabledText, Theme.MenuBackground, 3.0);

            // Баннеры: заголовок и пояснение на фоне баннера ≥ 4.5.
            DarkContrastPair("banner green title", g.Title, g.Background, 4.5);
            DarkContrastPair("banner green text", g.Text, g.Background, 4.5);
            DarkContrastPair("banner yellow title", y.Title, y.Background, 4.5);
            DarkContrastPair("banner yellow text", y.Text, y.Background, 4.5);
            DarkContrastPair("banner red title", r.Title, r.Background, 4.5);
            DarkContrastPair("banner red text", r.Text, r.Background, 4.5);
            DarkContrastPair("banner blue title", b.Title, b.Background, 4.5);
            DarkContrastPair("banner blue text", b.Text, b.Background, 4.5);
            DarkContrastPair("banner gray title", gray.Title, gray.Background, 4.5);
            DarkContrastPair("banner gray text", gray.Text, gray.Background, 4.5);

            // Марки проверок ✓ / i / ! / ✕ / — на карточке и на фоне окна.
            foreach (CheckMark m in new CheckMark[] { CheckMark.Ok, CheckMark.Info, CheckMark.Warn, CheckMark.Fail, CheckMark.None })
            {
                Color mc = Theme.MarkColor(m);
                DarkContrastPair("mark " + m + " on card", mc, Theme.CardBackground, 4.5);
                DarkContrastPair("mark " + m + " on page", mc, Theme.PageBackground, 4.5);
            }
            DarkContrastPair("mark ok on green banner", Theme.MarkOk, g.Background, 3.0);
            DarkContrastPair("mark warn on yellow banner", Theme.MarkWarn, y.Background, 3.0);
            DarkContrastPair("mark fail on red banner", Theme.MarkFail, r.Background, 3.0);
            DarkContrastPair("mark blue on blue banner", Theme.MarkColor(CheckMark.None), b.Background, 4.5);

            // Меню трея.
            DarkContrastPair("menu text", Theme.TextPrimary, Theme.MenuBackground, 4.5);
            DarkContrastPair("menu hover text", Theme.TextPrimary, Theme.MenuHover, 4.5);
            DarkContrastPair("menu pressed text", Theme.TextPrimary, Theme.MenuPressed, 4.5);
            DarkContrastPair("focus ring on card", Theme.FocusRing, Theme.CardBackground, 3.0);
            DarkContrastPair("focus ring on input", Theme.FocusRing, Theme.InputBackground, 3.0);

            // Иконки трея читаются на тёмной панели задач (#0E131B).
            DarkContrastPair("icon green on taskbar", Theme.AccentGreen, Theme.PageBackground, 3.0);
            DarkContrastPair("icon yellow on taskbar", Theme.AccentYellow, Theme.PageBackground, 3.0);
            DarkContrastPair("icon red on taskbar", Theme.AccentRed, Theme.PageBackground, 3.0);
            DarkContrastPair("icon blue on taskbar", Theme.AccentBlue, Theme.PageBackground, 3.0);
            DarkContrastPair("icon gray on taskbar", Theme.AccentNeutral, Theme.PageBackground, 3.0);
            // Глифы статусных иконок тёмные (#0E131B): читаются на ярких заливках лучше белого.
            DarkContrastPair("icon glyph on green", Theme.PageBackground, Theme.AccentGreen, 3.0);
            DarkContrastPair("icon glyph on yellow", Theme.PageBackground, Theme.AccentYellow, 3.0);
            DarkContrastPair("icon glyph on red", Theme.PageBackground, Theme.AccentRed, 3.0);
            DarkContrastPair("icon glyph on blue", Theme.PageBackground, Theme.AccentBlue, 3.0);
            DarkContrastPair("icon glyph on gray", Theme.PageBackground, Theme.AccentNeutral, 3.0);

            // ---------------- 3. P/Invoke: DWM и тёмный скроллбар, guard-проверки исходников.
            string appDir = Path.Combine(Path.Combine(_root, "src"), "ZapretTray");
            string uiDir = Path.Combine(appDir, "UI");
            string themeSource = File.ReadAllText(Path.Combine(uiDir, "Theme.cs"), Encoding.UTF8);
            string statusSource = File.ReadAllText(Path.Combine(uiDir, "StatusForm.cs"), Encoding.UTF8);
            string aboutSource = File.ReadAllText(Path.Combine(uiDir, "AboutForm.cs"), Encoding.UTF8);
            string firstSource = File.ReadAllText(Path.Combine(uiDir, "FirstRunDialog.cs"), Encoding.UTF8);
            string updateSource = File.ReadAllText(Path.Combine(uiDir, "UpdateDialog.cs"), Encoding.UTF8);
            Check("dark dwm attribute 20", themeSource.Contains("DwmSetWindowAttribute") &&
                themeSource.Contains("DWMWA_USE_IMMERSIVE_DARK_MODE = 20"));
            Check("dark dwm fallback 19", themeSource.Contains("DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19") &&
                themeSource.Contains("TryDwm(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, 1)"));
            Check("dark dwm colors", themeSource.Contains("DWMWA_BORDER_COLOR = 34") &&
                themeSource.Contains("DWMWA_CAPTION_COLOR = 35") && themeSource.Contains("DWMWA_TEXT_COLOR = 36"));
            Check("dark explorer theme", themeSource.Contains("\"DarkMode_Explorer\"") &&
                themeSource.Contains("SetWindowTheme("));
            Check("dark dwm in status", statusSource.Contains("Theme.ApplyDarkTitleBar(this)") &&
                statusSource.Contains("protected override void OnHandleCreated") &&
                statusSource.Contains("Theme.ApplyDarkExplorerTheme(_scroll)"));
            Check("dark dwm in dialogs", aboutSource.Contains("Theme.ApplyDarkTitleBar(this)") &&
                firstSource.Contains("Theme.ApplyDarkTitleBar(this)") &&
                updateSource.Contains("Theme.ApplyDarkTitleBar(this)") &&
                aboutSource.Contains("protected override void OnHandleCreated") &&
                firstSource.Contains("protected override void OnHandleCreated") &&
                updateSource.Contains("protected override void OnHandleCreated"));
            Check("dark combo used in status", statusSource.Contains("DarkComboBox") &&
                statusSource.IndexOf("new ComboBox()", StringComparison.Ordinal) < 0);
            Check("dark combo ownerdraw", themeSource.Contains("DrawMode = DrawMode.OwnerDrawFixed") &&
                themeSource.Contains("override void OnDrawItem") && themeSource.Contains("WndProc"));
            Check("dark inputs custom", aboutSource.Contains("DarkTextBox") && aboutSource.Contains("InputHostPanel") &&
                firstSource.Contains("DarkTextBox") && firstSource.Contains("InputHostPanel"));
            Check("dark no hardcoded light backdrops",
                aboutSource.IndexOf("248, 250, 252", StringComparison.Ordinal) < 0 &&
                aboutSource.IndexOf("Color.White", StringComparison.Ordinal) < 0 &&
                firstSource.IndexOf("Color.White", StringComparison.Ordinal) < 0 &&
                updateSource.IndexOf("Color.White", StringComparison.Ordinal) < 0 &&
                statusSource.IndexOf("Color.White", StringComparison.Ordinal) < 0);
            string confirmSource = File.ReadAllText(Path.Combine(uiDir, "ConfirmDialog.cs"), Encoding.UTF8);
            // 0.5.0: геометрия 0 px — в Theme нет ненулевых радиусов и скруглённых путей.
            Check("geometry theme corner radius zero", Theme.CornerRadius == 0 && themeSource.Contains("public const int CornerRadius = 0;"));
            Check("geometry no rounded paths in theme", !themeSource.Contains("RoundedRect") && !themeSource.Contains("AddArc") &&
                !themeSource.Contains("LogicalRadius") && !themeSource.Contains("FillPath") && !themeSource.Contains("DrawPath"));
            Check("geometry no rounded cards in dialogs", !statusSource.Contains("LogicalRadius") && !aboutSource.Contains("LogicalRadius") &&
                !firstSource.Contains("LogicalRadius") && !updateSource.Contains("LogicalRadius") && !confirmSource.Contains("LogicalRadius") &&
                !confirmSource.Contains("RoundedRect") && !confirmSource.Contains("GraphicsPath"));
            Check("geometry no rounded controls", !themeSource.Contains("RoundedEdges = true") && themeSource.Contains("RoundedEdges = false;"));
            Check("geometry buttons unified height", Theme.ButtonHeight == 32 &&
                confirmSource.Contains("Px(Theme.ButtonHeight)") && statusSource.Contains("Px(Theme.ButtonHeight)") &&
                updateSource.Contains("Px(Theme.ButtonHeight)") && firstSource.Contains("Px(Theme.ButtonHeight)") &&
                aboutSource.Contains("Px(Theme.ButtonHeight)"));
            // 0.5.0: в обеих README-схемах все углы прямые — нет rx > 0.
            string docsDir = Path.Combine(_root, "docs");
            string overviewPath = Path.Combine(docsDir, "zapret-tray-overview.svg");
            string howPath = Path.Combine(docsDir, "how-it-works.svg");
            Check("geometry svg files exist", File.Exists(overviewPath) && File.Exists(howPath));
            if (File.Exists(overviewPath) && File.Exists(howPath))
            {
                string overviewSvg = File.ReadAllText(overviewPath, Encoding.UTF8);
                string howSvg = File.ReadAllText(howPath, Encoding.UTF8);
                Regex rxAttr = new Regex("\\brx\\s*=\\s*[\"']\\s*([0-9]+(?:\\.[0-9]+)?)", RegexOptions.IgnoreCase);
                bool overviewSquare = true;
                foreach (Match m in rxAttr.Matches(overviewSvg))
                {
                    double v;
                    if (!double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) || v > 0)
                        overviewSquare = false;
                }
                bool howSquare = true;
                foreach (Match m in rxAttr.Matches(howSvg))
                {
                    double v;
                    if (!double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) || v > 0)
                        howSquare = false;
                }
                Check("geometry overview svg no rx > 0", overviewSvg.Length > 1000 && overviewSquare && overviewSvg.Contains("<svg"));
                Check("geometry how-it-works svg no rx > 0", howSvg.Length > 1000 && howSquare && howSvg.Contains("<svg"));
            }
            Check("dark checkbox styles", themeSource.Contains("public sealed class FlatCheckBox") &&
                themeSource.Contains("Theme.AccentGreen : (_hover ? Theme.FocusRing : Theme.SecondaryBorder)"));

            // Живой вызов P/Invoke не бросает исключений (поддержка зависит от ОС).
            using (Form probe = new Form())
            {
                probe.StartPosition = FormStartPosition.Manual;
                probe.Location = new Point(-32000, -32000);
                probe.Show();
                Application.DoEvents();
                bool noThrow = true;
                try
                {
                    Theme.ApplyDarkTitleBar(probe);
                    Theme.ApplyDarkTitleBar(null);
                    Theme.ApplyDarkExplorerTheme(probe);
                    Theme.ApplyDarkExplorerTheme(null);
                }
                catch (Exception)
                {
                    noThrow = false;
                }
                Check("dark dwm calls no throw", noThrow);
                probe.Close();
            }

            // ---------------- 4. Рендер кнопок, чекбокса, ComboBox.
            using (Icon appIcon = IconFactory.CreateAppIcon(32))
            {
                using (Form hostForm = new Form())
                using (CardPanel host = new CardPanel())
                {
                    hostForm.StartPosition = FormStartPosition.Manual;
                    hostForm.Location = new Point(-32000, -32000);
                    hostForm.ClientSize = new Size(420, 190);
                    hostForm.BackColor = Theme.PageBackground;
                    host.UiScale = 1.0f;
                    host.Dock = DockStyle.Fill;
                    hostForm.Controls.Add(host);

                    FlatButton primary = new FlatButton();
                    primary.StyleKind = FlatButtonStyle.Primary;
                    primary.Text = "ОК";
                    primary.AccessibleName = "ОК";
                    primary.Bounds = new Rectangle(16, 16, 160, 40);
                    FlatButton danger = new FlatButton();
                    danger.StyleKind = FlatButtonStyle.Danger;
                    danger.Text = "Закрыть";
                    danger.AccessibleName = "Закрыть";
                    danger.Bounds = new Rectangle(190, 16, 160, 40);
                    FlatButton secondary = new FlatButton();
                    secondary.Text = "Ещё";
                    secondary.AccessibleName = "Ещё";
                    secondary.Bounds = new Rectangle(16, 66, 160, 40);
                    FlatCheckBox check = new FlatCheckBox();
                    check.Text = "Автозапуск";
                    check.Checked = true;
                    check.Bounds = new Rectangle(16, 122, 200, 30);
                    FlatCheckBox uncheck = new FlatCheckBox();
                    uncheck.Text = "Без галочки";
                    uncheck.Checked = false;
                    uncheck.Bounds = new Rectangle(220, 122, 180, 30);
                    host.Controls.Add(primary);
                    host.Controls.Add(danger);
                    host.Controls.Add(secondary);
                    host.Controls.Add(check);
                    host.Controls.Add(uncheck);
                    hostForm.Show();
                    hostForm.Activate();
                    Application.DoEvents();

                    using (Bitmap bmp = DarkShot(host, host.Width, host.Height))
                    {
                        Check("dark render page backdrop", DarkNear(DarkPixel(bmp, 1, 1), Theme.PageBackground, 6),
                            DarkHex(DarkPixel(bmp, 1, 1)));
                        Color pc = DarkPixel(bmp, 16 + 18, 16 + 20);
                        Check("dark render primary fill", DarkNear(pc, Theme.PrimaryButton, 8), DarkHex(pc));
                        Color dc = DarkPixel(bmp, 190 + 18, 16 + 20);
                        Check("dark render danger fill", DarkNear(dc, Theme.DangerButton, 8), DarkHex(dc));
                        Color sc = DarkPixel(bmp, 16 + 18, 66 + 20);
                        Check("dark render secondary fill", DarkNear(sc, Theme.SecondaryButton, 8), DarkHex(sc));
                        Color cb = DarkPixel(bmp, 16 + 2 + 16, 122 + 5 + 4);
                        Check("dark render checkbox checked green", DarkNear(cb, Theme.AccentGreen, 10), DarkHex(cb));
                        Color ub = DarkPixel(bmp, 220 + 2 + 16, 122 + 5 + 4);
                        Check("dark render checkbox unchecked dark", DarkNear(ub, Theme.InputBackground, 10), DarkHex(ub));
                        // Светлая галочка видна на зелёном квадрате.
                        int whiteInBox = 0;
                        for (int yy = 122 + 4; yy < 122 + 26; yy++)
                            for (int xx = 16 + 2; xx < 16 + 24; xx++)
                            {
                                Color c = DarkPixel(bmp, xx, yy);
                                if (c.R > 225 && c.G > 225 && c.B > 225) whiteInBox++;
                            }
                        Check("dark render checkbox check mark visible", whiteInBox >= 4, "white=" + whiteInBox);
                    }

                    // Фокус-кольцо: кнопка получает фокус на активной форме и рисует синее кольцо.
                    primary.Focus();
                    Application.DoEvents();
                    bool hasFocus = primary.Focused;
                    using (Bitmap bmp = DarkShot(host, host.Width, host.Height))
                    {
                        int ring = 0;
                        for (int yy = 16; yy < 16 + 40; yy += 2)
                            for (int xx = 16; xx < 16 + 160; xx += 2)
                            {
                                Color c = DarkPixel(bmp, xx, yy);
                                if (DarkNear(c, Theme.FocusRing, 40)) ring++;
                            }
                        Check("dark focus ring visible", !hasFocus || ring >= 2, "focus=" + hasFocus + " ring=" + ring);
                    }
                    // Без фокуса кольца нет.
                    secondary.Focus();
                    Application.DoEvents();
                    using (Bitmap bmp = DarkShot(host, host.Width, host.Height))
                    {
                        int ring = 0;
                        for (int yy = 16; yy < 16 + 40; yy += 2)
                            for (int xx = 16; xx < 16 + 160; xx += 2)
                            {
                                Color c = DarkPixel(bmp, xx, yy);
                                if (DarkNear(c, Theme.FocusRing, 40)) ring++;
                            }
                        Check("dark focus ring only on focused", !secondary.Focused || ring == 0, "ring=" + ring);
                    }
                    hostForm.Close();
                }

                // ComboBox: закрытое поле рисуется тёмным, элементы — OwnerDraw.
                using (Form comboForm = new Form())
                {
                    comboForm.StartPosition = FormStartPosition.Manual;
                    comboForm.Location = new Point(-32000, -32000);
                    comboForm.ClientSize = new Size(360, 120);
                    comboForm.BackColor = Theme.CardBackground;
                    DarkComboBox combo = new DarkComboBox();
                    combo.DropDownStyle = ComboBoxStyle.DropDownList;
                    combo.Font = Theme.BodyFont;
                    combo.Bounds = new Rectangle(16, 16, 300, 30);
                    combo.Items.Add("general (ALT 2).bat");
                    combo.Items.Add("general (ALT 3).bat");
                    combo.SelectedIndex = 0;
                    comboForm.Controls.Add(combo);
                    comboForm.Show();
                    Application.DoEvents();
                    using (Bitmap direct = DarkShot(combo, combo.Width, combo.Height))
                    {
                        // Закрытое поле рисуется нашим WndProc (WM_PAINT / WM_PRINT): фон #111923, текст и шеврон.
                        Color bgRight = DarkPixel(direct, combo.Width - 40, 6);
                        Color bgBottom = DarkPixel(direct, combo.Width - 60, combo.Height - 4);
                        Color bgText = DarkPixel(direct, 70, combo.Height / 2 - 1);
                        Check("dark combo closed fill", DarkNear(bgRight, Theme.InputBackground, 8) &&
                            DarkNear(bgBottom, Theme.InputBackground, 8),
                            DarkHex(bgRight) + " / " + DarkHex(bgBottom) + " text=" + DarkHex(bgText) + " size=" + combo.Size);
                        int lightText = 0;
                        for (int yy = 4; yy < combo.Height - 4; yy++)
                            for (int xx = 10; xx < 200; xx++)
                            {
                                Color c = DarkPixel(direct, xx, yy);
                                if (c.R > 190 && c.G > 195 && c.B > 205) lightText++;
                            }
                        Check("dark combo light text", lightText >= 10, "px=" + lightText);
                        int chevron = 0;
                        for (int yy = 8; yy < combo.Height - 8; yy++)
                            for (int xx = combo.Width - 26; xx < combo.Width - 6; xx++)
                            {
                                Color c = DarkPixel(direct, xx, yy);
                                if (DarkNear(c, Theme.TextSecondary, 45)) chevron++;
                            }
                        Check("dark combo chevron drawn", chevron >= 3, "px=" + chevron);
                    }
                    // OnDrawItem: выбранный пункт — тёмный hover, текст светлый.
                    bool drew = true;
                    try
                    {
                        using (Bitmap item = new Bitmap(200, 24, PixelFormat.Format32bppArgb))
                        using (Graphics ig = Graphics.FromImage(item))
                        {
                            DrawItemEventArgs dea = new DrawItemEventArgs(ig, combo.Font, new Rectangle(0, 0, 200, 24), 0,
                                DrawItemState.Selected, Theme.InputBackground, Theme.TextPrimary);
                            MethodInfo onDraw = typeof(DarkComboBox).GetMethod("OnDrawItem", BindingFlags.Instance | BindingFlags.NonPublic);
                            onDraw.Invoke(combo, new object[] { dea });
                            Check("dark combo item selected bg", DarkNear(DarkPixel(item, 2, 2), Theme.MenuHover, 8),
                                DarkHex(DarkPixel(item, 2, 2)));
                            DrawItemEventArgs dea2 = new DrawItemEventArgs(ig, combo.Font, new Rectangle(0, 0, 200, 24), 1,
                                DrawItemState.None, Theme.InputBackground, Theme.TextPrimary);
                            onDraw.Invoke(combo, new object[] { dea2 });
                            Check("dark combo item normal bg", DarkNear(DarkPixel(item, 2, 22), Theme.InputBackground, 8),
                                DarkHex(DarkPixel(item, 2, 22)));
                        }
                    }
                    catch (Exception)
                    {
                        drew = false;
                    }
                    Check("dark combo item draws", drew);
                    Check("dark combo ownerdraw props", combo.DrawMode == DrawMode.OwnerDrawFixed &&
                        combo.BackColor == Theme.InputBackground && combo.ForeColor == Theme.TextPrimary);
                    comboForm.Close();
                }

                // ---------------- 5. Меню трея: рендерер и тёмные пиксели.
                TrayMenuRenderer renderer = new TrayMenuRenderer();
                Check("dark tray color table", renderer.ColorTable.ToolStripDropDownBackground == Theme.MenuBackground &&
                    renderer.ColorTable.MenuBorder == Theme.MenuBorder &&
                    renderer.ColorTable.MenuItemSelected == Theme.MenuHover &&
                    renderer.ColorTable.MenuItemPressedGradientBegin == Theme.MenuPressed &&
                    renderer.ColorTable.ImageMarginGradientBegin == Theme.MenuBackground &&
                    renderer.ColorTable.SeparatorDark == Theme.MenuBorder &&
                    renderer.ColorTable.CheckBackground == Theme.MenuHover);
                using (ContextMenuStrip menu = new ContextMenuStrip())
                {
                    menu.Renderer = new TrayMenuRenderer();
                    menu.BackColor = Theme.MenuBackground;
                    menu.ForeColor = Theme.TextPrimary;
                    menu.Font = Theme.Font(10f, FontStyle.Regular);
                    menu.ShowItemToolTips = true;
                    ToolStripMenuItem status = new ToolStripMenuItem("Открыть статус");
                    ToolStripMenuItem disabled = new ToolStripMenuItem("Недоступно");
                    disabled.Enabled = false;
                    ToolStripMenuItem config = new ToolStripMenuItem("Конфиг");
                    config.Checked = true;
                    config.DropDownItems.Add(new ToolStripMenuItem("general (ALT 2).bat"));
                    ToolStripMenuItem auto = new ToolStripMenuItem("Автоподбор с YouTube");
                    menu.Items.Add(status);
                    menu.Items.Add(disabled);
                    menu.Items.Add(new ToolStripSeparator());
                    menu.Items.Add(config);
                    menu.Items.Add(auto);
                    menu.Show(new Point(-30000, -30000));
                    Application.DoEvents();
                    Size menuSize = menu.Size;
                    using (Bitmap bmp = DarkShot(menu, menuSize.Width, menuSize.Height))
                    {
                        Check("dark menu size valid", menuSize.Width > 120 && menuSize.Height > 80, menuSize.ToString());
                        Color mbg = DarkPixel(bmp, menuSize.Width / 2, menuSize.Height - 4);
                        Check("dark menu background pixel", DarkNear(mbg, Theme.MenuBackground, 12), DarkHex(mbg));
                        double luma = DarkMeanLuma(bmp);
                        Check("dark menu overall dark", luma < 70, luma.ToString("0.0"));
                        // Текст пунктов светлый (есть светлые пиксели #EAF0F8-подобные).
                        int light = 0;
                        for (int yy = 0; yy < bmp.Height; yy += 2)
                            for (int xx = 0; xx < bmp.Width; xx += 2)
                            {
                                Color c = DarkPixel(bmp, xx, yy);
                                if (c.R > 190 && c.G > 200 && c.B > 210) light++;
                            }
                        Check("dark menu light text pixels", light >= 10, "light=" + light);
                    }
                    menu.Close();
                }

                // ---------------- 6. Формы: конструируются, Bind, DrawToBitmap тёмные.
                using (StatusForm form = new StatusForm(appIcon, 1.0f, 1.0f))
                {
                    form.StartPosition = FormStartPosition.Manual;
                    form.Location = new Point(-32000, -32000);
                    form.ClientSize = new Size(720, 620);
                    form.Show();
                    AppState s = UiState();
                    s.Updates = FakeUpdateCheckService.UpToDate();
                    StatusEvaluator.Evaluate(s);
                    form.Bind(s);
                    Application.DoEvents();
                    using (Bitmap bmp = DarkShot(form, form.Width, form.Height))
                    {
                        double luma = DarkMeanLuma(bmp);
                        Check("dark status form mean dark", luma > 0 && luma < 75, luma.ToString("0.0"));
                        int pagePx = DarkCountClose(bmp, Theme.PageBackground, 10);
                        int cardPx = DarkCountClose(bmp, Theme.CardBackground, 10);
                        Check("dark status form has page and cards", pagePx > 200 && cardPx > 200,
                            "page=" + pagePx + " card=" + cardPx);
                        Color bannerPx = DarkPixel(bmp, form.Width / 2, 60);
                        Check("dark status form banner region not white", bannerPx.R < 120 && bannerPx.G < 160 && bannerPx.B < 140,
                            DarkHex(bannerPx));
                        Check("dark status form flat background", form.BackColor == Theme.PageBackground);
                    }
                    form.Close();
                }

                using (AboutForm about = new AboutForm(AppInfo.Version, new EmbeddedAssets(), 1.0f))
                {
                    about.StartPosition = FormStartPosition.Manual;
                    about.Location = new Point(-32000, -32000);
                    about.Show();
                    Application.DoEvents();
                    using (Bitmap bmp = DarkShot(about, about.Width, about.Height))
                    {
                        double luma = DarkMeanLuma(bmp);
                        Check("dark about form mean dark", luma > 0 && luma < 85, luma.ToString("0.0"));
                        Check("dark about form bg", about.BackColor == Theme.PageBackground);
                    }
                    about.Close();
                }

                using (FirstRunDialog first = new FirstRunDialog("C:\\Flowseal", true, false,
                    delegate (string p) { return null; }, appIcon, 1.0f))
                {
                    first.StartPosition = FormStartPosition.Manual;
                    first.Location = new Point(-32000, -32000);
                    first.Show();
                    Application.DoEvents();
                    using (Bitmap bmp = DarkShot(first, first.Width, first.Height))
                    {
                        double luma = DarkMeanLuma(bmp);
                        Check("dark first run form mean dark", luma > 0 && luma < 95, luma.ToString("0.0"));
                        Check("dark first run path field dark", first.PathBox.BackColor == Theme.InputBackground &&
                            first.PathBox.ForeColor == Theme.TextPrimary);
                    }
                    first.Close();
                }

                using (UpdateDialog dlg = new UpdateDialog(appIcon, "Заголовок", "Вопрос?", "1.0", "2.0", "file.zip", "1,0 МБ",
                    "https://example.test/", "sha256:abc", "План действий", 1.0f))
                {
                    dlg.StartPosition = FormStartPosition.Manual;
                    dlg.Location = new Point(-32000, -32000);
                    dlg.Show();
                    Application.DoEvents();
                    using (Bitmap bmp = DarkShot(dlg, dlg.Width, dlg.Height))
                    {
                        double luma = DarkMeanLuma(bmp);
                        Check("dark update dialog mean dark", luma > 0 && luma < 85, luma.ToString("0.0"));
                        Check("dark update dialog no is default", dlg.AcceptButton == dlg.NoButton &&
                            dlg.CancelButton == dlg.NoButton && dlg.YesButton.StyleKind == FlatButtonStyle.Secondary);
                    }
                    dlg.Close();
                }

                // ---------------- 7. Иконки трея: палитровые цвета и светлая обводка для тёмной панели задач.
                foreach (TrayIconKind kind in new TrayIconKind[]
                {
                    TrayIconKind.Running, TrayIconKind.DiscordFailed, TrayIconKind.Conflict, TrayIconKind.Off,
                    TrayIconKind.Busy, TrayIconKind.NotConfigured, TrayIconKind.EngineError,
                    TrayIconKind.VpnDefault, TrayIconKind.NotChecked, TrayIconKind.YoutubeWarning
                })
                {
                    using (Bitmap bmp = IconFactory.CreateStatusBitmap(kind, 32))
                    {
                        int lightRing = 0;
                        int opaque = 0;
                        for (int yy = 0; yy < bmp.Height; yy++)
                            for (int xx = 0; xx < bmp.Width; xx++)
                            {
                                Color c = bmp.GetPixel(xx, yy);
                                if (c.A < 150) continue;
                                opaque++;
                                if (c.R > 170 && c.G > 180 && c.B > 190) lightRing++;
                            }
                        Check("dark icon outline " + kind, opaque > 100 && lightRing >= 8,
                            "opaque=" + opaque + " light=" + lightRing);
                    }
                }
                using (Bitmap running = IconFactory.CreateStatusBitmap(TrayIconKind.Running, 32))
                {
                    // 0.5.0: зелёный #36CC86 — цвет точки-индикатора в правом нижнем углу; щит остаётся нейтральным.
                    PointF center = IconFactory.IndicatorCenter(32);
                    float rad = IconFactory.IndicatorRadius(32);
                    bool greenFill = false;
                    for (int yy = (int)(center.Y - rad * 0.6f); yy <= (int)(center.Y + rad * 0.6f); yy++)
                        for (int xx = (int)(center.X - rad * 0.6f); xx <= (int)(center.X + rad * 0.6f); xx++)
                        {
                            Color c = running.GetPixel(xx, yy);
                            if (DarkNear(c, Theme.AccentGreen, 28)) greenFill = true;
                        }
                    Check("dark icon green palette", greenFill && IconFactory.IndicatorColor(TrayIconKind.Running).ToArgb() == Theme.AccentGreen.ToArgb());
                }
                using (Icon ico = IconFactory.CreateStatusIcon(TrayIconKind.Running, 16))
                {
                    Check("dark icon 16 constructs", ico != null && ico.Width == 16 && ico.Height == 16);
                }
            }
        }
    }
}
