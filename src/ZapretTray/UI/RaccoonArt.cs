using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace ZapretTray.UI
{
    /// <summary>
    /// 0.6.6: чистый зелёный ASCII-енот (64x30, 5 тонов: « .+%@») — логотип, иконка
    /// приложения и иконка трея. Арт один и тот же: в логотипе и «О программе» —
    /// жирный #36CC86 на #121821, в трее — цветом статуса на тёмной подложке #121821,
    /// форма/силуэт не меняются.
    /// </summary>
    public static class RaccoonArt
    {
        public const int AsciiColumns = 64;
        public const int AsciiRows = 30;
        public const int TraySize = 32;
        public static readonly Color TrayBackColor = Color.FromArgb(0x12, 0x18, 0x21);   // #121821
        public static readonly Color LogoBorderColor = Color.FromArgb(0x28, 0x34, 0x45);
        public static readonly Color LogoGreen = Color.FromArgb(0x36, 0xCC, 0x86);      // #36CC86

        private static readonly string[] AsciiLines = new string[]
        {
            "                                                                ",
            "                                                                ",
            "                                                                ",
            "          .%%%++..                            ..++%%+.          ",
            "          %%%   . ....                    .... .   +++          ",
            "         .%%+ .+...  ..++%%%%@@@@@@%%%+++..  ...+. .++          ",
            "          %%+  ..++%%@@@@@@%%%%%%%%%%%%%%%%%%+...  +++          ",
            "          ++. +%%%@@@@%%%%%%%%%%%%%%%%%@@@@@@%%%%. .++          ",
            "            +%%%@@@@@@@@@%%%%%%%%%%@@@@@@%%%%@@@%%%+            ",
            "           %%%%@@@@@@@@@@@@@@%%%%%%%%%%%%%%%%%%%%%%%+           ",
            "          %%  ...++++++%%%%%%%%%%%%%%%%%++++++....  ++          ",
            "         +%%%             ..+%%%%%%+..             +%%+         ",
            "        .%%%%%                 ++                 +%%%%.        ",
            "        %%%%%%%+                                +%%%%%%+        ",
            "        %%%%%%%%   .++. +++.        .++ .+++.   %%%%%%%+        ",
            "       .%%%%%%%+  .%@@+..%@%.      .%@%..+@@%.  +%%%++++.       ",
            "       +%%%%%%%+               ++               ++++++++.       ",
            "       +%%%%%%%%.              ..              .++++++++.       ",
            "       .%%%%%%%%%+           .+..             .+++++++++.       ",
            "        %%%%%%%%%%@@%++++%@@%      %@@%++++%@@%+++++++++        ",
            "         %%%%%%%%@@@@@@@@@@@@@%..%@@@@@@@%+@@@%++++++++         ",
            "          +%%%%%%%@@@@@@@%+%%%+..%@@@@@%+.++@@%+++++++          ",
            "           .+%%%%%@@@@@@@@@%%%%@@%++..+%@@@@@%++++++.           ",
            "             .++%%%%@@@@@@@@@@@@@@@@%@@@@@@@%++++..             ",
            "                 .++%%%@@@@@@@@@@@@@@@@@@%%++..                 ",
            "                      ..++%%%@@@@@@%%%+...                      ",
            "                                                                ",
            "                                                                ",
            "                                                                ",
            "                                                                ",
        };

        private const int MasterSize = 640;
        private static readonly object MaskLock = new object();
        private static readonly Dictionary<int, byte[]> MaskCache = new Dictionary<int, byte[]>();
        private static byte[] _masterCoverage;

        public static string[] AsciiArtLines
        {
            get { return (string[])AsciiLines.Clone(); }
        }

        // ---------------------------------------------------------------- ASCII-енот (логотип, «О программе», иконки)

        /// <summary>Рисует логотип: фон #121821, рамка 1 px #283445, ASCII-енот #36CC86.</summary>
        public static void DrawAsciiLogo(Graphics g, Rectangle rect, Color background, Color border, Color ink)
        {
            if (g == null || rect.Width < 4 || rect.Height < 4) return;
            using (SolidBrush bg = new SolidBrush(background))
                g.FillRectangle(bg, rect);
            if (border.A > 0)
            {
                using (Pen pen = new Pen(border, 1f))
                    g.DrawRectangle(pen, rect.X, rect.Y, rect.Width - 1, rect.Height - 1);
            }
            float pad = Math.Max(4f, Math.Min(rect.Width, rect.Height) * 0.055f);
            RectangleF inner = new RectangleF(rect.X + pad, rect.Y + pad,
                rect.Width - pad * 2f, rect.Height - pad * 2f);
            DrawAsciiArt(g, inner, ink, true, 0.9f);
        }

        /// <summary>
        /// Рисует 30 строк чистого ASCII-арта (5 тонов) моноширинным шрифтом (Consolas / Cascadia Mono / monospace).
        /// 0.6.7: символы идут натуральным шагом шрифта (без растяжки и подгонки межсимвольного интервала);
        /// размер шрифта подбирается по натуральной ширине строки из 64 знакомест и центрируется по ней же.
        /// </summary>
        public static void DrawAsciiArt(Graphics g, RectangleF inner, Color ink, bool bold, float lineStepRatio)
        {
            if (g == null || inner.Width <= 0 || inner.Height <= 0) return;
            const float charAdvance = 0.55f; // Consolas: 1126 / 2048 em (только начальная оценка размера)
            float emByHeight = inner.Height / (AsciiRows * lineStepRatio);
            float em = Math.Min(inner.Width / (AsciiColumns * charAdvance), emByHeight);
            if (em < 1f) em = 1f;
            GraphicsState state = g.Save();
            try
            {
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                using (StringFormat sf = StringFormat.GenericTypographic)
                {
                    sf.FormatFlags = sf.FormatFlags | StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces;
                    // Натуральная ширина строки при текущем размере шрифта: если не влезает, уменьшаем кегль,
                    // но не растягиваем и не сжимаем шаг символов.
                    float textWidth;
                    using (Font probe = new Font("Consolas", em, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
                    {
                        textWidth = MeasureNaturalLineWidth(g, probe, sf);
                        if (textWidth > inner.Width && textWidth > 0f)
                        {
                            em = Math.Max(1f, em * (inner.Width / textWidth));
                        }
                    }
                    float step = em * lineStepRatio;
                    using (Font font = new Font("Consolas", em, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
                    using (SolidBrush brush = new SolidBrush(ink))
                    {
                        textWidth = MeasureNaturalLineWidth(g, font, sf);
                        float totalHeight = AsciiRows * step;
                        float x = inner.X + (inner.Width - textWidth) / 2f;
                        float y = inner.Y + (inner.Height - totalHeight) / 2f;
                        for (int i = 0; i < AsciiRows; i++)
                            g.DrawString(AsciiLines[i], font, brush, x, y + i * step, sf);
                    }
                }
            }
            finally
            {
                g.Restore(state);
            }
        }

        /// <summary>0.6.7: натуральная ширина строки из AsciiColumns знакомест (моноширинный шрифт, без растяжки).</summary>
        private static float MeasureNaturalLineWidth(Graphics g, Font font, StringFormat sf)
        {
            string probe = new string('M', AsciiColumns);
            return g.MeasureString(probe, font, PointF.Empty, sf).Width;
        }

        /// <summary>
        /// Альфа-маска ASCII-енота для размера size (0..255): одна и та же для всех статусов и для app.ico.
        /// Строится из крупного рендера 640x640 (Consolas Bold) усреднением по площади с усилением контраста,
        /// чтобы на 16-32 px силуэт и маска читались.
        /// </summary>
        public static byte[] GetAsciiMask(int size)
        {
            if (size < 8) size = 8;
            if (size > 256) size = 256;
            lock (MaskLock)
            {
                byte[] cached;
                if (MaskCache.TryGetValue(size, out cached)) return cached;
                if (_masterCoverage == null) _masterCoverage = BuildMasterCoverage();
                byte[] mask = DownsampleCoverage(_masterCoverage, MasterSize, size);
                MaskCache[size] = mask;
                return mask;
            }
        }

        private static byte[] BuildMasterCoverage()
        {
            byte[] coverage = new byte[MasterSize * MasterSize];
            using (Bitmap bmp = new Bitmap(MasterSize, MasterSize, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.TextRenderingHint = TextRenderingHint.AntiAlias;
                    const float charAdvance = 0.55f;
                    float em = Math.Min(MasterSize * 0.94f / (AsciiColumns * charAdvance),
                        MasterSize * 0.94f / (AsciiRows * 0.9f));
                    float step = em * 0.9f;
                    float textWidth = AsciiColumns * charAdvance * em;
                    float totalHeight = AsciiRows * step;
                    float x = (MasterSize - textWidth) / 2f;
                    float y = (MasterSize - totalHeight) / 2f;
                    using (Font font = new Font("Consolas", em, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (SolidBrush brush = new SolidBrush(Color.White))
                    using (StringFormat sf = StringFormat.GenericTypographic)
                    {
                        sf.FormatFlags = sf.FormatFlags | StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces;
                        for (int i = 0; i < AsciiRows; i++)
                            g.DrawString(AsciiLines[i], font, brush, x, y + i * step, sf);
                    }
                }
                for (int yy = 0; yy < MasterSize; yy++)
                {
                    for (int xx = 0; xx < MasterSize; xx++)
                        coverage[yy * MasterSize + xx] = bmp.GetPixel(xx, yy).A;
                }
            }
            return coverage;
        }

        private static byte[] DownsampleCoverage(byte[] source, int sourceSize, int size)
        {
            byte[] mask = new byte[size * size];
            float scale = (float)sourceSize / size;
            for (int oy = 0; oy < size; oy++)
            {
                int y0 = (int)Math.Floor(oy * scale);
                int y1 = (int)Math.Ceiling((oy + 1) * scale);
                if (y1 > sourceSize) y1 = sourceSize;
                if (y1 <= y0) y1 = y0 + 1;
                for (int ox = 0; ox < size; ox++)
                {
                    int x0 = (int)Math.Floor(ox * scale);
                    int x1 = (int)Math.Ceiling((ox + 1) * scale);
                    if (x1 > sourceSize) x1 = sourceSize;
                    if (x1 <= x0) x1 = x0 + 1;
                    long sum = 0;
                    int count = 0;
                    for (int yy = y0; yy < y1; yy++)
                    {
                        int row = yy * sourceSize;
                        for (int xx = x0; xx < x1; xx++)
                        {
                            sum += source[row + xx];
                            count++;
                        }
                    }
                    float v = count == 0 ? 0f : (float)sum / (count * 255f);
                    // Усиление контраста: тонкие штрихи ASCII на 16-32 px становятся плотнее.
                    float a = (v - 0.035f) * 3.6f;
                    if (a < 0f) a = 0f;
                    if (a > 1f) a = 1f;
                    mask[oy * size + ox] = (byte)(a * 255f + 0.5f);
                }
            }
            return mask;
        }
    }
}
