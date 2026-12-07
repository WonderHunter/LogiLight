// LogiLight: tiny lighting control for Logitech G devices, without G HUB. One self-sufficient exe.
//   LogiLight.exe           window (changes apply live, settings saved automatically)
//   LogiLight.exe --tray    apply saved settings and stay in the notification area (used at Windows startup)
//   LogiLight.exe --apply   apply saved settings and exit
//   LogiLight.exe --probe   write a diagnostic dump of the devices to %APPDATA%\LogiLight\probe.txt
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("LogiLight")]
[assembly: System.Reflection.AssemblyDescription("Logitech G lighting without G HUB")]
[assembly: System.Reflection.AssemblyProduct("LogiLight")]
[assembly: System.Reflection.AssemblyCopyright("LogiLight")]
[assembly: System.Reflection.AssemblyVersion("1.2.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.2.0.0")]

namespace LogiLight
{
    static class Program
    {
        public const string Version = "1.2";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "LogiLight";
        /// <summary>Where the exe copies itself when startup is enabled, so it keeps working if the original file is moved or deleted.</summary>
        public static readonly string InstallPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\LogiLight\LogiLight.exe");

        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);

        [STAThread]
        static int Main(string[] args)
        {
            if (args.Contains("--apply")) return ApplySaved() ? 0 : 1;
            if (args.Contains("--probe"))
            {
                Directory.CreateDirectory(Settings.Dir);
                string f = Path.Combine(Settings.Dir, "probe.txt");
                File.WriteAllText(f, Probe.Run());
                Process.Start("notepad.exe", "\"" + f + "\"");
                return 0;
            }
            bool tray = args.Contains("--tray");
            bool first;
            using (new Mutex(true, "LogiLight.Window", out first))
            {
                if (!first)
                {
                    if (tray) return 0;
                    IntPtr host = FindWindow(null, TrayContext.HostTitle);
                    if (host != IntPtr.Zero) { AllowSetForegroundWindow(-1); PostMessage(host, TrayContext.WM_SHOW, IntPtr.Zero, IntPtr.Zero); return 0; }
                    IntPtr w = FindWindow(null, "LogiLight");                       // a 1.1 window
                    if (w != IntPtr.Zero) { ShowWindow(w, 9); SetForegroundWindow(w); }
                    return 0;
                }
                SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                L.Load();
                using (var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero)) Theme.Init(g.DpiX / 96f);
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                Engine.I = new Engine();
                try { if (StartupEnabled) EnableStartup(); } catch (Exception) { } // keeps the installed copy up to date
                Application.Run(new TrayContext(!tray, tray));
            }
            return 0;
        }

        /// <summary>Applies the saved settings, waiting up to ~40 s for the devices to show up after logon.</summary>
        static bool ApplySaved()
        {
            var saved = Settings.Load();
            if (saved.Count == 0) return true;
            var done = new HashSet<ushort>();
            for (int attempt = 0; attempt < 20 && done.Count < saved.Count; attempt++)
            {
                if (attempt > 0) Thread.Sleep(2000);
                foreach (var dev in LedDevice.Discover())
                {
                    DeviceSetting s;
                    if (!dev.Controllable || done.Contains(dev.Pid) || !saved.TryGetValue(dev.Pid, out s)) continue;
                    try { dev.Apply(s); done.Add(dev.Pid); } catch (Exception) { }
                }
            }
            return done.Count == saved.Count;
        }

        public static bool StartupEnabled
        {
            get { using (var key = Registry.CurrentUser.OpenSubKey(RunKey)) return key != null && key.GetValue(RunName) != null; }
        }

        public static void EnableStartup()
        {
            string self = Application.ExecutablePath;
            if (!string.Equals(Path.GetFullPath(self), Path.GetFullPath(InstallPath), StringComparison.OrdinalIgnoreCase))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(InstallPath));
                if (!File.Exists(InstallPath) || !File.ReadAllBytes(InstallPath).SequenceEqual(File.ReadAllBytes(self)))
                    File.Copy(self, InstallPath, true);
            }
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey)) key.SetValue(RunName, "\"" + InstallPath + "\" --tray");
        }

        public static void DisableStartup()
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey)) key.DeleteValue(RunName, false);
            try
            {
                if (!string.Equals(Path.GetFullPath(Application.ExecutablePath), Path.GetFullPath(InstallPath), StringComparison.OrdinalIgnoreCase) && File.Exists(InstallPath))
                {
                    File.Delete(InstallPath);
                    Directory.Delete(Path.GetDirectoryName(InstallPath));
                }
            }
            catch (Exception) { }
        }
    }
}
