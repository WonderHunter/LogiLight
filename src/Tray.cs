// Resident part: notification-area icon, quick panel (presets + on/off), hidden host window
// (single instance, device plug-in and resume from sleep).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace LogiLight
{
    class TrayContext : ApplicationContext
    {
        public static TrayContext Current;
        public const string HostTitle = "LogiLight.Host";
        public const int WM_SHOW = 0x8001;                 // WM_APP + 1: another launch asks to show the window

        readonly Engine E = Engine.I;
        readonly NotifyIcon icon;
        readonly Host host;
        readonly Flyout flyout;
        readonly SynchronizationContext ui = SynchronizationContext.Current;
        MainForm main;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern uint ExtractIconEx(string file, int index, IntPtr[] large, IntPtr[] small, uint n);

        public TrayContext(bool showMain, bool atLogon)
        {
            Current = this;
            icon = new NotifyIcon { Icon = SmallIcon(), Text = "LogiLight", Visible = true };
            icon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) flyout.Toggle(); };
            icon.ContextMenuStrip = new ContextMenuStrip { Renderer = new DarkRenderer(), Font = Theme.Body, ShowImageMargin = false, BackColor = Theme.Surface2, Padding = new Padding(0, Theme.S(4), 0, Theme.S(4)) };
            BuildMenu();
            flyout = new Flyout();
            host = new Host(this);

            if (showMain) ShowMain();
            E.Discover(applySaved: true, applyAll: true, waitAttempts: atLogon ? 20 : 1);
        }

        static Icon SmallIcon()
        {
            try
            {
                var small = new IntPtr[1];
                if (ExtractIconEx(Application.ExecutablePath, 0, null, small, 1) > 0 && small[0] != IntPtr.Zero) return Icon.FromHandle(small[0]);
                return Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch (Exception) { return SystemIcons.Application; }
        }

        void BuildMenu()
        {
            var m = icon.ContextMenuStrip;
            m.Items.Clear();
            var open = Menus.Item(L.T("tray.open"), ShowMain);
            open.Font = Theme.Semi;
            m.Items.Add(open);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(Menus.Item(L.T("tray.quit"), Quit));
        }

        public void ShowMain()
        {
            flyout.Hide();
            if (main == null || main.IsDisposed)
            {
                main = new MainForm();
                var opened = main;
                opened.FormClosed += (s, e) =>
                {
                    if (main == opened) main = null;
                    if (opened.Tag as string != "relaunch" && L.Pref("trayHint") == null)
                    {
                        L.SetPref("trayHint", "1");
                        icon.ShowBalloonTip(5000, "LogiLight", L.T("tray.still"), ToolTipIcon.None);
                    }
                    GC.Collect();
                };
            }
            main.Show();
            if (main.WindowState == FormWindowState.Minimized) main.WindowState = FormWindowState.Normal;
            main.Activate();
        }

        /// <summary>Switches language: everything visible is rebuilt with the new strings.</summary>
        public void SetLanguage(int index)
        {
            ui.Post(_ =>
            {
                L.Set(index);
                E.ReloadBuiltIns();
                BuildMenu();
                if (main != null && !main.IsDisposed)
                {
                    var at = main.Location;
                    main.Tag = "relaunch";
                    main.Close();
                    main = new MainForm { StartPosition = FormStartPosition.Manual };
                    var opened = main;
                    opened.FormClosed += (s, e) => { if (main == opened) main = null; };
                    opened.Load += (s, e) => opened.Location = at;
                    opened.Show();
                }
            }, null);
        }

        public void Quit()
        {
            flyout.Hide();
            if (main != null && !main.IsDisposed) { main.Tag = "relaunch"; main.Close(); }
            E.Drain();
            icon.Visible = false;
            icon.Dispose();
            host.DestroyHandle();
            ExitThread();
        }

        /// <summary>Hidden top-level window: receives "show yourself" from a second launch, device arrivals and resume.</summary>
        class Host : NativeWindow
        {
            readonly TrayContext tray;
            readonly System.Windows.Forms.Timer devices = new System.Windows.Forms.Timer { Interval = 1500 };
            readonly System.Windows.Forms.Timer resume = new System.Windows.Forms.Timer { Interval = 3000 };

            public Host(TrayContext tray)
            {
                this.tray = tray;
                CreateHandle(new CreateParams { Caption = HostTitle });
                devices.Tick += (s, e) => { devices.Stop(); tray.E.Discover(applySaved: true, waitAttempts: 2); };
                resume.Tick += (s, e) => { resume.Stop(); tray.E.Discover(applySaved: true, applyAll: true, waitAttempts: 5); };
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_SHOW) tray.ShowMain();
                else if (m.Msg == 0x0219 && (long)m.WParam == 0x0007) { devices.Stop(); devices.Start(); }   // WM_DEVICECHANGE / DBT_DEVNODES_CHANGED
                else if (m.Msg == 0x0218 && (long)m.WParam == 0x0012) { resume.Stop(); resume.Start(); }     // WM_POWERBROADCAST / PBT_APMRESUMEAUTOMATIC
                base.WndProc(ref m);
            }
        }
    }

    /// <summary>The quick panel opened from the notification area: devices, presets, looks, lights on/off.</summary>
    class Flyout : Form
    {
        readonly Engine E = Engine.I;
        readonly int W, Pad;
        readonly System.Windows.Forms.Timer anim = new System.Windows.Forms.Timer { Interval = 40 };
        readonly List<Preview> previews = new List<Preview>();
        Panel scroll;
        int hiddenAt;
        bool pending;

        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

        static int S(float v) { return Theme.S(v); }

        public Flyout()
        {
            W = S(360); Pad = S(16);
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.Surface; ForeColor = Theme.Text; Font = Theme.Body;
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Hide(); };
            Deactivate += (s, e) => Hide();
            VisibleChanged += (s, e) => { if (Visible) anim.Start(); else { anim.Stop(); hiddenAt = Environment.TickCount; } };
            anim.Tick += (s, e) => { foreach (var p in previews) if (p.Animated) p.Invalidate(); };
            Action later = () => { if (Visible) Later(); };
            E.DevicesChanged += later; E.SettingsReplaced += later; E.PresetsChanged += later;
            new WheelScroll(this, () => scroll);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x80;          // WS_EX_TOOLWINDOW: not in Alt+Tab
                cp.ClassStyle |= 0x20000;    // CS_DROPSHADOW
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.RoundCorners(Handle); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var p = new Pen(Theme.Border)) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }

        /// <summary>Rebuild once the current event (often a click inside the panel) is over.</summary>
        void Later()
        {
            if (pending || !IsHandleCreated) return;
            pending = true;
            BeginInvoke((Action)(() => { pending = false; if (Visible) { Build(); Place(); } }));
        }

        public void Toggle()
        {
            if (Visible) { Hide(); return; }
            if (unchecked(Environment.TickCount - hiddenAt) < 300) return;   // the click that just closed it
            Build();
            Place();
            Show();
            Activate();
            SetForegroundWindow(Handle);
        }

        void Place()
        {
            var screen = Screen.FromPoint(Cursor.Position);
            Rectangle wa = screen.WorkingArea, b = screen.Bounds;
            int m = S(12);
            int x = wa.Right - Width - m, y = wa.Bottom - Height - m;
            if (wa.Top > b.Top) y = wa.Top + m;          // taskbar at the top
            if (wa.Left > b.Left) x = wa.Left + m;       // taskbar on the left
            Location = new Point(x, y);
        }

        static Label Caps(string text, int top)
        {
            return new Label { Text = text, AutoSize = true, Font = Theme.Caps, ForeColor = Theme.Faint, Margin = new Padding(S(4), top, 0, S(6)) };
        }

        /// <summary>Builds the panel; if it has to scroll, builds it again narrower so the vertical scrollbar fits (no horizontal one).</summary>
        void Build()
        {
            if (!Build(false)) return;
            Build(true);
        }

        bool Build(bool narrow)
        {
            SuspendLayout();
            previews.Clear();
            foreach (Control c in Controls.Cast<Control>().ToList()) c.Dispose();
            Controls.Clear();
            int inner = W - 2 * Pad - (narrow ? SystemInformation.VerticalScrollBarWidth : 0);

            // header
            var head = new Panel { Dock = DockStyle.Top, Height = S(54), BackColor = Theme.Surface };
            head.Controls.Add(new Logo(S(26)) { Location = new Point(Pad, S(15)) });
            head.Controls.Add(new Label { Text = "LogiLight", Font = Theme.H2, ForeColor = Theme.Text, AutoSize = true, Location = new Point(Pad + S(36), S(16)) });
            var close = new IconButton("", "") { Tint = Theme.Sub };
            close.Location = new Point(W - Pad - close.Width + S(8), S(10));
            close.Click += (s, e) => Hide();
            head.Controls.Add(close);

            // footer
            var foot = new Panel { Dock = DockStyle.Bottom, Height = S(66), BackColor = Theme.Surface };
            var open = new AccentButton(L.T("tray.open"), W - 2 * Pad) { Location = new Point(Pad, S(12)) };
            open.Click += (s, e) => { Hide(); TrayContext.Current.ShowMain(); };
            foot.Controls.Add(open);

            // body
            scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Surface };
            Theme.DarkScroll(scroll);
            var col = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Location = new Point(Pad, 0), Margin = Padding.Empty, BackColor = Theme.Surface };
            scroll.Controls.Add(col);

            col.Controls.Add(PowerRow(inner));

            var lit = E.Lit.ToList();
            var devs = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, S(8), 0, 0), BackColor = Theme.Surface };
            if (lit.Count == 0)
                devs.Controls.Add(new Label { Text = E.Discovering ? L.T("scan.short") : L.T("tray.noDevices"), AutoSize = true, ForeColor = Theme.Faint, Margin = new Padding(S(4), S(4), 0, S(4)) });
            foreach (var d in lit)
            {
                var row = new Panel { Size = new Size(inner, S(30)), BackColor = Theme.Surface, Margin = Padding.Empty };
                row.Controls.Add(new Label { Text = MainForm.GlyphFor(d), Font = Theme.IconShared(10f), ForeColor = Theme.Sub, AutoSize = false, Size = new Size(S(24), S(30)), TextAlign = ContentAlignment.MiddleCenter, Location = Point.Empty });
                row.Controls.Add(new Label { Text = d.Name, AutoSize = false, AutoEllipsis = true, Size = new Size(inner - S(150), S(30)), TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Text, Location = new Point(S(30), 0) });
                var pv = new Preview(d, E.SettingFor(d), S(108)) { Location = new Point(inner - S(112), S(6)) };
                previews.Add(pv);
                row.Controls.Add(pv);
                devs.Controls.Add(row);
            }
            col.Controls.Add(devs);

            col.Controls.Add(Caps(L.T("tray.mine"), S(14)));
            if (E.User.Count == 0)
                col.Controls.Add(new Label { Text = L.T("tray.noPresets"), AutoSize = true, MaximumSize = new Size(inner, 0), ForeColor = Theme.Faint, Margin = new Padding(S(4), 0, 0, S(4)) });
            foreach (var p in E.User)
            {
                var preset = p;
                var row = new PresetRow(p.Name, p.Preview ?? Presets.PreviewOf(p.Saved), p.Name == E.ActivePreset, inner);
                row.Click += (s, e) => E.ApplyPreset(preset);
                col.Controls.Add(row);
            }

            col.Controls.Add(Caps(L.T("tray.looks"), S(14)));
            var looks = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, MaximumSize = new Size(inner + S(8), 0), Margin = new Padding(0, 0, 0, S(6)), BackColor = Theme.Surface };
            foreach (var b in E.BuiltIns.Take(E.BuiltIns.Count - 1))     // "Off" is the switch above
            {
                var preset = b;
                var chip = new Chip(b.Name, b.Preview) { Active = b.Name == E.ActivePreset };
                chip.Click += (s, e) => E.ApplyPreset(preset);
                looks.Controls.Add(chip);
            }
            col.Controls.Add(looks);

            Controls.Add(scroll); Controls.Add(foot); Controls.Add(head);
            int content = col.PreferredSize.Height + S(6);
            int max = S(470);
            ClientSize = new Size(W, Math.Min(max, head.Height + foot.Height + content));
            ResumeLayout();
            return head.Height + foot.Height + content > max;
        }

        Control PowerRow(int inner)
        {
            var card = new PowerCard(L.T("tray.lights"), L.T("tray.on"), L.T("tray.off"), !E.IsOff, E.Lit.Any(), inner);
            card.Toggled += on => { if (on) E.TurnOn(); else E.TurnOff(); };
            return card;
        }
    }

    /// <summary>The panel's "Lighting on/off" card, drawn as one control (no stacked children, no seams).</summary>
    class PowerCard : Ctl
    {
        readonly string title, onText, offText;
        readonly bool usable;
        bool on;
        public event Action<bool> Toggled;

        public PowerCard(string title, string onText, string offText, bool on, bool usable, int width)
        {
            this.title = title; this.onText = onText; this.offText = offText; this.on = on; this.usable = usable;
            Size = new Size(width, Theme.S(56));
            Cursor = usable ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (!usable) return;
            on = !on; Invalidate();
            if (Toggled != null) Toggled(on);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            using (var path = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.S(10)))
            using (var b = new SolidBrush(Hot && usable ? Theme.Hover : Theme.Surface2)) g.FillPath(b, path);
            bool lit = on && usable;
            using (var f = Theme.Icon(13f)) Theme.Text_(g, "", f, lit ? Theme.Accent : Theme.Faint, new Rectangle(Theme.S(4), 0, Theme.S(40), Height), TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
            Theme.Text_(g, title, Theme.Semi, Theme.Text, new Rectangle(Theme.S(48), Theme.S(9), Width - Theme.S(110), Theme.S(20)), TextFormatFlags.Top);
            Theme.Text_(g, on ? onText : offText, Theme.Small, Theme.Sub, new Rectangle(Theme.S(48), Theme.S(30), Width - Theme.S(110), Theme.S(18)), TextFormatFlags.Top);

            float w = Theme.S(40), h = Theme.S(22), x = Width - w - Theme.S(14), y = (Height - h) / 2f;
            var track = new RectangleF(x, y, w, h);
            using (var path = Theme.Round(track, h / 2))
            {
                using (var b = new SolidBrush(lit ? Theme.Accent : Theme.Surface)) g.FillPath(b, path);
                if (!lit) using (var p = new Pen(Theme.Faint)) g.DrawPath(p, path);
            }
            float k = h - Theme.S(8);
            float kx = on ? track.Right - k - Theme.S(4) : track.X + Theme.S(4);
            using (var b = new SolidBrush(lit ? Color.White : Theme.Sub)) g.FillEllipse(b, kx, y + Theme.S(4), k, k);
        }
    }
}
