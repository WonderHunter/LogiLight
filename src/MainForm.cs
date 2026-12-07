// The LogiLight window: fixed header and footer, a scrolling middle with presets and one compact card per device.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace LogiLight
{
    class MainForm : Form
    {
        readonly int W, Pad;                              // content width, side margin
        readonly Engine E = Engine.I;
        readonly Panel header, footer, scroll;
        readonly FlowLayoutPanel root, presetsRow, body;
        readonly Label status, presetsHint, others;
        readonly Card ghubCard;
        readonly System.Windows.Forms.Timer anim = new System.Windows.Forms.Timer { Interval = 40 };
        readonly System.Windows.Forms.Timer statusReset = new System.Windows.Forms.Timer { Interval = 5000 };
        readonly List<Preview> previews = new List<Preview>();
        readonly ToolTip tips = new ToolTip();
        bool building;

        static int S(float v) { return Theme.S(v); }

        public MainForm()
        {
            W = S(840); Pad = S(22);
            Text = "LogiLight";
            Font = Theme.Body; BackColor = Theme.Bg; ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.Sizable; MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            ClientSize = new Size(W + 2 * Pad + SystemInformation.VerticalScrollBarWidth, S(560));

            header = BuildHeader();
            footer = BuildFooter(out status);
            scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Bg };
            Theme.DarkScroll(scroll);
            new WheelScroll(this, () => scroll);

            root = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Location = new Point(Pad, S(2)), Margin = Padding.Empty, BackColor = Theme.Bg };
            scroll.Controls.Add(root);
            Controls.Add(scroll); Controls.Add(footer); Controls.Add(header);

            ghubCard = BuildGHubCard();
            root.Controls.Add(ghubCard);

            root.Controls.Add(Section(L.T("sec.presets")));
            presetsRow = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, MaximumSize = new Size(W, 0), Margin = Padding.Empty };
            root.Controls.Add(presetsRow);
            presetsHint = new Label { Text = L.T("p.hint"), AutoSize = true, ForeColor = Theme.Faint, Margin = new Padding(S(2), 0, 0, S(4)) };
            root.Controls.Add(presetsHint);

            root.Controls.Add(Section(L.T("sec.devices")));
            body = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty };
            root.Controls.Add(body);
            others = new Label { AutoSize = true, MaximumSize = new Size(W, 0), ForeColor = Theme.Faint, Margin = new Padding(S(2), 0, 0, S(12)), Visible = false };
            root.Controls.Add(others);

            // rebuilds wait for the current event to finish: it often comes from a control they dispose
            Action devices = () => Later(() => { BuildDevices(); DefaultStatus(); });
            Action replaced = () => Later(BuildDevices);
            Action presets = () => Later(BuildPresets);
            Action<string, Tone> message = (t, tone) => Status(t, Theme.Of(tone));
            E.DevicesChanged += devices; E.SettingsReplaced += replaced; E.PresetsChanged += presets; E.Message += message;
            FormClosed += (s, e) =>
            {
                E.DevicesChanged -= devices; E.SettingsReplaced -= replaced; E.PresetsChanged -= presets; E.Message -= message;
                anim.Dispose(); statusReset.Dispose(); tips.Dispose(); E.Flush();
            };

            anim.Tick += (s, e) => { foreach (var p in previews) if (p.Animated) p.Invalidate(); };
            statusReset.Tick += (s, e) => { statusReset.Stop(); DefaultStatus(); };
            BuildPresets();
            BuildDevices();
            DefaultStatus();
            Shown += (s, e) => { anim.Start(); if (E.Devices.Count == 0 && !E.Discovering) E.Discover(); };
            VisibleChanged += (s, e) => { if (Visible) anim.Start(); else anim.Stop(); };
        }

        void Later(Action a) { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); else a(); }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.DarkTitleBar(Handle);
            MinimumSize = new Size(Width, S(380));
            MaximumSize = new Size(Width, Screen.FromHandle(Handle).WorkingArea.Height + S(100));
        }

        // ---------------------------------------------------------------- layout

        Label Section(string text)
        {
            return new Label { Text = text, AutoSize = true, Font = Theme.Caps, ForeColor = Theme.Faint, Margin = new Padding(S(2), S(12), 0, S(8)) };
        }

        static FlowLayoutPanel Row(Color back) { return new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty, BackColor = back }; }

        static Label IconLabel(string glyph, Color c, float size, int width, int height)
        {
            return new Label { Text = glyph, Font = Theme.IconShared(size), ForeColor = c, AutoSize = false, Size = new Size(width, height), TextAlign = ContentAlignment.MiddleCenter, Margin = Padding.Empty };
        }

        Panel BuildHeader()
        {
            var h = new Panel { Dock = DockStyle.Top, Height = S(70), BackColor = Theme.Bg };
            h.Controls.Add(new Logo(S(40)) { Location = new Point(Pad, S(16)) });
            using (var title = new Font("Segoe UI Semibold", 15f))
                h.Controls.Add(new Label { Text = "LogiLight", Font = (Font)title.Clone(), ForeColor = Theme.Text, AutoSize = true, Location = new Point(Pad + S(50), S(11)) });
            h.Controls.Add(new Label { Text = L.T("tagline") + "  ·  v" + Program.Version, ForeColor = Theme.Sub, AutoSize = true, Location = new Point(Pad + S(52), S(41)) });

            int right = Pad + W, y = S(18);
            var refresh = new IconButton("", L.T("refresh"));
            refresh.Location = new Point(right - refresh.Width, y);
            refresh.Click += (s, e) => E.Discover();
            var one = new IconButton("", L.T("single"));
            one.Location = new Point(refresh.Left - one.Width - S(4), y);
            one.Click += (s, e) => ColorPopup.Show(one, Theme.Accent, c =>
            {
                Tone tone; string msg = E.ApplyPresetMessage(Presets.Solid(L.T("single"), c.ToArgb() & 0xFFFFFF), out tone);
                Status(msg, Theme.Of(tone));
            });
            var lang = new LangButton();
            lang.Location = new Point(one.Left - lang.Width - S(4), y);
            lang.Picked += i => { if (TrayContext.Current != null) TrayContext.Current.SetLanguage(i); };
            h.Controls.Add(refresh); h.Controls.Add(one); h.Controls.Add(lang);
            return h;
        }

        Panel BuildFooter(out Label statusLabel)
        {
            var f = new Panel { Dock = DockStyle.Bottom, Height = S(50), BackColor = Theme.Bg };
            f.Paint += (s, e) => { using (var p = new Pen(Theme.Border)) e.Graphics.DrawLine(p, 0, 0, f.Width, 0); };
            var t = new Toggle(L.T("startup"), Program.StartupEnabled) { Location = new Point(Pad, S(11)) };
            t.CheckedChanged += (s, e) => SetStartup(t.Checked);
            f.Controls.Add(t);
            statusLabel = new Label { AutoSize = false, Size = new Size(W - t.Width - S(16), S(48)), Location = new Point(t.Right + S(16), 1), TextAlign = ContentAlignment.MiddleRight, ForeColor = Theme.Sub, AutoEllipsis = true, Anchor = AnchorStyles.Top | AnchorStyles.Left };
            f.Controls.Add(statusLabel);
            return f;
        }

        Card BuildGHubCard()
        {
            var card = new Card(W) { Visible = false, Margin = new Padding(0, S(6), 0, 0) };
            card.SetFill(Theme.C(0x241C10), Theme.C(0x4D3B1C));
            card.Padding = new Padding(S(12), S(6), S(8), S(6));
            card.Content.Location = new Point(card.Padding.Left, card.Padding.Top);
            card.Content.MinimumSize = new Size(W - card.Padding.Horizontal, 0);
            var row = Row(card.Fill);
            row.Controls.Add(IconLabel("", Theme.Warn, 11f, S(24), S(34)));
            row.Controls.Add(new Label { Text = L.T("ghub.warn"), AutoSize = true, ForeColor = Theme.Warn, Margin = new Padding(S(4), S(9), S(14), 0) });
            var quit = new IconButton("", L.T("ghub.quit")) { Tint = Theme.Warn, Outlined = true };
            quit.Click += (s, e) => KillGHub();
            row.Controls.Add(quit);
            card.Content.Controls.Add(row);
            return card;
        }

        /// <summary>Sizes the window to its content, up to the screen's working area.</summary>
        void FitToContent()
        {
            if (!IsHandleCreated || WindowState != FormWindowState.Normal) return;
            var wa = Screen.FromHandle(Handle).WorkingArea;
            int nc = Height - ClientSize.Height;
            int want = header.Height + footer.Height + root.PreferredSize.Height + S(14) + nc;
            int h = Math.Max(MinimumSize.Height, Math.Min(want, wa.Height - S(24)));
            if (Math.Abs(h - Height) < 2) return;
            Height = h;
            if (Bottom > wa.Bottom) Top = Math.Max(wa.Top, wa.Bottom - Height);
        }

        protected override void OnLoad(EventArgs e) { base.OnLoad(e); FitToContent(); CenterToScreen(); }

        // ---------------------------------------------------------------- presets

        void BuildPresets()
        {
            presetsRow.SuspendLayout();
            foreach (Control c in presetsRow.Controls.Cast<Control>().ToList()) c.Dispose();
            presetsRow.Controls.Clear();
            foreach (var p in E.User)
            {
                var chip = new Chip(p.Name, p.Preview ?? Presets.PreviewOf(p.Saved)) { Active = p.Name == E.ActivePreset };
                var preset = p;
                chip.MouseUp += (s, e) =>
                {
                    if (e.Button == MouseButtons.Left) Apply(preset);
                    else if (e.Button == MouseButtons.Right) PresetMenu(preset, chip, e.Location);
                };
                presetsRow.Controls.Add(chip);
            }
            var add = new Chip(E.User.Count == 0 ? L.T("p.saveFirst") : L.T("p.save"), null, true);
            add.Click += (s, e) => SavePreset();
            presetsRow.Controls.Add(add);

            var active = E.BuiltIns.FirstOrDefault(b => b.Name == E.ActivePreset);
            var ideas = new Chip(active != null ? active.Name : L.T("p.ideas"), null, "", true) { Active = active != null };
            ideas.Click += (s, e) =>
            {
                var m = Menus.Create();
                m.ShowImageMargin = true; m.ShowCheckMargin = false;
                m.ImageScalingSize = new Size(S(30), S(14));
                foreach (var b in E.BuiltIns)
                {
                    var preset = b;
                    var it = Menus.Item(b.Name, () => Apply(preset));
                    it.Image = Chip.PillBitmap(b.Preview);
                    if (b.Name == E.ActivePreset) it.Font = Theme.Semi;
                    m.Items.Add(it);
                }
                m.Show(ideas, new Point(0, ideas.Height + S(3)));
            };
            presetsRow.Controls.Add(ideas);
            presetsHint.Visible = E.User.Count == 0;
            presetsRow.ResumeLayout();
            FitToContent();
        }

        void Apply(Preset p)
        {
            Tone tone; string msg = E.ApplyPresetMessage(p, out tone);
            Status(msg, Theme.Of(tone));
        }

        void PresetMenu(Preset p, Control chip, Point at)
        {
            var m = Menus.Create();
            m.Items.Add(Menus.Item(L.T("p.apply"), () => Apply(p)));
            m.Items.Add(Menus.Item(L.T("p.replace"), () => { E.SavePreset(p.Name); Status(L.F("p.updated", p.Name), Theme.Ok); }));
            m.Items.Add(Menus.Item(L.T("p.rename"), () => RenamePreset(p)));
            m.Items.Add(new ToolStripSeparator());
            var del = Menus.Item(L.T("p.delete"), () => { E.DeletePreset(p); Status(L.F("p.deleted", p.Name), Theme.Sub); });
            del.Tag = "danger";
            m.Items.Add(del);
            m.Show(chip, at);
        }

        void SavePreset()
        {
            using (var dlg = new NamePrompt(L.T("p.new"), L.F("p.default", E.User.Count + 1)))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                bool replaced = E.SavePreset(dlg.Value);
                Status(L.F(replaced ? "p.updated" : "p.saved", dlg.Value), Theme.Ok);
            }
        }

        void RenamePreset(Preset p)
        {
            using (var dlg = new NamePrompt(L.T("p.renameTitle"), p.Name))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK || dlg.Value == p.Name) return;
                if (!E.RenamePreset(p, dlg.Value)) Status(L.T("p.exists"), Theme.Danger);
            }
        }

        // ---------------------------------------------------------------- devices

        void BuildDevices()
        {
            building = true;
            root.SuspendLayout();
            previews.Clear();
            foreach (Control c in body.Controls.Cast<Control>().ToList()) c.Dispose();
            body.Controls.Clear();

            var lit = E.Lit.ToList();
            if (E.Discovering && lit.Count == 0) body.Controls.Add(MessageCard("", L.T("scan"), null));
            else if (lit.Count == 0) body.Controls.Add(MessageCard("", L.T("empty.title"), L.T("empty.text")));
            foreach (var d in lit) body.Controls.Add(DeviceCard(d));

            var rest = E.Devices.Where(d => !d.Controllable).ToList();
            others.Visible = rest.Count > 0;
            others.Text = L.T("also") + "  " + string.Join("   ·   ", rest.Select(d => d.Name + (string.IsNullOrEmpty(d.Note) ? "" : " (" + L.T(d.Note) + ")")));
            ghubCard.Visible = GHubRunning();
            root.ResumeLayout();
            building = false;
            FitToContent();
        }

        Control MessageCard(string glyph, string title, string text)
        {
            var card = new Card(W);
            var row = Row(Theme.Surface);
            row.Controls.Add(IconLabel(glyph, text == null ? Theme.Accent : Theme.Sub, 13f, S(30), S(40)));
            var col = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Theme.Surface, Margin = new Padding(S(8), text == null ? S(10) : S(2), 0, 0) };
            col.Controls.Add(new Label { Text = title, AutoSize = true, Font = text == null ? Theme.Body : Theme.Semi, ForeColor = text == null ? Theme.Sub : Theme.Text, Margin = Padding.Empty });
            if (text != null) col.Controls.Add(new Label { Text = text, AutoSize = true, ForeColor = Theme.Sub, Margin = new Padding(0, S(3), 0, 0) });
            row.Controls.Add(col);
            card.Content.Controls.Add(row);
            return card;
        }

        public static string GlyphFor(LedDevice d)
        {
            switch (d.Type)
            {
                case "MOUSE": return "";
                case "KEYBOARD": return "";
                case "HEADSET": return "";
                case "CAMERA": return "";
                case "MICROPHONE": return "";
                case "STEERING_WHEEL": case "PEDALS": return "";
                default: return "";
            }
        }

        Control DeviceCard(LedDevice d)
        {
            var s = E.SettingFor(d);
            var card = new Card(W);
            card.Padding = new Padding(S(16), S(12), S(16), S(8));
            card.Content.Location = new Point(card.Padding.Left, card.Padding.Top);
            card.Content.MinimumSize = new Size(W - card.Padding.Horizontal, 0);
            card.Margin = new Padding(0, 0, 0, S(10));
            int inner = W - card.Padding.Horizontal;

            var head = new Panel { Size = new Size(inner, S(38)), BackColor = Theme.Surface, Margin = Padding.Empty };
            head.Controls.Add(new Glyph(GlyphFor(d), Theme.Accent, S(38)) { Location = new Point(0, 0) });
            head.Controls.Add(new Label { Text = d.Name, Font = Theme.H2, ForeColor = Theme.Text, AutoSize = true, Location = new Point(S(50), S(-1)) });
            int zones = d.Main != null ? d.Regions.Count() : d.Zones.Count;
            head.Controls.Add(new Label { Text = d.TypeName + "  ·  " + d.Connection + "  ·  " + (zones > 1 ? L.F("zones", zones) : L.T("zone1")), ForeColor = Theme.Sub, Font = Theme.Small, AutoSize = true, Location = new Point(S(51), S(21)) });
            var preview = new Preview(d, s, S(200)) { Location = new Point(inner - S(200), S(10)) };
            previews.Add(preview);
            head.Controls.Add(preview);
            card.Content.Controls.Add(head);
            card.Content.Controls.Add(new Panel { Size = new Size(inner, 1), BackColor = Theme.Border, Margin = new Padding(0, S(10), 0, S(4)) });

            if (d.Main != null)
            {
                Control regionsRow = null;
                card.Content.Controls.Add(ZoneRow(d, d.Main, s, true, perZone => { if (regionsRow != null) { regionsRow.Visible = perZone; FitToContent(); } }));
                regionsRow = RegionsRow(d, s);
                regionsRow.Visible = s.PerZone;
                card.Content.Controls.Add(regionsRow);
            }
            else
                foreach (var z in d.Zones) card.Content.Controls.Add(ZoneRow(d, z, s, false, null));
            return card;
        }

        const int PerZoneId = -1;

        static Panel Slot(int width, int height) { return new Panel { Size = new Size(width, height), BackColor = Theme.Surface, Margin = Padding.Empty }; }

        void Changed(LedDevice d) { if (!building) E.Changed(d); }

        Control ZoneRow(LedDevice d, ZoneInfo z, DeviceSetting ds, bool isMain, Action<bool> perZoneChanged)
        {
            var zs = ds.Zone(z.Index);
            int h = S(38);
            var row = Row(Theme.Surface);
            row.Controls.Add(new Label { Text = d.ZoneName(z), Size = new Size(S(112), h), TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Sub, Margin = Padding.Empty, AutoEllipsis = true });

            var effect = new DropButton(S(184)) { Margin = new Padding(0, S(3), S(10), 0) };
            if (isMain) effect.Items.Add(new KeyValuePair<int, string>(PerZoneId, L.T("perZone")));
            foreach (var id in Fx.Supported)
                if (z.Find(id) != null) effect.Items.Add(new KeyValuePair<int, string>(id, Fx.Name(id)));
            int want = isMain && ds.PerZone ? PerZoneId : zs.Effect;
            effect.Selected = effect.Items.Any(i => i.Key == want) ? want : effect.Items.First(i => i.Key != PerZoneId).Key;
            row.Controls.Add(effect);

            var swSlot = Slot(S(42), h);
            var swatch = new Swatch(ColorMath.Rgb(zs.Color), S(30)) { Location = new Point(0, S(4)) };
            swSlot.Controls.Add(swatch);
            row.Controls.Add(swSlot);

            var spSlot = Slot(S(158), h);
            var spIcon = IconLabel("", Theme.Sub, 10.5f, S(24), h);
            spIcon.Location = Point.Empty;
            var speed = new Slider(1, 20, 21 - zs.PeriodMs / 1000, S(118)) { Location = new Point(S(28), S(3)) };
            spSlot.Controls.Add(spIcon); spSlot.Controls.Add(speed);
            tips.SetToolTip(spIcon, L.T("speed"));
            row.Controls.Add(spSlot);

            var inSlot = Slot(S(158), h);
            var inIcon = IconLabel("", Theme.Sub, 10.5f, S(24), h);
            inIcon.Location = Point.Empty;
            var inten = new Slider(5, 100, zs.Intensity, S(118)) { Location = new Point(S(28), S(3)) };
            inSlot.Controls.Add(inIcon); inSlot.Controls.Add(inten);
            tips.SetToolTip(inIcon, L.T("brightness"));
            row.Controls.Add(inSlot);

            var dir = new DropButton(S(150)) { Margin = new Padding(0, S(3), 0, 0) };
            var dirNames = Fx.WaveDirNames;
            for (int i = 0; i < Fx.WaveDirs.Length; i++) dir.Items.Add(new KeyValuePair<int, string>(Fx.WaveDirs[i], dirNames[i]));
            dir.Selected = Fx.WaveDirs.Contains(zs.Direction) ? zs.Direction : 1;
            row.Controls.Add(dir);

            Action refresh = () =>
            {
                int id = effect.Selected;
                swatch.Visible = Fx.HasColor(id);
                spIcon.Visible = speed.Visible = Fx.HasSpeed(id);
                inIcon.Visible = inten.Visible = Fx.HasIntensity(id);
                dir.Visible = id == Fx.Wave;
            };
            refresh();

            effect.Changed += (s, e) =>
            {
                int id = effect.Selected;
                if (isMain) { ds.PerZone = id == PerZoneId; perZoneChanged(ds.PerZone); }
                if (id != PerZoneId) zs.Effect = id;
                refresh(); Changed(d);
            };
            swatch.ColorChanged += (s, e) => { zs.Color = swatch.Color.ToArgb() & 0xFFFFFF; Changed(d); };
            speed.ValueChanged += (s, e) => { zs.PeriodMs = (21 - speed.Value) * 1000; Changed(d); };
            inten.ValueChanged += (s, e) => { zs.Intensity = inten.Value; Changed(d); };
            dir.Changed += (s, e) => { zs.Direction = dir.Selected; Changed(d); };
            return row;
        }

        Control RegionsRow(LedDevice d, DeviceSetting ds)
        {
            int h = S(38);
            var row = Row(Theme.Surface);
            row.Controls.Add(new Label { Text = L.T("zones15"), Size = new Size(S(112), h), TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Sub, Margin = Padding.Empty });
            var regions = d.Regions.ToList();
            var swatches = new List<Swatch>();
            foreach (var z in regions)
            {
                var zs = ds.Zone(z.Index);
                var sw = new Swatch(ColorMath.Rgb(zs.Color), S(32)) { Margin = new Padding(0, S(3), S(8), 0) };
                sw.ColorChanged += (s, e) => { zs.Color = sw.Color.ToArgb() & 0xFFFFFF; Changed(d); };
                swatches.Add(sw);
                row.Controls.Add(sw);
            }
            var grad = new IconButton("", L.T("gradient")) { Margin = new Padding(S(8), S(2), S(4), 0), Tint = Theme.Sub };
            grad.Click += (s, e) =>
            {
                int a = ds.Zone(regions[0].Index).Color, b = ds.Zone(regions[regions.Count - 1].Index).Color;
                for (int i = 0; i < regions.Count; i++)
                {
                    int c = ColorMath.Lerp(a, b, i / (float)Math.Max(1, regions.Count - 1));
                    ds.Zone(regions[i].Index).Color = c; swatches[i].Color = ColorMath.Rgb(c);
                }
                Changed(d);
            };
            var same = new IconButton("", L.T("copyZone1")) { Margin = new Padding(0, S(2), 0, 0), Tint = Theme.Sub };
            same.Click += (s, e) =>
            {
                int c = ds.Zone(regions[0].Index).Color;
                for (int i = 0; i < regions.Count; i++) { ds.Zone(regions[i].Index).Color = c; swatches[i].Color = ColorMath.Rgb(c); }
                Changed(d);
            };
            row.Controls.Add(grad); row.Controls.Add(same);
            return row;
        }

        // ---------------------------------------------------------------- status, startup, G HUB

        public void Status(string text, Color color)
        {
            status.Text = text; status.ForeColor = color;
            statusReset.Stop(); statusReset.Start();
        }

        void DefaultStatus()
        {
            statusReset.Stop();
            status.ForeColor = Theme.Faint;
            status.Text = E.Discovering ? L.T("scan.short") : L.F("status.devices", E.Lit.Count()) + "  ·  " + (Catalog.Source ?? "");
        }

        void SetStartup(bool on)
        {
            try
            {
                if (on) { Program.EnableStartup(); Status(L.T("startup.on"), Theme.Ok); }
                else { Program.DisableStartup(); Status(L.T("startup.off"), Theme.Sub); }
            }
            catch (Exception ex) { Status(L.F("startup.err", ex.Message), Theme.Danger); }
        }

        static bool GHubRunning() { return Process.GetProcesses().Any(p => p.ProcessName.StartsWith("lghub", StringComparison.OrdinalIgnoreCase)); }

        void KillGHub()
        {
            int killed = 0, failed = 0;
            foreach (var p in Process.GetProcesses().Where(p => p.ProcessName.StartsWith("lghub", StringComparison.OrdinalIgnoreCase)))
            {
                try { p.Kill(); killed++; } catch (Exception) { failed++; }
            }
            ghubCard.Visible = false;
            FitToContent();
            Status(L.F("ghub.killed", killed, failed > 0 ? L.F("ghub.protected", failed) : ""), Theme.Ok);
            Thread.Sleep(500);
            E.ReapplyAll();
        }
    }

    /// <summary>App logo, drawn as vectors: dark disc with a hue ring.</summary>
    class Logo : Ctl
    {
        public Logo(int size) { Size = new Size(size, size); Cursor = Cursors.Default; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            float s = Width - 1;
            using (var b = new SolidBrush(Theme.Surface2)) g.FillEllipse(b, 0, 0, s, s);
            float pad = s * 0.2f, w = s * 0.13f;
            var r = new RectangleF(pad, pad, s - 2 * pad, s - 2 * pad);
            for (int a = 0; a < 360; a += 3)
                using (var p = new Pen(ColorMath.Hue(a), w)) g.DrawArc(p, r, a - 90, 4);
        }
    }
}
