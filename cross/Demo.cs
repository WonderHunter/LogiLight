// --screenshot mode: shows the window with two demo devices (no hardware needed) and saves it as a PNG.
// Used by CI to check the Linux and macOS builds render correctly.
using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace LogiLight
{
    static class Demo
    {
        static ZoneInfo Zone(int index, int location, params int[] effects)
        {
            var z = new ZoneInfo { Index = index, Location = location };
            for (int i = 0; i < effects.Length; i++) z.Effects.Add(new EffectInfo { Index = i, Id = effects[i] });
            return z;
        }

        public static List<LedDevice> Devices()
        {
            var mouse = new LedDevice { Pid = 0xC08B, Name = "G502 HERO", Type = "MOUSE", FeatureIndex = 1 };
            mouse.Zones.Add(Zone(0, 1, Fx.Off, Fx.Static, Fx.Cycle, Fx.Breathe));
            mouse.Zones.Add(Zone(1, 2, Fx.Off, Fx.Static, Fx.Cycle, Fx.Breathe));
            var kb = new LedDevice { Pid = 0xC336, Name = "G213 Prodigy", Type = "KEYBOARD", FeatureIndex = 1 };
            kb.Zones.Add(Zone(0, 0, Fx.Off, Fx.Static, Fx.Breathe, Fx.Cycle, Fx.Wave));
            for (int i = 1; i <= 5; i++) kb.Zones.Add(Zone(i, i, Fx.Off, Fx.Static));
            return new List<LedDevice> { mouse, kb };
        }

        public static void Screenshot(string path, string lang, IClassicDesktopStyleApplicationLifetime life)
        {
            var E = Engine.I;
            int li = lang == null ? -1 : Array.IndexOf(L.Codes, lang);
            if (li >= 0) { L.Lang = li; E.ReloadBuiltIns(); }

            E.Devices = Devices();
            var m = E.SettingFor(E.Devices[0]);
            foreach (var z in E.Devices[0].Zones) { var s = m.Zone(z.Index); s.Effect = Fx.Cycle; s.PeriodMs = 6000; s.Intensity = 100; }
            var k = E.SettingFor(E.Devices[1]);
            var main = k.Zone(0); main.Effect = Fx.Wave; main.PeriodMs = 4000; main.Direction = 1;
            int[] cols = { 0xFF0040, 0xFF8A00, 0xFFE600, 0x00A8FF, 0x8A2BFF };
            for (int i = 1; i <= 5; i++) { var s = k.Zone(i); s.Effect = Fx.Static; s.Color = cols[i - 1]; }

            E.User = new List<Preset>
            {
                new Preset { Name = "Gaming", Preview = new[] { 0xFF0040, 0x8A2BFF } },
                new Preset { Name = L.Code == "fr" ? "Soirée" : "Evening", Preview = new[] { 0xFF8A00 } },
            };
            E.ActivePreset = "Gaming";

            var w = new MainWindow { WindowStartupLocation = Avalonia.Controls.WindowStartupLocation.Manual, Position = new PixelPoint(40, 40) };
            w.Show();
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1800) };
            t.Tick += (s, e) =>
            {
                t.Stop();
                try
                {
                    const double scale = 2;
                    var size = new PixelSize((int)Math.Ceiling(w.Bounds.Width * scale), (int)Math.Ceiling(w.Bounds.Height * scale));
                    using (var rtb = new RenderTargetBitmap(size, new Vector(96 * scale, 96 * scale)))
                    {
                        rtb.Render(w);
                        rtb.Save(path);
                    }
                    Console.WriteLine("screenshot " + size.Width + "x" + size.Height + " -> " + path);
                }
                catch (Exception ex) { Console.Error.WriteLine("screenshot failed: " + ex); Environment.ExitCode = 2; }
                w.Close();
                life.Shutdown(Environment.ExitCode);
            };
            t.Start();
        }
    }
}
