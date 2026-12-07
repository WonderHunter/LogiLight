// Presets: built-in looks that adapt to each device's zones, and the user's own snapshots (presets.ini).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;

namespace LogiLight
{
    class Preset
    {
        public string Name;
        public bool BuiltIn;
        public int[] Preview;                                   // colours shown on the chip
        public Func<LedDevice, DeviceSetting> Make;             // built-in: computed per device
        public Dictionary<ushort, DeviceSetting> Saved;         // user: snapshot per product id

        public DeviceSetting For(LedDevice d)
        {
            if (Make != null) return Make(d);
            DeviceSetting s;
            return Saved != null && Saved.TryGetValue(d.Pid, out s) ? s.Clone() : null;
        }
    }

    static class Presets
    {
        static readonly string File_ = Path.Combine(Settings.Dir, "presets.ini");
        public static readonly int[] Rainbow = { 0xFF0040, 0xFF8A00, 0xFFE600, 0x00FF6A, 0x00A8FF, 0x8A2BFF };

        public static List<Preset> BuiltIns()
        {
            return new List<Preset>
            {
                new Preset { Name = L.T("pr.rainbow"), BuiltIn = true, Preview = Rainbow, Make = d => Animated(d, Fx.Wave, Fx.Cycle, 0, 4000) },
                new Preset { Name = L.T("pr.breathe"), BuiltIn = true, Preview = new[] { 0x00E5FF, 0x003A44 }, Make = d => Animated(d, Fx.Breathe, Fx.Breathe, 0x00E5FF, 4000) },
                Gradient(L.T("pr.sunset"), 0xFF1E3C, 0xFFB000),
                Gradient(L.T("pr.aurora"), 0x00FFA3, 0x5B2BFF),
                Gradient(L.T("pr.neon"), 0xFF00D4, 0x00E5FF),
                Solid(L.T("pr.white"), 0xFFFFFF),
                new Preset { Name = L.T("pr.off"), BuiltIn = true, Preview = new[] { 0x2A2A30 }, Make = d => All(d, Fx.Off, 0) },
            };
        }

        public static Preset Solid(string name, int c) { return new Preset { Name = name, BuiltIn = true, Preview = new[] { c }, Make = d => All(d, Fx.Static, c) }; }

        static Preset Gradient(string name, int a, int b)
        {
            return new Preset
            {
                Name = name, BuiltIn = true, Preview = new[] { a, b },
                Make = d =>
                {
                    var s = new DeviceSetting();
                    var zones = d.Main != null ? d.Regions.ToList() : d.Zones;
                    s.PerZone = d.Main != null;
                    for (int i = 0; i < zones.Count; i++)
                    {
                        var z = s.Zone(zones[i].Index);
                        z.Effect = Fx.Static;
                        z.Color = ColorMath.Lerp(a, b, zones.Count < 2 ? 0 : i / (float)(zones.Count - 1));
                    }
                    if (d.Main != null) s.Zone(d.Main.Index).Effect = Fx.Static;
                    return s;
                }
            };
        }

        static DeviceSetting All(LedDevice d, int effect, int color)
        {
            var s = new DeviceSetting();
            foreach (var z in d.Zones) { var zs = s.Zone(z.Index); zs.Effect = effect; zs.Color = color; }
            return s;
        }

        /// <summary>Main-zone effect on keyboards (falls back to cycle), per-zone effect elsewhere.</summary>
        static DeviceSetting Animated(LedDevice d, int keyboardEffect, int zoneEffect, int color, int period)
        {
            var s = new DeviceSetting();
            foreach (var z in d.Zones)
            {
                var zs = s.Zone(z.Index);
                int want = d.Main == z ? keyboardEffect : zoneEffect;
                zs.Effect = z.Find(want) != null ? want : z.Find(Fx.Cycle) != null ? Fx.Cycle : Fx.Static;
                zs.Color = color == 0 ? 0x00A8FF : color;
                zs.PeriodMs = zs.Effect == Fx.Cycle && want == Fx.Wave ? 6000 : period;
            }
            return s;
        }

        // ------------------------------------------------------------ user presets: [Name] sections in presets.ini

        public static List<Preset> LoadUser()
        {
            var list = new List<Preset>();
            if (!File.Exists(File_)) return list;
            string name = null; var lines = new List<string>();
            Action flush = () =>
            {
                if (name != null) list.Add(new Preset { Name = name, Saved = Settings.Parse(lines) });
                lines = new List<string>();
            };
            foreach (var raw in File.ReadAllLines(File_, Encoding.UTF8))
            {
                var line = raw.Trim();
                if (line.StartsWith("[") && line.EndsWith("]")) { flush(); name = line.Substring(1, line.Length - 2); }
                else if (line.Length > 0) lines.Add(line);
            }
            flush();
            foreach (var p in list) p.Preview = PreviewOf(p.Saved);
            return list;
        }

        public static void SaveUser(IEnumerable<Preset> user)
        {
            var sb = new StringBuilder();
            foreach (var p in user)
                sb.Append('[').Append(p.Name).Append("]\r\n").Append(Settings.Serialize(p.Saved)).Append("\r\n");
            Directory.CreateDirectory(Settings.Dir);
            File.WriteAllText(File_, sb.ToString(), Encoding.UTF8);
        }

        /// <summary>Chip colours for a snapshot: the static colours used, or a rainbow for animated effects.</summary>
        public static int[] PreviewOf(Dictionary<ushort, DeviceSetting> all)
        {
            var colors = new List<int>();
            foreach (var d in all.Values)
                foreach (var z in d.Zones.OrderBy(k => k.Key).Select(k => k.Value))
                {
                    if (z.Effect == Fx.Cycle || z.Effect == Fx.Wave) return Rainbow;
                    if (z.Effect == Fx.Off) continue;
                    if (!colors.Contains(z.Color)) colors.Add(z.Color);
                }
            return colors.Count == 0 ? new[] { 0x2A2A30 } : colors.Take(5).ToArray();
        }
    }

    static class ColorMath
    {
        public static int Lerp(int a, int b, float t)
        {
            Func<int, int> ch = sh => (int)Math.Round(((a >> sh) & 255) + (((b >> sh) & 255) - ((a >> sh) & 255)) * t);
            return (ch(16) << 16) | (ch(8) << 8) | ch(0);
        }

        public static Color Rgb(int rgb, double k = 1)
        {
            k = Math.Max(0, Math.Min(1, k));
            return Color.FromArgb((int)(((rgb >> 16) & 255) * k), (int)(((rgb >> 8) & 255) * k), (int)((rgb & 255) * k));
        }

        public static Color Hue(double h, double k = 1)
        {
            h = ((h % 360) + 360) % 360 / 60.0;
            double x = 1 - Math.Abs(h % 2 - 1);
            double r, g, b;
            switch ((int)h) { case 0: r = 1; g = x; b = 0; break; case 1: r = x; g = 1; b = 0; break; case 2: r = 0; g = 1; b = x; break;
                case 3: r = 0; g = x; b = 1; break; case 4: r = x; g = 0; b = 1; break; default: r = 1; g = 0; b = x; break; }
            return Color.FromArgb((int)(255 * r * k), (int)(255 * g * k), (int)(255 * b * k));
        }

        /// <summary>What a zone looks like at time t (ms) — drives the live preview. seg/n place the segment for waves.</summary>
        public static Color Simulate(int effect, ZoneSetting z, double t, int seg, int n)
        {
            double inten = Math.Max(0.15, z.Intensity / 100.0);
            double period = Math.Max(500, z.PeriodMs);
            switch (effect)
            {
                case Fx.Off: return Color.FromArgb(42, 42, 48);
                case Fx.Static: return Rgb(z.Color);
                case Fx.Breathe:
                case Fx.Pulse:
                    return Rgb(z.Color, inten * (0.12 + 0.88 * (0.5 - 0.5 * Math.Cos(2 * Math.PI * t / period))));
                case Fx.Cycle: return Hue(360 * t / period, inten);
                case Fx.Wave:
                    double pos = n < 2 ? 0 : seg / (double)(n - 1);
                    if (z.Direction == 6) pos = 1 - pos;
                    else if (z.Direction == 3) pos = Math.Abs(pos - 0.5) * 2;
                    else if (z.Direction == 8) pos = 1 - Math.Abs(pos - 0.5) * 2;
                    return Hue(360 * t / period - pos * 300, inten);
                default: return Rgb(z.Color);
            }
        }
    }
}
