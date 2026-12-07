// LogiLight for Linux and macOS: entry point, single instance, start at login, Avalonia application.
//   LogiLight             window + tray / menu bar icon
//   LogiLight --tray      apply the saved lighting and stay in the tray (used at login)
//   LogiLight --apply     apply the saved lighting and exit
//   LogiLight --probe     print a diagnostic dump of the detected devices
//   LogiLight --screenshot out.png [lang]   render the window with demo devices (used by CI)
//   LogiLight --icon out.png [size]          save the app icon as a PNG (used to build the packages)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;

namespace LogiLight
{
    static class Program
    {
        public const string Version = "1.2";
        public static bool StartInTray;
        public static string ScreenshotPath, ScreenshotLang, IconPath;
        public static int IconSize = 1024;

        [STAThread]
        static int Main(string[] args)
        {
            if (args.Contains("--probe")) { Console.Write(Probe.Run()); return 0; }
            if (args.Contains("--apply")) return ApplySaved() ? 0 : 1;

            L.Load();
            if (L.Pref("lang") == null) { int i = Array.IndexOf(L.Codes, SystemLanguage()); L.Lang = i >= 0 ? i : 1; }
            StartInTray = args.Contains("--tray");
            int s = Array.IndexOf(args, "--screenshot");
            if (s >= 0 && s + 1 < args.Length) { ScreenshotPath = args[s + 1]; ScreenshotLang = s + 2 < args.Length ? args[s + 2] : null; }

            int ic = Array.IndexOf(args, "--icon");
            if (ic >= 0 && ic + 1 < args.Length) { IconPath = args[ic + 1]; if (ic + 2 < args.Length) int.TryParse(args[ic + 2], out IconSize); }

            if (ScreenshotPath == null && IconPath == null && !Instance.Claim())
            {
                if (!StartInTray) Instance.AskToShow();
                return 0;
            }
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);
            return 0;
        }

        public static AppBuilder BuildAvaloniaApp()
        {
            return AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont()
                .With(new MacOSPlatformOptions { ShowInDock = false });
        }

        /// <summary>Two-letter UI language of the session (the app runs with invariant globalization).</summary>
        static string SystemLanguage()
        {
            try
            {
                if (OperatingSystem.IsMacOS())
                {
                    var psi = new ProcessStartInfo("/usr/bin/defaults", "read -g AppleLanguages") { RedirectStandardOutput = true, UseShellExecute = false };
                    using (var p = Process.Start(psi))
                    {
                        string o = p.StandardOutput.ReadToEnd(); p.WaitForExit(2000);
                        int q = o.IndexOf('"');
                        string first = q >= 0 ? o.Substring(q + 1) : o.Trim('(', ')', ' ', '\n');
                        return first.Trim().Substring(0, 2).ToLowerInvariant();
                    }
                }
                foreach (var v in new[] { "LC_ALL", "LC_MESSAGES", "LANGUAGE", "LANG" })
                {
                    string val = Environment.GetEnvironmentVariable(v);
                    if (!string.IsNullOrEmpty(val) && val.Length >= 2 && val != "C" && val != "POSIX") return val.Substring(0, 2).ToLowerInvariant();
                }
            }
            catch (Exception) { }
            return "en";
        }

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
                    if (!dev.Controllable || done.Contains(dev.Pid) || !saved.TryGetValue(dev.Pid, out var st)) continue;
                    try { dev.Apply(st); done.Add(dev.Pid); } catch (Exception) { }
                }
            }
            return done.Count == saved.Count;
        }
    }

    /// <summary>One running copy per user: the first one listens on a Unix socket, later launches ask it to show its window.</summary>
    static class Instance
    {
        static readonly string SockPath = Path.Combine(Settings.Dir, "instance.sock");
        static Socket listener;
        public static Action ShowRequested;

        public static bool Claim()
        {
            Directory.CreateDirectory(Settings.Dir);
            try
            {
                using (var probe = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified))
                {
                    probe.Connect(new UnixDomainSocketEndPoint(SockPath));
                    return false;                      // someone answers: already running
                }
            }
            catch (Exception) { }
            try
            {
                if (File.Exists(SockPath)) File.Delete(SockPath);
                listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                listener.Bind(new UnixDomainSocketEndPoint(SockPath));
                listener.Listen(4);
                new Thread(() =>
                {
                    while (true)
                    {
                        try
                        {
                            using (var c = listener.Accept())
                            {
                                var buf = new byte[16]; int n = c.Receive(buf);
                                if (Encoding.ASCII.GetString(buf, 0, n).StartsWith("show"))
                                    Dispatcher.UIThread.Post(() => ShowRequested?.Invoke());
                            }
                        }
                        catch (Exception) { return; }
                    }
                }) { IsBackground = true }.Start();
            }
            catch (Exception) { }                      // no socket support: run without single-instance
            return true;
        }

        public static void AskToShow()
        {
            try
            {
                using (var s = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified))
                {
                    s.Connect(new UnixDomainSocketEndPoint(SockPath));
                    s.Send(Encoding.ASCII.GetBytes("show"));
                }
            }
            catch (Exception) { }
        }

        public static void Release()
        {
            try { listener?.Close(); if (File.Exists(SockPath)) File.Delete(SockPath); } catch (Exception) { }
        }
    }

    /// <summary>Start at login: a .desktop file in ~/.config/autostart (Linux) or a LaunchAgent (macOS).</summary>
    static class Startup
    {
        static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        static string LinuxDesktop => Path.Combine(Home, ".config", "autostart", "logilight.desktop");
        static string LinuxCopy => Path.Combine(Home, ".local", "share", "LogiLight", "LogiLight");
        static string MacAgent => Path.Combine(Home, "Library", "LaunchAgents", "io.github.wonderhunter.logilight.plist");

        public static bool Enabled => File.Exists(OperatingSystem.IsMacOS() ? MacAgent : LinuxDesktop);

        /// <summary>macOS runs apps from a random read-only location until they are moved out of Downloads.</summary>
        public static bool MacNeedsMove
        {
            get
            {
                string p = Environment.ProcessPath ?? "";
                return OperatingSystem.IsMacOS() && (p.Contains("/AppTranslocation/") || p.StartsWith("/Volumes/"));
            }
        }

        public static void Enable()
        {
            string self = Environment.ProcessPath;
            if (OperatingSystem.IsMacOS())
            {
                Directory.CreateDirectory(Path.GetDirectoryName(MacAgent));
                File.WriteAllText(MacAgent,
                    "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" +
                    "<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n" +
                    "<plist version=\"1.0\"><dict>\n" +
                    "  <key>Label</key><string>io.github.wonderhunter.logilight</string>\n" +
                    "  <key>ProgramArguments</key><array><string>" + System.Security.SecurityElement.Escape(self) + "</string><string>--tray</string></array>\n" +
                    "  <key>RunAtLoad</key><true/>\n" +
                    "</dict></plist>\n");
                return;
            }
            // Linux: keep a private copy, so the downloaded file can be moved or deleted
            Directory.CreateDirectory(Path.GetDirectoryName(LinuxCopy));
            if (!string.Equals(Path.GetFullPath(self), LinuxCopy, StringComparison.Ordinal))
                File.Copy(self, LinuxCopy, true);
            File.SetUnixFileMode(LinuxCopy, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
            Directory.CreateDirectory(Path.GetDirectoryName(LinuxDesktop));
            File.WriteAllText(LinuxDesktop,
                "[Desktop Entry]\nType=Application\nName=LogiLight\nComment=Logitech G lighting without G HUB\n" +
                "Exec=\"" + LinuxCopy + "\" --tray\nTerminal=false\nX-GNOME-Autostart-enabled=true\n");
        }

        public static void Disable()
        {
            try { if (File.Exists(MacAgent)) File.Delete(MacAgent); } catch (Exception) { }
            try { if (File.Exists(LinuxDesktop)) File.Delete(LinuxDesktop); } catch (Exception) { }
            try
            {
                if (!OperatingSystem.IsMacOS() && File.Exists(LinuxCopy) && Environment.ProcessPath != LinuxCopy) File.Delete(LinuxCopy);
            }
            catch (Exception) { }
        }

        /// <summary>Keeps the Linux copy up to date when a newer download is launched.</summary>
        public static void Refresh() { try { if (Enabled && !OperatingSystem.IsMacOS() && Environment.ProcessPath != LinuxCopy) Enable(); } catch (Exception) { } }
    }

    class App : Application
    {
        public static App Me => (App)Current;
        public MainWindow Main;
        TrayMenu tray;
        IClassicDesktopStyleApplicationLifetime life;

        public override void Initialize()
        {
            Styles.Add(new FluentTheme());
            RequestedThemeVariant = ThemeVariant.Dark;
            // the app's blue for sliders, switches and focus, instead of the system accent
            foreach (var k in new[] { "SystemAccentColor", "SystemAccentColorLight1", "SystemAccentColorLight2", "SystemAccentColorLight3",
                                      "SystemAccentColorDark1", "SystemAccentColorDark2", "SystemAccentColorDark3" })
                Resources[k] = Ui.Accent;
            Name = "LogiLight";
        }

        public override void OnFrameworkInitializationCompleted()
        {
            life = (IClassicDesktopStyleApplicationLifetime)ApplicationLifetime;
            AvaloniaSynchronizationContext.InstallIfNeeded();
            Ui.Init();
            Engine.I = new Engine();

            if (Program.IconPath != null)
            {
                using (var b = Ui.AppIcon(Program.IconSize)) b.Save(Program.IconPath);
                Dispatcher.UIThread.Post(() => life.Shutdown()); base.OnFrameworkInitializationCompleted(); return;
            }
            if (Program.ScreenshotPath != null) { Demo.Screenshot(Program.ScreenshotPath, Program.ScreenshotLang, life); base.OnFrameworkInitializationCompleted(); return; }

            Startup.Refresh();
            tray = new TrayMenu();
            Instance.ShowRequested = ShowMain;
            if (!Program.StartInTray) ShowMain();
            Engine.I.Discover(applySaved: true, applyAll: true, waitAttempts: Program.StartInTray ? 20 : 1);
            Hotplug.Start();
            base.OnFrameworkInitializationCompleted();
        }

        public void ShowMain()
        {
            if (Main == null)
            {
                Main = new MainWindow();
                Main.Closed += (s, e) => { Main = null; GC.Collect(); };
            }
            Main.Show();
            if (Main.WindowState == WindowState.Minimized) Main.WindowState = WindowState.Normal;
            Main.Activate();
        }

        public void SetLanguage(int index)
        {
            Dispatcher.UIThread.Post(() =>
            {
                L.Set(index);
                Engine.I.ReloadBuiltIns();
                tray?.Rebuild();
                if (Main != null)
                {
                    var at = Main.Position;
                    var old = Main; Main = null; old.Close();
                    ShowMain();
                    Main.Position = at;
                }
            });
        }

        public void Quit()
        {
            Engine.I.Drain();
            tray?.Dispose();
            Instance.Release();
            life.Shutdown();
        }
    }

    /// <summary>Re-applies the saved lighting when a Logitech device appears (plugged in, or back from sleep).</summary>
    static class Hotplug
    {
        static DispatcherTimer timer;
        public static void Start()
        {
            timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
            timer.Tick += (s, e) => { timer.Stop(); Engine.I.Discover(applySaved: true, waitAttempts: 2); };
            HidSharp.DeviceList.Local.Changed += (s, e) => Dispatcher.UIThread.Post(() => { timer.Stop(); timer.Start(); });
        }
    }
}
