using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using ZapretTray.Core;

namespace ZapretTray.UI
{
    /// <summary>Цвета, шрифты, скруглённые фигуры и проверка контраста (WCAG AA ≥ 4.5:1).</summary>
    public static class Theme
    {
        public static readonly Color PageBackground = Color.FromArgb(244, 246, 250);   // #F4F6FA
        public static readonly Color CardBackground = Color.FromArgb(255, 255, 255);
        public static readonly Color CardBorder = Color.FromArgb(221, 227, 236);
        public static readonly Color Separator = Color.FromArgb(232, 236, 242);

        public static readonly Color TextPrimary = Color.FromArgb(26, 36, 51);        // #1A2433
        public static readonly Color TextSecondary = Color.FromArgb(74, 86, 102);     // #4A5666
        public static readonly Color TextMuted = Color.FromArgb(95, 107, 122);        // #5F6B7A

        public static readonly Color PrimaryButton = Color.FromArgb(21, 122, 52);     // #157A34
        public static readonly Color PrimaryButtonHover = Color.FromArgb(18, 105, 44);
        public static readonly Color PrimaryButtonPressed = Color.FromArgb(15, 90, 38);

        public static readonly Color AccentButton = Color.FromArgb(26, 95, 196);      // #1A5FC4
        public static readonly Color AccentButtonHover = Color.FromArgb(22, 83, 172);
        public static readonly Color AccentButtonPressed = Color.FromArgb(18, 69, 148);

        public static readonly Color DangerButton = Color.FromArgb(179, 38, 30);      // #B3261E
        public static readonly Color DangerButtonHover = Color.FromArgb(156, 32, 25);
        public static readonly Color DangerButtonPressed = Color.FromArgb(132, 27, 21);

        public static readonly Color SecondaryButton = Color.FromArgb(255, 255, 255);
        public static readonly Color SecondaryButtonHover = Color.FromArgb(238, 243, 251);
        public static readonly Color SecondaryButtonPressed = Color.FromArgb(226, 234, 246);
        public static readonly Color SecondaryBorder = Color.FromArgb(195, 204, 216);

        public static readonly Color DisabledBackground = Color.FromArgb(232, 236, 241);
        public static readonly Color DisabledBorder = Color.FromArgb(213, 220, 230);
        public static readonly Color DisabledText = Color.FromArgb(107, 118, 132);

        public static readonly Color MarkOk = Color.FromArgb(21, 122, 52);
        public static readonly Color MarkWarn = Color.FromArgb(138, 90, 0);
        public static readonly Color MarkFail = Color.FromArgb(179, 38, 30);
        public static readonly Color MarkNone = Color.FromArgb(95, 107, 122);

        public static readonly Color NoticeAmberText = Color.FromArgb(107, 74, 0);
        public static readonly Color ErrorText = Color.FromArgb(140, 29, 24);

        public static readonly Color FocusRing = Color.FromArgb(26, 95, 196);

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
                    p.Background = Color.FromArgb(227, 244, 232);
                    p.Border = Color.FromArgb(169, 216, 183);
                    p.Accent = Color.FromArgb(21, 122, 52);
                    p.Title = Color.FromArgb(15, 90, 38);
                    p.Text = Color.FromArgb(18, 58, 36);
                    break;
                case StatusColor.Yellow:
                    p.Background = Color.FromArgb(255, 244, 214);
                    p.Border = Color.FromArgb(232, 199, 102);
                    p.Accent = Color.FromArgb(154, 103, 0);
                    p.Title = Color.FromArgb(107, 74, 0);
                    p.Text = Color.FromArgb(77, 54, 0);
                    break;
                case StatusColor.Red:
                    p.Background = Color.FromArgb(253, 231, 229);
                    p.Border = Color.FromArgb(240, 169, 162);
                    p.Accent = Color.FromArgb(179, 38, 30);
                    p.Title = Color.FromArgb(140, 29, 24);
                    p.Text = Color.FromArgb(78, 23, 19);
                    break;
                case StatusColor.Blue:
                    p.Background = Color.FromArgb(228, 238, 252);
                    p.Border = Color.FromArgb(168, 199, 245);
                    p.Accent = Color.FromArgb(26, 95, 196);
                    p.Title = Color.FromArgb(22, 74, 153);
                    p.Text = Color.FromArgb(27, 43, 69);
                    break;
                default:
                    p.Background = Color.FromArgb(236, 239, 243);
                    p.Border = Color.FromArgb(203, 210, 219);
                    p.Accent = Color.FromArgb(95, 107, 122);
                    p.Title = Color.FromArgb(46, 55, 66);
                    p.Text = Color.FromArgb(58, 68, 80);
                    break;
            }
            return p;
        }

        public static Color MarkColor(CheckMark mark)
        {
            switch (mark)
            {
                case CheckMark.Ok: return MarkOk;
                case CheckMark.Warn: return MarkWarn;
                case CheckMark.Fail: return MarkFail;
                default: return MarkNone;
            }
        }

        public static GraphicsPath RoundedRect(RectangleF box, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (box.Width <= 0 || box.Height <= 0) return path;
            float d = Math.Min(radius * 2f, Math.Min(box.Width, box.Height));
            if (d <= 0.5f)
            {
                path.AddRectangle(box);
                return path;
            }
            path.AddArc(box.Left, box.Top, d, d, 180, 90);
            path.AddArc(box.Right - d, box.Top, d, d, 270, 90);
            path.AddArc(box.Right - d, box.Bottom - d, d, d, 0, 90);
            path.AddArc(box.Left, box.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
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

    /// <summary>Плоская кнопка со своим рисованием: скругление, hover/pressed, фокус, disabled.</summary>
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

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentColor = Parent != null ? Parent.BackColor : Theme.CardBackground;
            g.Clear(parentColor);

            Color fill;
            Color fore;
            Color border = Color.Empty;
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
                        fore = Color.White;
                        break;
                    case FlatButtonStyle.Accent:
                        fill = _pressed ? Theme.AccentButtonPressed : (_hover ? Theme.AccentButtonHover : Theme.AccentButton);
                        fore = Color.White;
                        break;
                    case FlatButtonStyle.Danger:
                        fill = _pressed ? Theme.DangerButtonPressed : (_hover ? Theme.DangerButtonHover : Theme.DangerButton);
                        fore = Color.White;
                        break;
                    default:
                        fill = _pressed ? Theme.SecondaryButtonPressed : (_hover ? Theme.SecondaryButtonHover : Theme.SecondaryButton);
                        fore = Theme.TextPrimary;
                        border = Theme.SecondaryBorder;
                        break;
                }
            }

            RectangleF box = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            float radius = Math.Max(3f, Height * 0.22f);
            using (GraphicsPath path = Theme.RoundedRect(box, radius))
            {
                using (SolidBrush brush = new SolidBrush(fill)) g.FillPath(brush, path);
                if (!border.IsEmpty)
                {
                    using (Pen pen = new Pen(border, 1f)) g.DrawPath(pen, path);
                }
            }

            Rectangle textRect = new Rectangle(4, 0, Math.Max(0, Width - 8), Height);
            TextRenderer.DrawText(g, Text ?? "", Font, textRect, fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            if (Focused && Enabled && ShowFocusCues)
            {
                using (Pen pen = new Pen(fore, 1f))
                {
                    pen.DashStyle = DashStyle.Dot;
                    RectangleF ring = new RectangleF(3f, 3f, Width - 6f, Height - 6f);
                    using (GraphicsPath path = Theme.RoundedRect(ring, Math.Max(2f, radius - 2f)))
                        g.DrawPath(pen, path);
                }
            }
        }
    }

    /// <summary>Плоский чекбокс в стиле окна: квадрат со скруглением, галочка, фокус, disabled.</summary>
    public sealed class FlatCheckBox : CheckBox
    {
        private bool _hover;
        private string _hint = "";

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

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            int box = Math.Max(14, Math.Min(20, Height - 8));
            float x = 2f;
            float y = (Height - box) / 2f;
            RectangleF boxRect = new RectangleF(x, y, box, box);
            Color border = !Enabled ? Theme.DisabledBorder : (Checked ? Theme.PrimaryButton : (_hover ? Theme.AccentButton : Theme.SecondaryBorder));
            Color fill = !Enabled ? Theme.DisabledBackground : (Checked ? Theme.PrimaryButton : Color.White);
            using (GraphicsPath path = Theme.RoundedRect(boxRect, 4f))
            {
                using (SolidBrush brush = new SolidBrush(fill)) g.FillPath(brush, path);
                using (Pen pen = new Pen(border, 1.5f)) g.DrawPath(pen, path);
            }
            if (Checked)
            {
                Color mark = Enabled ? Color.White : Theme.DisabledText;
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
            }
            if (Focused && Enabled && ShowFocusCues)
            {
                RectangleF ring = new RectangleF(x - 2f, y - 2f, box + 4f, box + 4f);
                using (Pen pen = new Pen(Theme.FocusRing, 1f))
                {
                    pen.DashStyle = DashStyle.Dot;
                    using (GraphicsPath path = Theme.RoundedRect(ring, 6f)) g.DrawPath(pen, path);
                }
            }

            Color fore = Enabled ? ForeColor : Theme.DisabledText;
            int textX = (int)Math.Ceiling(x + box + 10f);
            Rectangle textRect = new Rectangle(textX, 0, Math.Max(0, Width - textX - 2), Height);
            TextRenderer.DrawText(g, Text ?? "", Font, textRect, fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>Белая карточка со скруглёнными углами (рисуется в OnPaint).</summary>
    public class CardPanel : Panel
    {
        public float UiScale { get; set; }
        public int LogicalRadius { get; set; }

        public CardPanel()
        {
            UiScale = 1f;
            LogicalRadius = 14;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.PageBackground;
            Margin = new Padding(0);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.PageBackground);
            RectangleF box = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            float radius = LogicalRadius * (UiScale > 0 ? UiScale : 1f);
            using (GraphicsPath path = Theme.RoundedRect(box, radius))
            {
                using (SolidBrush brush = new SolidBrush(Theme.CardBackground)) g.FillPath(brush, path);
                using (Pen pen = new Pen(Theme.CardBorder, 1f)) g.DrawPath(pen, path);
            }
        }
    }

    /// <summary>Верхний баннер вердикта: крупная иконка, жирный заголовок, пояснение.</summary>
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
            if (_icon != null && _iconKind == iconKind && _iconSize == Px(52)) { }
            else
            {
                if (_icon != null) { try { _icon.Dispose(); } catch (Exception) { } _icon = null; }
            }
            _color = color;
            _iconKind = iconKind;
            _title = title ?? "";
            _description = description ?? "";
            _iconSize = Px(52);
            if (_icon == null) _icon = IconFactory.CreateStatusBitmap(iconKind, _iconSize);
            Invalidate();
        }

        private int PadH { get { return Px(24); } }
        private int PadV { get { return Px(18); } }
        private int Gap { get { return Px(18); } }

        private int TextWidth(int width)
        {
            return Math.Max(Px(80), width - PadH * 2 - _iconSize - Gap);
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
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.PageBackground);
            Theme.BannerPalette palette = Theme.BannerPaletteFor(_color);
            RectangleF box = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            float radius = 16f * _scale;
            using (GraphicsPath path = Theme.RoundedRect(box, radius))
            {
                using (SolidBrush brush = new SolidBrush(palette.Background)) g.FillPath(brush, path);
                using (Pen pen = new Pen(palette.Border, 1f)) g.DrawPath(pen, path);
            }

            int iconX = PadH;
            int iconY = PadV;
            if (_icon != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(_icon, new Rectangle(iconX, iconY, _iconSize, _iconSize));
            }

            int textX = PadH + _iconSize + Gap;
            int textWidth = TextWidth(Width);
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

    /// <summary>Плоская цветовая таблица и рендерер для контекстного меню трея в стиле окна.</summary>
    public sealed class TrayColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.CardBackground; } }
        public override Color MenuBorder { get { return Theme.CardBorder; } }
        public override Color MenuItemBorder { get { return Theme.AccentButton; } }
        public override Color MenuItemSelected { get { return Color.FromArgb(228, 238, 252); } }
        public override Color MenuItemSelectedGradientBegin { get { return Color.FromArgb(228, 238, 252); } }
        public override Color MenuItemSelectedGradientEnd { get { return Color.FromArgb(228, 238, 252); } }
        public override Color MenuItemPressedGradientBegin { get { return Color.FromArgb(228, 238, 252); } }
        public override Color MenuItemPressedGradientEnd { get { return Color.FromArgb(228, 238, 252); } }
        public override Color ImageMarginGradientBegin { get { return Theme.CardBackground; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.CardBackground; } }
        public override Color ImageMarginGradientEnd { get { return Theme.CardBackground; } }
        public override Color SeparatorDark { get { return Theme.Separator; } }
        public override Color SeparatorLight { get { return Theme.Separator; } }
        public override Color CheckBackground { get { return Color.FromArgb(228, 238, 252); } }
        public override Color CheckSelectedBackground { get { return Color.FromArgb(210, 226, 250); } }
        public override Color CheckPressedBackground { get { return Color.FromArgb(210, 226, 250); } }
    }

    public sealed class TrayMenuRenderer : ToolStripProfessionalRenderer
    {
        public TrayMenuRenderer() : base(new TrayColorTable())
        {
            RoundedEdges = false;
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            ToolStripMenuItem item = e.Item as ToolStripMenuItem;
            if (item == null)
            {
                base.OnRenderMenuItemBackground(e);
                return;
            }
            if (item.Selected && item.Enabled)
            {
                Rectangle r = new Rectangle(4, 0, Math.Max(0, item.Width - 8), item.Height);
                using (SolidBrush brush = new SolidBrush(Color.FromArgb(228, 238, 252)))
                    e.Graphics.FillRectangle(brush, r);
                using (Pen pen = new Pen(Color.FromArgb(168, 199, 245)))
                    e.Graphics.DrawRectangle(pen, r.X, r.Y, r.Width - 1, r.Height - 1);
            }
            else
            {
                using (SolidBrush brush = new SolidBrush(Theme.CardBackground))
                    e.Graphics.FillRectangle(brush, new Rectangle(0, 0, item.Width, item.Height));
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Theme.TextPrimary : Theme.DisabledText;
            base.OnRenderItemText(e);
        }
    }
}
