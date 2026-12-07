// Portable HID + Logitech HID++ layer for Linux (hidraw) and macOS (IOKit), through HidSharp.
// Same surface as src/Hid.cs on Windows, so the shared lighting code works unchanged.
// On Linux and macOS one HID device = one USB interface: HID++ short (0x10) and long (0x11) reports
// travel on the same handle, so the "long" and "short" paths are usually the same device.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HidSharp;
using HidSharp.Reports;

namespace LogiLight
{
    class HidPath
    {
        public string Path = "";
        public ushort Pid, UsagePage, Usage;
        public int InLen, OutLen;
        public bool HasLong, HasShort;
        public HidDevice Device = null!;

        public bool IsHidppLong => HasLong;
        public bool IsHidppShort => HasShort;
        /// <summary>Paths of the same USB interface. On Linux/macOS a device node is already one interface.</summary>
        public string InterfaceKey => Path;
    }

    static class HidEnum
    {
        /// <summary>Set when a Logitech HID++ device exists but could not be opened (Linux: missing udev rule).</summary>
        public static bool AccessDenied;

        public static List<HidPath> List(ushort vid)
        {
            var res = new List<HidPath>();
            foreach (var d in DeviceList.Local.GetHidDevices(vid))
            {
                var p = new HidPath { Path = d.DevicePath, Pid = (ushort)d.ProductID, Device = d };
                try { p.InLen = d.GetMaxInputReportLength(); p.OutLen = d.GetMaxOutputReportLength(); } catch (Exception) { }
                try
                {
                    var desc = d.GetReportDescriptor();
                    var first = desc.DeviceItems.Count > 0 ? desc.DeviceItems[0].Usages.GetAllValues().FirstOrDefault() : 0u;
                    p.UsagePage = (ushort)(first >> 16); p.Usage = (ushort)first;
                    foreach (var r in desc.OutputReports)
                    {
                        if (!IsVendor(r)) continue;
                        if (r.ReportID == 0x11) p.HasLong = true;
                        if (r.ReportID == 0x10) p.HasShort = true;
                    }
                }
                catch (Exception)
                {
                    // descriptor not readable: guess from the report sizes
                    p.HasLong = p.OutLen >= 20;
                }
                res.Add(p);
            }
            return res;
        }

        static bool IsVendor(Report r)
        {
            try
            {
                foreach (uint u in r.DeviceItem.Usages.GetAllValues())
                    if ((u >> 16) >= 0xFF00) return true;
                return false;
            }
            catch (Exception) { return true; }
        }

        /// <summary>Product ids of every present USB device of this vendor (Linux: sysfs; elsewhere: HID devices only).</summary>
        public static HashSet<ushort> UsbPids(ushort vid)
        {
            var res = new HashSet<ushort>();
            const string root = "/sys/bus/usb/devices";
            if (!Directory.Exists(root)) return res;
            foreach (var dir in Directory.GetDirectories(root))
            {
                try
                {
                    string v = System.IO.Path.Combine(dir, "idVendor"), p = System.IO.Path.Combine(dir, "idProduct");
                    if (!File.Exists(v) || !File.Exists(p)) continue;
                    if (Convert.ToUInt16(File.ReadAllText(v).Trim(), 16) != vid) continue;
                    res.Add(Convert.ToUInt16(File.ReadAllText(p).Trim(), 16));
                }
                catch (Exception) { }
            }
            return res;
        }
    }

    /// <summary>HID++ link to a wired device (index 0xFF) or to a receiver and the devices paired to it (1-6).</summary>
    class HidppDevice : IDisposable
    {
        public const byte SWID = 0x0B;
        public const byte Wired = 0xFF;
        readonly HidStream longCh;
        readonly HidStream? shortCh;          // null when short reports share the long channel
        readonly Dictionary<int, byte> featureIdx = new Dictionary<int, byte>();
        readonly object gate = new object();

        public HidppDevice(HidPath longPath, HidPath? shortPath)
        {
            longCh = Open(longPath);
            if (shortPath != null && shortPath.Path != longPath.Path)
                try { shortCh = Open(shortPath); } catch (Exception) { shortCh = null; }
        }

        static HidStream Open(HidPath p)
        {
            try
            {
                var cfg = new OpenConfiguration();
                cfg.SetOption(OpenOption.Exclusive, false);
                cfg.SetOption(OpenOption.Interruptible, true);
                return p.Device.Open(cfg);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException || ex is IOException)
            {
                HidEnum.AccessDenied = true;
                throw;
            }
        }

        public static HidppDevice? Open(ushort pid)
        {
            var all = HidEnum.List(0x046D);
            foreach (var p in all)
                if (p.Pid == pid && p.IsHidppLong)
                    return new HidppDevice(p, all.Find(s => s.IsHidppShort && s.InterfaceKey == p.InterfaceKey));
            return null;
        }

        static byte[]? ReadOne(HidStream s, int timeoutMs)
        {
            s.ReadTimeout = Math.Max(1, timeoutMs);
            try { return s.Read(); }
            catch (TimeoutException) { return null; }
        }

        byte[]? Next(int timeoutMs)
        {
            if (shortCh == null) return ReadOne(longCh, timeoutMs);
            // two handles (rare outside Windows): poll both in short slices
            var r = ReadOne(longCh, Math.Min(timeoutMs, 25));
            return r ?? ReadOne(shortCh, Math.Min(timeoutMs, 25));
        }

        byte[] Transact(byte[] report, bool viaShort, int timeoutMs)
        {
            lock (gate)
            {
                (viaShort && shortCh != null ? shortCh : longCh).Write(report);
                int deadline = Environment.TickCount + timeoutMs;
                while (true)
                {
                    int left = deadline - Environment.TickCount;
                    if (left <= 0) throw new TimeoutException("No HID++ reply");
                    var r = Next(left);
                    if (r == null || r.Length < 7 || r[1] != report[1]) continue;
                    if (r[0] == 0x10 && r[2] == 0x8F && r[3] == report[2] && r[4] == report[3]) throw new HidppException(r[5], true);
                    if (r[0] != 0x11 || r.Length < 20) continue;
                    if (r[2] == 0xFF && r[3] == report[2] && r[4] == report[3]) throw new HidppException(r[5], false);
                    if (r[2] == report[2] && r[3] == report[3])
                    {
                        var p = new byte[16]; Array.Copy(r, 4, p, 0, 16); return p;
                    }
                }
            }
        }

        public byte[] Request(byte devIndex, byte feature, byte fn, byte[]? args, int timeoutMs = 1000)
        {
            var rep = new byte[20];
            rep[0] = 0x11; rep[1] = devIndex; rep[2] = feature; rep[3] = (byte)((fn << 4) | SWID);
            if (args != null) Array.Copy(args, 0, rep, 4, Math.Min(args.Length, 16));
            return Transact(rep, false, timeoutMs);
        }

        public byte[] Request(byte devIndex, byte feature, byte fn, params byte[] args) => Request(devIndex, feature, fn, args, 1000);

        public byte[] ReadLongRegister(byte devIndex, byte register, byte param)
            => Transact(new byte[] { 0x10, devIndex, 0x83, register, param, 0, 0 }, true, 500);

        public byte FeatureIndex(byte devIndex, ushort featureId)
        {
            int key = (devIndex << 16) | featureId;
            if (featureIdx.TryGetValue(key, out var idx)) return idx;
            var r = Request(devIndex, 0x00, 0, (byte)(featureId >> 8), (byte)featureId);
            featureIdx[key] = r[0];
            return r[0];
        }

        public byte[] Ping(byte devIndex, int timeoutMs) => Request(devIndex, 0x00, 1, new byte[] { 0, 0, 0x5A }, timeoutMs);

        public string? Name(byte devIndex)
        {
            byte f = FeatureIndex(devIndex, 0x0005);
            if (f == 0) return null;
            int len = Request(devIndex, f, 0)[0];
            var sb = new StringBuilder();
            while (sb.Length < len)
            {
                var r = Request(devIndex, f, 1, (byte)sb.Length);
                int before = sb.Length;
                foreach (var b in r) { if (b == 0 || sb.Length >= len) break; sb.Append((char)b); }
                if (sb.Length == before) break;
            }
            return sb.ToString().Trim();
        }

        public void Dispose()
        {
            longCh.Dispose();
            shortCh?.Dispose();
        }
    }

    class HidppException : Exception
    {
        public readonly byte Code;
        static readonly string[] Names20 = { "NoError", "Unknown", "InvalidArgument", "OutOfRange", "HWError", "LogitechInternal",
            "InvalidFeatureIndex", "InvalidFunctionID", "Busy", "Unsupported" };
        public HidppException(byte code, bool v10)
            : base("HID++ " + (v10 ? "1.0" : "2.0") + " error 0x" + code.ToString("X2") + (!v10 && code < Names20.Length ? " (" + Names20[code] + ")" : ""))
        { Code = code; }
    }
}
