// Diagnostic dump (LogiLight.exe --probe): HID collections, detected devices, their HID++ features and lighting zones.
using System;
using System.Linq;
using System.Text;

namespace LogiLight
{
    static class Probe
    {
        static string Hex(byte[] b, int n) { var s = new StringBuilder(); for (int i = 0; i < n; i++) s.Append(b[i].ToString("X2")).Append(' '); return s.ToString(); }

        public static string Run()
        {
            var o = new StringBuilder();
            o.Append("HID collections (VID 046D):\r\n");
            foreach (var p in HidEnum.List(0x046D))
                o.AppendFormat("  PID {0:X4} page {1:X4} usage {2:X4} in {3} out {4}{5}\r\n", p.Pid, p.UsagePage, p.Usage, p.InLen, p.OutLen,
                    p.IsHidppLong ? "  [HID++ long]" : p.IsHidppShort ? "  [HID++ short]" : "");
            var devices = LedDevice.Discover();
            o.Append("\r\nSource: " + Catalog.Source + "\r\n");
            foreach (var d in devices)
            {
                o.AppendFormat("\r\n=== {0} ({1}) PID {2:X4} - {3}\r\n", d.Name, d.TypeName, d.Pid, d.Connection);
                if (d.Note != null) o.Append("  " + d.Note + "\r\n");
                if (d.LongPath == null) continue;
                try
                {
                    using (var h = new HidppDevice(d.LongPath, d.ShortPath))
                    {
                        var ping = h.Ping(d.DevIndex, 1000);
                        o.AppendFormat("  HID++ {0}.{1}\r\n", ping[0], ping[1]);
                        byte fs = h.FeatureIndex(d.DevIndex, 0x0001);
                        int count = fs == 0 ? 0 : h.Request(d.DevIndex, fs, 0)[0];
                        for (int i = 0; i <= count && fs != 0; i++)
                        {
                            var r = h.Request(d.DevIndex, fs, 1, (byte)i);
                            o.AppendFormat("  [{0,2}] feature {1:X2}{2:X2} type {3:X2} v{4}\r\n", i, r[0], r[1], r[2], r[3]);
                        }
                    }
                }
                catch (Exception ex) { o.Append("  ERROR: " + ex.Message + "\r\n"); }
                foreach (var z in d.Zones)
                    o.AppendFormat("  zone {0} \"{1}\" location {2}: {3}\r\n", z.Index, d.ZoneName(z), z.Location,
                        string.Join(", ", z.Effects.Select(e => e.Index + "=" + Fx.Name(e.Id))));
            }
            return o.ToString();
        }
    }
}
