using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using ZapretTray.Core;
using ZapretTray.UI;

namespace ZapretTray.Tests
{
    internal static partial class TestMain
    {
        // ================================================================ 0.6.7: логотип-ASCII-енот без растяжки символов

        private static void TestBugfix067(string tmp)
        {
            string[] art = RaccoonArt.AsciiArtLines;
            string docsDir = Path.Combine(_root, "docs");
            string logoPath = Path.Combine(docsDir, "zapret-tray-logo.svg");
            string svg = File.ReadAllText(logoPath, Encoding.UTF8);
            string readme = File.ReadAllText(Path.Combine(_root, "README.md"), Encoding.UTF8);

            // ---------- Версия 0.6.7.
            Eq("067 app version", "1.2.2", AppInfo.Version);
            string appDir = Path.Combine(Path.Combine(_root, "src"), "ZapretTray");
            string manifest = File.ReadAllText(Path.Combine(appDir, "app.manifest"), Encoding.UTF8);
            string program = File.ReadAllText(Path.Combine(appDir, "Program.cs"), Encoding.UTF8);
            Check("067 manifest version", manifest.Contains("version=\"1.2.2.0\""));
            Check("067 program version", program.Contains("AssemblyVersion(\"1.2.2.0\")") &&
                program.Contains("AssemblyFileVersion(\"1.2.2.0\")") &&
                program.Contains("AssemblyInformationalVersion(\"1.2.2\")"), program);

            // ---------- SVG: никаких textLength/lengthAdjust, натуральный шаг моноширинного шрифта.
            Check("067 logo svg no textLength", svg.IndexOf("textLength", StringComparison.OrdinalIgnoreCase) < 0);
            Check("067 logo svg no lengthAdjust", svg.IndexOf("lengthAdjust", StringComparison.OrdinalIgnoreCase) < 0);
            XmlDocument doc = new XmlDocument();
            doc.LoadXml(svg);
            XmlElement root = doc.DocumentElement;
            int w = 0, h = 0;
            int.TryParse(root.GetAttribute("width"), out w);
            int.TryParse(root.GetAttribute("height"), out h);
            Check("067 logo svg viewBox 640-660 x 480-520", w >= 640 && w <= 660 && h >= 480 && h <= 520 &&
                root.GetAttribute("viewBox") == "0 0 " + w + " " + h, "w=" + w + " h=" + h + " viewBox=" + root.GetAttribute("viewBox"));

            double fontSize = 0, x0 = -1;
            bool groupOk = false;
            XmlNodeList groups = doc.GetElementsByTagName("g");
            for (int i = 0; i < groups.Count; i++)
            {
                XmlElement g = groups[i] as XmlElement;
                if (g == null || !g.HasAttribute("font-family")) continue;
                double.TryParse(g.GetAttribute("font-size"), NumberStyles.Float, CultureInfo.InvariantCulture, out fontSize);
                string family = g.GetAttribute("font-family");
                groupOk = fontSize >= 16.0 && fontSize <= 17.0 &&
                    g.GetAttribute("font-weight") == "700" &&
                    g.GetAttribute("letter-spacing") == "0" &&
                    g.GetAttribute("fill") == "#36CC86" &&
                    family.Contains("Consolas") && family.Contains("Cascadia Mono") &&
                    family.Contains("Courier New") && family.Contains("monospace");
                break;
            }
            Check("067 logo svg compact natural font", groupOk, "font-size=" + fontSize.ToString(CultureInfo.InvariantCulture));

            XmlNodeList texts = doc.GetElementsByTagName("text");
            bool noStretchAttrs = texts.Count == 30;
            bool sameX = texts.Count == 30;
            bool stepOk = texts.Count == 30;
            bool preserveOk = texts.Count == 30;
            bool linesOk = texts.Count == 30;
            double prevY = 0, lastY = 0;
            for (int i = 0; i < texts.Count; i++)
            {
                XmlElement el = texts[i] as XmlElement;
                if (el == null) { noStretchAttrs = false; continue; }
                if (el.HasAttribute("textLength") || el.HasAttribute("lengthAdjust") || el.HasAttribute("dx") || el.HasAttribute("letter-spacing"))
                    noStretchAttrs = false;
                double y = 0, x = 0;
                double.TryParse(el.GetAttribute("y"), NumberStyles.Float, CultureInfo.InvariantCulture, out y);
                double.TryParse(el.GetAttribute("x"), NumberStyles.Float, CultureInfo.InvariantCulture, out x);
                if (i == 0) x0 = x;
                if (Math.Abs(x - x0) > 0.001) sameX = false;
                if (i > 0)
                {
                    double dy = y - prevY;
                    if (dy < 14.0 || dy > 15.0) stepOk = false;
                }
                prevY = y;
                lastY = y;
                if (el.GetAttribute("xml:space") != "preserve" &&
                    el.GetAttribute("style").IndexOf("white-space", StringComparison.OrdinalIgnoreCase) < 0)
                    preserveOk = false;
                string inner = (el.InnerText ?? "").Replace("\u00A0", " ");
                if (i < art.Length && inner != SvgEscapeAscii(art[i])) linesOk = false;
            }
            Check("067 logo svg 30 text lines", texts.Count == 30);
            Check("067 logo svg no stretch attrs on texts", noStretchAttrs);
            Check("067 logo svg same x all lines", sameX, "x0=" + x0.ToString(CultureInfo.InvariantCulture));
            Check("067 logo svg line step 14-15", stepOk);
            Check("067 logo svg leading spaces preserved", preserveOk);
            Check("067 logo svg 30 lines equal art", linesOk);

            // Поля по 20-25 px при натуральной ширине строки 64 * 0.55 em (Consolas).
            double naturalWidth = 64.0 * 0.55 * fontSize;
            double padLeft = x0;
            double padRight = w - (x0 + naturalWidth);
            Check("067 logo svg natural width padding 20-25", fontSize >= 16.0 && padLeft >= 20.0 && padLeft <= 25.0 &&
                padRight >= 20.0 && padRight <= 25.0 && (lastY + fontSize * 0.25) <= h - 15.0,
                "font=" + fontSize.ToString(CultureInfo.InvariantCulture) + " left=" + padLeft.ToString("0.0", CultureInfo.InvariantCulture) +
                " right=" + padRight.ToString("0.0", CultureInfo.InvariantCulture) + " lastY=" + lastY.ToString(CultureInfo.InvariantCulture));
            Check("067 logo svg colors and border", svg.Contains("fill=\"#121821\"") && svg.Contains("stroke=\"#283445\"") &&
                svg.Contains("fill=\"#36CC86\"") && !svg.Contains("rx=") && !svg.Contains("ry="));

            // ---------- README (компактный с 1.2.0) и docs/: лого 640, версия, честное описание скриншотов.
            string featuresDoc = File.ReadAllText(Path.Combine(docsDir, "features.md"), Encoding.UTF8);
            string checklistsDoc = File.ReadAllText(Path.Combine(docsDir, "checklists.md"), Encoding.UTF8);
            string screenshotsDoc = File.ReadAllText(Path.Combine(docsDir, "screenshots.md"), Encoding.UTF8);
            Match logoImg = Regex.Match(readme, "<img[^>]*docs/zapret-tray-logo\\.svg[^>]*>", RegexOptions.IgnoreCase);
            int imgW = 0;
            if (logoImg.Success)
            {
                Match wm = Regex.Match(logoImg.Value, "width\\s*=\\s*[\"']?(\\d+)", RegexOptions.IgnoreCase);
                if (wm.Success) int.TryParse(wm.Groups[1].Value, out imgW);
            }
            Check("067 readme logo removed in 068", !logoImg.Success && readme.Contains("docs/zapret-tray-overview.svg"), logoImg.Value + " w=" + imgW);
            Check("067 readme version 100", readme.Contains("**1.1.0**") && readme.Contains("e27918f") &&
                featuresDoc.Contains("**Статус:** 1.2.2") && featuresDoc.Contains("версия 1.2.2") &&
                checklistsDoc.Contains("Ручной чек-лист 1.2.1") && checklistsDoc.Contains("Ручной чек-лист 1.2.0") &&
                checklistsDoc.Contains("Ручной чек-лист 1.1.0") &&
                featuresDoc.Contains("#121821"));
            string ss = screenshotsDoc;
            Check("067 readme screenshots current 068", ss.Length > 500 && ss.Contains("0.6.8") &&
                ss.Contains("about-100.png") && ss.Contains("about-150.png") &&
                ss.Contains("39") && !ss.Contains("0.6.2") && !ss.Contains("0.6.5") && !ss.Contains("0.6.6") && !ss.Contains("0.6.7") && !ss.Contains("прежн") && !ss.Contains("щит"));

            // ---------- «О программе»: ширина строки измеряется по натуральному шагу шрифта, без растяжки.
            string artSource = File.ReadAllText(Path.Combine(Path.Combine(appDir, "UI"), "RaccoonArt.cs"), Encoding.UTF8);
            int logoIdx = artSource.IndexOf("public static void DrawAsciiLogo", StringComparison.Ordinal);
            int artIdx = artSource.IndexOf("public static void DrawAsciiArt", StringComparison.Ordinal);
            int measureIdx = artSource.IndexOf("MeasureNaturalLineWidth", StringComparison.Ordinal);
            Check("067 raccoon draws natural step measured", logoIdx >= 0 && artIdx > logoIdx && measureIdx > artIdx &&
                artSource.Contains("MeasureString") && artSource.Contains("DrawString(AsciiLines[i], font, brush, x, y + i * step, sf)") &&
                !artSource.Contains("textLength") && !artSource.Contains("lengthAdjust") && !artSource.Contains("GlyphScale"));
            string aboutSource = File.ReadAllText(Path.Combine(Path.Combine(appDir, "UI"), "AboutForm.cs"), Encoding.UTF8);
            Check("067 about panel draws ascii logo directly", aboutSource.Contains("RaccoonArt.DrawAsciiLogo") &&
                !aboutSource.Contains("DrawImage") && !aboutSource.Contains("textLength") && !aboutSource.Contains("Stretch"));

            // ---------- Переснятые about-100/about-150: версия 0.6.7, плотный логотип по центру панели.
            Check("067 about 100 screenshot dense centered logo", AboutShotOk(Path.Combine(Path.Combine(docsDir, "screenshots"), "about-100.png"), 776, 739, 3000));
            Check("067 about 150 screenshot dense centered logo", AboutShotOk(Path.Combine(Path.Combine(docsDir, "screenshots"), "about-150.png"), 1156, 1089, 8000));

            // ---------- CHANGELOG и история 0.6.7.
            string changelog = File.ReadAllText(Path.Combine(_root, "CHANGELOG.md"), Encoding.UTF8);
            Check("067 changelog has 0.6.7", changelog.Contains("## [0.6.7]") && changelog.Contains("textLength") &&
                changelog.Contains("## [0.6.6]"));
            string histPath = Path.Combine(Path.Combine(docsDir, "history"), "0.6.7.md");
            string histText = File.Exists(histPath) ? File.ReadAllText(histPath, Encoding.UTF8) : "";
            Check("067 history 0.6.7 exists", File.Exists(histPath) && histText.Contains("0.6.7") && histText.Contains("textLength"));
            string histReadme = File.ReadAllText(Path.Combine(Path.Combine(docsDir, "history"), "README.md"), Encoding.UTF8);
            Check("067 history readme links 0.6.7 above 0.6.6", histReadme.Contains("[0.6.7](0.6.7.md)") &&
                histReadme.IndexOf("[0.6.7]", StringComparison.Ordinal) < histReadme.IndexOf("[0.6.6]", StringComparison.Ordinal));
        }

        private static bool AboutShotOk(string path, int expectedW, int expectedH, int minGreen)
        {
            if (!File.Exists(path)) return false;
            using (Bitmap bmp = new Bitmap(path))
            {
                if (bmp.Width != expectedW || bmp.Height != expectedH) return false;
                int argbBg = Color.FromArgb(255, 0x12, 0x18, 0x21).ToArgb();
                int titleGreen = 0;
                int limX = Math.Min(bmp.Width, 72), limY = Math.Min(bmp.Height, 48);
                for (int yy = 0; yy < limY; yy++)
                    for (int xx = 0; xx < limX; xx++)
                    {
                        Color c = bmp.GetPixel(xx, yy);
                        if (c.G > c.R + 18 && c.G > c.B + 4 && c.G > 50) titleGreen++;
                    }
                if (titleGreen < 20) return false;

                // Панель логотипа — правый верхний угол: подложка #121821 (не фон карточки), ищем её bbox.
                int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1, bgCount = 0;
                int sx = bmp.Width / 2, syMax = bmp.Height / 2 + 60;
                for (int yy = 40; yy < syMax && yy < bmp.Height; yy++)
                    for (int xx = sx; xx < bmp.Width; xx++)
                        if (bmp.GetPixel(xx, yy).ToArgb() == argbBg)
                        {
                            bgCount++;
                            if (xx < minX) minX = xx;
                            if (xx > maxX) maxX = xx;
                            if (yy < minY) minY = yy;
                            if (yy > maxY) maxY = yy;
                        }
                if (bgCount < 20000 || maxX < 0) return false;

                int gMinX = int.MaxValue, gMaxX = -1, gMinY = int.MaxValue, gMaxY = -1, green = 0;
                for (int yy = minY; yy <= maxY; yy++)
                    for (int xx = minX; xx <= maxX; xx++)
                    {
                        Color c = bmp.GetPixel(xx, yy);
                        if (c.G > c.R + 30 && c.G > c.B + 10 && c.G > 60)
                        {
                            green++;
                            if (xx < gMinX) gMinX = xx;
                            if (xx > gMaxX) gMaxX = xx;
                            if (yy < gMinY) gMinY = yy;
                            if (yy > gMaxY) gMaxY = yy;
                        }
                    }
                if (green < minGreen || gMaxX < 0) return false;
                // Натуральный шаг и центрирование по измеренной ширине: центр енота совпадает с центром панели.
                double panelCx = (minX + maxX) / 2.0, inkCx = (gMinX + gMaxX) / 2.0;
                double panelCy = (minY + maxY) / 2.0, inkCy = (gMinY + gMaxY) / 2.0;
                return Math.Abs(panelCx - inkCx) <= 3.0 && Math.Abs(panelCy - inkCy) <= 5.0;
            }
        }
    }
}
