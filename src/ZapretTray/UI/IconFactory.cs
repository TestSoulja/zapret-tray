using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ZapretTray.Core;

namespace ZapretTray.UI
{
    /// <summary>
    /// Рисует иконки статуса в 16/20/24/32 px: форма всегда одна, статус — только цвет индикатора.
    /// Силуэт — светлый щит с тёмной молнией и тёмной обводкой #0E131B (совпадает с app.ico),
    /// в правом нижнем углу — фиксированная точка-индикатор статуса (цвета палитры 0.5.0).
    /// Иконка приложения читается из вшитого ресурса app.ico.
    /// </summary>
    public static class IconFactory
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        private static readonly Color DarkOutline = Theme.PageBackground;                 // #0E131B
        private static readonly Color ShieldTop = Color.FromArgb(0xF2, 0xF6, 0xFC);      // светлый блик
        private static readonly Color ShieldBottom = Color.FromArgb(0xC6, 0xD0, 0xDD);   // нейтральная заливка
        private static readonly Color NotConfiguredGray = Color.FromArgb(0xC6, 0xD0, 0xDD);
        private static readonly Color IndicatorHighlight = Color.FromArgb(165, 255, 255, 255);
        private static readonly Color BoltColor = Theme.PageBackground;                  // прорезь-молния #0E131B

        private const float IndicatorCenterX = 0.735f;
        private const float IndicatorCenterY = 0.735f;
        private const float IndicatorRadiusFactor = 0.155f;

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

        /// <summary>Цвет точки-индикатора для статуса (только палитра тёмной темы 0.5.0).</summary>
        public static Color IndicatorColor(TrayIconKind kind)
        {
            switch (kind)
            {
                case TrayIconKind.Running:
                    return Theme.AccentGreen;      // #36CC86
                case TrayIconKind.Busy:
                    return Theme.AccentBlue;       // #5A9BFF
                case TrayIconKind.NotConfigured:
                    return NotConfiguredGray;      // #C6D0DD
                case TrayIconKind.Off:
                case TrayIconKind.Conflict:
                case TrayIconKind.DiscordFailed:
                case TrayIconKind.EngineError:
                    return Theme.AccentRed;        // #F06565
                case TrayIconKind.VpnDefault:
                case TrayIconKind.ServiceManaged:
                case TrayIconKind.ServiceInstalledWarning:
                case TrayIconKind.UnknownConfig:
                case TrayIconKind.KnownWarning:
                case TrayIconKind.NotChecked:
                case TrayIconKind.YoutubeWarning:
                    return Theme.AccentYellow;     // #F5B942
                default:
                    return Theme.AccentNeutral;    // #7F93B0
            }
        }

        public static PointF IndicatorCenter(int size)
        {
            if (size < 12) size = 12;
            if (size > 256) size = 256;
            return new PointF(size * IndicatorCenterX, size * IndicatorCenterY);
        }

        public static float IndicatorRadius(int size)
        {
            if (size < 12) size = 12;
            if (size > 256) size = 256;
            return size * IndicatorRadiusFactor;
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
                g.Clear(Color.Transparent);

                // Форма всегда одна, статус — только цвет индикатора.
                // Щит с молнией нейтральный: светлая заливка с бликом и тёмная обводка #0E131B.
                float outline = Math.Max(1.2f, size * 0.075f);
                using (GraphicsPath shield = ShieldPath(size))
                {
                    RectangleF bounds = new RectangleF(0, 0, size, size);
                    using (LinearGradientBrush fill = new LinearGradientBrush(bounds, ShieldTop, ShieldBottom, 90f))
                        g.FillPath(fill, shield);
                    using (Pen pen = new Pen(DarkOutline, outline))
                    {
                        pen.LineJoin = LineJoin.Round;
                        pen.StartCap = LineCap.Round;
                        pen.EndCap = LineCap.Round;
                        g.DrawPath(pen, shield);
                    }
                }

                // Молния — тёмная прорезь по центру щита (не зависит от статуса).
                using (SolidBrush bolt = new SolidBrush(BoltColor))
                    g.FillPolygon(bolt, BoltPoints(size));

                // Точка-индикатор: фиксированное место и размер для всех статусов,
                // тёмная обводка + цветная заливка + светлый блик.
                float cx = size * IndicatorCenterX;
                float cy = size * IndicatorCenterY;
                float r = size * IndicatorRadiusFactor;
                RectangleF dot = new RectangleF(cx - r, cy - r, r * 2f, r * 2f);
                using (SolidBrush dotBrush = new SolidBrush(IndicatorColor(kind)))
                    g.FillEllipse(dotBrush, dot);
                float dotOutline = Math.Max(1.2f, size * 0.07f);
                using (Pen dotPen = new Pen(DarkOutline, dotOutline))
                    g.DrawEllipse(dotPen, dot);
                float hr = r * 0.36f;
                RectangleF highlight = new RectangleF(cx - r * 0.48f, cy - r * 0.52f, hr, hr);
                using (SolidBrush hb = new SolidBrush(IndicatorHighlight))
                    g.FillEllipse(hb, highlight);
            }
            return bitmap;
        }

        private static GraphicsPath ShieldPath(int size)
        {
            float s = size;
            GraphicsPath p = new GraphicsPath();
            p.StartFigure();
            p.AddLine(s * 0.50f, s * 0.060f, s * 0.895f, s * 0.175f);
            p.AddLine(s * 0.895f, s * 0.175f, s * 0.895f, s * 0.465f);
            p.AddBezier(s * 0.895f, s * 0.465f,
                        s * 0.895f, s * 0.695f,
                        s * 0.715f, s * 0.855f,
                        s * 0.50f, s * 0.945f);
            p.AddBezier(s * 0.50f, s * 0.945f,
                        s * 0.285f, s * 0.855f,
                        s * 0.105f, s * 0.695f,
                        s * 0.105f, s * 0.465f);
            p.AddLine(s * 0.105f, s * 0.465f, s * 0.105f, s * 0.175f);
            p.CloseFigure();
            return p;
        }

        private static PointF[] BoltPoints(int size)
        {
            float s = size;
            return new PointF[]
            {
                new PointF(s * 0.590f, s * 0.195f),
                new PointF(s * 0.305f, s * 0.550f),
                new PointF(s * 0.462f, s * 0.550f),
                new PointF(s * 0.400f, s * 0.815f),
                new PointF(s * 0.700f, s * 0.435f),
                new PointF(s * 0.545f, s * 0.435f)
            };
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
    }
}
