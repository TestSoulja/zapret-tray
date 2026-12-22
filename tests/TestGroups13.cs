using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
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
        // ================================================================ 0.6.6: чистый ASCII-енот и все скриншоты 0.6.6

        private static string Sha256Hex(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(data);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("X2"));
                return sb.ToString();
            }
        }

        private static void TestBugfix066(string tmp)
        {
            string[] art = RaccoonArt.AsciiArtLines;
            string docsDir = Path.Combine(_root, "docs");
            string readme = File.ReadAllText(Path.Combine(_root, "README.md"), Encoding.UTF8);
            string featuresDoc = File.ReadAllText(Path.Combine(docsDir, "features.md"), Encoding.UTF8);
            string checklistsDoc = File.ReadAllText(Path.Combine(docsDir, "checklists.md"), Encoding.UTF8);
            string screenshotsDoc = File.ReadAllText(Path.Combine(docsDir, "screenshots.md"), Encoding.UTF8);

            // ---------- Чистый 5-тоновый арт (64x30, символы ' .+%@').
            bool dimsOk = art.Length == 30;
            if (dimsOk)
                for (int i = 0; i < art.Length; i++)
                    if (art[i] == null || art[i].Length != 64) dimsOk = false;
            Check("066 art dimensions 30x64", dimsOk);
            bool onlyClean = true, hasDot = false, hasPlus = false, hasPct = false, hasAt = false, noNoise = true;
            for (int i = 0; i < art.Length; i++)
                for (int j = 0; j < art[i].Length; j++)
                {
                    char ch = art[i][j];
                    if (ch == '.') hasDot = true;
                    else if (ch == '+') hasPlus = true;
                    else if (ch == '%') hasPct = true;
                    else if (ch == '@') hasAt = true;
                    else if (ch != ' ') onlyClean = false;
                    if (":-=*#".IndexOf(ch) >= 0) noNoise = false;
                }
            Check("066 art only five tones .+%@", onlyClean && hasDot && hasPlus && hasPct && hasAt);
            Check("066 art no 10-tone noise chars", noNoise);

            string cleanPath = @"C:\VS\BGAssistant\outbox\zapret-tray-raccoon-ascii-clean.txt";
            if (File.Exists(cleanPath))
            {
                byte[] cleanBytes = File.ReadAllBytes(cleanPath);
                string cleanHash = Sha256Hex(cleanBytes);
                Check("066 clean source unchanged", cleanHash == "B02C1FCD394B19D65DDA9F133D7DF70AD21F2934584C06E455CE5720EC0A1CD8", cleanHash);
                string[] clean = File.ReadAllLines(cleanPath, Encoding.UTF8);
                int firstClean = -1, countClean = 0;
                for (int i = 0; i < clean.Length; i++)
                    if (clean[i].Trim().Length > 0) { if (firstClean < 0) firstClean = i; countClean++; }
                int firstArt = -1, countArt = 0;
                for (int i = 0; i < art.Length; i++)
                    if (art[i].Trim().Length > 0) { if (firstArt < 0) firstArt = i; countArt++; }
                bool match = firstClean >= 0 && firstArt >= 0 && countClean == countArt;
                if (match)
                {
                    for (int i = 0; i < art.Length; i++)
                    {
                        bool inBlock = i >= firstArt && i < firstArt + countArt;
                        if (!inBlock && art[i].Trim().Length != 0) match = false;
                    }
                    for (int j = 0; j < countArt && match; j++)
                        if (clean[firstClean + j].TrimEnd() != art[firstArt + j].TrimEnd()) match = false;
                }
                Check("066 art matches clean source", match, "cleanRows=" + countClean + " artRows=" + countArt);
            }

            // ---------- SVG-логотип: 648x478, жирный 16 px, плотные строки, 30 строк = арт.
            string logoSvgPath = Path.Combine(docsDir, "zapret-tray-logo.svg");
            string logoSvg = File.ReadAllText(logoSvgPath, Encoding.UTF8);
            XmlDocument doc = new XmlDocument();
            doc.LoadXml(logoSvg);
            XmlElement svgRoot = doc.DocumentElement;
            string wAttr = svgRoot != null ? svgRoot.GetAttribute("width") : "";
            int logoW = 0;
            int.TryParse(wAttr, out logoW);
            Check("066 logo svg width 640-660", logoW >= 640 && logoW <= 660, "width=" + wAttr);
            Check("066 logo svg bold 16-17 dense", logoSvg.Contains("font-weight=\"700\"") && (logoSvg.Contains("font-size=\"16\"") || logoSvg.Contains("font-size=\"17\"")) &&
                logoSvg.Contains("Consolas") && logoSvg.Contains("Cascadia Mono") && logoSvg.Contains("Courier New") &&
                logoSvg.Contains("monospace") && logoSvg.Contains("fill=\"#121821\"") &&
                logoSvg.Contains("stroke=\"#283445\"") && logoSvg.Contains("fill=\"#36CC86\""));
            XmlNodeList texts = doc.GetElementsByTagName("text");
            bool linesOk = texts.Count == 30;
            if (linesOk)
                for (int i = 0; i < 30; i++)
                    if ((texts[i].InnerText ?? "") != SvgEscapeAscii(art[i])) { linesOk = false; break; }
            Check("066 logo svg 30 lines equal art", linesOk, "texts=" + texts.Count);
            bool denseOk = texts.Count == 30;
            double prevY = 0;
            if (denseOk)
            {
                for (int i = 0; i < texts.Count; i++)
                {
                    XmlElement el = texts[i] as XmlElement;
                    double y = 0;
                    double.TryParse(el.GetAttribute("y"), NumberStyles.Float, CultureInfo.InvariantCulture, out y);
                    if (i > 0 && (y - prevY < 12.0 || y - prevY > 16.0)) denseOk = false;
                    prevY = y;
                }
            }
            Check("066 logo svg dense line step", denseOk);
            Check("066 logo svg no rounding", !logoSvg.Contains("rx=") && !logoSvg.Contains("ry="));

            // ---------- README: лого 620-660, раздел скриншотов только 0.6.6.
            Match logoImg = Regex.Match(readme, "<img[^>]*docs/zapret-tray-logo\\.svg[^>]*>", RegexOptions.IgnoreCase);
            int imgW = 0;
            if (logoImg.Success)
            {
                Match wm = Regex.Match(logoImg.Value, "width\\s*=\\s*[\"']?(\\d+)", RegexOptions.IgnoreCase);
                if (wm.Success) int.TryParse(wm.Groups[1].Value, out imgW);
            }
            Check("066 readme logo removed 068", !logoImg.Success && readme.Contains("docs/zapret-tray-overview.svg"), logoImg.Value + " w=" + imgW);
            Check("066 readme version 100", readme.Contains("**1.1.0**") && readme.Contains("e27918f") &&
                featuresDoc.Contains("**Статус:** 1.2.2") && featuresDoc.Contains("версия 1.2.2") &&
                checklistsDoc.Contains("Ручной чек-лист 1.2.1") && checklistsDoc.Contains("Ручной чек-лист 1.2.0") &&
                checklistsDoc.Contains("Ручной чек-лист 1.1.0"));
            string ss = screenshotsDoc;
            Check("066 readme screenshots section current", ss.Length > 500 && ss.Contains("0.6.8") && ss.Contains("39") &&
                ss.Contains("status-green-110.png") &&
                !ss.Contains("0.6.2") && !ss.Contains("0.6.5") && !ss.Contains("0.6.6") && !ss.Contains("0.6.7") && !ss.Contains("прежн") && !ss.Contains("щит"));
            Check("066 readme old icon wording removed", !readme.Contains("щит с молнией") &&
                !readme.Contains("прежняя иконка") && !readme.Contains("старая иконка"));

            // ---------- Все 39 скриншотов: имена, README, зелёная ASCII-иконка в заголовке каждого окна.
            string shotsDir = Path.Combine(docsDir, "screenshots");
            string[] expected = new string[]
            {
                "about-100.png", "about-150.png", "autoselect-progress-100.png", "autoselect-youtube-failed-100.png",
                "chain-cancel-100.png", "chain-cancel-150.png", "chain-done-notification.png", "chain-progress-100.png",
                "chain-progress-150.png", "chain-step1-100.png", "chain-step3-100.png", "chain-step4-100.png",
                "dialog-discord-restart-100.png", "dialog-error-100.png", "dialog-flowseal-100.png", "dialog-flowseal-150.png",
                "dialog-pinned-change-100.png", "dialog-self-update-100.png", "dialog-self-update-150.png",
                "first-run-100.png", "first-run-150.png", "status-autostart-off-100.png", "status-autostart-off-150.png",
                "status-autostart-on-100.png", "status-autostart-on-150.png", "status-blue-100.png", "status-doh-green-100.png",
                "status-gray-100.png", "status-green-100.png", "status-green-110.png", "status-green-125.png", "status-green-150.png",
                "status-pinned-100.png", "status-red-discord-100.png", "status-red-off-100.png", "status-vpn-warning-100.png",
                "status-vpn-warning-150.png", "status-yellow-youtube-100.png", "status-yellow-youtube-150.png",
                "tray-icons-100.png"
            };
            string[] pngs = Directory.GetFiles(shotsDir, "*.png");
            string[] pngNames = new string[pngs.Length];
            for (int i = 0; i < pngs.Length; i++) pngNames[i] = Path.GetFileName(pngs[i]);
            Array.Sort(pngNames);
            string[] sortedExpected = (string[])expected.Clone();
            Array.Sort(sortedExpected);
            bool sameSet = pngNames.Length == sortedExpected.Length;
            if (sameSet)
                for (int i = 0; i < pngNames.Length; i++)
                    if (pngNames[i] != sortedExpected[i]) sameSet = false;
            Check("066 screenshots exactly 40 expected files", sameSet, "count=" + pngNames.Length);
            bool allReferenced = true;
            string notRef = "";
            for (int i = 0; i < expected.Length; i++)
                if (!screenshotsDoc.Contains(expected[i])) { allReferenced = false; notRef += expected[i] + ";"; }
            Check("066 docs/screenshots.md references all 40 screenshots", allReferenced, notRef);

            int greenIcons = 0, windowShots = 0;
            string noGreen = "";
            for (int i = 0; i < expected.Length; i++)
            {
                string name = expected[i];
                if (name == "chain-done-notification.png" || name == "tray-icons-100.png") continue;
                windowShots++;
                string p = Path.Combine(shotsDir, name);
                if (!File.Exists(p)) continue;
                using (Bitmap bmp = new Bitmap(p))
                {
                    int limX = Math.Min(bmp.Width, 72), limY = Math.Min(bmp.Height, 48);
                    bool hasGreen = false;
                    for (int yy = 0; yy < limY && !hasGreen; yy++)
                        for (int xx = 0; xx < limX; xx++)
                        {
                            Color c = bmp.GetPixel(xx, yy);
                            if (c.G > c.R + 18 && c.G > c.B + 4 && c.G > 50) { hasGreen = true; break; }
                        }
                    if (hasGreen) greenIcons++; else noGreen += name + ";";
                }
            }
            Check("066 all window screenshots have green ascii title icon", windowShots == 38 && greenIcons == windowShots,
                "green=" + greenIcons + "/" + windowShots + " no=" + noGreen);

            using (Bitmap sheet = new Bitmap(Path.Combine(shotsDir, "tray-icons-100.png")))
            {
                bool sheetSize = sheet.Width == 1200 && sheet.Height == 572;
                int green = 0, bg = 0;
                int greenArgb = Color.FromArgb(255, 0x36, 0xCC, 0x86).ToArgb();
                int bgArgb = Color.FromArgb(255, 0x12, 0x18, 0x21).ToArgb();
                for (int yy = 0; yy < sheet.Height; yy += 2)
                    for (int xx = 0; xx < sheet.Width; xx += 2)
                    {
                        int argb = sheet.GetPixel(xx, yy).ToArgb();
                        if (argb == greenArgb) green++;
                        if (argb == bgArgb) bg++;
                    }
                Check("066 tray sheet has green ascii on #121821", sheetSize && green > 50 && bg > 200, "green=" + green + " bg=" + bg);
            }
            using (Bitmap toast = new Bitmap(Path.Combine(shotsDir, "chain-done-notification.png")))
            {
                bool sizeOk = toast.Width >= 250 && toast.Width <= 650 && toast.Height >= 90 && toast.Height <= 260;
                int green = 0;
                for (int yy = 0; yy < toast.Height; yy++)
                    for (int xx = 0; xx < toast.Width; xx++)
                    {
                        Color c = toast.GetPixel(xx, yy);
                        if (c.G > c.R + 15 && c.G > c.B + 3) green++;
                    }
                Check("066 toast screenshot has green raccoon icon", sizeOk && green >= 2, toast.Width + "x" + toast.Height + " green=" + green);
            }

            // ---------- Обзорная схема: мини-ASCII из чистого арта (5 тонов).
            string overview = File.ReadAllText(Path.Combine(docsDir, "zapret-tray-overview.svg"), Encoding.UTF8);
            Check("066 overview tray icon clean five tones", overview.Contains("ASCII-енот") && overview.Contains("5 тонов") &&
                overview.Contains("fill=\"#121821\"") && overview.Contains("fill=\"#36CC86\"") &&
                !overview.Contains("M54 6") && !overview.Contains("молни"));

            // ---------- Альфа-маска трея 16/32: форма одна, отличается только цвет статусных пикселей.
            foreach (int size in new int[] { 16, 32 })
            {
                byte[] mask = RaccoonArt.GetAsciiMask(size);
                int bgArgb = Color.FromArgb(255, 0x12, 0x18, 0x21).ToArgb();
                using (Bitmap run = IconFactory.CreateStatusBitmap(TrayIconKind.Running, size))
                using (Bitmap off = IconFactory.CreateStatusBitmap(TrayIconKind.Off, size))
                using (Bitmap warn = IconFactory.CreateStatusBitmap(TrayIconKind.VpnDefault, size))
                using (Bitmap busy = IconFactory.CreateStatusBitmap(TrayIconKind.Busy, size))
                {
                    bool opaque = true, shapeOnlyInk = true, allStatusesDiffer = false;
                    for (int yy = 0; yy < size; yy++)
                        for (int xx = 0; xx < size; xx++)
                        {
                            Color cr = run.GetPixel(xx, yy), co = off.GetPixel(xx, yy), cw = warn.GetPixel(xx, yy), cb = busy.GetPixel(xx, yy);
                            if (cr.A != 255 || co.A != 255 || cw.A != 255 || cb.A != 255) opaque = false;
                            bool ink = mask[yy * size + xx] > 0;
                            if (!ink)
                            {
                                if (cr.ToArgb() != bgArgb || co.ToArgb() != bgArgb || cw.ToArgb() != bgArgb || cb.ToArgb() != bgArgb)
                                    shapeOnlyInk = false;
                            }
                            else if (cr.ToArgb() != co.ToArgb() && cr.ToArgb() != cw.ToArgb() && cr.ToArgb() != cb.ToArgb() &&
                                co.ToArgb() != cw.ToArgb() && co.ToArgb() != cb.ToArgb() && cw.ToArgb() != cb.ToArgb())
                            {
                                allStatusesDiffer = true;
                            }
                        }
                    Check("066 tray alpha mask same " + size, opaque && shapeOnlyInk);
                    Check("066 tray differs only status ink " + size, allStatusesDiffer);
                }
            }

            // ---------- StatusForm.Dispose: шрифты освобождаются после base.Dispose.
            string statusSource = File.ReadAllText(Path.Combine(Path.Combine(Path.Combine(_root, "src"), "ZapretTray"), "UI", "StatusForm.cs"), Encoding.UTF8);
            int disposeIdx = statusSource.IndexOf("protected override void Dispose(bool disposing)", StringComparison.Ordinal);
            int baseIdx = disposeIdx >= 0 ? statusSource.IndexOf("base.Dispose(disposing);", disposeIdx, StringComparison.Ordinal) : -1;
            int fontIdx = disposeIdx >= 0 ? statusSource.IndexOf("_bodyFont.Dispose()", disposeIdx, StringComparison.Ordinal) : -1;
            Check("066 status dispose fonts after base", disposeIdx >= 0 && baseIdx > disposeIdx && fontIdx > baseIdx,
                disposeIdx + " < " + baseIdx + " < " + fontIdx);

            // ---------- CHANGELOG и история 0.6.6.
            string changelog = File.ReadAllText(Path.Combine(_root, "CHANGELOG.md"), Encoding.UTF8);
            Check("066 changelog has 0.6.6", changelog.Contains("## [0.6.6]") && changelog.Contains("39") && changelog.Contains("## [0.6.5]"));
            string hist = Path.Combine(Path.Combine(docsDir, "history"), "0.6.6.md");
            Check("066 history 0.6.6 exists", File.Exists(hist) && File.ReadAllText(hist, Encoding.UTF8).Contains("0.6.6"));
            string histReadme = File.ReadAllText(Path.Combine(Path.Combine(docsDir, "history"), "README.md"), Encoding.UTF8);
            Check("066 history readme links 0.6.6 above 0.6.5", histReadme.Contains("[0.6.6](0.6.6.md)") &&
                histReadme.IndexOf("[0.6.6]", StringComparison.Ordinal) < histReadme.IndexOf("[0.6.5]", StringComparison.Ordinal));
        }
    }
}
