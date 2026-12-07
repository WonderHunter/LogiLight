// Owner-drawn dark controls: theme, card, dropdown, slider, colour swatch + palette, toggle, preset chip, icon button, live preview.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LogiLight
{
    static class Theme
    {
        public static readonly Color Bg = C(0x111114), Surface = C(0x1A1A1F), Surface2 = C(0x24242B), Hover = C(0x2E2E37),
            Border = C(0x2C2C34), Text = C(0xEDEDF2), Sub = C(0x9696A2), Faint = C(0x5C5C67), Accent = C(0x00A8FF),
            Warn = C(0xFFB84C), Ok = C(0x3DDC84), Danger = C(0xFF5A5A);

        public static float K = 1f;
        public static Font Body, Small, Title, H2, Caps, Semi;
        public static bool Ready { get { return Body != null; } }
        static string iconFamily;

        public static Color Of(Tone t) { return t == Tone.Ok ? Ok : t == Tone.Warn ? Warn : t == Tone.Error ? Danger : Sub; }

        public static Color C(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }
        public static int S(float v) { return (int)Math.Round(v * K); }

        public static void Init(float dpiScale)
        {
            K = dpiScale;
            Body = new Font("Segoe UI", 9.5f);
            Small = new Font("Segoe UI", 8.5f);
            Semi = new Font("Segoe UI Semibold", 9.5f);
            H2 = new Font("Segoe UI Semibold", 11.5f);
            Title = new Font("Segoe UI Semibold", 17f);
            Caps = new Font("Segoe UI Semibold", 8f);
            using (var fonts = new InstalledFontCollection())
                iconFamily = fonts.Families.Any(f => f.Name == "Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
        }

        public static Font Icon(float size) { return new Font(iconFamily, size); }

        static readonly Dictionary<float, Font> iconCache = new Dictionary<float, Font>();
        /// <summary>Shared icon font for labels (never dispose it).</summary>
        public static Font IconShared(float size)
        {
            Font f;
            if (!iconCache.TryGetValue(size, out f)) iconCache[size] = f = new Font(iconFamily, size);
            return f;
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Text_(Graphics g, string s, Font f, Color c, Rectangle r, TextFormatFlags flags)
        {
            TextRenderer.DrawText(g, s, f, r, c, flags | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        public static int Measure(string s, Font f) { return TextRenderer.MeasureText(s, f, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width; }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        /// <summary>Dark title bar (Windows 10 20H1+) and caption colour matching the window (Windows 11).</summary>
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr hwnd, string app, string idList);

        /// <summary>Dark scrollbars on a scrollable control (Windows 10 1809+).</summary>
        public static void DarkScroll(Control c)
        {
            if (c.IsHandleCreated) SetWindowTheme(c.Handle, "DarkMode_Explorer", null);
            c.HandleCreated += (s, e) => SetWindowTheme(c.Handle, "DarkMode_Explorer", null);
        }

        /// <summary>Rounded corners for a borderless window (Windows 11).</summary>
        public static void RoundCorners(IntPtr hwnd) { int round = 2; DwmSetWindowAttribute(hwnd, 33, ref round, 4); }

        public static void DarkTitleBar(IntPtr hwnd)
        {
            int on = 1; DwmSetWindowAttribute(hwnd, 20, ref on, 4);
            int caption = (Bg.B << 16) | (Bg.G << 8) | Bg.R; DwmSetWindowAttribute(hwnd, 35, ref caption, 4);
            int text = (Text.B << 16) | (Text.G << 8) | Text.R; DwmSetWindowAttribute(hwnd, 36, ref text, 4);
        }
    }

    /// <summary>Base for owner-drawn controls: double buffered, transparent, not focusable, hover/press state.</summary>
    class Ctl : Control
    {
        protected bool Hot, Pressed;
        public Ctl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            SetStyle(ControlStyles.Selectable, false);
            BackColor = Color.Transparent; ForeColor = Theme.Text; Cursor = Cursors.Hand;
            Margin = Padding.Empty;
        }
        protected override void OnMouseEnter(EventArgs e) { Hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hot = false; Pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { Pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected static Graphics Prep(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            return e.Graphics;
        }
    }

    /// <summary>Rounded surface holding a vertical stack (Content).</summary>
    class Card : Panel
    {
        public readonly FlowLayoutPanel Content;
        public Color Fill = Theme.Surface, Stroke = Theme.Border;

        public Card(int width)
        {
            DoubleBuffered = true; ResizeRedraw = true;
            BackColor = Theme.Bg;
            AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(Theme.S(18), Theme.S(14), Theme.S(18), Theme.S(12));
            Margin = new Padding(0, 0, 0, Theme.S(12));
            Content = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Fill,
                Location = new Point(Padding.Left, Padding.Top), Margin = Padding.Empty, MinimumSize = new Size(width - Padding.Horizontal, 0)
            };
            Controls.Add(Content);
        }

        public void SetFill(Color fill, Color stroke) { Fill = fill; Stroke = stroke; Content.BackColor = fill; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.S(12)))
            using (var b = new SolidBrush(Fill)) using (var p = new Pen(Stroke))
            { g.FillPath(b, path); g.DrawPath(p, path); }
        }
    }

    class DarkColors : ProfessionalColorTable
    {
        public override Color MenuItemSelected { get { return Theme.Hover; } }
        public override Color MenuItemBorder { get { return Theme.Hover; } }
        public override Color MenuBorder { get { return Theme.Border; } }
        public override Color ToolStripDropDownBackground { get { return Theme.Surface2; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Surface2; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Surface2; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Surface2; } }
        public override Color MenuItemSelectedGradientBegin { get { return Theme.Hover; } }
        public override Color MenuItemSelectedGradientEnd { get { return Theme.Hover; } }
        public override Color MenuItemPressedGradientBegin { get { return Theme.Hover; } }
        public override Color MenuItemPressedGradientEnd { get { return Theme.Hover; } }
        public override Color SeparatorDark { get { return Theme.Border; } }
        public override Color SeparatorLight { get { return Theme.Border; } }
        public override Color CheckBackground { get { return Theme.Surface2; } }
        public override Color CheckSelectedBackground { get { return Theme.Hover; } }
        public override Color CheckPressedBackground { get { return Theme.Hover; } }
    }

    class DarkRenderer : ToolStripProfessionalRenderer
    {
        public DarkRenderer() : base(new DarkColors()) { RoundedEdges = false; }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var color = !e.Item.Enabled ? Theme.Faint : e.Item.Tag as string == "danger" ? Theme.Danger : Theme.Text;
            if (!(e.Item is ToolStripMenuItem)) { e.TextColor = color; base.OnRenderItemText(e); return; }
            // centred on the whole item height, so it lines up with the image (flag, colour pill)
            var r = new Rectangle(e.TextRectangle.X, 0, e.Item.Width - e.TextRectangle.X, e.Item.Height);
            TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, r, color,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }
        protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
        {
            if (e.Image == null) return;
            var ir = e.ImageRectangle;
            int y = (e.Item.Height - ir.Height) / 2;
            e.Graphics.DrawImage(e.Image, new Rectangle(ir.X, y, ir.Width, ir.Height));
        }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            using (var f = Theme.Icon(9f))
                TextRenderer.DrawText(e.Graphics, "", f, e.ImageRectangle, Theme.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    static class Menus
    {
        public static ContextMenuStrip Create()
        {
            var m = new ContextMenuStrip { Renderer = new DarkRenderer(), Font = Theme.Body, ShowImageMargin = false, ShowCheckMargin = false, BackColor = Theme.Surface2, Padding = new Padding(0, Theme.S(4), 0, Theme.S(4)) };
            m.Closed += (s, e) => m.BeginInvoke((Action)m.Dispose);
            return m;
        }
        public static ToolStripMenuItem Item(string text, Action click, bool check = false)
        {
            var it = new ToolStripMenuItem(text) { Checked = check, Padding = new Padding(Theme.S(4), Theme.S(5), Theme.S(4), Theme.S(5)) };
            it.Click += (s, e) => click();
            return it;
        }
    }

    /// <summary>Dark dropdown: a button that opens a menu of choices.</summary>
    class DropButton : Ctl
    {
        public readonly List<KeyValuePair<int, string>> Items = new List<KeyValuePair<int, string>>();
        int sel;
        public event EventHandler Changed;

        public DropButton(int width) { Size = new Size(width, Theme.S(32)); }

        public int Selected { get { return sel; } set { sel = value; Invalidate(); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = Theme.Round(r, Theme.S(7)))
            using (var b = new SolidBrush(Hot ? Theme.Hover : Theme.Surface2)) using (var p = new Pen(Hot ? Theme.Faint : Theme.Border))
            { g.FillPath(b, path); g.DrawPath(p, path); }
            string text = Items.Where(i => i.Key == sel).Select(i => i.Value).FirstOrDefault() ?? "";
            Theme.Text_(g, text, Theme.Body, Theme.Text, new Rectangle(Theme.S(11), 0, Width - Theme.S(36), Height), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            using (var f = Theme.Icon(8f))
                Theme.Text_(g, "", f, Theme.Sub, new Rectangle(Width - Theme.S(28), 0, Theme.S(20), Height), TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            var m = Menus.Create();
            m.ShowCheckMargin = true;
            foreach (var it in Items)
            {
                int key = it.Key;
                m.Items.Add(Menus.Item(it.Value, () => { if (sel != key) { sel = key; Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty); } }, key == sel));
            }
            m.MinimumSize = new Size(Width, 0);
            m.Show(this, new Point(0, Height + Theme.S(3)));
        }
    }

    /// <summary>Flat slider with an accent fill and a round thumb.</summary>
    class Slider : Ctl
    {
        public int Minimum, Maximum;
        int value;
        public event EventHandler ValueChanged;

        public Slider(int min, int max, int val, int width) { Minimum = min; Maximum = max; value = Clamp(val); Size = new Size(width, Theme.S(32)); }

        int Clamp(int v) { return Math.Max(Minimum, Math.Min(Maximum, v)); }
        public int Value { get { return value; } }

        void Set(int v)
        {
            v = Clamp(v);
            if (v == value) return;
            value = v; Invalidate();
            if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
        }

        float R { get { return Theme.S(7); } }
        void FromX(int x) { float w = Width - 2 * R; Set(Minimum + (int)Math.Round((x - R) / w * (Maximum - Minimum))); }

        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { Capture = true; FromX(e.X); } }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (Capture && e.Button == MouseButtons.Left) FromX(e.X); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); Capture = false; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            float cy = Height / 2f, x0 = R, x1 = Width - R;
            float pos = x0 + (x1 - x0) * (value - Minimum) / Math.Max(1f, Maximum - Minimum);
            float th = Theme.S(4);
            using (var path = Theme.Round(new RectangleF(x0, cy - th / 2, x1 - x0, th), th / 2)) using (var b = new SolidBrush(Theme.Hover)) g.FillPath(b, path);
            using (var path = Theme.Round(new RectangleF(x0, cy - th / 2, Math.Max(th, pos - x0), th), th / 2)) using (var b = new SolidBrush(Theme.Accent)) g.FillPath(b, path);
            float r = (Hot || Capture) ? R : R - Theme.S(1);
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, pos - r, cy - r, 2 * r, 2 * r);
            using (var p = new Pen(Theme.Accent, Theme.S(2))) g.DrawEllipse(p, pos - r + 1, cy - r + 1, 2 * r - 2, 2 * r - 2);
        }
    }

    /// <summary>Round colour swatch; opens the palette.</summary>
    class Swatch : Ctl
    {
        Color color;
        public event EventHandler ColorChanged;
        public Swatch(Color c, int size) { color = c; Size = new Size(size, size); }
        public Color Color { get { return color; } set { color = value; Invalidate(); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            float pad = Theme.S(2);
            var outer = new RectangleF(pad, pad, Width - 2 * pad - 1, Height - 2 * pad - 1);
            using (var p = new Pen(Hot ? Theme.Accent : Theme.Faint, Theme.S(1.5f))) g.DrawEllipse(p, outer);
            var inner = RectangleF.Inflate(outer, -Theme.S(3), -Theme.S(3));
            using (var b = new SolidBrush(color)) g.FillEllipse(b, inner);
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            ColorPopup.Show(this, color, c => { Color = c; if (ColorChanged != null) ColorChanged(this, EventArgs.Empty); });
        }
    }

    static class ColorPopup
    {
        public static readonly int[] Palette = {
            0x00A8FF, 0x00E5FF, 0x00FFA3, 0x00FF40, 0xA6FF00, 0xFFE600, 0xFF8A00, 0xFF1A1A,
            0xFF2D7A, 0xFF00D4, 0xA100FF, 0x5B2BFF, 0x0040FF, 0xFFFFFF, 0xFFC680, 0xCFE8FF };
        static readonly int[] customColors = new int[16];

        public static void Show(Control owner, Color current, Action<Color> pick)
        {
            var dd = new ToolStripDropDown { Padding = Padding.Empty, Renderer = new DarkRenderer(), BackColor = Theme.Surface2, DropShadowEnabled = true };
            var panel = new PalettePanel(current);
            var host = new ToolStripControlHost(panel) { Margin = Padding.Empty, Padding = Padding.Empty, AutoSize = false, Size = panel.Size };
            dd.Items.Add(host);
            panel.Picked = c => { dd.Close(); pick(c); };
            panel.Custom = () =>
            {
                dd.Close();
                owner.BeginInvoke((Action)(() =>
                {
                    using (var dlg = new ColorDialog { FullOpen = true, AnyColor = true, Color = current, CustomColors = customColors })
                        if (dlg.ShowDialog(owner.FindForm()) == DialogResult.OK)
                        {
                            Array.Copy(dlg.CustomColors, customColors, Math.Min(16, dlg.CustomColors.Length));
                            pick(Color.FromArgb(255, dlg.Color));
                        }
                }));
            };
            dd.Closed += (s, e) => dd.BeginInvoke((Action)dd.Dispose);
            dd.Show(owner, new Point(0, owner.Height + Theme.S(4)));
        }

        class PalettePanel : Ctl
        {
            public Action<Color> Picked; public Action Custom;
            readonly Color current;
            int hot = -1;
            int Cell { get { return Theme.S(24); } }
            int Gap { get { return Theme.S(7); } }
            int Pad { get { return Theme.S(12); } }

            public PalettePanel(Color current)
            {
                this.current = current;
                BackColor = Theme.Surface2;
                Size = new Size(Pad * 2 + 8 * Cell + 7 * Gap, Pad * 2 + 2 * Cell + Gap + Theme.S(38));
            }

            Rectangle CellRect(int i) { return new Rectangle(Pad + (i % 8) * (Cell + Gap), Pad + (i / 8) * (Cell + Gap), Cell, Cell); }
            Rectangle CustomRect { get { return new Rectangle(Pad - Theme.S(4), Height - Pad - Theme.S(28), Width - 2 * Pad + Theme.S(8), Theme.S(30)); } }

            int HitTest(Point p)
            {
                for (int i = 0; i < Palette.Length; i++) if (CellRect(i).Contains(p)) return i;
                return CustomRect.Contains(p) ? 100 : -1;
            }

            protected override void OnMouseMove(MouseEventArgs e) { int h = HitTest(e.Location); if (h != hot) { hot = h; Invalidate(); } base.OnMouseMove(e); }
            protected override void OnMouseClick(MouseEventArgs e)
            {
                int h = HitTest(e.Location);
                if (h == 100) Custom();
                else if (h >= 0) Picked(Theme.C(Palette[h]));
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = Prep(e);
                g.Clear(Theme.Surface2);
                for (int i = 0; i < Palette.Length; i++)
                {
                    var r = CellRect(i);
                    bool selected = (current.ToArgb() & 0xFFFFFF) == Palette[i];
                    if (hot == i || selected)
                        using (var p = new Pen(selected ? Theme.Accent : Theme.Text, Theme.S(1.5f))) g.DrawEllipse(p, RectangleF.Inflate(r, Theme.S(2.5f), Theme.S(2.5f)));
                    using (var b = new SolidBrush(Theme.C(Palette[i]))) g.FillEllipse(b, r);
                }
                var cr = CustomRect;
                if (hot == 100) using (var path = Theme.Round(cr, Theme.S(6))) using (var b = new SolidBrush(Theme.Hover)) g.FillPath(b, path);
                using (var f = Theme.Icon(10f)) Theme.Text_(g, "", f, Theme.Sub, new Rectangle(cr.X + Theme.S(8), cr.Y, Theme.S(20), cr.Height), TextFormatFlags.VerticalCenter);
                Theme.Text_(g, L.T("customColor"), Theme.Body, Theme.Text, new Rectangle(cr.X + Theme.S(34), cr.Y, cr.Width, cr.Height), TextFormatFlags.VerticalCenter);
            }
        }
    }

    /// <summary>On/off switch with its label.</summary>
    class Toggle : Ctl
    {
        bool on;
        readonly string label;
        public event EventHandler CheckedChanged;

        public Toggle(string label, bool on)
        {
            this.label = label; this.on = on;
            Size = new Size(Theme.S(44) + Theme.S(10) + Theme.Measure(label, Theme.Body) + Theme.S(4), Theme.S(28));
        }
        public bool Checked { get { return on; } }

        protected override void OnClick(EventArgs e) { base.OnClick(e); on = !on; Invalidate(); if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            float w = Theme.S(40), h = Theme.S(22), y = (Height - h) / 2f;
            var track = new RectangleF(1, y, w, h);
            using (var path = Theme.Round(track, h / 2))
            {
                using (var b = new SolidBrush(on ? Theme.Accent : Theme.Surface2)) g.FillPath(b, path);
                if (!on) using (var p = new Pen(Hot ? Theme.Sub : Theme.Faint)) g.DrawPath(p, path);
            }
            float k = h - Theme.S(8);
            float kx = on ? track.Right - k - Theme.S(4) : track.X + Theme.S(4);
            using (var b = new SolidBrush(on ? Color.White : Theme.Sub)) g.FillEllipse(b, kx, y + Theme.S(4), k, k);
            Theme.Text_(g, label, Theme.Body, Theme.Text, new Rectangle(Theme.S(54), 0, Width, Height), TextFormatFlags.VerticalCenter);
        }
    }

    /// <summary>Preset pill: colour preview + name. IsAdd draws the dashed "save" chip.</summary>
    class Chip : Ctl
    {
        public readonly string Label;
        public int[] Colors;
        public bool IsAdd;
        readonly string glyph;
        readonly bool menu;
        bool active;

        public Chip(string label, int[] colors, bool isAdd = false) : this(label, colors, isAdd ? "\uE710" : null, false) { IsAdd = isAdd; }

        /// <summary>Chip with a leading glyph instead of a colour pill, and optionally a dropdown chevron.</summary>
        public Chip(string label, int[] colors, string glyph, bool menu)
        {
            Label = label; Colors = colors; this.glyph = glyph; this.menu = menu;
            int w = Theme.S(12) + (glyph != null ? Theme.S(16) : Theme.S(28)) + Theme.S(8) + Theme.Measure(label, Theme.Body) + Theme.S(13) + (menu ? Theme.S(18) : 0);
            Size = new Size(w, Theme.S(34));
            Margin = new Padding(0, 0, Theme.S(7), Theme.S(8));
        }
        public bool Active { get { return active; } set { active = value; Invalidate(); } }

        /// <summary>Rounded colour preview: one colour, or a gradient through several.</summary>
        public static void Pill(Graphics g, RectangleF pr, int[] colors)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Theme.Round(pr, pr.Height / 2))
            {
                if (colors.Length == 1) using (var b = new SolidBrush(Theme.C(colors[0]))) g.FillPath(b, path);
                else
                    using (var b = new LinearGradientBrush(pr, Color.Black, Color.White, 0f))
                    {
                        var blend = new ColorBlend(colors.Length);
                        blend.Colors = colors.Select(Theme.C).ToArray();
                        blend.Positions = Enumerable.Range(0, colors.Length).Select(i => i / (float)(colors.Length - 1)).ToArray();
                        b.InterpolationColors = blend;
                        g.FillPath(b, path);
                    }
                using (var p = new Pen(Color.FromArgb(60, 255, 255, 255))) g.DrawPath(p, path);
            }
        }

        public static Bitmap PillBitmap(int[] colors)
        {
            var bmp = new Bitmap(Theme.S(30), Theme.S(14));
            using (var g = Graphics.FromImage(bmp)) Pill(g, new RectangleF(1, 1, bmp.Width - 2, bmp.Height - 2), colors);
            return bmp;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            var r = new RectangleF(0.75f, 0.75f, Width - 2f, Height - 2f);
            using (var path = Theme.Round(r, r.Height / 2))
            {
                using (var b = new SolidBrush(Pressed ? Theme.Surface : Hot ? Theme.Hover : Theme.Surface2)) g.FillPath(b, path);
                using (var p = new Pen(active ? Theme.Accent : IsAdd ? Theme.Faint : Theme.Border, active ? Theme.S(1.6f) : 1f))
                {
                    if (IsAdd) p.DashStyle = DashStyle.Dash;
                    g.DrawPath(p, path);
                }
            }
            int x = Theme.S(12);
            if (glyph != null)
            {
                using (var f = Theme.Icon(9f)) Theme.Text_(g, glyph, f, IsAdd ? Theme.Sub : Theme.Accent, new Rectangle(x, 0, Theme.S(16), Height), TextFormatFlags.VerticalCenter);
                x += Theme.S(16);
            }
            else
            {
                Pill(g, new RectangleF(x, (Height - Theme.S(12)) / 2f, Theme.S(28), Theme.S(12)), Colors);
                x += Theme.S(28);
            }
            Theme.Text_(g, Label, Theme.Body, IsAdd ? Theme.Sub : Theme.Text, new Rectangle(x + Theme.S(8), 0, Width, Height), TextFormatFlags.VerticalCenter);
            if (menu)
                using (var f = Theme.Icon(7.5f)) Theme.Text_(g, "\uE70D", f, Theme.Sub, new Rectangle(Width - Theme.S(28), 0, Theme.S(16), Height), TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        }
    }

    /// <summary>Flat button with a Segoe icon glyph and optional text.</summary>
    class IconButton : Ctl
    {
        readonly string glyph, text;
        public Color Tint = Theme.Text;
        public bool Outlined;

        public IconButton(string glyph, string text)
        {
            this.glyph = glyph; this.text = text;
            int w = Theme.S(12) + Theme.S(18) + (string.IsNullOrEmpty(text) ? 0 : Theme.S(8) + Theme.Measure(text, Theme.Body)) + Theme.S(12);
            Size = new Size(w, Theme.S(34));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            if (Hot || Outlined)
                using (var path = Theme.Round(r, Theme.S(8)))
                {
                    if (Hot) using (var b = new SolidBrush(Pressed ? Theme.Surface2 : Theme.Hover)) g.FillPath(b, path);
                    if (Outlined) using (var p = new Pen(Theme.Faint)) g.DrawPath(p, path);
                }
            using (var f = Theme.Icon(11f)) Theme.Text_(g, glyph, f, Tint, new Rectangle(Theme.S(12), 0, Theme.S(18), Height), TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
            if (!string.IsNullOrEmpty(text))
                Theme.Text_(g, text, Theme.Body, Tint, new Rectangle(Theme.S(38), 0, Width, Height), TextFormatFlags.VerticalCenter);
        }
    }

    /// <summary>Round tile with a device glyph.</summary>
    class Glyph : Ctl
    {
        readonly string glyph; readonly Color tint;
        public Glyph(string glyph, Color tint, int size) { this.glyph = glyph; this.tint = tint; Size = new Size(size, size); Cursor = Cursors.Default; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            using (var path = Theme.Round(new RectangleF(0, 0, Width - 1, Height - 1), Theme.S(10))) using (var b = new SolidBrush(Theme.Surface2)) g.FillPath(b, path);
            using (var f = Theme.Icon(15f)) Theme.Text_(g, glyph, f, tint, ClientRectangle, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        }
    }

    /// <summary>Animated picture of what the device's zones are showing, from the current settings.</summary>
    class Preview : Ctl
    {
        static readonly Stopwatch clock = Stopwatch.StartNew();
        readonly LedDevice dev; readonly DeviceSetting set;
        public Preview(LedDevice dev, DeviceSetting set, int width) { this.dev = dev; this.set = set; Size = new Size(width, Theme.S(18)); Cursor = Cursors.Default; }

        public bool Animated
        {
            get
            {
                if (dev.Main != null) return !set.PerZone && set.Zone(dev.Main.Index).Effect > Fx.Static;
                return dev.Zones.Any(z => set.Zone(z.Index).Effect > Fx.Static);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            double t = clock.Elapsed.TotalMilliseconds;
            var cols = new List<Color>();
            if (dev.Main != null)
            {
                var regions = dev.Regions.ToList();
                var main = set.Zone(dev.Main.Index);
                for (int i = 0; i < regions.Count; i++)
                    cols.Add(set.PerZone ? ColorMath.Rgb(set.Zone(regions[i].Index).Color) : ColorMath.Simulate(main.Effect, main, t, i, regions.Count));
            }
            else
                for (int i = 0; i < dev.Zones.Count; i++)
                {
                    var z = set.Zone(dev.Zones[i].Index);
                    cols.Add(ColorMath.Simulate(z.Effect, z, t, i, dev.Zones.Count));
                }
            if (cols.Count == 0) return;
            float gap = Theme.S(5), h = Theme.S(8), w = (Width - gap * (cols.Count - 1)) / cols.Count, y = (Height - h) / 2f;
            for (int i = 0; i < cols.Count; i++)
            {
                var r = new RectangleF(i * (w + gap), y, w, h);
                using (var glow = Theme.Round(RectangleF.Inflate(r, Theme.S(2), Theme.S(3)), Theme.S(6))) using (var b = new SolidBrush(Color.FromArgb(55, cols[i]))) g.FillPath(b, glow);
                using (var path = Theme.Round(r, h / 2)) using (var b = new SolidBrush(cols[i])) g.FillPath(b, path);
            }
        }
    }

    /// <summary>Small dark modal asking for a preset name.</summary>
    class NamePrompt : Form
    {
        readonly TextBox box;
        public string Value { get { return box.Text.Trim(); } }

        public NamePrompt(string title, string initial)
        {
            Text = title; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent; BackColor = Theme.Surface; ForeColor = Theme.Text; Font = Theme.Body;
            ClientSize = new Size(Theme.S(380), Theme.S(150));
            Controls.Add(new Label { Text = L.T("p.name"), AutoSize = true, ForeColor = Theme.Sub, Location = new Point(Theme.S(20), Theme.S(18)) });
            box = new TextBox { Text = initial, Location = new Point(Theme.S(20), Theme.S(44)), Width = Theme.S(340), BackColor = Theme.Surface2, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle, MaxLength = 40 };
            Controls.Add(box);
            var ok = new IconButton("", L.T("p.save")) { Tint = Theme.Accent, Outlined = true };
            ok.Location = new Point(ClientSize.Width - ok.Width - Theme.S(20), ClientSize.Height - ok.Height - Theme.S(16));
            ok.Click += (s, e) => { if (Value.Length > 0) { DialogResult = DialogResult.OK; Close(); } };
            var cancel = new IconButton("", L.T("cancel")) { Tint = Theme.Sub };
            cancel.Location = new Point(ok.Left - cancel.Width - Theme.S(8), ok.Top);
            cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(ok); Controls.Add(cancel);
            KeyPreview = true;
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter && Value.Length > 0) { DialogResult = DialogResult.OK; Close(); }
                if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
            };
            Shown += (s, e) => { box.SelectAll(); box.Focus(); };
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.DarkTitleBar(Handle); }
    }

    /// <summary>Language picker: flag + language name + chevron; opens a menu of flags.</summary>
    class LangButton : Ctl
    {
        public event Action<int> Picked;
        public LangButton() { Size = new Size(Theme.S(22) + Theme.S(10) + L.Names.Max(n => Theme.Measure(n, Theme.Body)) + Theme.S(34), Theme.S(34)); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            if (Hot)
                using (var path = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.S(8)))
                using (var b = new SolidBrush(Pressed ? Theme.Surface2 : Theme.Hover)) g.FillPath(b, path);
            L.DrawFlag(g, new RectangleF(Theme.S(11), (Height - Theme.S(14)) / 2f, Theme.S(21), Theme.S(14)), L.Code);
            Theme.Text_(g, L.Names[L.Lang], Theme.Body, Theme.Text, new Rectangle(Theme.S(40), 0, Width, Height), TextFormatFlags.VerticalCenter);
            using (var f = Theme.Icon(7.5f)) Theme.Text_(g, "\uE70D", f, Theme.Sub, new Rectangle(Width - Theme.S(24), 0, Theme.S(16), Height), TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            var m = Menus.Create();
            m.ShowImageMargin = true;
            m.ImageScalingSize = new Size(Theme.S(21), Theme.S(14));
            for (int i = 0; i < L.Codes.Length; i++)
            {
                int k = i;
                var it = Menus.Item(L.Names[i], () => { if (k != L.Lang && Picked != null) Picked(k); });
                it.Image = L.FlagBitmap(L.Codes[i], Theme.S(21), Theme.S(14));
                if (i == L.Lang) it.Font = Theme.Semi;
                m.Items.Add(it);
            }
            m.Show(this, new Point(0, Height + Theme.S(3)));
        }
    }

    /// <summary>Full-width row of the tray panel: colour pill + name, accent tick when active.</summary>
    class PresetRow : Ctl
    {
        readonly string label; readonly int[] colors; readonly bool active;
        public PresetRow(string label, int[] colors, bool active, int width)
        {
            this.label = label; this.colors = colors; this.active = active;
            Size = new Size(width, Theme.S(38));
            Margin = new Padding(0, 0, 0, Theme.S(2));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            if (Hot || active)
                using (var path = Theme.Round(new RectangleF(0, 0, Width - 1, Height - 1), Theme.S(8)))
                using (var b = new SolidBrush(Pressed ? Theme.Surface2 : Hot ? Theme.Hover : Theme.Surface2)) g.FillPath(b, path);
            Chip.Pill(g, new RectangleF(Theme.S(12), (Height - Theme.S(12)) / 2f, Theme.S(30), Theme.S(12)), colors);
            Theme.Text_(g, label, Theme.Body, Theme.Text, new Rectangle(Theme.S(54), 0, Width - Theme.S(90), Height), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (active)
                using (var f = Theme.Icon(10f)) Theme.Text_(g, "\uE73E", f, Theme.Accent, new Rectangle(Width - Theme.S(36), 0, Theme.S(24), Height), TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        }
    }

    /// <summary>Filled accent button (the panel's main action).</summary>
    class AccentButton : Ctl
    {
        readonly string text;
        public AccentButton(string text, int width) { this.text = text; Size = new Size(width, Theme.S(38)); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            var c = Pressed ? Theme.C(0x0088D0) : Hot ? Theme.C(0x33BAFF) : Theme.Accent;
            using (var path = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), (Height - 1) / 2f))
            using (var b = new SolidBrush(c)) g.FillPath(b, path);
            Theme.Text_(g, text, Theme.Semi, Theme.C(0x06121C), ClientRectangle, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        }
    }

    /// <summary>Scrolls a panel with the mouse wheel wherever the pointer is over it (child controls included).</summary>
    class WheelScroll : IMessageFilter
    {
        readonly Func<ScrollableControl> get; readonly Form owner;
        public WheelScroll(Form owner, Func<ScrollableControl> target)
        {
            this.owner = owner; get = target;
            Application.AddMessageFilter(this);
            owner.FormClosed += (s, e) => Application.RemoveMessageFilter(this);
        }

        public bool PreFilterMessage(ref Message m)
        {
            var target = get();
            if (m.Msg != 0x020A || target == null || target.IsDisposed || !owner.Visible || !target.IsHandleCreated || !target.VerticalScroll.Visible) return false;
            var p = target.PointToClient(Cursor.Position);
            if (!target.ClientRectangle.Contains(p)) return false;
            if (Form.ActiveForm != null && Form.ActiveForm != owner) return false;
            int delta = (short)((long)m.WParam >> 16);
            int y = -target.AutoScrollPosition.Y - delta * Theme.S(64) / 120;
            target.AutoScrollPosition = new Point(0, Math.Max(0, y));
            return true;
        }
    }
}
