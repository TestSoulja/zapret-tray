using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ZapretTray.Core;

namespace ZapretTray.UI
{
    /// <summary>
    /// 0.6.5: иконка — зелёный ASCII-енот на тёмной подложке #121821.
    /// Форма всегда одна (ASCII-арт 64x30, альфа-маска совпадает для всех статусов),
    /// статус — только цвет енота: Running #36CC86, предупреждения #F5B942,
    /// Off/Conflict #F06565, Busy #5A9BFF, NotConfigured #C6D0DD. Других фигур и точек нет.
    /// Иконка приложения (app.ico) — тот же зелёный ASCII-енот без статуса.
    /// </summary>
    public static class IconFactory
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        private static readonly Color TrayBack = RaccoonArt.TrayBackColor;             // #121821
        private static readonly Color AppInk = RaccoonArt.LogoGreen;                  // #36CC86
        private static readonly Color NotConfiguredGray = Color.FromArgb(0xC6, 0xD0, 0xDD);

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

        /// <summary>Цвет ASCII-енота для статуса (палитра тёмной темы 0.5.0).</summary>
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

        /// <summary>Иконка трея: ASCII-енот цветом статуса на тёмной подложке #121821.</summary>
        public static Bitmap CreateStatusBitmap(TrayIconKind kind, int size)
        {
            return CreateRaccoonBitmap(IndicatorColor(kind), size);
        }

        /// <summary>Иконка приложения (app.ico): тот же ASCII-енот, зелёный #36CC86 на #121821.</summary>
        public static Bitmap CreateAppBitmap(int size)
        {
            return CreateRaccoonBitmap(AppInk, size);
        }

        private static Bitmap CreateRaccoonBitmap(Color ink, int size)
        {
            if (size < 12) size = 12;
            if (size > 256) size = 256;
            byte[] mask = RaccoonArt.GetAsciiMask(size);
            Bitmap bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            Rectangle rect = new Rectangle(0, 0, size, size);
            BitmapData data = bitmap.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                int[] pixels = new int[size * size];
                int bgArgb = Color.FromArgb(255, TrayBack.R, TrayBack.G, TrayBack.B).ToArgb();
                for (int i = 0; i < pixels.Length; i++)
                {
                    int a = mask[i];
                    if (a <= 0)
                    {
                        pixels[i] = bgArgb;
                    }
                    else if (a >= 255)
                    {
                        pixels[i] = Color.FromArgb(255, ink.R, ink.G, ink.B).ToArgb();
                    }
                    else
                    {
                        int r = (ink.R * a + TrayBack.R * (255 - a)) / 255;
                        int g = (ink.G * a + TrayBack.G * (255 - a)) / 255;
                        int b = (ink.B * a + TrayBack.B * (255 - a)) / 255;
                        pixels[i] = Color.FromArgb(255, r, g, b).ToArgb();
                    }
                }
                Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
            }
            finally
            {
                bitmap.UnlockBits(data);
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
    }
}
