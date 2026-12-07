// Minimal Windows HID + Logitech HID++ layer. No dependencies (P/Invoke only).
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace LogiLight
{
    static class Native
    {
        public const uint GENERIC_READ = 0x80000000, GENERIC_WRITE = 0x40000000;
        public const uint FILE_SHARE_READ = 1, FILE_SHARE_WRITE = 2, OPEN_EXISTING = 3, FILE_FLAG_OVERLAPPED = 0x40000000;
        public const int DIGCF_PRESENT = 2, DIGCF_ALLCLASSES = 4, DIGCF_DEVICEINTERFACE = 0x10;
        public const int ERROR_IO_PENDING = 997;
        public const uint WAIT_OBJECT_0 = 0, WAIT_TIMEOUT = 0x102;

        [StructLayout(LayoutKind.Sequential)]
        public struct SP_DEVICE_INTERFACE_DATA { public int cbSize; public Guid InterfaceClassGuid; public int Flags; public IntPtr Reserved; }

        [StructLayout(LayoutKind.Sequential)]
        public struct SP_DEVINFO_DATA { public int cbSize; public Guid ClassGuid; public int DevInst; public IntPtr Reserved; }

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDD_ATTRIBUTES { public int Size; public ushort VendorID; public ushort ProductID; public ushort VersionNumber; }

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDP_CAPS
        {
            public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes, NumberInputButtonCaps, NumberInputValueCaps, NumberInputDataIndices,
                NumberOutputButtonCaps, NumberOutputValueCaps, NumberOutputDataIndices,
                NumberFeatureButtonCaps, NumberFeatureValueCaps, NumberFeatureDataIndices;
        }

        [DllImport("hid.dll")] public static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid.dll")] public static extern bool HidD_GetAttributes(SafeFileHandle h, ref HIDD_ATTRIBUTES a);
        [DllImport("hid.dll")] public static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
        [DllImport("hid.dll")] public static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid.dll")] public static extern int HidP_GetCaps(IntPtr p, ref HIDP_CAPS caps);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr enumerator, IntPtr hwnd, int flags);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, EntryPoint = "SetupDiGetClassDevsW")]
        public static extern IntPtr SetupDiGetClassDevsAll(IntPtr g, string enumerator, IntPtr hwnd, int flags);
        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr devInfo, ref Guid g, int idx, ref SP_DEVICE_INTERFACE_DATA d);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref SP_DEVICE_INTERFACE_DATA d, IntPtr detail, int size, out int required, IntPtr devInfo);
        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiEnumDeviceInfo(IntPtr set, int idx, ref SP_DEVINFO_DATA d);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetupDiGetDeviceInstanceId(IntPtr set, ref SP_DEVINFO_DATA d, StringBuilder id, int size, out int required);
        [DllImport("setupapi.dll")] public static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool WriteFile(SafeFileHandle h, byte[] buf, int len, IntPtr written, IntPtr overlapped);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool ReadFile(SafeFileHandle h, IntPtr buf, int len, IntPtr read, IntPtr overlapped);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetOverlappedResult(SafeFileHandle h, IntPtr overlapped, out int transferred, bool wait);
        [DllImport("kernel32.dll")] public static extern bool CancelIo(SafeFileHandle h);
        [DllImport("kernel32.dll")] public static extern IntPtr CreateEvent(IntPtr a, bool manual, bool initial, string name);
        [DllImport("kernel32.dll")] public static extern bool ResetEvent(IntPtr h);
        [DllImport("kernel32.dll")] public static extern uint WaitForSingleObject(IntPtr h, uint ms);
        [DllImport("kernel32.dll")] public static extern uint WaitForMultipleObjects(int n, IntPtr[] h, bool all, uint ms);
        [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
    }

    class HidPath
    {
        public string Path; public ushort Pid, UsagePage, Usage, InLen, OutLen;

        /// <summary>HID++ long reports (20 bytes): FF00/0002 on mice and receivers, FF43/xx02 on keyboards and headsets.</summary>
        public bool IsHidppLong { get { return OutLen == 20 && ((UsagePage == 0xFF00 && Usage == 0x0002) || (UsagePage == 0xFF43 && (Usage & 0xFF) == 0x02)); } }
        /// <summary>HID++ short reports (7 bytes): receivers send HID++ 1.0 errors and register replies there.</summary>
        public bool IsHidppShort { get { return OutLen == 7 && ((UsagePage == 0xFF00 && Usage == 0x0001) || (UsagePage == 0xFF43 && (Usage & 0xFF) == 0x01)); } }
        /// <summary>Collections of the same USB interface share the path up to "&amp;col".</summary>
        public string InterfaceKey { get { int i = Path.IndexOf("&col", StringComparison.OrdinalIgnoreCase); return (i < 0 ? Path : Path.Substring(0, i)).ToLowerInvariant(); } }
    }

    static class HidEnum
    {
        public static List<HidPath> List(ushort vid)
        {
            var res = new List<HidPath>();
            Guid g; Native.HidD_GetHidGuid(out g);
            IntPtr set = Native.SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, Native.DIGCF_PRESENT | Native.DIGCF_DEVICEINTERFACE);
            try
            {
                var d = new Native.SP_DEVICE_INTERFACE_DATA(); d.cbSize = Marshal.SizeOf(d);
                for (int i = 0; Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d); i++)
                {
                    int req; Native.SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out req, IntPtr.Zero);
                    IntPtr buf = Marshal.AllocHGlobal(req);
                    try
                    {
                        Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6); // cbSize of SP_DEVICE_INTERFACE_DETAIL_DATA_W
                        if (!Native.SetupDiGetDeviceInterfaceDetail(set, ref d, buf, req, out req, IntPtr.Zero)) continue;
                        string path = Marshal.PtrToStringUni(buf + 4);
                        if (path.IndexOf("vid_" + vid.ToString("x4"), StringComparison.OrdinalIgnoreCase) < 0) continue;
                        // No access rights requested: enough to read attributes/caps even for OS-owned collections.
                        using (var h = Native.CreateFile(path, 0, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE, IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero))
                        {
                            if (h.IsInvalid) continue;
                            var a = new Native.HIDD_ATTRIBUTES(); a.Size = Marshal.SizeOf(a);
                            if (!Native.HidD_GetAttributes(h, ref a)) continue;
                            IntPtr pp; if (!Native.HidD_GetPreparsedData(h, out pp)) continue;
                            var caps = new Native.HIDP_CAPS();
                            Native.HidP_GetCaps(pp, ref caps); Native.HidD_FreePreparsedData(pp);
                            res.Add(new HidPath { Path = path, Pid = a.ProductID, UsagePage = caps.UsagePage, Usage = caps.Usage,
                                InLen = caps.InputReportByteLength, OutLen = caps.OutputReportByteLength });
                        }
                    }
                    finally { Marshal.FreeHGlobal(buf); }
                }
            }
            finally { Native.SetupDiDestroyDeviceInfoList(set); }
            return res;
        }

        /// <summary>Product ids of every present USB device of this vendor (webcams, mics, wheels… not only HID).</summary>
        public static HashSet<ushort> UsbPids(ushort vid)
        {
            var res = new HashSet<ushort>();
            IntPtr set = Native.SetupDiGetClassDevsAll(IntPtr.Zero, "USB", IntPtr.Zero, Native.DIGCF_PRESENT | Native.DIGCF_ALLCLASSES);
            try
            {
                var d = new Native.SP_DEVINFO_DATA(); d.cbSize = Marshal.SizeOf(d);
                var sb = new StringBuilder(512);
                string tag = "VID_" + vid.ToString("X4") + "&PID_";
                for (int i = 0; Native.SetupDiEnumDeviceInfo(set, i, ref d); i++)
                {
                    int req;
                    if (!Native.SetupDiGetDeviceInstanceId(set, ref d, sb, sb.Capacity, out req)) continue;
                    string id = sb.ToString().ToUpperInvariant();
                    int p = id.IndexOf(tag);
                    ushort pid;
                    if (p >= 0 && id.Length >= p + tag.Length + 4 && ushort.TryParse(id.Substring(p + tag.Length, 4), System.Globalization.NumberStyles.HexNumber, null, out pid))
                        res.Add(pid);
                }
            }
            finally { Native.SetupDiDestroyDeviceInfoList(set); }
            return res;
        }
    }

    /// <summary>One HID collection opened for overlapped I/O, with a read kept pending at all times.</summary>
    class HidChannel : IDisposable
    {
        public readonly SafeFileHandle Handle;
        public readonly IntPtr ReadEvent;
        readonly IntPtr readOv, readBuf, writeOv, writeEvt;
        readonly int inLen;
        bool pending;

        public HidChannel(string path, int inLen)
        {
            this.inLen = Math.Max(inLen, 1);
            Handle = Native.CreateFile(path, Native.GENERIC_READ | Native.GENERIC_WRITE, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE,
                IntPtr.Zero, Native.OPEN_EXISTING, Native.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
            if (Handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
            ReadEvent = Native.CreateEvent(IntPtr.Zero, true, false, null);
            writeEvt = Native.CreateEvent(IntPtr.Zero, true, false, null);
            readOv = AllocOverlapped(ReadEvent); writeOv = AllocOverlapped(writeEvt);
            readBuf = Marshal.AllocHGlobal(this.inLen);
        }

        static IntPtr AllocOverlapped(IntPtr evt)
        {
            int size = IntPtr.Size == 8 ? 32 : 20; // OVERLAPPED
            IntPtr p = Marshal.AllocHGlobal(size);
            for (int i = 0; i < size; i++) Marshal.WriteByte(p, i, 0);
            Marshal.WriteIntPtr(p, size - IntPtr.Size, evt); // hEvent is the last field
            return p;
        }

        /// <summary>Starts a read if none is pending. Returns a completed report immediately if one was already there.</summary>
        public byte[] Arm()
        {
            if (pending) return null;
            Native.ResetEvent(ReadEvent);
            if (Native.ReadFile(Handle, readBuf, inLen, IntPtr.Zero, readOv)) return Collect();
            int err = Marshal.GetLastWin32Error();
            if (err != Native.ERROR_IO_PENDING) throw new Win32Exception(err);
            pending = true;
            return null;
        }

        /// <summary>Call once ReadEvent is signalled.</summary>
        public byte[] Collect()
        {
            pending = false;
            int n;
            if (!Native.GetOverlappedResult(Handle, readOv, out n, false) || n <= 0) return null;
            var r = new byte[n]; Marshal.Copy(readBuf, r, 0, n); return r;
        }

        public void Write(byte[] report)
        {
            Native.ResetEvent(writeEvt);
            if (!Native.WriteFile(Handle, report, report.Length, IntPtr.Zero, writeOv))
            {
                int err = Marshal.GetLastWin32Error();
                if (err != Native.ERROR_IO_PENDING) throw new Win32Exception(err);
                if (Native.WaitForSingleObject(writeEvt, 1000) != Native.WAIT_OBJECT_0)
                {
                    Native.CancelIo(Handle);
                    int ignored; Native.GetOverlappedResult(Handle, writeOv, out ignored, true);
                    throw new TimeoutException("HID write timeout");
                }
            }
            int n; Native.GetOverlappedResult(Handle, writeOv, out n, true);
        }

        public void Dispose()
        {
            if (pending) { Native.CancelIo(Handle); int n; Native.GetOverlappedResult(Handle, readOv, out n, true); }
            Handle.Dispose();
            Native.CloseHandle(ReadEvent); Native.CloseHandle(writeEvt);
            Marshal.FreeHGlobal(readOv); Marshal.FreeHGlobal(writeOv); Marshal.FreeHGlobal(readBuf);
        }
    }

    /// <summary>
    /// HID++ link to a wired device (device index 0xFF) or to a receiver and the wireless devices behind it (indexes 1-6).
    /// Requests go out as long reports; replies come back on the long channel, HID++ 1.0 errors on the short one.
    /// </summary>
    class HidppDevice : IDisposable
    {
        public const byte SWID = 0x0B; // our software id, distinguishes our replies from G HUB's
        public const byte Wired = 0xFF;
        readonly HidChannel longCh, shortCh;
        readonly Dictionary<int, byte> featureIdx = new Dictionary<int, byte>();
        readonly object gate = new object();

        public HidppDevice(HidPath longPath, HidPath shortPath)
        {
            longCh = new HidChannel(longPath.Path, longPath.InLen);
            try { if (shortPath != null) shortCh = new HidChannel(shortPath.Path, shortPath.InLen); }
            catch (Exception) { shortCh = null; } // optional: only speeds up error detection
        }

        /// <summary>Opens the wired device with this product id (diagnostics).</summary>
        public static HidppDevice Open(ushort pid)
        {
            var all = HidEnum.List(0x046D);
            foreach (var p in all)
                if (p.Pid == pid && p.IsHidppLong)
                    return new HidppDevice(p, all.Find(s => s.IsHidppShort && s.InterfaceKey == p.InterfaceKey));
            return null;
        }

        byte[] Next(int timeoutMs)
        {
            var r = longCh.Arm(); if (r != null) return r;
            if (shortCh != null) { r = shortCh.Arm(); if (r != null) return r; }
            var evts = shortCh != null ? new[] { longCh.ReadEvent, shortCh.ReadEvent } : new[] { longCh.ReadEvent };
            uint w = Native.WaitForMultipleObjects(evts.Length, evts, false, (uint)Math.Max(0, timeoutMs));
            if (w == Native.WAIT_OBJECT_0) return longCh.Collect();
            if (w == Native.WAIT_OBJECT_0 + 1) return shortCh.Collect();
            return null;
        }

        /// <summary>Sends a report and waits for the reply with the same first four bytes. Returns its 16 data bytes.</summary>
        byte[] Transact(byte[] report, bool viaShort, int timeoutMs)
        {
            lock (gate)
            {
                if (viaShort && shortCh == null) throw new InvalidOperationException("No HID++ short channel");
                (viaShort ? shortCh : longCh).Write(report);
                int deadline = Environment.TickCount + timeoutMs;
                while (true)
                {
                    int left = deadline - Environment.TickCount;
                    if (left <= 0) throw new TimeoutException("No HID++ reply");
                    var r = Next(left);
                    if (r == null || r.Length < 7 || r[1] != report[1]) continue;
                    // HID++ 1.0 error: 10 idx 8F <subid> <addr> <code>
                    if (r[0] == 0x10 && r[2] == 0x8F && r[3] == report[2] && r[4] == report[3]) throw new HidppException(r[5], true);
                    if (r[0] != 0x11 || r.Length < 20) continue;
                    // HID++ 2.0 error: 11 idx FF <feature> <fn|swid> <code>
                    if (r[2] == 0xFF && r[3] == report[2] && r[4] == report[3]) throw new HidppException(r[5], false);
                    if (r[2] == report[2] && r[3] == report[3])
                    {
                        var p = new byte[16]; Array.Copy(r, 4, p, 0, 16); return p;
                    }
                }
            }
        }

        /// <summary>HID++ 2.0 feature call on the device at this index.</summary>
        public byte[] Request(byte devIndex, byte feature, byte fn, byte[] args, int timeoutMs = 1000)
        {
            var rep = new byte[20];
            rep[0] = 0x11; rep[1] = devIndex; rep[2] = feature; rep[3] = (byte)((fn << 4) | SWID);
            if (args != null) Array.Copy(args, 0, rep, 4, Math.Min(args.Length, 16));
            return Transact(rep, false, timeoutMs);
        }

        public byte[] Request(byte devIndex, byte feature, byte fn, params byte[] args) { return Request(devIndex, feature, fn, args, 1000); }

        /// <summary>HID++ 1.0 long register read (receivers), e.g. 0xB5 pairing information.</summary>
        public byte[] ReadLongRegister(byte devIndex, byte register, byte param)
        {
            return Transact(new byte[] { 0x10, devIndex, 0x83, register, param, 0, 0 }, true, 500);
        }

        /// <summary>IRoot.getFeature. Returns 0 if the device lacks the feature.</summary>
        public byte FeatureIndex(byte devIndex, ushort featureId)
        {
            byte idx; int key = (devIndex << 16) | featureId;
            if (featureIdx.TryGetValue(key, out idx)) return idx;
            var r = Request(devIndex, 0x00, 0, (byte)(featureId >> 8), (byte)featureId);
            featureIdx[key] = r[0];
            return r[0];
        }

        /// <summary>IRoot.ping: HID++ protocol version (major, minor), or throws if nothing answers.</summary>
        public byte[] Ping(byte devIndex, int timeoutMs) { return Request(devIndex, 0x00, 1, new byte[] { 0, 0, 0x5A }, timeoutMs); }

        /// <summary>Feature 0x0005 DeviceName: the marketing name stored in the device.</summary>
        public string Name(byte devIndex)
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
            if (shortCh != null) shortCh.Dispose();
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
