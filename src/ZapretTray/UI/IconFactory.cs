using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ZapretTray.Core;

namespace ZapretTray.UI
{
    /// <summary>
    /// Рисует иконки статуса в 16/20/24/32 px (форма и значок различаются не только цветом).
    /// Иконка приложения читается из вшитого ресурса app.ico.
    /// </summary>
    public static class IconFactory
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        private static readonly Color Blue = Color.FromArgb(255, 30, 111, 217);
        private static readonly Color Gray = Color.FromArgb(255, 122, 128, 137);
        private static readonly Color Red = Color.FromArgb(255, 217, 48, 37);
        private static readonly Color Yellow = Color.FromArgb(255, 233, 175, 14);
        private static readonly Color YellowGlyph = Color.FromArgb(255, 58, 42, 0);
        private static readonly Color Green = Color.FromArgb(255, 30, 142, 62);

        public static int DefaultTraySize
        {
            get
            {
                int w = SystemInformation.SmallIconSize.Width;
                if (w < 16) w = 16;
                if (w > 32) w = 32;
                return w;
            }
        }

        public static Icon CreateStatusIcon(TrayIconKind kind, int size)
        {
            using (Bitmap bitmap = CreateStatusBitmap(kind, size))
            {
                return IconFromBitmap(bitmap);
            }
        }

        public static Icon IconFromBitmap(Bitmap bitmap)
        {
            if (bitmap == null) throw new ArgumentNullException("bitmap");
            IntPtr hIcon = bitmap.GetHicon();
            try
            {
                using (Icon temp = Icon.FromHandle(hIcon))
                {
                    return (Icon)temp.Clone();
                }
            }
            finally
            {
                DestroyIcon(hIcon);
            }
        }

        public static Bitmap CreateStatusBitmap(TrayIconKind kind, int size)
        {
            if (size < 12) size = 12;
            if (size > 256) size = 256;
            Bitmap bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                float pad = size * 0.05f;
                float d = size - 2 * pad;
                RectangleF circle = new RectangleF(pad, pad, d, d);

                switch (kind)
                {
                    case TrayIconKind.Busy:
                        FillEllipse(g, Blue, circle);
                        float dot = Math.Max(2.0f, size * 0.15f);
                        float y = size / 2f - dot / 2f;
                        FillEllipse(g, Color.White, new RectangleF(size * 0.24f, y, dot, dot));
                        FillEllipse(g, Color.White, new RectangleF(size * 0.425f, y, dot, dot));
                        FillEllipse(g, Color.White, new RectangleF(size * 0.61f, y, dot, dot));
                        break;

                    case TrayIconKind.NotConfigured:
                        FillRoundedRect(g, Gray, circle, size * 0.16f);
                        DrawGlyph(g, "?", Color.White, size, size * 0.66f, 0.02f);
                        break;

                    case TrayIconKind.Conflict:
                        PointF[] tri = new PointF[]
                        {
                            new PointF(size / 2f, pad),
                            new PointF(size - pad, size - pad),
                            new PointF(pad, size - pad)
                        };
                        using (SolidBrush brush = new SolidBrush(Red)) g.FillPolygon(brush, tri);
                        DrawGlyph(g, "!", Color.White, size, size * 0.58f, size * 0.12f);
                        break;

                    case TrayIconKind.Off:
                        FillEllipse(g, Red, circle);
                        using (SolidBrush brush = new SolidBrush(Color.White))
                        using (GraphicsPath bar = RoundedRect(new RectangleF(size * 0.27f, size * 0.5f - size * 0.075f, size * 0.46f, size * 0.15f), size * 0.05f))
                            g.FillPath(brush, bar);
                        break;

                    case TrayIconKind.VpnDefault:
                    case TrayIconKind.ServiceManaged:
                    case TrayIconKind.ServiceInstalledWarning:
                    case TrayIconKind.UnknownConfig:
                    case TrayIconKind.KnownWarning:
                        PointF[] diamond = new PointF[]
                        {
                            new PointF(size / 2f, pad),
                            new PointF(size - pad, size / 2f),
                            new PointF(size / 2f, size - pad),
                            new PointF(pad, size / 2f)
                        };
                        using (SolidBrush brush = new SolidBrush(Yellow)) g.FillPolygon(brush, diamond);
                        DrawGlyph(g, "!", YellowGlyph, size, size * 0.60f, size * 0.06f);
                        break;

                    case TrayIconKind.Running:
                        FillEllipse(g, Green, circle);
                        using (Pen pen = new Pen(Color.White, Math.Max(1.8f, size * 0.14f)))
                        {
                            pen.StartCap = LineCap.Round;
                            pen.EndCap = LineCap.Round;
                            pen.LineJoin = LineJoin.Round;
                            g.DrawLines(pen, new PointF[]
                            {
                                new PointF(size * 0.27f, size * 0.52f),
                                new PointF(size * 0.44f, size * 0.69f),
                                new PointF(size * 0.74f, size * 0.33f)
                            });
                        }
                        break;

                    case TrayIconKind.DiscordFailed:
                        FillEllipse(g, Red, circle);
                        using (Pen pen = new Pen(Color.White, Math.Max(1.8f, size * 0.14f)))
                        {
                            pen.StartCap = LineCap.Round;
                            pen.EndCap = LineCap.Round;
                            g.DrawLine(pen, size * 0.32f, size * 0.32f, size * 0.68f, size * 0.68f);
                            g.DrawLine(pen, size * 0.68f, size * 0.32f, size * 0.32f, size * 0.68f);
                        }
                        break;

                    case TrayIconKind.EngineError:
                        FillRoundedRect(g, Red, circle, size * 0.22f);
                        DrawGlyph(g, "!", Color.White, size, size * 0.64f, size * 0.02f);
                        break;

                    case TrayIconKind.NotChecked:
                        DrawDiamond(g, Yellow, size, pad);
                        DrawGlyph(g, "?", YellowGlyph, size, size * 0.62f, size * 0.02f);
                        break;

                    case TrayIconKind.YoutubeWarning:
                        DrawDiamond(g, Yellow, size, pad);
                        using (SolidBrush brush = new SolidBrush(YellowGlyph))
                        {
                            PointF[] play = new PointF[]
                            {
                                new PointF(size * 0.40f, size * 0.32f),
                                new PointF(size * 0.40f, size * 0.68f),
                                new PointF(size * 0.70f, size * 0.50f)
                            };
                            g.FillPolygon(brush, play);
                        }
                        break;

                    default:
                        FillEllipse(g, Gray, circle);
                        break;
                }
            }
            return bitmap;
        }

        public static Icon CreateAppIcon(int size)
        {
            return LoadAppIcon(size, new EmbeddedAssets());
        }

        public static Icon LoadAppIcon(int size, IAssetProvider assets)
        {
            if (assets == null) throw new ArgumentNullException("assets");
            if (size < 16) size = 16;
            byte[] bytes = assets.Read(EngineInfo.AppIconResourceName);
            using (MemoryStream stream = new MemoryStream(bytes))
            {
                return new Icon(stream, new Size(size, size));
            }
        }

        private static void FillEllipse(Graphics g, Color color, RectangleF rect)
        {
            using (SolidBrush brush = new SolidBrush(color)) g.FillEllipse(brush, rect);
        }

        private static void DrawDiamond(Graphics g, Color color, int size, float pad)
        {
            PointF[] diamond = new PointF[]
            {
                new PointF(size / 2f, pad),
                new PointF(size - pad, size / 2f),
                new PointF(size / 2f, size - pad),
                new PointF(pad, size / 2f)
            };
            using (SolidBrush brush = new SolidBrush(color)) g.FillPolygon(brush, diamond);
        }

        private static void FillRoundedRect(Graphics g, Color color, RectangleF rect, float radius)
        {
            using (SolidBrush brush = new SolidBrush(color))
            using (GraphicsPath path = RoundedRect(rect, radius))
                g.FillPath(brush, path);
        }

        private static GraphicsPath RoundedRect(RectangleF box, float radius)
        {
            float d = Math.Min(radius * 2, Math.Min(box.Width, box.Height));
            GraphicsPath p = new GraphicsPath();
            p.AddArc(box.Left, box.Top, d, d, 180, 90);
            p.AddArc(box.Right - d, box.Top, d, d, 270, 90);
            p.AddArc(box.Right - d, box.Bottom - d, d, d, 0, 90);
            p.AddArc(box.Left, box.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private static void DrawGlyph(Graphics g, string text, Color color, int size, float pixelSize, float yOffset)
        {
            using (Font font = new Font("Segoe UI", pixelSize, FontStyle.Bold, GraphicsUnit.Pixel))
            using (SolidBrush brush = new SolidBrush(color))
            using (StringFormat format = new StringFormat(StringFormatFlags.NoWrap))
            {
                format.Alignment = StringAlignment.Center;
                format.LineAlignment = StringAlignment.Center;
                RectangleF rect = new RectangleF(0, yOffset, size, size);
                g.DrawString(text, font, brush, rect, format);
            }
        }
    }
}
