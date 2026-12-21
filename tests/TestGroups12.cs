using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Xml;
using ZapretTray.Core;
using ZapretTray.UI;

namespace ZapretTray.Tests
{
    internal static partial class TestMain
    {
        // ================================================================ 0.6.5: зелёный ASCII-енот везде

        private static string SvgEscapeAscii(string line)
        {
            return line.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        }

        private static bool IsAsciiSymmetricalRow(string s, int from, int to)
        {
            if (s == null || s.Length != 64) return false;
            for (int i = from; i <= to; i++)
                if (s[i] != s[63 - i]) return false;
            return true;
        }

        private static void TestBugfix065(string tmp)
        {
            string[] art = RaccoonArt.AsciiArtLines;

            // ---------- ASCII-арт: 30x64, рот ровный и симметричный (строки 19-24).
            Check("065 ascii dimensions", art.Length == 30 && RaccoonArt.AsciiColumns == 64 && RaccoonArt.AsciiRows == 30);
            bool allWidth = true;
            for (int i = 0; i < art.Length; i++)
                if (art[i] == null || art[i].Length != 64) allWidth = false;
            Check("065 ascii each line 64 chars", allWidth);
            bool mouthSym = true;
            for (int r = 19; r <= 24; r++)
                if (!IsAsciiSymmetricalRow(art[r], 18, 45)) mouthSym = false;
            Check("065 ascii mouth rows symmetrical", mouthSym, art.Length > 24 ? art[21] + " | " + art[22] + " | " + art[23] : "");
            // Ровный рот: по центру (колонки 31/32) симметричный стык "--" в строках 21-23, без перекоса справа.
            Check("065 ascii mouth even seam", art[21].Contains("@@@@@@@@#--#@@@@@@@@") &&
                art[22].Contains("#%#*--*#%#") &&
                art[23].Contains("#*#%@@%#*#") && !art[23].Contains("+=-+") &&
                art[21][31] == '-' && art[21][32] == '-' && art[22][31] == '-' && art[22][32] == '-' &&
                art[23][31] == '@' && art[23][32] == '@',
                art[21] + " | " + art[22] + " | " + art[23]);
            string[] original = File.Exists(@"C:\VS\BGAssistant\outbox\zapret-tray-raccoon-ascii-green.txt")
                ? File.ReadAllLines(@"C:\VS\BGAssistant\outbox\zapret-tray-raccoon-ascii-green.txt", Encoding.UTF8) : null;
            if (original != null && original.Length == 30 && allWidth)
            {
                bool onlyMouthChanged = true;
                for (int i = 0; i < 30; i++)
                    if (i < 19 || i > 24)
                        if (original[i] != art[i]) onlyMouthChanged = false;
                Check("065 ascii changes only mouth rows", onlyMouthChanged);
            }

            // ---------- Логотип SVG: 64x30, Consolas/Cascadia Mono/monospace, #36CC86 на #121821.
            string docsDir = Path.Combine(_root, "docs");
            string logoSvgPath = Path.Combine(docsDir, "zapret-tray-logo.svg");
            Check("065 logo svg exists", File.Exists(logoSvgPath));
            string logoSvg = File.Exists(logoSvgPath) ? File.ReadAllText(logoSvgPath, Encoding.UTF8) : "";
            bool logoXmlOk = false;
            int logoTexts = 0;
            bool logoLinesMatch = false;
            if (logoSvg.Length > 0)
            {
                try
                {
                    XmlDocument doc = new XmlDocument();
                    doc.LoadXml(logoSvg);
                    XmlNodeList nodes = doc.GetElementsByTagName("text");
                    logoTexts = nodes.Count;
                    logoXmlOk = doc.DocumentElement != null && doc.DocumentElement.Name == "svg";
                    logoLinesMatch = logoTexts == 30;
                    if (logoLinesMatch)
                    {
                        for (int i = 0; i < 30; i++)
                        {
                            string expected = SvgEscapeAscii(art[i]);
                            string got = nodes[i].InnerText ?? "";
                            if (got != expected) { logoLinesMatch = false; break; }
                        }
                    }
                }
                catch (Exception) { logoXmlOk = false; }
            }
            Check("065 logo svg valid xml 30 lines", logoXmlOk && logoTexts == 30, "texts=" + logoTexts);
            Check("065 logo svg lines match corrected ascii", logoLinesMatch);
            Check("065 logo svg colors and font", logoSvg.Contains("#121821") && logoSvg.Contains("#36CC86") &&
                logoSvg.Contains("Consolas") && logoSvg.Contains("Cascadia Mono") && logoSvg.Contains("monospace") &&
                logoSvg.Contains("64") && (logoSvg.Contains("30") || logoSvg.Contains("430")));
            Check("065 logo svg straight corners", !logoSvg.Contains("rx=\"") && !logoSvg.Contains("ry=\"") && !logoSvg.Contains("rounded"));

            // ---------- Обзорная схема: вместо щита с молнией — мини-ASCII енот на тёмной подложке.
            string overviewPath = Path.Combine(docsDir, "zapret-tray-overview.svg");
            string overview = File.Exists(overviewPath) ? File.ReadAllText(overviewPath, Encoding.UTF8) : "";
            bool overviewXmlOk = false;
            try
            {
                XmlDocument ov = new XmlDocument();
                ov.LoadXml(overview);
                overviewXmlOk = ov.DocumentElement != null && ov.DocumentElement.Name == "svg";
            }
            catch (Exception) { overviewXmlOk = false; }
            Check("065 overview svg valid and not broken", overviewXmlOk && overview.Contains("fix-discord-media") &&
                overview.Contains("Flowseal") && overview.Length > 10000, "len=" + overview.Length);
            Check("065 overview svg no shield lightning", !overview.Contains("молни") && !overview.Contains("M54 6") &&
                !overview.Contains("щит"));
            Check("065 overview svg ascii tray raccoon", overview.Contains("иконка в трее") &&
                overview.Contains("fill=\"#121821\"") && overview.Contains("fill=\"#36CC86\"") && overview.Contains("ASCII-енот"));

            // ---------- README: логотип под заголовком, упоминание ASCII-енота, версия 0.6.5.
            string readme = File.ReadAllText(Path.Combine(_root, "README.md"), Encoding.UTF8);
            Match logoImg = Regex.Match(readme, "<img[^>]*docs/zapret-tray-logo\\.svg[^>]*>", RegexOptions.IgnoreCase);
            bool readmeLogo = logoImg.Success && Regex.IsMatch(logoImg.Value, "width\\s*=\\s*[\"']?(3[6-9][0-9]|4[0-2][0-9])", RegexOptions.IgnoreCase);
            if (!readmeLogo)
            {
                Match altImg = Regex.Match(readme, "!\\[[^\\]]*\\]\\(docs/zapret-tray-logo\\.svg\\)", RegexOptions.IgnoreCase);
                readmeLogo = altImg.Success;
            }
            Check("065 readme logo image width 360-420", readmeLogo, logoImg.Value);
            Check("065 readme mentions green ascii raccoon", readme.Contains("ASCII-енот") && readme.Contains("зелёный ASCII-енот"));
            Check("065 readme overview kept", readme.Contains("docs/zapret-tray-overview.svg"));
            Check("065 readme version 065", readme.Contains("**Статус:** 0.6.5") && readme.Contains("Ручной чек-лист 0.6.5") &&
                readme.Contains("версия 0.6.5"));
            Check("065 readme old shield text removed", !readme.Contains("щит с молнией") && !readme.Contains("точка-индикатор иконки трея") &&
                !readme.Contains("сам щит-логотип"));
            Check("065 readme tray section ascii raccoon", readme.Contains("Иконки трея") &&
                readme.Contains("#121821") && readme.Contains("цветом статуса"));

            // ---------- CHANGELOG и история.
            string changelog = File.ReadAllText(Path.Combine(_root, "CHANGELOG.md"), Encoding.UTF8);
            Check("065 changelog has 0.6.5", changelog.Contains("## [0.6.5]") && changelog.Contains("ASCII-енот") &&
                changelog.Contains("app.ico"));
            string historyPath = Path.Combine(Path.Combine(docsDir, "history"), "0.6.5.md");
            Check("065 history 0.6.5 exists", File.Exists(historyPath) &&
                File.ReadAllText(historyPath, Encoding.UTF8).Contains("0.6.5"));
            string historyReadme = File.ReadAllText(Path.Combine(Path.Combine(docsDir, "history"), "README.md"), Encoding.UTF8);
            Check("065 history readme links 0.6.5", historyReadme.Contains("[0.6.5](0.6.5.md)") &&
                historyReadme.IndexOf("0.6.5", StringComparison.Ordinal) < historyReadme.IndexOf("0.6.4", StringComparison.Ordinal));

            // ---------- app.ico: 8 PNG-кадров 16..256 — зелёный ASCII-енот на #121821 (без вектора и без статуса).
            byte[] ico = new EmbeddedAssets().Read(EngineInfo.AppIconResourceName);
            int[] expectedSizes = new int[] { 16, 20, 24, 32, 48, 64, 128, 256 };
            int bgArgb = Color.FromArgb(255, 0x12, 0x18, 0x21).ToArgb();
            int greenArgb = Color.FromArgb(255, 0x36, 0xCC, 0x86).ToArgb();
            bool framesOk = true;
            bool framesMatch = true;
            bool framesOpaqueBg = true;
            bool framesHaveGreen = true;
            foreach (int size in expectedSizes)
            {
                using (Bitmap frame = LoadIcoPngFrame(ico, size))
                using (Bitmap expected = IconFactory.CreateAppBitmap(size))
                {
                    if (frame == null || frame.Width != size || frame.Height != size)
                    {
                        framesOk = false;
                        continue;
                    }
                    if (frame.GetPixel(0, 0).ToArgb() != bgArgb || frame.GetPixel(size - 1, size - 1).ToArgb() != bgArgb)
                        framesOpaqueBg = false;
                    int green = 0;
                    for (int yy = 0; yy < size; yy++)
                    {
                        for (int xx = 0; xx < size; xx++)
                        {
                            Color fc = frame.GetPixel(xx, yy);
                            if (fc.A != 255) framesOpaqueBg = false;
                            if (fc.ToArgb() == greenArgb) green++;
                            if (fc.ToArgb() != expected.GetPixel(xx, yy).ToArgb()) framesMatch = false;
                        }
                    }
                    if (green < Math.Max(3, size / 8)) framesHaveGreen = false;
                }
            }
            Check("065 app.ico 8 png frames decode", framesOk);
            Check("065 app.ico frames equal green ascii raccoon", framesMatch);
            Check("065 app.ico opaque dark backing and green ink", framesOpaqueBg && framesHaveGreen);

            // ---------- Иконки трея 16/32: один и тот же ASCII-енот, статус — только цвет.
            foreach (int size in new int[] { 16, 20, 24, 32 })
            {
                using (Bitmap running = IconFactory.CreateStatusBitmap(TrayIconKind.Running, size))
                {
                    int ink = 0;
                    bool opaque = true;
                    for (int yy = 0; yy < size; yy++)
                        for (int xx = 0; xx < size; xx++)
                        {
                            Color c = running.GetPixel(xx, yy);
                            if (c.A != 255) opaque = false;
                            if (c.ToArgb() != bgArgb) ink++;
                        }
                    Check("065 tray raccoon ink " + size, opaque && ink >= (size == 16 ? 24 : 60) &&
                        running.GetPixel(0, 0).ToArgb() == bgArgb, "ink=" + ink);
                }
            }
            // Пиксельные цвета енота в 32 px: ровно палитра статусов, без других фигур/точек.
            using (Bitmap running = IconFactory.CreateStatusBitmap(TrayIconKind.Running, 32))
            {
                int exactGreen = 0;
                for (int yy = 0; yy < 32; yy++)
                    for (int xx = 0; xx < 32; xx++)
                        if (running.GetPixel(xx, yy).ToArgb() == greenArgb) exactGreen++;
                Check("065 tray running uses logo green #36CC86", exactGreen >= 40, "exactGreen=" + exactGreen);
            }
            using (Bitmap red = IconFactory.CreateStatusBitmap(TrayIconKind.Off, 32))
            using (Bitmap yellow = IconFactory.CreateStatusBitmap(TrayIconKind.VpnDefault, 32))
            using (Bitmap blue = IconFactory.CreateStatusBitmap(TrayIconKind.Busy, 32))
            using (Bitmap gray = IconFactory.CreateStatusBitmap(TrayIconKind.NotConfigured, 32))
            {
                Check("065 tray status colors", DarkNear(InkPixel(red), Theme.AccentRed, 24) &&
                    DarkNear(InkPixel(yellow), Theme.AccentYellow, 24) &&
                    DarkNear(InkPixel(blue), Theme.AccentBlue, 24) &&
                    DarkNear(InkPixel(gray), Color.FromArgb(0xC6, 0xD0, 0xDD), 24));
            }

            // ---------- Окно «О программе»: логотип-панель (#36CC86 на #121821, прямые углы) и иконка в заголовке.
            using (AboutForm about = new AboutForm(AppInfo.Version, new EmbeddedAssets(), 1.0f))
            {
                Check("065 about has app icon in title", about.ShowIcon && about.Icon != null && about.Text == Strings.AboutTitle);
                about.StartPosition = FormStartPosition.Manual;
                about.Location = new Point(-3000, -3000);
                about.Show();
                Application.DoEvents();
                AsciiLogoPanel panel = FindControl<AsciiLogoPanel>(about);
                Check("065 about logo panel exists", panel != null && panel.Width >= 200 && panel.Height >= 180,
                    panel == null ? "null" : panel.Bounds.ToString());
                if (panel != null)
                {
                    using (Bitmap bmp = new Bitmap(panel.Width, panel.Height, PixelFormat.Format32bppArgb))
                    {
                        panel.DrawToBitmap(bmp, new Rectangle(0, 0, panel.Width, panel.Height));
                        Color corner = bmp.GetPixel(0, 0);
                        Color inside = bmp.GetPixel(2, 2);
                        Color inner = bmp.GetPixel(panel.Width / 2, panel.Height / 2);
                        int green = 0;
                        int darkBg = 0;
                        for (int yy = 1; yy < panel.Height - 1; yy++)
                            for (int xx = 1; xx < panel.Width - 1; xx++)
                            {
                                Color c = bmp.GetPixel(xx, yy);
                                // Антиалиасинг ASCII-текста: любой пиксель, заметно зеленее подложки.
                                if (c.G > c.R + 30 && c.G > c.B + 10) green++;
                                if (c.ToArgb() == RaccoonArt.TrayBackColor.ToArgb()) darkBg++;
                            }
                        Check("065 about logo panel pixels", corner.ToArgb() == RaccoonArt.LogoBorderColor.ToArgb() &&
                            inside.ToArgb() == RaccoonArt.TrayBackColor.ToArgb() && green >= 2000 && darkBg >= 1000,
                            "corner=" + corner + " inside=" + inside + " green=" + green + " bg=" + darkBg + " center=" + inner);
                    }
                }
                string aboutSource = File.ReadAllText(Path.Combine(Path.Combine(Path.Combine(_root, "src"), "ZapretTray"), "UI", "AboutForm.cs"), Encoding.UTF8);
                Check("065 about logo straight corners no rounding", aboutSource.Contains("class AsciiLogoPanel") &&
                    aboutSource.Contains("RaccoonArt.DrawAsciiLogo") && !aboutSource.Contains("RoundedRect") &&
                    !aboutSource.Contains("AddArc") && !aboutSource.Contains("Region"));
                about.Close();
            }

            // ---------- Исходники: ASCII-енот везде, вектора и старого щита нет.
            string appDir = Path.Combine(Path.Combine(_root, "src"), "ZapretTray");
            string iconSource = File.ReadAllText(Path.Combine(Path.Combine(appDir, "UI"), "IconFactory.cs"), Encoding.UTF8);
            string artSource = File.ReadAllText(Path.Combine(Path.Combine(appDir, "UI"), "RaccoonArt.cs"), Encoding.UTF8);
            Check("065 icon factory ascii only", iconSource.Contains("GetAsciiMask") && iconSource.Contains("TrayBackColor") &&
                !iconSource.Contains("IndicatorCenter") && !iconSource.Contains("IndicatorRadius") &&
                !iconSource.Contains("DrawVectorRaccoon") && !iconSource.Contains("щит") && !iconSource.Contains("молни"));
            Check("065 raccoon art no vector leftover", !artSource.Contains("DrawVectorRaccoon") &&
                !artSource.Contains("GraphicsPath") && artSource.Contains("DrawAsciiLogo") && artSource.Contains("GetAsciiMask"));
            string runTests = File.ReadAllText(Path.Combine(_root, "tests", "run-tests.ps1"), Encoding.UTF8);
            Check("065 tests compile RaccoonArt", runTests.Contains("'RaccoonArt.cs'"));
        }

        private static T FindControl<T>(Control parent) where T : Control
        {
            if (parent == null) return null;
            for (int i = 0; i < parent.Controls.Count; i++)
            {
                Control c = parent.Controls[i];
                T found = c as T;
                if (found != null) return found;
                found = FindControl<T>(c);
                if (found != null) return found;
            }
            return null;
        }
    }
}
