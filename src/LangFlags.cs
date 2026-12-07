// Windows only: the language flags, drawn with GDI+ (Windows has no flag emoji).
using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace LogiLight
{
    static partial class L
    {
        public static void DrawFlag(Graphics g, RectangleF r, string code)
        {
            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var clip = Theme.Round(r, Math.Max(1.5f, r.Height * 0.18f)))
            {
                g.SetClip(clip);
                Func<int, Brush> B = rgb => new SolidBrush(Theme.C(rgb));
                switch (code)
                {
                    case "fr": V(g, r, B, 0x0055A4, 0xFFFFFF, 0xEF4135); break;
                    case "it": V(g, r, B, 0x009246, 0xFFFFFF, 0xCE2B37); break;
                    case "de": H(g, r, B, new[] { 0x000000, 0xDD0000, 0xFFCE00 }, new[] { 1f, 1f, 1f }); break;
                    case "es": H(g, r, B, new[] { 0xAA151B, 0xF1BF00, 0xAA151B }, new[] { 1f, 2f, 1f }); break;
                    case "pt":
                        using (var b = B(0x006600)) g.FillRectangle(b, r.X, r.Y, r.Width * 0.4f, r.Height);
                        using (var b = B(0xFF0000)) g.FillRectangle(b, r.X + r.Width * 0.4f, r.Y, r.Width * 0.6f, r.Height);
                        float d = r.Height * 0.5f;
                        using (var b = B(0xFFCC00)) g.FillEllipse(b, r.X + r.Width * 0.4f - d / 2, r.Y + (r.Height - d) / 2, d, d);
                        break;
                    case "en":
                        using (var b = B(0x012169)) g.FillRectangle(b, r);
                        float k = r.Height / 30f;
                        using (var p = new Pen(Color.White, 6 * k)) { g.DrawLine(p, r.Left, r.Top, r.Right, r.Bottom); g.DrawLine(p, r.Left, r.Bottom, r.Right, r.Top); }
                        using (var p = new Pen(Theme.C(0xC8102E), 2 * k)) { g.DrawLine(p, r.Left, r.Top, r.Right, r.Bottom); g.DrawLine(p, r.Left, r.Bottom, r.Right, r.Top); }
                        using (var b = new SolidBrush(Color.White))
                        { g.FillRectangle(b, r.X + r.Width / 2 - 5 * k, r.Y, 10 * k, r.Height); g.FillRectangle(b, r.X, r.Y + r.Height / 2 - 5 * k, r.Width, 10 * k); }
                        using (var b = B(0xC8102E))
                        { g.FillRectangle(b, r.X + r.Width / 2 - 3 * k, r.Y, 6 * k, r.Height); g.FillRectangle(b, r.X, r.Y + r.Height / 2 - 3 * k, r.Width, 6 * k); }
                        break;
                }
                g.ResetClip();
                using (var p = new Pen(Color.FromArgb(70, 255, 255, 255))) g.DrawPath(p, clip);
            }
            g.Restore(state);
        }

        static void V(Graphics g, RectangleF r, Func<int, Brush> B, int a, int b2, int c)
        {
            float w = r.Width / 3;
            using (var x = B(a)) g.FillRectangle(x, r.X, r.Y, w + 0.5f, r.Height);
            using (var x = B(b2)) g.FillRectangle(x, r.X + w, r.Y, w + 0.5f, r.Height);
            using (var x = B(c)) g.FillRectangle(x, r.X + 2 * w, r.Y, w, r.Height);
        }

        static void H(Graphics g, RectangleF r, Func<int, Brush> B, int[] cols, float[] weights)
        {
            float total = 0; foreach (var w in weights) total += w;
            float y = r.Y;
            for (int i = 0; i < cols.Length; i++)
            {
                float h = r.Height * weights[i] / total;
                using (var x = B(cols[i])) g.FillRectangle(x, r.X, y, r.Width, h + 0.5f);
                y += h;
            }
        }

        public static Bitmap FlagBitmap(string code, int w, int h)
        {
            var bmp = new Bitmap(w, h);
            using (var g = Graphics.FromImage(bmp)) DrawFlag(g, new RectangleF(1, 1, w - 2, h - 2), code);
            return bmp;
        }
    }
}
