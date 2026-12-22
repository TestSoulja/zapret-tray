using System;
using System.Collections.Generic;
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
        // ================================================================ 0.6.8: без лого в README, арт прежний, все 39 скриншотов 0.6.8

        private static void TestBugfix068(string tmp)
        {
            string[] art = RaccoonArt.AsciiArtLines;
            string docsDir = Path.Combine(_root, "docs");
            string appDir = Path.Combine(Path.Combine(_root, "src"), "ZapretTray");
            string readme = File.ReadAllText(Path.Combine(_root, "README.md"), Encoding.UTF8);

            // ---------- Версия 0.6.8.
            Eq("068 app version", "1.2.1", AppInfo.Version);
            string manifest = File.ReadAllText(Path.Combine(appDir, "app.manifest"), Encoding.UTF8);
            string program = File.ReadAllText(Path.Combine(appDir, "Program.cs"), Encoding.UTF8);
            Check("068 manifest version", manifest.Contains("version=\"1.2.1.0\""));
            Check("068 program version", program.Contains("AssemblyVersion(\"1.2.1.0\")") &&
                program.Contains("AssemblyFileVersion(\"1.2.1.0\")") &&
                program.Contains("AssemblyInformationalVersion(\"1.2.1\")"), program);

            // ---------- Арт прежний: чистый 5-тоновый ASCII-енот 0.6.6/0.6.7 (64x30, ' .+%@').
            bool dimsOk = art.Length == 30;
            if (dimsOk)
                for (int i = 0; i < art.Length; i++)
                    if (art[i] == null || art[i].Length != 64) dimsOk = false;
            Check("068 art dimensions 30x64", dimsOk);
            bool onlyClean = true, hasDot = false, hasPlus = false, hasPct = false, hasAt = false;
            for (int i = 0; i < art.Length; i++)
                for (int j = 0; j < art[i].Length; j++)
                {
                    char ch = art[i][j];
                    if (ch == '.') hasDot = true;
                    else if (ch == '+') hasPlus = true;
                    else if (ch == '%') hasPct = true;
                    else if (ch == '@') hasAt = true;
                    else if (ch != ' ') onlyClean = false;
                }
            Check("068 art only five tones .+%@", onlyClean && hasDot && hasPlus && hasPct && hasAt);

            string cleanPath = @"C:\VS\BGAssistant\outbox\zapret-tray-raccoon-ascii-clean.txt";
            if (File.Exists(cleanPath))
            {
                byte[] cleanBytes = File.ReadAllBytes(cleanPath);
                string cleanHash = Sha256Hex(cleanBytes);
                Check("068 clean source unchanged", cleanHash == "B02C1FCD394B19D65DDA9F133D7DF70AD21F2934584C06E455CE5720EC0A1CD8", cleanHash);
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
                Check("068 art matches clean source", match, "cleanRows=" + countClean + " artRows=" + countArt);
            }

            // ---------- SVG-логотип: тот же арт, 648x498, 17 px, без растяжки.
            string svgPath = Path.Combine(docsDir, "zapret-tray-logo.svg");
            string svg = File.ReadAllText(svgPath, Encoding.UTF8);
            Check("068 logo svg no textLength", svg.IndexOf("textLength", StringComparison.OrdinalIgnoreCase) < 0);
            Check("068 logo svg no lengthAdjust", svg.IndexOf("lengthAdjust", StringComparison.OrdinalIgnoreCase) < 0);
            XmlDocument doc = new XmlDocument();
            doc.LoadXml(svg);
            XmlElement root = doc.DocumentElement;
            int w = 0, h = 0;
            int.TryParse(root.GetAttribute("width"), out w);
            int.TryParse(root.GetAttribute("height"), out h);
            Check("068 logo svg viewBox 648x498", w == 648 && h == 498 && root.GetAttribute("viewBox") == "0 0 648 498",
                "w=" + w + " h=" + h + " viewBox=" + root.GetAttribute("viewBox"));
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
            Check("068 logo svg compact natural font", groupOk, "font-size=" + fontSize.ToString(CultureInfo.InvariantCulture));
            XmlNodeList texts = doc.GetElementsByTagName("text");
            bool noStretch = texts.Count == 30, sameX = texts.Count == 30, stepOk = texts.Count == 30;
            bool preserveOk = texts.Count == 30, linesOk = texts.Count == 30;
            double prevY = 0, lastY = 0;
            for (int i = 0; i < texts.Count; i++)
            {
                XmlElement el = texts[i] as XmlElement;
                if (el == null) { noStretch = false; continue; }
                if (el.HasAttribute("textLength") || el.HasAttribute("lengthAdjust") || el.HasAttribute("dx") || el.HasAttribute("letter-spacing"))
                    noStretch = false;
                double y = 0, x = 0;
                double.TryParse(el.GetAttribute("y"), NumberStyles.Float, CultureInfo.InvariantCulture, out y);
                double.TryParse(el.GetAttribute("x"), NumberStyles.Float, CultureInfo.InvariantCulture, out x);
                if (i == 0) x0 = x;
                if (Math.Abs(x - x0) > 0.001) sameX = false;
                if (i > 0 && (y - prevY < 14.0 || y - prevY > 15.0)) stepOk = false;
                prevY = y;
                lastY = y;
                if (el.GetAttribute("xml:space") != "preserve" &&
                    el.GetAttribute("style").IndexOf("white-space", StringComparison.OrdinalIgnoreCase) < 0)
                    preserveOk = false;
                string inner = (el.InnerText ?? "").Replace("\u00A0", " ");
                if (i < art.Length && inner != SvgEscapeAscii(art[i])) linesOk = false;
            }
            Check("068 logo svg 30 text lines", texts.Count == 30);
            Check("068 logo svg no stretch attrs on texts", noStretch);
            Check("068 logo svg same x all lines", sameX, "x0=" + x0.ToString(CultureInfo.InvariantCulture));
            Check("068 logo svg line step 14-15", stepOk);
            Check("068 logo svg leading spaces preserved", preserveOk);
            Check("068 logo svg 30 lines equal art", linesOk);
            double naturalWidth = 64.0 * 0.55 * fontSize;
            double padLeft = x0, padRight = w - (x0 + naturalWidth);
            Check("068 logo svg natural width padding 20-25", fontSize >= 16.0 && padLeft >= 20.0 && padLeft <= 25.0 &&
                padRight >= 20.0 && padRight <= 25.0 && (lastY + fontSize * 0.25) <= h - 15.0,
                "left=" + padLeft.ToString("0.0", CultureInfo.InvariantCulture) + " right=" + padRight.ToString("0.0", CultureInfo.InvariantCulture));
            Check("068 logo svg colors and border", svg.Contains("fill=\"#121821\"") && svg.Contains("stroke=\"#283445\"") &&
                svg.Contains("fill=\"#36CC86\"") && !svg.Contains("rx=") && !svg.Contains("ry="));

            // ---------- Обзорная схема: мини-енот в блоке трея из того же чистого арта (233 прямоугольника).
            string overview = File.ReadAllText(Path.Combine(docsDir, "zapret-tray-overview.svg"), Encoding.UTF8);
            int blockStart = overview.IndexOf("<!-- tray icon:", StringComparison.Ordinal);
            int blockEnd = blockStart >= 0 ? overview.IndexOf("</g>", blockStart, StringComparison.Ordinal) : -1;
            Check("068 overview tray block comment", blockStart >= 0 && blockEnd > blockStart &&
                overview.Substring(blockStart, blockEnd - blockStart).Contains("ASCII-енот") &&
                overview.Substring(blockStart, blockEnd - blockStart).Contains("5 тонов"));
            List<string> rectLines = new List<string>();
            if (blockStart >= 0 && blockEnd > blockStart)
            {
                string[] lines = overview.Substring(blockStart, blockEnd - blockStart).Replace("\r", "").Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    string t = lines[i].Trim();
                    if (t.StartsWith("<rect ", StringComparison.Ordinal) && t.Contains("fill-opacity=")) rectLines.Add(t);
                }
            }
            string blockHash = Sha256Hex(Encoding.UTF8.GetBytes(string.Join("\n", rectLines.ToArray())));
            Check("068 overview tray mini raccoon matches clean art", rectLines.Count == 233 &&
                blockHash == "640BC70EF721F34B1CBCDB3A48BA5F58C22B81B4CDD2B9D7C702AA73D45F30B9",
                "rects=" + rectLines.Count + " sha=" + blockHash);

            // ---------- README (компактный с 1.2.0) и docs/: без лого-картинки, свежий скриншот, версия, честные пометки 0.6.8.
            string featuresDoc = File.ReadAllText(Path.Combine(docsDir, "features.md"), Encoding.UTF8);
            string checklistsDoc = File.ReadAllText(Path.Combine(docsDir, "checklists.md"), Encoding.UTF8);
            string screenshotsDoc = File.ReadAllText(Path.Combine(docsDir, "screenshots.md"), Encoding.UTF8);
            Check("068 readme starts with heading", readme.StartsWith("# Zapret Tray\n", StringComparison.Ordinal));
            Match firstImg = Regex.Match(readme, @"!\[[^\]]*\]\(([^)]+)\)");
            Check("068 readme first image is fresh 1.1.0 window screenshot", firstImg.Success && firstImg.Groups[1].Value == "docs/screenshots/status-green-110.png",
                firstImg.Success ? firstImg.Groups[1].Value : "no image");
            Check("068 readme no logo image", !Regex.IsMatch(readme, "<img[^>]*docs/zapret-tray-logo\\.svg[^>]*>", RegexOptions.IgnoreCase) &&
                !Regex.IsMatch(readme, @"!\[[^\]]*\]\([^)]*zapret-tray-logo\.svg\)", RegexOptions.IgnoreCase) &&
                !readme.Contains("[логотип](docs/zapret-tray-logo.svg)"));
            Check("068 readme version 100", readme.Contains("**1.1.0**") && readme.Contains("e27918f") &&
                featuresDoc.Contains("**Статус:** 1.2.1") && featuresDoc.Contains("версия 1.2.1") &&
                checklistsDoc.Contains("Ручной чек-лист 1.2.1") && checklistsDoc.Contains("Ручной чек-лист 1.2.0") &&
                checklistsDoc.Contains("Ручной чек-лист 1.1.0") &&
                featuresDoc.Contains("цвет енота"));
            string ss = screenshotsDoc;
            Check("068 readme screenshots section only 068", ss.Length > 500 && ss.Contains("0.6.8") && ss.Contains("39") &&
                ss.Contains("about-100.png") && ss.Contains("about-150.png") && ss.Contains("status-green-110.png") &&
                !ss.Contains("0.6.2") && !ss.Contains("0.6.5") && !ss.Contains("0.6.6") && !ss.Contains("0.6.7") &&
                !ss.Contains("прежн") && !ss.Contains("щит"));
            Check("068 readme no experimental art wording", !readme.Contains("clean-even") && !readme.Contains("зверин") &&
                !readme.Contains("ровным симметричным ртом"));

            // ---------- app.ico: прежний чистый енот (8 PNG-кадров 16..256), sha256 из 0.6.7.
            string icoPath = Path.Combine(Path.Combine(appDir, "Resources"), "app.ico");
            byte[] icoBytes = File.ReadAllBytes(icoPath);
            string icoHash = Sha256Hex(icoBytes);
            Check("068 app.ico unchanged clean raccoon", icoHash == "7EDF137ADCB30C8438AF389D2456FB31548B38A8801BBEE1751A3B1FA5EA2522", icoHash);
            int[] expectedSizes = new int[] { 16, 20, 24, 32, 48, 64, 128, 256 };
            int bgArgb = Color.FromArgb(255, 0x12, 0x18, 0x21).ToArgb();
            int greenArgb = Color.FromArgb(255, 0x36, 0xCC, 0x86).ToArgb();
            bool framesOk = true, framesMatch = true, framesOpaqueBg = true, framesHaveGreen = true;
            foreach (int size in expectedSizes)
            {
                using (Bitmap frame = LoadIcoPngFrame(icoBytes, size))
                using (Bitmap expected = IconFactory.CreateAppBitmap(size))
                {
                    if (frame == null || frame.Width != size || frame.Height != size) { framesOk = false; continue; }
                    if (frame.GetPixel(0, 0).ToArgb() != bgArgb || frame.GetPixel(size - 1, size - 1).ToArgb() != bgArgb)
                        framesOpaqueBg = false;
                    int green = 0;
                    for (int yy = 0; yy < size; yy++)
                        for (int xx = 0; xx < size; xx++)
                        {
                            Color fc = frame.GetPixel(xx, yy);
                            if (fc.A != 255) framesOpaqueBg = false;
                            if (fc.ToArgb() == greenArgb) green++;
                            if (fc.ToArgb() != expected.GetPixel(xx, yy).ToArgb()) framesMatch = false;
                        }
                    if (green < Math.Max(3, size / 8)) framesHaveGreen = false;
                }
            }
            Check("068 app.ico 8 png frames decode", framesOk);
            Check("068 app.ico frames equal clean raccoon", framesMatch);
            Check("068 app.ico opaque dark backing and green ink", framesOpaqueBg && framesHaveGreen);

            // ---------- Иконки трея 16/20/24/32: одна альфа-маска, статус — только цвет енота.
            Color[] kindInks = new Color[]
            {
                Color.FromArgb(0xFF, 0x36, 0xCC, 0x86), // Running
                Color.FromArgb(0xFF, 0xF0, 0x65, 0x65), // Off
                Color.FromArgb(0xFF, 0xF5, 0xB9, 0x42), // VpnDefault (предупреждение)
                Color.FromArgb(0xFF, 0x5A, 0x9B, 0xFF)  // Busy
            };
            Color bgColor = Color.FromArgb(0xFF, 0x12, 0x18, 0x21);
            foreach (int size in new int[] { 16, 20, 24, 32 })
            {
                byte[] mask = RaccoonArt.GetAsciiMask(size);
                int inkCells = 0, fullInk = 0;
                using (Bitmap run = IconFactory.CreateStatusBitmap(TrayIconKind.Running, size))
                using (Bitmap off = IconFactory.CreateStatusBitmap(TrayIconKind.Off, size))
                using (Bitmap warn = IconFactory.CreateStatusBitmap(TrayIconKind.VpnDefault, size))
                using (Bitmap busy = IconFactory.CreateStatusBitmap(TrayIconKind.Busy, size))
                {
                    Bitmap[] bmps = new Bitmap[] { run, off, warn, busy };
                    bool opaque = true, shapeOnlyInk = true, blendOk = true, differs = true;
                    int diffCells = 0;
                    for (int yy = 0; yy < size; yy++)
                        for (int xx = 0; xx < size; xx++)
                        {
                            int a = mask[yy * size + xx];
                            Color cr = run.GetPixel(xx, yy), co = off.GetPixel(xx, yy), cw = warn.GetPixel(xx, yy), cb = busy.GetPixel(xx, yy);
                            if (cr.A != 255 || co.A != 255 || cw.A != 255 || cb.A != 255) opaque = false;
                            if (a == 0)
                            {
                                if (cr.ToArgb() != bgArgb || co.ToArgb() != bgArgb || cw.ToArgb() != bgArgb || cb.ToArgb() != bgArgb)
                                    shapeOnlyInk = false;
                            }
                            else
                            {
                                inkCells++;
                                if (a == 255) fullInk++;
                                for (int k = 0; k < 4; k++)
                                {
                                    Color c = bmps[k].GetPixel(xx, yy);
                                    Color ink = kindInks[k];
                                    int er = (ink.R * a + bgColor.R * (255 - a)) / 255;
                                    int eg = (ink.G * a + bgColor.G * (255 - a)) / 255;
                                    int eb = (ink.B * a + bgColor.B * (255 - a)) / 255;
                                    if (c.R != er || c.G != eg || c.B != eb) blendOk = false;
                                }
                                if (cr.ToArgb() != co.ToArgb() && cr.ToArgb() != cw.ToArgb() && cr.ToArgb() != cb.ToArgb() &&
                                    co.ToArgb() != cw.ToArgb() && co.ToArgb() != cb.ToArgb() && cw.ToArgb() != cb.ToArgb())
                                    diffCells++;
                            }
                        }
                    if (fullInk == 0 || diffCells < fullInk) differs = false;
                    Check("068 tray icon clean art " + size, opaque && shapeOnlyInk && blendOk && inkCells > 0 && differs,
                        "ink=" + inkCells + " full=" + fullInk + " diff=" + diffCells);
                }
            }

            // ---------- Все 39 скриншотов пересняты на 0.6.8 (sha256 каждого файла).
            string shotsDir = Path.Combine(docsDir, "screenshots");
            Dictionary<string, string> expectedHashes = new Dictionary<string, string>
            {
                { "about-100.png", "AE9A76039CB82C65A0EB12B345AF5B2A87F3081F977C4ED21D8629C67C83719F" },
                { "about-150.png", "F7C326F2F6C3833FB29AE21944A9E7430744DE091E95123F4B9CCE576FF84E4E" },
                { "autoselect-progress-100.png", "7B9858B95506BE9344DEE86B073729097215F47641A28E8E1227761FE1B456FF" },
                { "autoselect-youtube-failed-100.png", "08F22D205FB031661D4A4472D52F2BC7B0AF91B9BD0FEB8959688C7C3B064C36" },
                { "chain-cancel-100.png", "07675EC6897001C5C12257E7C2771249A7EAF49FC955DB99DAD9E9EAD7354D21" },
                { "chain-cancel-150.png", "B1E4C3173555FBCB06F44C556E5D557CCD54F886AB09ED548F1B18BFD3EC395B" },
                { "chain-done-notification.png", "692DE0F35E92FAA8E6C0AD654884166739D5676F2EBE9A1AC821B9D05CA50E4D" },
                { "chain-progress-100.png", "43441AF773DA8704D0DBCE10B37E8C6BB53307D5AD4E7B8F092F42CC8B503DC9" },
                { "chain-progress-150.png", "743D053CED0E857CDB7D447123EFB8F88F8A801554736F2EC8A3A7A22248B116" },
                { "chain-step1-100.png", "106D85F551F6A483ED3A7B779781646553916AC6B0BA0369954E35676322AEF8" },
                { "chain-step3-100.png", "23106E4BFF004ECC13D96B73AE6E51FF7DB673A6C80BDD1FA8906EEACAC3897C" },
                { "chain-step4-100.png", "427F9E3AB99B07332B62FB77C117BD39DB5C6A5E6FC1A77B432F4D6BBDC7F52E" },
                { "dialog-discord-restart-100.png", "0CBF02EE7556EED27480B78EF8D29FA98E458A8804E9BFF83BD9CB11A8053D3F" },
                { "dialog-error-100.png", "414017D7B5DEE11A4929BB3D76F035E43C2F24ACF446BF4D7C31AA57C0A05745" },
                { "dialog-flowseal-100.png", "2F187A5B640F7CA10EB1721D132B4CC7513B0E048C1FB301D85B997C946BC607" },
                { "dialog-flowseal-150.png", "CF4ED19BF94475C238DEE111752C5A710CED41218397101AE83D87FD68F18025" },
                { "dialog-pinned-change-100.png", "DE59EB6EC083A84E354FF1C75DB56C402F213E2C00126376202D24766566DB7D" },
                { "dialog-self-update-100.png", "9B8CB8A567441164BDA911734C4EB1A08FACA3FEB18FEB0E4099F9FE8B81147F" },
                { "dialog-self-update-150.png", "99578605D1C4F9A0A72D93B224BE22B9A5B9A505BB7E661A2F739FBEFD68E84F" },
                { "first-run-100.png", "D1D67C334930A6E3EBBA9CCF9DE41E872C0ABF1858670671CBABCFAD713FD63C" },
                { "first-run-150.png", "C95292DE4C53BAB40371318989BB5443ADDE431B4266A9E804CAAE1C65A5A6EA" },
                { "status-autostart-off-100.png", "56D8F3F0FFDD54F387E08EFAE31B11C49D80F03BDA82D1D4B64862DB3343287C" },
                { "status-autostart-off-150.png", "4B3239E65A8FE6F53F0C2225CBDC55785D4D965E12365AAA6AD6A47649481E07" },
                { "status-autostart-on-100.png", "A3C54A2695832CFF4178E71BDD8B6153988CA3A216FA0DC806CC351E0EBD4D1E" },
                { "status-autostart-on-150.png", "AB4217492FA437AF4937911B28C8C506001BBAA463EF0F921A6CA77D02D08EB7" },
                { "status-blue-100.png", "232F34CE3DEC0DEB411F636B4F44B3FD9FED4C585287F490ECAB6962BBD18186" },
                { "status-doh-green-100.png", "AC98174B4209CCF9D29C98FF5CC1825A2A3A610B7574CF8B6AF23ADB8793364A" },
                { "status-gray-100.png", "C13E56E497818B35A1D996C9ADA0A307FF87146F0CAD3F6B58B6E7DF710A28B9" },
                { "status-green-100.png", "45B9F81EBF59751BE92093062235EE2FB1EB22303E49F663A2721D2168B23459" },
                { "status-green-125.png", "F0BBE70ADC3B79A2D98A701C2CDD6DB702B101E8EA43916506BD769AB332F01A" },
                { "status-green-150.png", "7D915A91CDC5370E0A5C4DDCD9F4417F59D9C97FA3B1EA6E7295AEE9F04B6E96" },
                { "status-pinned-100.png", "4597AD4C8508EE1DFC8F195AD82BCBD73BDE2F2D5D81833C94131431E22894DC" },
                { "status-red-discord-100.png", "1F2C2C566ED9F804F00A89E38B271D6098CAD8C377161A5CE7B24680E3892185" },
                { "status-red-off-100.png", "EB692D23BFDE0B9205FF0C091768B98B5EB27D1B9583003C5BDBBC08BC7F2279" },
                { "status-vpn-warning-100.png", "0F4D4901DF4D34A1F5B2566A7B8AB27B8CCE93E73F7E489145AFD9079F2F9CCF" },
                { "status-vpn-warning-150.png", "CD6378582AF8FE43D028EBCF2AE5C1064E4B0FCE3BDF044C5B52C040D8DC9C9D" },
                { "status-yellow-youtube-100.png", "D530F88D07EED4392FDECF116AEE0968CE96C4EF675A0D236FB144AE15C91F1D" },
                { "status-yellow-youtube-150.png", "3E423656D58B62F5A130740D1FC3ED622D9DF807622927F53AE7C4A21A60BF6A" },
                { "tray-icons-100.png", "8822CA2E3F4FCFD329958FF4DADEDC8815291C0DE041CCAB39654944066F9161" },
            };
            string[] pngs = Directory.GetFiles(shotsDir, "*.png");
            string[] pngNames = new string[pngs.Length];
            for (int i = 0; i < pngs.Length; i++) pngNames[i] = Path.GetFileName(pngs[i]);
            Array.Sort(pngNames);
            string[] expectedNames = new string[expectedHashes.Count];
            expectedHashes.Keys.CopyTo(expectedNames, 0);
            Array.Sort(expectedNames);
            string[] allNames = new string[expectedNames.Length + 1];
            Array.Copy(expectedNames, allNames, expectedNames.Length);
            allNames[expectedNames.Length] = "status-green-110.png";
            Array.Sort(allNames);
            bool sameSet = pngNames.Length == allNames.Length;
            if (sameSet)
                for (int i = 0; i < pngNames.Length; i++)
                    if (pngNames[i] != allNames[i]) sameSet = false;
            Check("068 screenshots exactly 40 expected files", sameSet, "count=" + pngNames.Length);
            string badShots = "";
            int matchedShots = 0;
            foreach (KeyValuePair<string, string> kv in expectedHashes)
            {
                string path = Path.Combine(shotsDir, kv.Key);
                if (!File.Exists(path)) { badShots += kv.Key + ":missing;"; continue; }
                string actual = Sha256Hex(File.ReadAllBytes(path));
                if (actual == kv.Value) matchedShots++;
                else badShots += kv.Key + ":mismatch;";
            }
            Check("068 all 39 screenshots match 0.6.8 hashes", matchedShots == 39, "matched=" + matchedShots + " bad=" + badShots);
            string freshShot = Path.Combine(shotsDir, "status-green-110.png");
            bool freshOk = File.Exists(freshShot) &&
                Sha256Hex(File.ReadAllBytes(freshShot)) == "AB56141A5323856E78E2578E74A2F50D75A00CD76D8AEEA5CDCFA528A8639823";
            if (freshOk)
            {
                using (Bitmap bmp = new Bitmap(freshShot))
                {
                    if (bmp.Width != 796 || bmp.Height != 1482) freshOk = false;
                    int green = 0;
                    for (int yy = 0; yy < Math.Min(bmp.Height, 48); yy++)
                        for (int xx = 0; xx < Math.Min(bmp.Width, 72); xx++)
                        {
                            Color c = bmp.GetPixel(xx, yy);
                            if (c.G > c.R + 18 && c.G > c.B + 4 && c.G > 50) green++;
                        }
                    if (green == 0) freshOk = false;
                }
            }
            Check("120 fresh 1.1.0 window screenshot recorded", freshOk, freshShot);

            int greenIcons = 0, windowShots = 0;
            string noGreen = "";
            for (int i = 0; i < expectedNames.Length; i++)
            {
                string name = expectedNames[i];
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
            Check("068 all window screenshots have green ascii title icon", windowShots == 37 && greenIcons == windowShots,
                "green=" + greenIcons + "/" + windowShots + " no=" + noGreen);
            Check("068 about 100 screenshot clean logo centered", AboutShotOk(Path.Combine(shotsDir, "about-100.png"), 776, 739, 3000));
            Check("068 about 150 screenshot clean logo centered", AboutShotOk(Path.Combine(shotsDir, "about-150.png"), 1156, 1089, 8000));
            using (Bitmap toast = new Bitmap(Path.Combine(shotsDir, "chain-done-notification.png")))
            {
                bool sizeOk = toast.Width == 349 && toast.Height == 135;
                int green = 0;
                for (int yy = 0; yy < toast.Height; yy++)
                    for (int xx = 0; xx < toast.Width; xx++)
                    {
                        Color c = toast.GetPixel(xx, yy);
                        if (c.G > c.R + 15 && c.G > c.B + 3) green++;
                    }
                Check("068 toast screenshot 349x135 with green raccoon icon", sizeOk && green >= 2, toast.Width + "x" + toast.Height + " green=" + green);
            }

            // ---------- CHANGELOG и история 0.6.8.
            string changelog = File.ReadAllText(Path.Combine(_root, "CHANGELOG.md"), Encoding.UTF8);
            Check("068 changelog has 0.6.8 removed logo and screenshots", changelog.Contains("## [0.6.8]") &&
                changelog.Contains("### Removed") && changelog.Contains("### Changed") &&
                changelog.Contains("zapret-tray-logo.svg") && changelog.Contains("## [0.6.7]") && !changelog.Contains("clean-even"));
            string histPath = Path.Combine(Path.Combine(docsDir, "history"), "0.6.8.md");
            string histText = File.Exists(histPath) ? File.ReadAllText(histPath, Encoding.UTF8) : "";
            Check("068 history 0.6.8 exists", File.Exists(histPath) && histText.Contains("0.6.8") && histText.Contains("b02c1fcd") &&
                histText.Contains("README") && !histText.Contains("clean-even"));
            string histReadme = File.ReadAllText(Path.Combine(Path.Combine(docsDir, "history"), "README.md"), Encoding.UTF8);
            Check("068 history readme links 0.6.8 above 0.6.7", histReadme.Contains("[0.6.8](0.6.8.md)") &&
                histReadme.IndexOf("[0.6.8]", StringComparison.Ordinal) < histReadme.IndexOf("[0.6.7]", StringComparison.Ordinal));
        }
    }
}
