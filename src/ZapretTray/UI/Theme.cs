using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ZapretTray.Core;

namespace ZapretTray.UI
{
    /// <summary>
    /// Единый источник тёмной темы 0.5.0: цвета, шрифты, прямоугольная геометрия 0 px
    /// (без скруглений), проверка контраста WCAG AA (≥ 4.5:1) и нативная тёмная хромировка окон.
    /// </summary>
    public static class Theme
    {
        /// <summary>0.5.0: все углы строго прямые — радиус скругления 0 px.</summary>
        public const int CornerRadius = 0;

        /// <summary>Единая высота кнопок (логические пиксели, масштабируется DPI).</summary>
        public const int ButtonHeight = 32;

        // ------------------------------------------------------------ фон, карточки, границы
        public static readonly Color PageBackground = Color.FromArgb(0x0E, 0x13, 0x1B);   // #0E131B
        public static readonly Color PageBackgroundAlt = Color.FromArgb(0x12, 0x1A, 0x25); // #121A25
        public static readonly Color CardBackground = Color.FromArgb(0x16, 0x1E, 0x29);   // #161E29
        public static readonly Color CardBackgroundTop = Color.FromArgb(0x1A, 0x23, 0x30); // #1A2330
        public static readonly Color CardElevated = Color.FromArgb(0x1D, 0x27, 0x35);     // #1D2735
        public static readonly Color CardBorder = Color.FromArgb(0x24, 0x30, 0x40);        // #243040
        public static readonly Color CardBorderStrong = Color.FromArgb(0x2A, 0x37, 0x49);  // #2A3749
        public static readonly Color Separator = Color.FromArgb(0x24, 0x30, 0x40);         // #243040

        // ------------------------------------------------------------ поля ввода, чипы, меню
        public static readonly Color InputBackground = Color.FromArgb(0x11, 0x19, 0x23);   // #111923
        public static readonly Color InputBorder = Color.FromArgb(0x2A, 0x37, 0x49);       // #2A3749
        public static readonly Color BadgeBackground = Color.FromArgb(0x11, 0x19, 0x23);   // #111923
        public static readonly Color BadgeBorder = Color.FromArgb(0x28, 0x34, 0x45);       // #283445

        public static readonly Color MenuBackground = Color.FromArgb(0x18, 0x21, 0x2D);    // #18212D
        public static readonly Color MenuBorder = Color.FromArgb(0x2A, 0x37, 0x49);        // #2A3749
        public static readonly Color MenuHover = Color.FromArgb(0x24, 0x32, 0x47);         // #243247
        public static readonly Color MenuPressed = Color.FromArgb(0x2D, 0x3F, 0x58);       // #2D3F58
        public static readonly Color MenuDisabledText = Color.FromArgb(0x6F, 0x80, 0x96);  // #6F8096

        // ------------------------------------------------------------ текст
        public static readonly Color TextPrimary = Color.FromArgb(0xEA, 0xF0, 0xF8);       // #EAF0F8
        public static readonly Color TextSecondary = Color.FromArgb(0x95, 0xA6, 0xBC);     // #95A6BC
        public static readonly Color TextMuted = Color.FromArgb(0x7F, 0x93, 0xB0);         // #7F93B0
        public static readonly Color TextOnColor = Color.FromArgb(0xFF, 0xFF, 0xFF);       // #FFFFFF

        // ------------------------------------------------------------ акценты
        public static readonly Color AccentGreen = Color.FromArgb(0x36, 0xCC, 0x86);       // #36CC86
        public static readonly Color AccentYellow = Color.FromArgb(0xF5, 0xB9, 0x42);      // #F5B942
        public static readonly Color AccentRed = Color.FromArgb(0xF0, 0x65, 0x65);         // #F06565
        public static readonly Color AccentBlue = Color.FromArgb(0x5A, 0x9B, 0xFF);        // #5A9BFF
        public static readonly Color AccentNeutral = Color.FromArgb(0x7F, 0x93, 0xB0);     // #7F93B0

        // ------------------------------------------------------------ кнопки
        // #22A06B с белым текстом даёт только 3.33:1, поэтому для основной кнопки взят
        // более тёмный зелёный #188457 (4.69:1), а #22A06B используется как акцент (чекбокс).
        public static readonly Color PrimaryButton = Color.FromArgb(0x18, 0x84, 0x57);    // #188457
        public static readonly Color PrimaryButtonHover = Color.FromArgb(0x15, 0x7A, 0x4F);
        public static readonly Color PrimaryButtonPressed = Color.FromArgb(0x11, 0x68, 0x43);

        public static readonly Color AccentButton = Color.FromArgb(0x2F, 0x6F, 0xE0);     // #2F6FE0
        public static readonly Color AccentButtonHover = Color.FromArgb(0x2A, 0x63, 0xC8);
        public static readonly Color AccentButtonPressed = Color.FromArgb(0x24, 0x56, 0xAD);

        public static readonly Color DangerButton = Color.FromArgb(0xC9, 0x48, 0x4D);     // #C9484D
        public static readonly Color DangerButtonHover = Color.FromArgb(0xB9, 0x3F, 0x45);
        public static readonly Color DangerButtonPressed = Color.FromArgb(0xA6, 0x36, 0x3C);

        public static readonly Color SecondaryButton = Color.FromArgb(0x1E, 0x28, 0x36);  // #1E2836
        public static readonly Color SecondaryButtonHover = Color.FromArgb(0x26, 0x34, 0x47);
        public static readonly Color SecondaryButtonPressed = Color.FromArgb(0x2D, 0x3D, 0x54);
        public static readonly Color SecondaryBorder = Color.FromArgb(0x2E, 0x3B, 0x4E); // #2E3B4E

        public static readonly Color DisabledBackground = Color.FromArgb(0x15, 0x1D, 0x28);
        public static readonly Color DisabledBorder = Color.FromArgb(0x23, 0x2E, 0x3D);
        public static readonly Color DisabledText = Color.FromArgb(0x6F, 0x80, 0x96);     // #6F8096

        // ------------------------------------------------------------ марки проверок и текст-статусы
        public static readonly Color MarkOk = Color.FromArgb(0x36, 0xCC, 0x86);           // #36CC86
        public static readonly Color MarkInfo = Color.FromArgb(0x5A, 0x9B, 0xFF);         // #5A9BFF — инфо-марка «i» (0.5.1)
        public static readonly Color MarkWarn = Color.FromArgb(0xF5, 0xB9, 0x42);         // #F5B942
        public static readonly Color MarkFail = Color.FromArgb(0xF0, 0x65, 0x65);         // #F06565
        public static readonly Color MarkNone = Color.FromArgb(0x7F, 0x93, 0xB0);         // #7F93B0

        public static readonly Color NoticeAmberText = Color.FromArgb(0xFF, 0xD5, 0x87);  // #FFD587
        public static readonly Color ErrorText = Color.FromArgb(0xFF, 0x9B, 0x9B);        // #FF9B9B

        public static readonly Color FocusRing = Color.FromArgb(0x5A, 0x9B, 0xFF);        // #5A9BFF

        public static readonly Font BodyFont = new Font("Segoe UI", 10f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font BodyBoldFont = new Font("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font SmallFont = new Font("Segoe UI", 9.5f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font CardTitleFont = new Font("Segoe UI", 11f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font BannerTitleFont = new Font("Segoe UI", 16f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font ButtonFont = new Font("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Point);

        public static Font Font(float pointSize, FontStyle style)
        {
            return new Font("Segoe UI", pointSize, style, GraphicsUnit.Point);
        }

        // ------------------------------------------------------------ тёмная хромировка Win32

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);

        [DllImport("user32.dll", EntryPoint = "SendMessageW")]
        private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

        /// <summary>WM_MOUSEWHEEL: колесо мыши.</summary>
        public const int WM_MOUSEWHEEL = 0x020A;

        /// <summary>
        /// 0.5.1: передать WM_MOUSEWHEEL ближайшему родителю с AutoScroll (окну статуса), чтобы колесо
        /// над ComboBox/чекбоксом/кнопкой/карточкой прокручивало страницу, а не терялось и не меняло ALT.
        /// </summary>
        public static bool ForwardWheelToScrollParent(Control source, IntPtr wParam, IntPtr lParam)
        {
            if (source == null) return false;
            try
            {
                Control parent = source.Parent;
                while (parent != null)
                {
                    ScrollableControl scroll = parent as ScrollableControl;
                    if (scroll != null && scroll.AutoScroll && scroll.IsHandleCreated)
                    {
                        SendMessage(scroll.Handle, WM_MOUSEWHEEL, wParam, lParam);
                        return true;
                    }
                    parent = parent.Parent;
                }
            }
            catch (Exception) { }
            return false;
        }

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;
        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWA_CAPTION_COLOR = 35;
        private const int DWMWA_TEXT_COLOR = 36;

        private static int ColorRef(Color color)
        {
            return color.R | (color.G << 8) | (color.B << 16);
        }

        private static bool TryDwm(IntPtr hwnd, int attribute, int value)
        {
            try
            {
                int v = value;
                return DwmSetWindowAttribute(hwnd, attribute, ref v, sizeof(int)) == 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Тёмная строка заголовка: DWMWA_USE_IMMERSIVE_DARK_MODE (20), fallback 19;
        /// на Windows 11 дополнительно цвет заголовка, рамки и текста. На старых ОС тихо игнорируется.
        /// </summary>
        public static bool ApplyDarkTitleBar(Form form)
        {
            if (form == null) return false;
            IntPtr hwnd;
            try
            {
                if (!form.IsHandleCreated) return false;
                hwnd = form.Handle;
            }
            catch (Exception)
            {
                return false;
            }
            if (hwnd == IntPtr.Zero) return false;
            bool dark = TryDwm(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, 1);
            if (!dark) dark = TryDwm(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, 1);
            // Цвета есть только в Windows 11; ошибки/неподдержка просто игнорируются.
            TryDwm(hwnd, DWMWA_CAPTION_COLOR, ColorRef(PageBackground));
            TryDwm(hwnd, DWMWA_BORDER_COLOR, ColorRef(CardBorder));
            TryDwm(hwnd, DWMWA_TEXT_COLOR, ColorRef(TextPrimary));
            return dark;
        }

        /// <summary>Тёмная полоса прокрутки и список проводника (SetWindowTheme "DarkMode_Explorer").</summary>
        public static bool ApplyDarkExplorerTheme(Control control)
        {
            if (control == null) return false;
            try
            {
                if (!control.IsHandleCreated) return false;
                IntPtr hwnd = control.Handle;
                if (hwnd == IntPtr.Zero) return false;
                return SetWindowTheme(hwnd, "DarkMode_Explorer", null) == 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Палитра баннера для цвета вердикта.</summary>
        public sealed class BannerPalette
        {
            public Color Background;
            public Color Border;
            public Color Accent;
            public Color Title;
            public Color Text;
        }

        public static BannerPalette BannerPaletteFor(StatusColor color)
        {
            BannerPalette p = new BannerPalette();
            switch (color)
            {
                case StatusColor.Green:
                    p.Background = Color.FromArgb(0x12, 0x29, 0x1F);   // #12291F
                    p.Border = Color.FromArgb(0x1F, 0x51, 0x38);       // #1F5138
                    p.Accent = AccentGreen;
                    p.Title = Color.FromArgb(0x7B, 0xE3, 0xAE);        // #7BE3AE
                    p.Text = Color.FromArgb(0x7B, 0xE3, 0xAE);         // #7BE3AE
                    break;
                case StatusColor.Yellow:
                    p.Background = Color.FromArgb(0x2A, 0x23, 0x13);   // #2A2313
                    p.Border = Color.FromArgb(0x5C, 0x4A, 0x1F);       // #5C4A1F
                    p.Accent = AccentYellow;
                    p.Title = Color.FromArgb(0xFF, 0xD5, 0x87);        // #FFD587
                    p.Text = Color.FromArgb(0xFF, 0xD5, 0x87);         // #FFD587
                    break;
                case StatusColor.Red:
                    p.Background = Color.FromArgb(0x2C, 0x16, 0x18);   // #2C1618
                    p.Border = Color.FromArgb(0x5C, 0x2A, 0x2E);       // #5C2A2E
                    p.Accent = AccentRed;
                    p.Title = Color.FromArgb(0xFF, 0x9B, 0x9B);        // #FF9B9B
                    p.Text = Color.FromArgb(0xFF, 0x9B, 0x9B);         // #FF9B9B
                    break;
                case StatusColor.Blue:
                    p.Background = Color.FromArgb(0x16, 0x24, 0x3D);   // #16243D
                    p.Border = Color.FromArgb(0x2C, 0x4A, 0x80);       // #2C4A80
                    p.Accent = AccentBlue;
                    p.Title = Color.FromArgb(0x9C, 0xC2, 0xFF);        // #9CC2FF
                    p.Text = Color.FromArgb(0x9C, 0xC2, 0xFF);         // #9CC2FF
                    break;
                default:
                    p.Background = Color.FromArgb(0x1B, 0x24, 0x30);   // #1B2430
                    p.Border = Color.FromArgb(0x2A, 0x37, 0x49);       // #2A3749
                    p.Accent = AccentNeutral;
                    p.Title = TextPrimary;                              // #EAF0F8
                    p.Text = Color.FromArgb(0xC5, 0xD0, 0xDF);         // #C5D0DF
                    break;
            }
            return p;
        }

        public static Color MarkColor(CheckMark mark)
        {
            switch (mark)
            {
                case CheckMark.Ok: return MarkOk;
                case CheckMark.Info: return MarkInfo;
                case CheckMark.Warn: return MarkWarn;
                case CheckMark.Fail: return MarkFail;
                default: return MarkNone;
            }
        }

        // ---------------------------------------------------------------- контраст WCAG

        public static double RelativeLuminance(Color c)
        {
            double r = Channel(c.R);
            double g = Channel(c.G);
            double b = Channel(c.B);
            return 0.2126 * r + 0.7152 * g + 0.0722 * b;
        }

        private static double Channel(int value)
        {
            double s = value / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        /// <summary>Коэффициент контраста WCAG (от 1 до 21).</summary>
        public static double ContrastRatio(Color a, Color b)
        {
            double la = RelativeLuminance(a);
            double lb = RelativeLuminance(b);
            double light = Math.Max(la, lb);
            double dark = Math.Min(la, lb);
            return (light + 0.05) / (dark + 0.05);
        }
    }

    public enum FlatButtonStyle
    {
        Primary,
        Accent,
        Danger,
        Secondary
    }

    /// <summary>Плоская тёмная кнопка 0 px (прямоугольная, 1 px рамка): hover/pressed, фокус, disabled.</summary>
    public sealed class FlatButton : Button
    {
        private bool _hover;
        private bool _pressed;
        private string _hint = "";

        public FlatButtonStyle StyleKind { get; set; }

        /// <summary>Текст подсказки (причина недоступности или пояснение); хранится для тестов и скринридера.</summary>
        public string Hint
        {
            get { return _hint; }
            set
            {
                _hint = value ?? "";
                AccessibleDescription = _hint;
            }
        }

        public FlatButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            BackColor = Color.Transparent;
            Font = Theme.ButtonFont;
            TabStop = true;
            Cursor = Cursors.Hand;
            StyleKind = FlatButtonStyle.Secondary;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            if (mevent.Button == MouseButtons.Left)
            {
                _pressed = true;
                Invalidate();
            }
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            _pressed = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            if (!Enabled) { _hover = false; _pressed = false; }
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        // 0.5.1: колесо над кнопкой прокручивает окно статуса, а не теряется.
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Theme.WM_MOUSEWHEEL && Theme.ForwardWheelToScrollParent(this, m.WParam, m.LParam))
            {
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.None;
            Color parentColor = Parent != null ? Parent.BackColor : Theme.CardBackground;
            g.Clear(parentColor);
            if (Width <= 0 || Height <= 0) return;

            Color fill;
            Color fore;
            Color border;
            if (!Enabled)
            {
                fill = Theme.DisabledBackground;
                fore = Theme.DisabledText;
                border = Theme.DisabledBorder;
            }
            else
            {
                switch (StyleKind)
                {
                    case FlatButtonStyle.Primary:
                        fill = _pressed ? Theme.PrimaryButtonPressed : (_hover ? Theme.PrimaryButtonHover : Theme.PrimaryButton);
                        fore = Theme.TextOnColor;
                        border = Theme.PrimaryButtonPressed;
                        break;
                    case FlatButtonStyle.Accent:
                        fill = _pressed ? Theme.AccentButtonPressed : (_hover ? Theme.AccentButtonHover : Theme.AccentButton);
                        fore = Theme.TextOnColor;
                        border = Theme.AccentButtonPressed;
                        break;
                    case FlatButtonStyle.Danger:
                        fill = _pressed ? Theme.DangerButtonPressed : (_hover ? Theme.DangerButtonHover : Theme.DangerButton);
                        fore = Theme.TextOnColor;
                        border = Theme.DangerButtonPressed;
                        break;
                    default:
                        fill = _pressed ? Theme.SecondaryButtonPressed : (_hover ? Theme.SecondaryButtonHover : Theme.SecondaryButton);
                        fore = Theme.TextPrimary;
                        border = _hover ? Theme.FocusRing : Theme.SecondaryBorder;
                        break;
                }
            }

            // Прямоугольник 0 px: заливка + 1 px рамка.
            Rectangle box = new Rectangle(0, 0, Width, Height);
            using (SolidBrush brush = new SolidBrush(fill)) g.FillRectangle(brush, box);
            using (Pen pen = new Pen(border, 1f)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);

            Rectangle textRect = new Rectangle(6, 0, Math.Max(0, Width - 12), Height);
            TextRenderer.DrawText(g, Text ?? "", Font, textRect, fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            if (Focused && Enabled)
            {
                // Прямоугольное кольцо фокуса (0 px).
                int inset = StyleKind == FlatButtonStyle.Secondary ? 2 : 2;
                using (Pen pen = new Pen(Theme.FocusRing, 2f))
                    g.DrawRectangle(pen, inset, inset, Math.Max(0, Width - inset * 2 - 1), Math.Max(0, Height - inset * 2 - 1));
                if (StyleKind != FlatButtonStyle.Secondary)
                {
                    using (Pen white = new Pen(Color.FromArgb(230, Theme.TextOnColor), 1f))
                        g.DrawRectangle(white, inset + 2, inset + 2, Math.Max(0, Width - (inset + 2) * 2 - 1), Math.Max(0, Height - (inset + 2) * 2 - 1));
                }
            }
        }
    }

    /// <summary>Плоский тёмный чекбокс: квадрат 0 px, галочка, прямоугольное кольцо фокуса, disabled.</summary>
    public sealed class FlatCheckBox : CheckBox
    {
        private bool _hover;
        private string _hint = "";
        private bool _wrapText;

        // 0.6.0: длинные подписи (второй чекбокс запуска) переносятся на две строки.
        public bool WrapText
        {
            get { return _wrapText; }
            set
            {
                _wrapText = value;
                Invalidate();
            }
        }

        public string Hint
        {
            get { return _hint; }
            set
            {
                _hint = value ?? "";
                AccessibleDescription = _hint;
            }
        }

        public FlatCheckBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            AutoSize = false;
            FlatStyle = FlatStyle.Flat;
            BackColor = Theme.CardBackground;
            ForeColor = Theme.TextPrimary;
            Font = Theme.BodyFont;
            Cursor = Cursors.Hand;
            UseMnemonic = false;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            if (!Enabled) _hover = false;
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        // 0.5.1: колесо над чекбоксом прокручивает окно статуса, а не теряется.
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Theme.WM_MOUSEWHEEL && Theme.ForwardWheelToScrollParent(this, m.WParam, m.LParam))
            {
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.None;
            g.Clear(BackColor);

            int box = Math.Max(16, Math.Min(20, Height - 8));
            int x = 4;
            int y = (Height - box) / 2;
            Color border = !Enabled ? Theme.DisabledBorder
                : (Checked ? Theme.AccentGreen : (_hover ? Theme.FocusRing : Theme.SecondaryBorder));
            Color fill = !Enabled ? Theme.DisabledBackground
                : (Checked ? Theme.AccentGreen : Theme.InputBackground);
            using (SolidBrush brush = new SolidBrush(fill)) g.FillRectangle(brush, x, y, box, box);
            using (Pen pen = new Pen(border, 1f)) g.DrawRectangle(pen, x, y, box - 1, box - 1);
            if (Checked)
            {
                // Галочка — смысловой элемент, её штрихи могут быть скруглёнными.
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Color mark = Enabled ? Theme.TextOnColor : Theme.DisabledText;
                using (Pen pen = new Pen(mark, Math.Max(2f, box / 8f)))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    PointF[] pts = new PointF[]
                    {
                        new PointF(x + box * 0.24f, y + box * 0.52f),
                        new PointF(x + box * 0.43f, y + box * 0.72f),
                        new PointF(x + box * 0.77f, y + box * 0.29f)
                    };
                    g.DrawLines(pen, pts);
                }
                g.SmoothingMode = SmoothingMode.None;
            }
            if (Focused && Enabled)
            {
                using (Pen pen = new Pen(Theme.FocusRing, 1f))
                    g.DrawRectangle(pen, Math.Max(0, x - 2), Math.Max(0, y - 2), box + 4, box + 4);
            }

            Color fore = Enabled ? ForeColor : Theme.DisabledText;
            int textX = x + box + 8;
            Rectangle textRect = new Rectangle(textX, 0, Math.Max(0, Width - textX - 2), Height);
            TextFormatFlags textFlags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPrefix;
            if (_wrapText) textFlags |= TextFormatFlags.WordBreak;
            else textFlags |= TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(g, Text ?? "", Font, textRect, fore, textFlags);
        }
    }

    /// <summary>Тёмная прямоугольная карточка 0 px: тонкая рамка 1 px и мягкая тень.</summary>
    public class CardPanel : Panel
    {
        public float UiScale { get; set; }
        public bool DrawShadow { get; set; }
        /// <summary>0.5.0: радиус всегда 0 px (прямые углы).</summary>
        public int CornerRadius { get { return Theme.CornerRadius; } }

        public CardPanel()
        {
            UiScale = 1f;
            DrawShadow = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            // Дочерние элементы (кнопки, подписи) рисуют фон по BackColor родителя; он равен фону карточки.
            BackColor = Theme.CardBackground;
            Margin = new Padding(0);
        }

        // 0.5.1: колесо над карточкой (и над её подписями) прокручивает окно статуса.
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Theme.WM_MOUSEWHEEL && Theme.ForwardWheelToScrollParent(this, m.WParam, m.LParam))
            {
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.None;
            g.Clear(Theme.PageBackground);
            float scale = UiScale > 0 ? UiScale : 1f;
            int inset = DrawShadow ? Math.Max(2, (int)Math.Round(4f * scale)) : 0;
            if (Width <= inset * 2 + 2 || Height <= inset * 2 + 2) return;

            if (DrawShadow)
            {
                // Мягкая тень: несколько полупрозрачных прямоугольных слоёв со смещением вниз.
                for (int i = 0; i < 4; i++)
                {
                    int grow = Math.Max(1, (int)Math.Round((4 - i) * 1.0f * scale));
                    Rectangle shadow = new Rectangle(
                        inset - grow, inset - grow + Math.Max(1, (int)Math.Round(2f * scale)),
                        Width - 2 * (inset - grow), Height - 2 * inset + 2 * grow - Math.Max(1, (int)Math.Round(2f * scale)));
                    if (shadow.Width <= 1 || shadow.Height <= 1) continue;
                    int alpha = 14 + i * 9;
                    using (SolidBrush sb = new SolidBrush(Color.FromArgb(alpha, 0, 0, 0)))
                        g.FillRectangle(sb, shadow);
                }
            }

            // Прямоугольник 0 px: заливка + 1 px рамка.
            Rectangle box = new Rectangle(inset, inset, Width - 2 * inset, Height - 2 * inset - (DrawShadow ? 1 : 0));
            if (box.Width <= 0 || box.Height <= 0) return;
            using (SolidBrush brush = new SolidBrush(Theme.CardBackground)) g.FillRectangle(brush, box);
            using (Pen pen = new Pen(Theme.CardBorder, 1f)) g.DrawRectangle(pen, box.X, box.Y, box.Width - 1, box.Height - 1);
        }
    }

    /// <summary>Верхний баннер вердикта 0 px: прямоугольная полоса во всю ширину, рамка 1 px, акцент слева 4 px.</summary>
    public sealed class BannerPanel : Panel
    {
        private readonly float _scale;
        private readonly float _fontSim;
        private StatusColor _color = StatusColor.Gray;
        private TrayIconKind _iconKind = TrayIconKind.NotConfigured;
        private string _title = "";
        private string _description = "";
        private Bitmap _icon;
        private int _iconSize;
        private Font _titleFont;
        private Font _descFont;

        public string TitleText { get { return _title; } }
        public string DescriptionText { get { return _description; } }
        public StatusColor ColorKind { get { return _color; } }

        public BannerPanel(float scale, float fontSim)
        {
            _scale = scale > 0 ? scale : 1f;
            _fontSim = fontSim > 0 ? fontSim : 1f;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.PageBackground;
            Margin = new Padding(0);
            _titleFont = Theme.Font(16f * _fontSim, FontStyle.Bold);
            _descFont = Theme.Font(10f * _fontSim, FontStyle.Regular);
        }

        private int Px(int logical)
        {
            return (int)Math.Round(logical * _scale);
        }

        public void SetContent(StatusColor color, TrayIconKind iconKind, string title, string description)
        {
            int wantedIcon = Px(48);
            if (_icon != null && _iconKind == iconKind && _iconSize == wantedIcon) { }
            else
            {
                if (_icon != null) { try { _icon.Dispose(); } catch (Exception) { } _icon = null; }
            }
            _color = color;
            _iconKind = iconKind;
            _title = title ?? "";
            _description = description ?? "";
            _iconSize = wantedIcon;
            if (_icon == null) _icon = IconFactory.CreateStatusBitmap(iconKind, _iconSize);
            Invalidate();
        }

        private int PadH { get { return Px(16); } }
        private int PadV { get { return Px(16); } }
        private int Gap { get { return Px(16); } }
        private int AccentWidth { get { return Px(4); } }
        private int ContentLeft { get { return AccentWidth + PadH; } }

        private int TextWidth(int width)
        {
            return Math.Max(Px(80), width - ContentLeft - _iconSize - Gap - PadH);
        }

        public int MeasureHeight(int width)
        {
            int textWidth = TextWidth(width);
            Size titleSize = TextRenderer.MeasureText(string.IsNullOrEmpty(_title) ? " " : _title, _titleFont,
                new Size(textWidth, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            Size descSize = TextRenderer.MeasureText(string.IsNullOrEmpty(_description) ? " " : _description, _descFont,
                new Size(textWidth, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int textHeight = titleSize.Height + Px(2) + descSize.Height;
            return Math.Max(_iconSize, textHeight) + PadV * 2;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.None;
            g.Clear(Theme.PageBackground);
            if (Width <= 1 || Height <= 1) return;
            Theme.BannerPalette palette = Theme.BannerPaletteFor(_color);
            // Прямоугольная полоса во всю ширину: фон, акцентная полоса слева 4 px, рамка 1 px.
            using (SolidBrush brush = new SolidBrush(palette.Background))
                g.FillRectangle(brush, 0, 0, Width, Height);
            if (Height > 2)
            {
                using (SolidBrush accent = new SolidBrush(palette.Accent))
                    g.FillRectangle(accent, 0, 0, AccentWidth, Height);
            }
            using (Pen pen = new Pen(palette.Border, 1f))
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);

            int iconX = ContentLeft;
            int iconY = PadV;
            if (_icon != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(_icon, new Rectangle(iconX, iconY, _iconSize, _iconSize));
            }

            int textX = ContentLeft + _iconSize + Gap;
            int textWidth = Math.Max(1, Width - textX - PadH);
            Size titleSize = TextRenderer.MeasureText(_title, _titleFont, new Size(textWidth, 0),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            Rectangle titleRect = new Rectangle(textX, PadV, textWidth, titleSize.Height);
            TextRenderer.DrawText(g, _title, _titleFont, titleRect, palette.Title,
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.Top | TextFormatFlags.Left);

            Rectangle descRect = new Rectangle(textX, PadV + titleSize.Height + Px(2), textWidth,
                Math.Max(1, Height - PadV * 2 - titleSize.Height - Px(2)));
            TextRenderer.DrawText(g, _description, _descFont, descRect, palette.Text,
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.Top | TextFormatFlags.Left);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_icon != null) { try { _icon.Dispose(); } catch (Exception) { } _icon = null; }
                if (_titleFont != null) { try { _titleFont.Dispose(); } catch (Exception) { } _titleFont = null; }
                if (_descFont != null) { try { _descFont.Dispose(); } catch (Exception) { } _descFont = null; }
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>Тёмный выпадающий список ALT (OwnerDraw): закрытое поле и список читаемы на тёмном фоне.</summary>
    public sealed class DarkComboBox : ComboBox
    {
        public DarkComboBox()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            DropDownStyle = ComboBoxStyle.DropDownList;
            FlatStyle = FlatStyle.Flat;
            BackColor = Theme.InputBackground;
            ForeColor = Theme.TextPrimary;
            IntegralHeight = false;
            ItemHeight = 24;
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= Items.Count) return;
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Color background = !Enabled ? Theme.DisabledBackground
                : (selected ? Theme.MenuHover : Theme.InputBackground);
            using (SolidBrush brush = new SolidBrush(background))
                e.Graphics.FillRectangle(brush, e.Bounds);
            string text = GetItemText(Items[e.Index]);
            Color fore = !Enabled ? Theme.DisabledText : Theme.TextPrimary;
            Rectangle textRect = new Rectangle(e.Bounds.X + 10, e.Bounds.Y,
                Math.Max(0, e.Bounds.Width - 20), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, text, Font, textRect, fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (selected && Enabled)
            {
                using (Pen pen = new Pen(Theme.FocusRing, 1f))
                    e.Graphics.DrawRectangle(pen, e.Bounds.X, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 1), Math.Max(0, e.Bounds.Height - 1));
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyDarkExplorerTheme(this);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Invalidate();
        }

        protected override void OnSelectedIndexChanged(EventArgs e)
        {
            base.OnSelectedIndexChanged(e);
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Invalidate();
        }

        private void PaintClosed(Graphics g)
        {
            // Закрытое поле ComboBox рисуем сами: прямоугольник 0 px, рамка 1 px, без системной светлой кнопки.
            g.SmoothingMode = SmoothingMode.None;
            if (Width <= 1 || Height <= 1) return;
            // Заливаем только собственные границы: Graphics.Clear затёр бы весь HDC (WM_PRINT/DrawToBitmap).
            Color parent = Parent != null ? Parent.BackColor : Theme.CardBackground;
            using (SolidBrush back = new SolidBrush(parent)) g.FillRectangle(back, 0, 0, Width, Height);
            Color fill = Enabled ? Theme.InputBackground : Theme.DisabledBackground;
            Color border = !Enabled ? Theme.DisabledBorder : (Focused ? Theme.FocusRing : Theme.InputBorder);
            using (SolidBrush brush = new SolidBrush(fill)) g.FillRectangle(brush, 0, 0, Width, Height);
            using (Pen pen = new Pen(border, 1f)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            string text = SelectedIndex >= 0 && SelectedIndex < Items.Count ? GetItemText(Items[SelectedIndex]) : "";
            Color fore = Enabled ? Theme.TextPrimary : Theme.DisabledText;
            int right = Math.Max(0, Width - 28);
            Rectangle textRect = new Rectangle(12, 0, Math.Max(0, right - 12), Height);
            TextRenderer.DrawText(g, text, Font, textRect, fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            // Шеврон вместо системной стрелки (смысловая стрелка, прямые штрихи).
            int cx = Width - 16;
            int cy = Height / 2;
            using (Pen chevron = new Pen(Enabled ? Theme.TextSecondary : Theme.DisabledText, 1.5f))
            {
                chevron.StartCap = LineCap.Flat;
                chevron.EndCap = LineCap.Flat;
                chevron.LineJoin = LineJoin.Miter;
                g.DrawLines(chevron, new PointF[]
                {
                    new PointF(cx - 4.5f, cy - 2f),
                    new PointF(cx, cy + 2.5f),
                    new PointF(cx + 4.5f, cy - 2f)
                });
            }
        }

        protected override void WndProc(ref Message m)
        {
            // 0.5.1: закрытый ComboBox не меняет выбранный ALT колесом мыши — колесо уходит
            // родителю (окну статуса) для прокрутки страницы; раскрытый список ведёт себя обычно.
            if (m.Msg == Theme.WM_MOUSEWHEEL && !DroppedDown)
            {
                Theme.ForwardWheelToScrollParent(this, m.WParam, m.LParam);
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
            if (!IsHandleCreated) return;
            if (m.Msg == 0x000F)
            {
                using (Graphics g = Graphics.FromHwnd(Handle)) PaintClosed(g);
            }
            else if (m.Msg == 0x0318 || m.Msg == 0x0317)
            {
                // WM_PRINT/WM_PRINTCLIENT: так DrawToBitmap и скриншоты получают клиентскую часть.
                // Для WM_PRINT рисуем только при флаге PRF_CLIENT (0x4).
                if (m.Msg == 0x0318 || (((long)m.LParam) & 4L) != 0)
                {
                    using (Graphics g = Graphics.FromHdc(m.WParam)) PaintClosed(g);
                }
            }
        }
    }

    /// <summary>Тёмное текстовое поле без системной светлой рамки; помещается в InputHostPanel.</summary>
    public sealed class DarkTextBox : TextBox
    {
        public DarkTextBox()
        {
            BorderStyle = BorderStyle.None;
            BackColor = Theme.InputBackground;
            ForeColor = Theme.TextPrimary;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyDarkExplorerTheme(this);
        }
    }

    /// <summary>Прямоугольная тёмная рамка 0 px вокруг DarkTextBox; при фокусе подсвечивается акцентом.</summary>
    public sealed class InputHostPanel : Panel
    {
        private Control _child;

        public InputHostPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBackground;
            Padding = new Padding(1);
            Margin = new Padding(0);
        }

        public void Attach(Control child)
        {
            _child = child;
            if (child == null) return;
            child.Enter += delegate { Invalidate(); };
            child.Leave += delegate { Invalidate(); };
            child.GotFocus += delegate { Invalidate(); };
            child.LostFocus += delegate { Invalidate(); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.None;
            if (Width <= 1 || Height <= 1) return;
            Color parent = Parent != null ? Parent.BackColor : Theme.CardBackground;
            using (SolidBrush back = new SolidBrush(parent)) g.FillRectangle(back, 0, 0, Width, Height);
            bool focused = _child != null && _child.Focused;
            using (SolidBrush brush = new SolidBrush(Theme.InputBackground)) g.FillRectangle(brush, 0, 0, Width, Height);
            using (Pen pen = new Pen(focused ? Theme.FocusRing : Theme.InputBorder, 1f))
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }
    }

    /// <summary>Тёмная цветовая таблица и рендерер для контекстного меню трея.</summary>
    public sealed class TrayColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.MenuBackground; } }
        public override Color MenuBorder { get { return Theme.MenuBorder; } }
        public override Color MenuItemBorder { get { return Theme.MenuHover; } }
        public override Color MenuItemSelected { get { return Theme.MenuHover; } }
        public override Color MenuItemSelectedGradientBegin { get { return Theme.MenuHover; } }
        public override Color MenuItemSelectedGradientEnd { get { return Theme.MenuHover; } }
        public override Color MenuItemPressedGradientBegin { get { return Theme.MenuPressed; } }
        public override Color MenuItemPressedGradientEnd { get { return Theme.MenuPressed; } }
        public override Color ImageMarginGradientBegin { get { return Theme.MenuBackground; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.MenuBackground; } }
        public override Color ImageMarginGradientEnd { get { return Theme.MenuBackground; } }
        public override Color SeparatorDark { get { return Theme.MenuBorder; } }
        public override Color SeparatorLight { get { return Theme.MenuBorder; } }
        public override Color CheckBackground { get { return Theme.MenuHover; } }
        public override Color CheckSelectedBackground { get { return Theme.MenuPressed; } }
        public override Color CheckPressedBackground { get { return Theme.MenuPressed; } }
        public override Color ToolStripBorder { get { return Theme.MenuBorder; } }
        public override Color ToolStripGradientBegin { get { return Theme.MenuBackground; } }
        public override Color ToolStripGradientMiddle { get { return Theme.MenuBackground; } }
        public override Color ToolStripGradientEnd { get { return Theme.MenuBackground; } }
    }

    public sealed class TrayMenuRenderer : ToolStripProfessionalRenderer
    {
        public TrayMenuRenderer() : base(new TrayColorTable())
        {
            RoundedEdges = false;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (SolidBrush brush = new SolidBrush(Theme.MenuBackground))
                e.Graphics.FillRectangle(brush, new Rectangle(Point.Empty, e.ToolStrip.Size));
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            Rectangle r = new Rectangle(0, 0, Math.Max(1, e.ToolStrip.Width - 1), Math.Max(1, e.ToolStrip.Height - 1));
            using (Pen pen = new Pen(Theme.MenuBorder, 1f))
                e.Graphics.DrawRectangle(pen, r);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            ToolStripMenuItem item = e.Item as ToolStripMenuItem;
            if (item == null)
            {
                base.OnRenderMenuItemBackground(e);
                return;
            }
            Rectangle bounds = new Rectangle(0, 0, item.Width, item.Height);
            Color fill = Theme.MenuBackground;
            if (item.Enabled && (item.Selected || item.Pressed))
                fill = item.Pressed ? Theme.MenuPressed : Theme.MenuHover;
            using (SolidBrush brush = new SolidBrush(fill))
                e.Graphics.FillRectangle(brush, bounds);
            if (item.Selected && item.Enabled)
            {
                Rectangle r = new Rectangle(4, 0, Math.Max(0, item.Width - 8), item.Height);
                using (Pen pen = new Pen(Theme.MenuBorder, 1f))
                    e.Graphics.DrawRectangle(pen, r.X, r.Y, Math.Max(0, r.Width - 1), Math.Max(0, r.Height - 1));
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Theme.TextPrimary : Theme.MenuDisabledText;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (Pen pen = new Pen(Theme.MenuBorder, 1f))
                e.Graphics.DrawLine(pen, 10, y, Math.Max(11, e.Item.Width - 10), y);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle area = e.ImageRectangle;
            int size = 16;
            int x = area.X + Math.Max(0, (area.Width - size) / 2);
            int y = area.Y + Math.Max(0, (area.Height - size) / 2);
            // Прямоугольный чекбокс меню 0 px с рамкой 1 px (без скруглений).
            e.Graphics.SmoothingMode = SmoothingMode.None;
            using (SolidBrush fill = new SolidBrush(Theme.InputBackground))
                e.Graphics.FillRectangle(fill, x, y, size, size);
            using (Pen border = new Pen(e.Item.Selected ? Theme.FocusRing : Theme.MenuBorder, 1f))
                e.Graphics.DrawRectangle(border, x, y, size - 1, size - 1);
            if (e.Item.Enabled)
            {
                // Галочка — смысловой элемент; штрихи со скруглёнными концами.
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (Pen check = new Pen(Theme.MarkOk, 2f))
                {
                    check.StartCap = LineCap.Round;
                    check.EndCap = LineCap.Round;
                    check.LineJoin = LineJoin.Round;
                    e.Graphics.DrawLines(check, new PointF[]
                    {
                        new PointF(x + 4f, y + 8.2f),
                        new PointF(x + 7f, y + 11.2f),
                        new PointF(x + 12.2f, y + 5f)
                    });
                }
            }
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = e.Item.Enabled ? Theme.TextPrimary : Theme.MenuDisabledText;
            base.OnRenderArrow(e);
        }
    }
}
