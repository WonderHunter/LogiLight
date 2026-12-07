// Lighting model: discovery through HID++ feature 0x8070 (ColorLEDEffects), effect encoding, settings file.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace LogiLight
{
    static class Fx
    {
        public const int Off = 0x00, Static = 0x01, Pulse = 0x02, Cycle = 0x03, Wave = 0x04, Breathe = 0x0A;
        public static readonly int[] Supported = { Off, Static, Breathe, Cycle, Wave, Pulse };

        public static string Name(int id)
        {
            switch (id)
            {
                case Off: return L.T("fx.off");
                case Static: return L.T("fx.static");
                case Breathe: return L.T("fx.breathe");
                case Cycle: return L.T("fx.cycle");
                case Wave: return L.T("fx.wave");
                case Pulse: return L.T("fx.pulse");
                default: return L.F("fx.other", id.ToString("X2"));
            }
        }
        public static bool HasColor(int id) { return id == Static || id == Breathe || id == Pulse; }
        public static bool HasSpeed(int id) { return id == Breathe || id == Cycle || id == Wave || id == Pulse; }
        public static bool HasIntensity(int id) { return id == Breathe || id == Cycle || id == Wave; }

        /// <summary>10 effect parameter bytes + 1 persistence byte, as sent after (zone, effectIndex).</summary>
        public static byte[] Params(int id, ZoneSetting s)
        {
            var p = new byte[11];
            byte r = (byte)(s.Color >> 16), g = (byte)(s.Color >> 8), b = (byte)s.Color;
            int per = s.PeriodMs; byte inten = (byte)Math.Max(1, Math.Min(100, s.Intensity));
            switch (id)
            {
                case Static: p[0] = r; p[1] = g; p[2] = b; break;
                case Breathe: p[0] = r; p[1] = g; p[2] = b; p[3] = (byte)(per >> 8); p[4] = (byte)per; p[5] = 0; p[6] = inten; break;
                case Cycle: p[5] = (byte)(per >> 8); p[6] = (byte)per; p[7] = inten; break;
                case Pulse: p[0] = r; p[1] = g; p[2] = b; p[3] = (byte)Math.Max(1, Math.Min(255, per / 100)); break;
                case Wave: p[6] = (byte)per; p[7] = (byte)s.Direction; p[8] = inten; p[9] = (byte)(per >> 8); break;
            }
            return p;
        }

        // Wave directions understood by G keyboards.
        public static readonly int[] WaveDirs = { 1, 6, 3, 8 };
        public static string[] WaveDirNames { get { return new[] { L.T("dir.lr"), L.T("dir.rl"), L.T("dir.out"), L.T("dir.in") }; } }
    }

    class EffectInfo { public int Index, Id; }

    class ZoneInfo
    {
        public int Index, Location;
        public List<EffectInfo> Effects = new List<EffectInfo>();
        public EffectInfo Find(int id) { return Effects.FirstOrDefault(e => e.Id == id); }
        public bool StaticOnly { get { return Effects.All(e => e.Id == Fx.Off || e.Id == Fx.Static); } }
    }

    class LedDevice
    {
        public ushort Pid;                 // USB product id (wired) or wireless product id (behind a receiver)
        public string Name, Type = "", Note;           // Note: translation key, for devices without controllable lighting
        public bool Wired = true;
        public ushort ReceiverPid;

        public string TypeName { get { return L.Has("t." + Type) ? L.T("t." + Type) : L.T("t."); } }
        public string Connection { get { return Wired ? L.T("conn.usb") : L.F("conn.wireless", ReceiverPid.ToString("X4"), DevIndex); } }
        public HidPath LongPath, ShortPath;
        public byte DevIndex = HidppDevice.Wired;
        public byte FeatureIndex;          // 0x8070 index, 0 = no lighting control
        public List<ZoneInfo> Zones = new List<ZoneInfo>();

        public bool Controllable { get { return FeatureIndex != 0 && Zones.Count > 0; } }

        /// <summary>Keyboard layout: one "whole device" zone carrying the effects + static-only sub-regions (G213, G413...).</summary>
        public ZoneInfo Main { get { return Zones.Count > 1 && Zones.Skip(1).All(z => z.StaticOnly) && !Zones[0].StaticOnly ? Zones[0] : null; } }
        public IEnumerable<ZoneInfo> Regions { get { return Main == null ? Enumerable.Empty<ZoneInfo>() : Zones.Skip(1); } }

        public string ZoneName(ZoneInfo z)
        {
            if (Main == z) return L.T("z.keyboard");
            if (Main != null) return L.F("z.n", Zones.IndexOf(z));
            switch (z.Location)
            {
                case 1: return Pid == 0xC08B ? L.T("z.dpi") : L.T("z.primary");
                case 2: return L.T("z.logo");
                case 3: return L.T("z.left");
                case 4: return L.T("z.right");
                default: return L.F("z.n", z.Index + 1);
            }
        }

        /// <summary>
        /// Every connected Logitech device G HUB knows or that speaks HID++: wired devices, and wireless ones
        /// behind Lightspeed / Unifying / Bolt receivers. Devices without controllable lighting are listed with a note.
        /// </summary>
        public static List<LedDevice> Discover()
        {
            var list = new List<LedDevice>();
            var hid = HidEnum.List(0x046D);
            var done = new HashSet<string>();
            foreach (var p in hid)
            {
                if (!p.IsHidppLong || !done.Add(p.InterfaceKey)) continue;
                var shortPath = hid.Find(s => s.IsHidppShort && s.InterfaceKey == p.InterfaceKey);
                try
                {
                    using (var h = new HidppDevice(p, shortPath))
                    {
                        if (Catalog.Receivers.Contains(p.Pid))
                        {
                            for (byte idx = 1; idx <= 6; idx++)
                            {
                                try { h.Ping(idx, 400); } catch (Exception) { continue; } // empty slot or device asleep
                                var dev = Probe(h, p, shortPath, idx, WirelessPid(h, idx));
                                if (dev != null) list.Add(dev);
                            }
                        }
                        else
                        {
                            try { h.Ping(HidppDevice.Wired, 400); } catch (Exception) { continue; }
                            var dev = Probe(h, p, shortPath, HidppDevice.Wired, p.Pid);
                            if (dev != null && !list.Any(d => d.Pid == dev.Pid)) list.Add(dev);
                        }
                    }
                }
                catch (Exception) { /* collection busy or not HID++: skip */ }
            }

            // Devices G HUB knows that do not answer HID++ (webcams, mics, some headsets...): listed, not controllable.
            var present = new HashSet<ushort>(hid.Select(x => x.Pid));
            try { present.UnionWith(HidEnum.UsbPids(0x046D)); } catch (Exception) { }
            foreach (var pid in present.OrderBy(x => x))
            {
                var c = Catalog.Find(pid);
                if (c == null || list.Any(d => d.Pid == pid || d.Name == c.Name)) continue;
                list.Add(new LedDevice { Pid = pid, Name = c.Name, Type = c.Type, Wired = true,
                    Note = string.IsNullOrEmpty(c.Lighting) ? "note.none" : "note.protocol" });
            }
            return list.OrderBy(d => d.Controllable ? 0 : 1).ThenBy(d => d.Name).ToList();
        }

        /// <summary>Receiver register 0xB5 pairing info: wireless product id of the device in slot idx (Unifying / Lightspeed, then Bolt).</summary>
        static ushort WirelessPid(HidppDevice h, byte idx)
        {
            try { var r = h.ReadLongRegister(0xFF, 0xB5, (byte)(0x20 + idx - 1)); return (ushort)((r[3] << 8) | r[4]); } catch (Exception) { }
            try { var r = h.ReadLongRegister(0xFF, 0xB5, (byte)(0x50 + idx)); return (ushort)((r[2] << 8) | r[3]); } catch (Exception) { }
            return 0;
        }

        static LedDevice Probe(HidppDevice h, HidPath p, HidPath shortPath, byte idx, ushort pid)
        {
            var c = pid != 0 ? Catalog.Find(pid) : null;
            string name = null;
            try { name = h.Name(idx); } catch (Exception) { }
            var dev = new LedDevice
            {
                Pid = pid != 0 ? pid : (ushort)(0xFF00 | idx), LongPath = p, ShortPath = shortPath, DevIndex = idx,
                Name = c != null ? c.Name : (string.IsNullOrEmpty(name) ? "Logitech " + pid.ToString("X4") : name),
                Type = c != null ? c.Type : "",
                Wired = idx == HidppDevice.Wired, ReceiverPid = p.Pid
            };
            if (c == null && !string.IsNullOrEmpty(name) && !name.StartsWith("Logitech", StringComparison.OrdinalIgnoreCase)) dev.Name = name;

            byte fx = 0;
            try { fx = h.FeatureIndex(idx, 0x8070); } catch (Exception) { }
            if (fx == 0)
            {
                dev.Note = c != null && !string.IsNullOrEmpty(c.Lighting) ? "note.protocol" : "note.none";
                return dev;
            }
            dev.FeatureIndex = fx;
            int zones = h.Request(idx, fx, 0)[0];
            for (int z = 0; z < zones; z++)
            {
                var zi = h.Request(idx, fx, 1, (byte)z);
                var zone = new ZoneInfo { Index = zi[0], Location = (zi[1] << 8) | zi[2] };
                for (int e = 0; e < zi[3]; e++)
                {
                    var ei = h.Request(idx, fx, 2, (byte)z, (byte)e);
                    zone.Effects.Add(new EffectInfo { Index = ei[1], Id = (ei[2] << 8) | ei[3] });
                }
                dev.Zones.Add(zone);
            }
            return dev;
        }

        public void Apply(DeviceSetting s)
        {
            if (!Controllable) return;
            using (var h = new HidppDevice(LongPath, ShortPath))
            {
                if (Main != null)
                {
                    if (s.PerZone)
                        foreach (var z in Regions) SetZone(h, z, s.Zone(z.Index), Fx.Static);
                    else
                        SetZone(h, Main, s.Zone(Main.Index), s.Zone(Main.Index).Effect);
                }
                else
                    foreach (var z in Zones) SetZone(h, z, s.Zone(z.Index), s.Zone(z.Index).Effect);
            }
        }

        void SetZone(HidppDevice h, ZoneInfo z, ZoneSetting s, int effectId)
        {
            var e = z.Find(effectId) ?? z.Find(Fx.Static);
            if (e == null) return;
            var args = new List<byte> { (byte)z.Index, (byte)e.Index };
            args.AddRange(Fx.Params(e.Id, s));
            h.Request(DevIndex, FeatureIndex, 3, args.ToArray());
        }
    }

    class ZoneSetting
    {
        public int Effect = Fx.Static, Color = 0x00A8FF, PeriodMs = 5000, Intensity = 100, Direction = 1;
        public ZoneSetting Clone() { return (ZoneSetting)MemberwiseClone(); }
        public override string ToString()
        {
            return string.Join(";", Effect, Color.ToString("X6"), PeriodMs, Intensity, Direction);
        }
        public static ZoneSetting Parse(string v)
        {
            var f = v.Split(';'); var s = new ZoneSetting();
            try
            {
                s.Effect = int.Parse(f[0]); s.Color = int.Parse(f[1], NumberStyles.HexNumber);
                s.PeriodMs = int.Parse(f[2]); s.Intensity = int.Parse(f[3]); s.Direction = int.Parse(f[4]);
            }
            catch (Exception) { }
            return s;
        }
    }

    class DeviceSetting
    {
        public bool PerZone;
        public Dictionary<int, ZoneSetting> Zones = new Dictionary<int, ZoneSetting>();
        public ZoneSetting Zone(int i)
        {
            ZoneSetting z;
            if (!Zones.TryGetValue(i, out z)) Zones[i] = z = new ZoneSetting();
            return z;
        }
        public DeviceSetting Clone()
        {
            var c = new DeviceSetting { PerZone = PerZone };
            foreach (var kv in Zones) c.Zones[kv.Key] = kv.Value.Clone();
            return c;
        }
    }

    /// <summary>Plain-text settings: %APPDATA%\LogiLight\settings.ini, lines "PID.zone=effect;RRGGBB;periodMs;intensity;direction".</summary>
    static class Settings
    {
        public static readonly string Dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LogiLight");
        static readonly string File_ = System.IO.Path.Combine(Dir, "settings.ini");

        public static Dictionary<ushort, DeviceSetting> Load()
        {
            return File.Exists(File_) ? Parse(File.ReadAllLines(File_)) : new Dictionary<ushort, DeviceSetting>();
        }

        public static void Save(Dictionary<ushort, DeviceSetting> all)
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(File_, Serialize(all));
        }

        public static Dictionary<ushort, DeviceSetting> Parse(IEnumerable<string> lines)
        {
            var all = new Dictionary<ushort, DeviceSetting>();
            foreach (var line in lines)
            {
                int eq = line.IndexOf('='), dot = line.IndexOf('.');
                if (eq < 0 || dot < 0 || dot > eq) continue;
                ushort pid; if (!ushort.TryParse(line.Substring(0, dot), NumberStyles.HexNumber, null, out pid)) continue;
                DeviceSetting d; if (!all.TryGetValue(pid, out d)) all[pid] = d = new DeviceSetting();
                string key = line.Substring(dot + 1, eq - dot - 1), val = line.Substring(eq + 1);
                int zi;
                if (key == "perzone") d.PerZone = val == "1";
                else if (int.TryParse(key, out zi)) d.Zones[zi] = ZoneSetting.Parse(val);
            }
            return all;
        }

        public static string Serialize(Dictionary<ushort, DeviceSetting> all)
        {
            var sb = new StringBuilder();
            foreach (var kv in all.OrderBy(k => k.Key))
            {
                sb.AppendFormat("{0:X4}.perzone={1}\r\n", kv.Key, kv.Value.PerZone ? 1 : 0);
                foreach (var z in kv.Value.Zones.OrderBy(z => z.Key))
                    sb.AppendFormat("{0:X4}.{1}={2}\r\n", kv.Key, z.Key, z.Value);
            }
            return sb.ToString();
        }
    }
}
