// Theme and small drawn controls for the Avalonia UI: icons, flags, colour pills, live preview, colour palette.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace LogiLight
{
    static class Ui
    {
        public static readonly Color Bg = C(0x111114), Surface = C(0x1A1A1F), Surface2 = C(0x24242B), Hover = C(0x2E2E37),
            Border = C(0x2C2C34), Text = C(0xEDEDF2), Sub = C(0x9696A2), Faint = C(0x5C5C67), Accent = C(0x00A8FF),
            Warn = C(0xFFB84C), Ok = C(0x3DDC84), Danger = C(0xFF5A5A);

        public static Color C(int rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        public static IBrush B(Color c) => new SolidColorBrush(c);
        public static IBrush B(int rgb) => new SolidColorBrush(C(rgb));
        public static Color Of(Tone t) => t == Tone.Ok ? Ok : t == Tone.Warn ? Warn : t == Tone.Error ? Danger : Sub;
        public static Color From(System.Drawing.Color c) => Color.FromRgb(c.R, c.G, c.B);

        /// <summary>Shared animation clock (one timer drives every live preview).</summary>
        public static readonly Stopwatch Clock = Stopwatch.StartNew();
        public static event Action Tick;
        static DispatcherTimer timer;

        public static void Init()
        {
            timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
            timer.Tick += (s, e) => Tick?.Invoke();
            timer.Start();
        }

        // ------------------------------------------------------------ icons (24x24 stroke paths)

        public const string IcMouse = "M12,3 C8.7,3 6,5.7 6,9 L6,15 C6,18.3 8.7,21 12,21 C15.3,21 18,18.3 18,15 L18,9 C18,5.7 15.3,3 12,3 Z M12,6.5 L12,10";
        public const string IcKeyboard = "M3,7 L21,7 L21,17 L3,17 Z M6.5,10.5 L7.5,10.5 M10,10.5 L11,10.5 M13,10.5 L14,10.5 M16.5,10.5 L17.5,10.5 M7.5,13.8 L16.5,13.8";
        public const string IcDevice = "M5,5 L19,5 L19,19 L5,19 Z M9,9 L15,9 L15,15 L9,15 Z";
        public const string IcSpeed = "M4.5,17 A8,8 0 1 1 19.5,17 M12,13 L16,8.5";
        public const string IcSun = "M12,8.2 A3.8,3.8 0 1 1 11.99,8.2 Z M12,2.5 L12,4.5 M12,19.5 L12,21.5 M2.5,12 L4.5,12 M19.5,12 L21.5,12 M5.3,5.3 L6.7,6.7 M17.3,17.3 L18.7,18.7 M5.3,18.7 L6.7,17.3 M17.3,6.7 L18.7,5.3";
        public const string IcRefresh = "M19.5,12 A7.5,7.5 0 1 1 17.3,6.7 M19.5,4 L19.5,8.5 L15,8.5";
        public const string IcPalette = "M12,3.5 A8.5,8.5 0 1 0 12,20.5 C13.2,20.5 13.6,19.4 13,18.5 C12.3,17.5 13,16.3 14.2,16.3 L16,16.3 A4.5,4.5 0 0 0 20.5,11.8 C20.5,7.2 16.7,3.5 12,3.5 Z M8,10 L8.1,10 M11.5,7.3 L11.6,7.3 M15.5,9 L15.6,9";
        public const string IcPlus = "M12,5 L12,19 M5,12 L19,12";
        public const string IcChevron = "M6.5,9.5 L12,15 L17.5,9.5";
        public const string IcSpark = "M12,3 L13.8,10.2 L21,12 L13.8,13.8 L12,21 L10.2,13.8 L3,12 L10.2,10.2 Z";
        public const string IcGradient = "M4,6 L20,6 M4,12 L20,12 M4,18 L20,18";
        public const string IcCopy = "M8,8 L20,8 L20,20 L8,20 Z M4,16 L4,4 L16,4";
        public const string IcWarn = "M12,3.5 L21.5,20 L2.5,20 Z M12,10 L12,14 M12,17 L12,17.1";

        public static Control Icon(string data, double size, Color color, double thickness = 1.7)
        {
            var path = new Path
            {
                Data = Geometry.Parse(data), Stroke = B(color), StrokeThickness = thickness,
                StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round
            };
            var canvas = new Canvas { Width = 24, Height = 24 };
            canvas.Children.Add(path);
            return new Viewbox { Width = size, Height = size, Child = canvas, VerticalAlignment = VerticalAlignment.Center };
        }

        public static string GlyphFor(LedDevice d) => d.Type == "MOUSE" ? IcMouse : d.Type == "KEYBOARD" ? IcKeyboard : IcDevice;

        public static TextBlock Label(string text, double size = 13, Color? color = null, FontWeight weight = FontWeight.Normal)
            => new TextBlock { Text = text, FontSize = size, Foreground = B(color ?? Text), FontWeight = weight, VerticalAlignment = VerticalAlignment.Center };

        public static TextBlock Caps(string text) => new TextBlock
        {
            Text = text, FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = B(Faint), LetterSpacing = 0.6,
            Margin = new Thickness(2, 14, 0, 8)
        };

        /// <summary>Flat button with an icon and optional text.</summary>
        public static Button IconButton(string icon, string text, Color? tint = null)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            sp.Children.Add(Icon(icon, 16, tint ?? Text));
            if (!string.IsNullOrEmpty(text)) sp.Children.Add(Label(text, 13, tint ?? Text));
            return new Button { Content = sp, Background = Brushes.Transparent, Padding = new Thickness(10, 7), CornerRadius = new CornerRadius(8), VerticalAlignment = VerticalAlignment.Center };
        }

        /// <summary>Pill-shaped chip: colour preview (or icon) + text, accent outline when active.</summary>
        public static Button Chip(string text, int[] colors, bool active, string icon = null, bool dashed = false, bool menu = false)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            if (icon != null) sp.Children.Add(Icon(icon, 14, dashed ? Sub : Accent));
            else sp.Children.Add(new Pill(colors) { Width = 28, Height = 12 });
            sp.Children.Add(Label(text, 13, dashed ? Sub : Text));
            if (menu) sp.Children.Add(Icon(IcChevron, 12, Sub));
            return new Button
            {
                Content = sp, Padding = new Thickness(12, 7, 13, 7), CornerRadius = new CornerRadius(17), Margin = new Thickness(0, 0, 7, 8),
                Background = B(Surface2), BorderBrush = B(active ? Accent : dashed ? Faint : Border), BorderThickness = new Thickness(active ? 1.6 : 1)
            };
        }

        public static Border Card(Control content, Thickness? padding = null) => new Border
        {
            Background = B(Surface), BorderBrush = B(Border), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
            Padding = padding ?? new Thickness(16, 12, 16, 10), Margin = new Thickness(0, 0, 0, 10), Child = content
        };

        public static Bitmap AppIcon(int size)
        {
            var rtb = new RenderTargetBitmap(new PixelSize(size, size));
            using (var ctx = rtb.CreateDrawingContext())
                Logo.Draw(ctx, new Rect(0, 0, size, size));
            return rtb;
        }
    }

    /// <summary>App logo: dark disc with a hue ring.</summary>
    class Logo : Control
    {
        public static void Draw(DrawingContext ctx, Rect r)
        {
            double s = Math.Min(r.Width, r.Height);
            var c = r.Center;
            ctx.DrawEllipse(Ui.B(Ui.Surface2), null, c, s / 2, s / 2);
            var ring = new ConicGradientBrush { Center = RelativePoint.Center, Angle = 0 };
            for (int i = 0; i <= 6; i++) ring.GradientStops.Add(new GradientStop(Ui.From(ColorMath.Hue(i * 60)), i / 6.0));
            ctx.DrawEllipse(null, new Pen(ring, s * 0.13), c, s * 0.3, s * 0.3);
        }
        public override void Render(DrawingContext ctx) => Draw(ctx, new Rect(Bounds.Size));
    }

    /// <summary>Rounded colour preview: one colour or a gradient.</summary>
    class Pill : Control
    {
        readonly int[] colors;
        public Pill(int[] colors) { this.colors = colors ?? new[] { 0x2A2A30 }; }
        public override void Render(DrawingContext ctx)
        {
            var r = new Rect(Bounds.Size);
            IBrush b;
            if (colors.Length == 1) b = Ui.B(colors[0]);
            else
            {
                var g = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative) };
                for (int i = 0; i < colors.Length; i++) g.GradientStops.Add(new GradientStop(Ui.C(colors[i]), i / (double)(colors.Length - 1)));
                b = g;
            }
            ctx.DrawRectangle(b, new Pen(new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)), 1), r.Deflate(0.5), r.Height / 2, r.Height / 2);
        }
    }

    /// <summary>Language flag, drawn (no flag emoji needed).</summary>
    class Flag : Control
    {
        readonly string code;
        public Flag(string code) { this.code = code; Width = 21; Height = 14; VerticalAlignment = VerticalAlignment.Center; }
        public override void Render(DrawingContext ctx)
        {
            var r = new Rect(Bounds.Size);
            using (ctx.PushClip(new RoundedRect(r, 2.5)))
            {
                switch (code)
                {
                    case "fr": V(ctx, r, 0x0055A4, 0xFFFFFF, 0xEF4135); break;
                    case "it": V(ctx, r, 0x009246, 0xFFFFFF, 0xCE2B37); break;
                    case "de": H(ctx, r, new[] { 0x000000, 0xDD0000, 0xFFCE00 }, new[] { 1.0, 1, 1 }); break;
                    case "es": H(ctx, r, new[] { 0xAA151B, 0xF1BF00, 0xAA151B }, new[] { 1.0, 2, 1 }); break;
                    case "pt":
                        ctx.FillRectangle(Ui.B(0x006600), new Rect(r.X, r.Y, r.Width * 0.4, r.Height));
                        ctx.FillRectangle(Ui.B(0xFF0000), new Rect(r.X + r.Width * 0.4, r.Y, r.Width * 0.6, r.Height));
                        double d = r.Height * 0.5;
                        ctx.DrawEllipse(Ui.B(0xFFCC00), null, new Point(r.X + r.Width * 0.4, r.Center.Y), d / 2, d / 2);
                        break;
                    case "en":
                        ctx.FillRectangle(Ui.B(0x012169), r);
                        double k = r.Height / 30;
                        var white = new Pen(Brushes.White, 6 * k); var red = new Pen(Ui.B(0xC8102E), 2 * k);
                        foreach (var p in new[] { white, red }) { ctx.DrawLine(p, r.TopLeft, r.BottomRight); ctx.DrawLine(p, r.BottomLeft, r.TopRight); }
                        ctx.FillRectangle(Brushes.White, new Rect(r.Center.X - 5 * k, r.Y, 10 * k, r.Height));
                        ctx.FillRectangle(Brushes.White, new Rect(r.X, r.Center.Y - 5 * k, r.Width, 10 * k));
                        ctx.FillRectangle(Ui.B(0xC8102E), new Rect(r.Center.X - 3 * k, r.Y, 6 * k, r.Height));
                        ctx.FillRectangle(Ui.B(0xC8102E), new Rect(r.X, r.Center.Y - 3 * k, r.Width, 6 * k));
                        break;
                }
            }
            ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), 1), r.Deflate(0.5), 2.5, 2.5);
        }
        static void V(DrawingContext ctx, Rect r, int a, int b, int c)
        {
            double w = r.Width / 3;
            ctx.FillRectangle(Ui.B(a), new Rect(r.X, r.Y, w + 0.5, r.Height));
            ctx.FillRectangle(Ui.B(b), new Rect(r.X + w, r.Y, w + 0.5, r.Height));
            ctx.FillRectangle(Ui.B(c), new Rect(r.X + 2 * w, r.Y, w, r.Height));
        }
        static void H(DrawingContext ctx, Rect r, int[] cols, double[] weights)
        {
            double total = weights.Sum(), y = r.Y;
            for (int i = 0; i < cols.Length; i++)
            {
                double h = r.Height * weights[i] / total;
                ctx.FillRectangle(Ui.B(cols[i]), new Rect(r.X, y, r.Width, h + 0.5));
                y += h;
            }
        }
    }

    /// <summary>Animated picture of what the device's zones are showing.</summary>
    class Preview : Control
    {
        readonly LedDevice dev; readonly DeviceSetting set;
        public Preview(LedDevice dev, DeviceSetting set) { this.dev = dev; this.set = set; Height = 18; }

        bool Animated => dev.Main != null ? !set.PerZone && set.Zone(dev.Main.Index).Effect > Fx.Static : dev.Zones.Any(z => set.Zone(z.Index).Effect > Fx.Static);

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); Ui.Tick += OnTick; }
        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { Ui.Tick -= OnTick; base.OnDetachedFromVisualTree(e); }
        void OnTick() { if (Animated) InvalidateVisual(); }

        public override void Render(DrawingContext ctx)
        {
            double t = Ui.Clock.Elapsed.TotalMilliseconds;
            var cols = new List<Color>();
            if (dev.Main != null)
            {
                var regions = dev.Regions.ToList(); var main = set.Zone(dev.Main.Index);
                for (int i = 0; i < regions.Count; i++)
                    cols.Add(Ui.From(set.PerZone ? ColorMath.Rgb(set.Zone(regions[i].Index).Color) : ColorMath.Simulate(main.Effect, main, t, i, regions.Count)));
            }
            else
                for (int i = 0; i < dev.Zones.Count; i++) { var z = set.Zone(dev.Zones[i].Index); cols.Add(Ui.From(ColorMath.Simulate(z.Effect, z, t, i, dev.Zones.Count))); }
            if (cols.Count == 0) return;
            double gap = 5, h = 8, w = (Bounds.Width - gap * (cols.Count - 1)) / cols.Count, y = (Bounds.Height - h) / 2;
            for (int i = 0; i < cols.Count; i++)
            {
                var r = new Rect(i * (w + gap), y, w, h);
                ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb(55, cols[i].R, cols[i].G, cols[i].B)), null, r.Inflate(new Thickness(2, 3)), 6, 6);
                ctx.DrawRectangle(new SolidColorBrush(cols[i]), null, r, h / 2, h / 2);
            }
        }
    }

    /// <summary>Colour swatch button opening a palette (16 colours + hex entry).</summary>
    static class Palette
    {
        public static readonly int[] Colors = {
            0xFF0000, 0xFF4D00, 0xFF9900, 0xFFE600, 0x9DFF00, 0x00FF3C, 0x00FFB3, 0x00E5FF,
            0x00A8FF, 0x0055FF, 0x3A00FF, 0x8A2BFF, 0xD400FF, 0xFF00AA, 0xFF2E63, 0xFFFFFF };

        public static Button Swatch(int color, double size, Action<int> changed)
        {
            var face = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(8), Background = Ui.B(color), BorderBrush = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)), BorderThickness = new Thickness(1) };
            var btn = new Button { Content = face, Padding = new Thickness(0), Background = Brushes.Transparent, BorderThickness = new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
            btn.Click += (s, e) => Show(btn, c => { face.Background = Ui.B(c); changed(c); });
            return btn;
        }

        public static void Show(Control anchor, Action<int> picked)
        {
            var grid = new WrapPanel { Width = 8 * 30 };
            var fl = new Flyout { Placement = PlacementMode.BottomEdgeAlignedLeft };
            foreach (var c in Colors)
            {
                var col = c;
                var b = new Button { Width = 26, Height = 26, Margin = new Thickness(2), Padding = new Thickness(0), CornerRadius = new CornerRadius(6), Background = Ui.B(c), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(50, 255, 255, 255)) };
                b.Click += (s, e) => { picked(col); fl.Hide(); };
                grid.Children.Add(b);
            }
            var hex = new TextBox { Watermark = "#00A8FF", Width = 110, FontSize = 13 };
            var ok = new Button { Content = "OK", Padding = new Thickness(12, 5) };
            Action apply = () =>
            {
                string t = (hex.Text ?? "").Trim().TrimStart('#');
                if (t.Length == 6 && int.TryParse(t, System.Globalization.NumberStyles.HexNumber, null, out int v)) { picked(v); fl.Hide(); }
            };
            ok.Click += (s, e) => apply();
            hex.KeyDown += (s, e) => { if (e.Key == Key.Enter) apply(); };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(2, 8, 0, 0) };
            row.Children.Add(Ui.Label(L.T("hex"), 12, Ui.Sub)); row.Children.Add(hex); row.Children.Add(ok);
            var panel = new StackPanel(); panel.Children.Add(grid); panel.Children.Add(row);
            fl.Content = panel;
            fl.ShowAt(anchor);
        }
    }
}
