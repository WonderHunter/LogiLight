// The LogiLight window (Linux / macOS): header, presets, one compact card per device, footer.
using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace LogiLight
{
    class MainWindow : Window
    {
        const double W = 860;
        readonly Engine E = Engine.I;
        readonly WrapPanel presetsRow = new WrapPanel();
        readonly StackPanel body = new StackPanel();
        readonly TextBlock hint, others, status;
        readonly Border permBanner;
        readonly DispatcherTimer statusReset = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        bool building;

        public const string UdevCommand =
            "echo 'KERNEL==\"hidraw*\", ATTRS{idVendor}==\"046d\", MODE=\"0660\", TAG+=\"uaccess\"' | sudo tee /etc/udev/rules.d/70-logilight.rules && sudo udevadm control --reload-rules && sudo udevadm trigger";

        public MainWindow()
        {
            Title = "LogiLight";
            Width = W + 48; MinWidth = W + 48; MaxWidth = W + 48;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Ui.B(Ui.Bg);
            try { Icon = new WindowIcon(Ui.AppIcon(64)); } catch (Exception) { }

            var dock = new DockPanel();
            var header = BuildHeader(); DockPanel.SetDock(header, Dock.Top); dock.Children.Add(header);
            var footer = BuildFooter(out status); DockPanel.SetDock(footer, Dock.Bottom); dock.Children.Add(footer);

            var root = new StackPanel { Margin = new Thickness(24, 0, 24, 8), Width = W };
            permBanner = BuildPermBanner(); root.Children.Add(permBanner);
            root.Children.Add(Ui.Caps(L.T("sec.presets")));
            root.Children.Add(presetsRow);
            hint = Ui.Label(L.T("p.hint"), 12.5, Ui.Faint); hint.Margin = new Thickness(2, 0, 0, 4); root.Children.Add(hint);
            root.Children.Add(Ui.Caps(L.T("sec.devices")));
            root.Children.Add(body);
            others = Ui.Label("", 12.5, Ui.Faint); others.TextWrapping = TextWrapping.Wrap; others.Margin = new Thickness(2, 0, 0, 10); root.Children.Add(others);
            dock.Children.Add(new ScrollViewer { Content = root, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
            Content = dock;

            Action devices = () => Dispatcher.UIThread.Post(() => { BuildDevices(); DefaultStatus(); });
            Action replaced = () => Dispatcher.UIThread.Post(BuildDevices);
            Action presets = () => Dispatcher.UIThread.Post(BuildPresets);
            Action<string, Tone> message = (t, tone) => Status(t, Ui.Of(tone));
            E.DevicesChanged += devices; E.SettingsReplaced += replaced; E.PresetsChanged += presets; E.Message += message;
            Closed += (s, e) => { E.DevicesChanged -= devices; E.SettingsReplaced -= replaced; E.PresetsChanged -= presets; E.Message -= message; statusReset.Stop(); E.Flush(); };
            statusReset.Tick += (s, e) => { statusReset.Stop(); DefaultStatus(); };

            Opened += (s, e) =>
            {
                var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
                if (screen != null) MaxHeight = screen.WorkingArea.Height / screen.Scaling - 40;
            };
            BuildPresets(); BuildDevices(); DefaultStatus();
        }

        // ---------------------------------------------------------------- header / footer

        Control BuildHeader()
        {
            var g = new Grid { Margin = new Thickness(24, 16, 24, 4), ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
            var logo = new Logo { Width = 40, Height = 40, Margin = new Thickness(0, 0, 12, 0) };
            g.Children.Add(logo);
            var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            titles.Children.Add(Ui.Label("LogiLight", 20, Ui.Text, FontWeight.SemiBold));
            titles.Children.Add(Ui.Label(L.T("tagline") + "  ·  v" + Program.Version, 12.5, Ui.Sub));
            Grid.SetColumn(titles, 1); g.Children.Add(titles);

            var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
            right.Children.Add(LanguagePicker());
            var one = Ui.IconButton(Ui.IcPalette, L.T("single"));
            one.Click += (s, e) => Palette.Show(one, c =>
            {
                string msg = E.ApplyPresetMessage(Presets.Solid(L.T("single"), c), out Tone tone);
                Status(msg, Ui.Of(tone));
            });
            right.Children.Add(one);
            var refresh = Ui.IconButton(Ui.IcRefresh, L.T("refresh"));
            refresh.Click += (s, e) => E.Discover();
            right.Children.Add(refresh);
            Grid.SetColumn(right, 2); g.Children.Add(right);
            return g;
        }

        Control LanguagePicker()
        {
            var combo = new ComboBox { MinWidth = 150, VerticalAlignment = VerticalAlignment.Center, Background = Brushes.Transparent, BorderThickness = new Thickness(0) };
            for (int i = 0; i < L.Codes.Length; i++)
            {
                var item = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9 };
                item.Children.Add(new Flag(L.Codes[i]));
                item.Children.Add(Ui.Label(L.Names[i], 13));
                combo.Items.Add(new ComboBoxItem { Content = item });
            }
            combo.SelectedIndex = L.Lang;
            combo.SelectionChanged += (s, e) => { if (combo.SelectedIndex >= 0 && combo.SelectedIndex != L.Lang) App.Me.SetLanguage(combo.SelectedIndex); };
            return combo;
        }

        Control BuildFooter(out TextBlock statusText)
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Margin = new Thickness(24, 8, 24, 10) };
            var t = new ToggleSwitch { IsChecked = Startup.Enabled, OnContent = null, OffContent = null, MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
            t.IsCheckedChanged += (s, e) => SetStartup(t, t.IsChecked == true);
            var label = Ui.Label(L.T("login"), 13, Ui.Text);
            label.PointerPressed += (s, e) => t.IsChecked = t.IsChecked != true;
            var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
            left.Children.Add(t); left.Children.Add(label);
            g.Children.Add(left);
            statusText = Ui.Label("", 12.5, Ui.Sub);
            statusText.HorizontalAlignment = HorizontalAlignment.Right; statusText.TextTrimming = TextTrimming.CharacterEllipsis;
            Grid.SetColumn(statusText, 1); g.Children.Add(statusText);
            return new Border { BorderBrush = Ui.B(Ui.Border), BorderThickness = new Thickness(0, 1, 0, 0), Child = g };
        }

        Border BuildPermBanner()
        {
            var col = new StackPanel { Spacing = 6 };
            var top = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            top.Children.Add(Ui.Icon(Ui.IcWarn, 18, Ui.Warn));
            top.Children.Add(Ui.Label(L.T("perm.title"), 13.5, Ui.Warn, FontWeight.SemiBold));
            col.Children.Add(top);
            var text = Ui.Label(OperatingSystem.IsMacOS() ? L.T("perm.mac") : L.T("perm.linux"), 12.5, Ui.Text);
            text.TextWrapping = TextWrapping.Wrap;
            col.Children.Add(text);
            if (!OperatingSystem.IsMacOS())
            {
                var cmd = new SelectableTextBlock { Text = UdevCommand, FontFamily = new FontFamily("monospace"), FontSize = 11.5, Foreground = Ui.B(Ui.Sub), TextWrapping = TextWrapping.Wrap };
                col.Children.Add(cmd);
                var copy = new Button { Content = L.T("perm.copy"), Padding = new Thickness(12, 5) };
                copy.Click += async (s, e) =>
                {
                    var cb = TopLevel.GetTopLevel(this)?.Clipboard;
                    if (cb != null) { await cb.SetTextAsync(UdevCommand); Status(L.T("perm.copied"), Ui.Ok); }
                };
                col.Children.Add(copy);
            }
            return new Border
            {
                Background = Ui.B(0x241C10), BorderBrush = Ui.B(0x4D3B1C), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14, 10), Margin = new Thickness(0, 6, 0, 0), Child = col, IsVisible = false
            };
        }

        // ---------------------------------------------------------------- presets

        void BuildPresets()
        {
            presetsRow.Children.Clear();
            foreach (var p in E.User)
            {
                var preset = p;
                var chip = Ui.Chip(p.Name, p.Preview ?? Presets.PreviewOf(p.Saved), p.Name == E.ActivePreset);
                chip.Click += (s, e) => Apply(preset);
                var m = new MenuFlyout();
                m.Items.Add(Item(L.T("p.apply"), () => Apply(preset)));
                m.Items.Add(Item(L.T("p.replace"), () => { E.SavePreset(preset.Name); Status(L.F("p.updated", preset.Name), Ui.Ok); }));
                m.Items.Add(Item(L.T("p.rename"), () => Rename(preset)));
                m.Items.Add(new Separator());
                m.Items.Add(Item(L.T("p.delete"), () => { E.DeletePreset(preset); Status(L.F("p.deleted", preset.Name), Ui.Sub); }, Ui.Danger));
                chip.ContextFlyout = m;
                presetsRow.Children.Add(chip);
            }
            var add = Ui.Chip(E.User.Count == 0 ? L.T("p.saveFirst") : L.T("p.save"), null, false, Ui.IcPlus, dashed: true);
            add.Click += async (s, e) =>
            {
                string name = await NameDialog.Ask(this, L.T("p.new"), L.F("p.default", E.User.Count + 1));
                if (string.IsNullOrWhiteSpace(name)) return;
                bool replaced = E.SavePreset(name.Trim());
                Status(L.F(replaced ? "p.updated" : "p.saved", name.Trim()), Ui.Ok);
            };
            presetsRow.Children.Add(add);

            var active = E.BuiltIns.FirstOrDefault(b => b.Name == E.ActivePreset);
            var ideas = Ui.Chip(active != null ? active.Name : L.T("p.ideas"), null, active != null, Ui.IcSpark, menu: true);
            var menu = new MenuFlyout();
            foreach (var b in E.BuiltIns)
            {
                var preset = b;
                var it = Item(b.Name, () => Apply(preset));
                it.Icon = new Pill(b.Preview) { Width = 28, Height = 12 };
                menu.Items.Add(it);
            }
            ideas.Flyout = menu;
            presetsRow.Children.Add(ideas);
            hint.IsVisible = E.User.Count == 0;
        }

        static MenuItem Item(string text, Action click, Color? color = null)
        {
            var it = new MenuItem { Header = text };
            if (color != null) it.Foreground = Ui.B(color.Value);
            it.Click += (s, e) => click();
            return it;
        }

        void Apply(Preset p)
        {
            string msg = E.ApplyPresetMessage(p, out Tone tone);
            Status(msg, Ui.Of(tone));
        }

        async void Rename(Preset p)
        {
            string name = await NameDialog.Ask(this, L.T("p.renameTitle"), p.Name);
            if (string.IsNullOrWhiteSpace(name) || name.Trim() == p.Name) return;
            if (!E.RenamePreset(p, name.Trim())) Status(L.T("p.exists"), Ui.Danger);
        }

        // ---------------------------------------------------------------- devices

        void BuildDevices()
        {
            building = true;
            body.Children.Clear();
            var lit = E.Lit.ToList();
            if (E.Discovering && lit.Count == 0) body.Children.Add(MessageCard(Ui.IcRefresh, L.T("scan"), null));
            else if (lit.Count == 0) body.Children.Add(MessageCard(Ui.IcDevice, L.T("empty.title"), L.T("empty.text")));
            foreach (var d in lit) body.Children.Add(DeviceCard(d));
            var rest = E.Devices.Where(d => !d.Controllable).ToList();
            others.IsVisible = rest.Count > 0;
            others.Text = L.T("also") + "  " + string.Join("   ·   ", rest.Select(d => d.Name + (string.IsNullOrEmpty(d.Note) ? "" : " (" + L.T(d.Note) + ")")));
            permBanner.IsVisible = HidEnum.AccessDenied && lit.Count == 0;
            building = false;
        }

        Control MessageCard(string icon, string title, string text)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Margin = new Thickness(0, 4) };
            row.Children.Add(Ui.Icon(icon, 22, text == null ? Ui.Accent : Ui.Sub));
            var col = new StackPanel { Spacing = 3 };
            col.Children.Add(Ui.Label(title, 13.5, text == null ? Ui.Sub : Ui.Text, text == null ? FontWeight.Normal : FontWeight.SemiBold));
            if (text != null) col.Children.Add(Ui.Label(text, 12.5, Ui.Sub));
            row.Children.Add(col);
            return Ui.Card(row);
        }

        Control DeviceCard(LedDevice d)
        {
            var s = E.SettingFor(d);
            var stack = new StackPanel();
            var head = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Height = 40 };
            var glyph = new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(10), Background = Ui.B(Ui.Surface2), Child = Ui.Icon(Ui.GlyphFor(d), 20, Ui.Accent) };
            glyph.Child.HorizontalAlignment = HorizontalAlignment.Center;
            head.Children.Add(glyph);
            var names = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            names.Children.Add(Ui.Label(d.Name, 15, Ui.Text, FontWeight.SemiBold));
            int zones = d.Main != null ? d.Regions.Count() : d.Zones.Count;
            names.Children.Add(Ui.Label(d.TypeName + "  ·  " + d.Connection + "  ·  " + (zones > 1 ? L.F("zones", zones) : L.T("zone1")), 12, Ui.Sub));
            Grid.SetColumn(names, 1); head.Children.Add(names);
            var pv = new Preview(d, s) { Width = 200, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(pv, 2); head.Children.Add(pv);
            stack.Children.Add(head);
            stack.Children.Add(new Border { Height = 1, Background = Ui.B(Ui.Border), Margin = new Thickness(0, 10, 0, 4) });

            if (d.Main != null)
            {
                Control regions = null;
                stack.Children.Add(ZoneRow(d, d.Main, s, true, perZone => { if (regions != null) regions.IsVisible = perZone; }));
                regions = RegionsRow(d, s);
                regions.IsVisible = s.PerZone;
                stack.Children.Add(regions);
            }
            else
                foreach (var z in d.Zones) stack.Children.Add(ZoneRow(d, z, s, false, null));
            return Ui.Card(stack);
        }

        const int PerZoneId = -1;

        void Changed(LedDevice d) { if (!building) E.Changed(d); }

        Control ZoneRow(LedDevice d, ZoneInfo z, DeviceSetting ds, bool isMain, Action<bool> perZoneChanged)
        {
            var zs = ds.Zone(z.Index);
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("112,196,42,150,150,*"), Height = 42 };
            var name = Ui.Label(d.ZoneName(z), 13, Ui.Sub); name.TextTrimming = TextTrimming.CharacterEllipsis;
            row.Children.Add(name);

            var ids = new List<int>();
            var effect = Combo(184);
            if (isMain) { ids.Add(PerZoneId); effect.Items.Add(L.T("perZone")); }
            foreach (var id in Fx.Supported) if (z.Find(id) != null) { ids.Add(id); effect.Items.Add(Fx.Name(id)); }
            int want = isMain && ds.PerZone ? PerZoneId : zs.Effect;
            int sel = ids.IndexOf(want); effect.SelectedIndex = sel >= 0 ? sel : ids.FindIndex(i => i != PerZoneId);
            Grid.SetColumn(effect, 1); row.Children.Add(effect);

            var swatch = Palette.Swatch(zs.Color, 30, c => { zs.Color = c; Changed(d); });
            Grid.SetColumn(swatch, 2); row.Children.Add(swatch);

            var speed = SliderSlot(Ui.IcSpeed, L.T("speed"), 1, 20, 21 - zs.PeriodMs / 1000, v => { zs.PeriodMs = (21 - v) * 1000; Changed(d); });
            Grid.SetColumn(speed, 3); row.Children.Add(speed);
            var inten = SliderSlot(Ui.IcSun, L.T("brightness"), 5, 100, zs.Intensity, v => { zs.Intensity = v; Changed(d); });
            Grid.SetColumn(inten, 4); row.Children.Add(inten);

            var dir = Combo(160); dir.HorizontalAlignment = HorizontalAlignment.Right;
            var names = Fx.WaveDirNames;
            foreach (var n in names) dir.Items.Add(n);
            dir.SelectedIndex = Math.Max(0, Array.IndexOf(Fx.WaveDirs, zs.Direction));
            dir.SelectionChanged += (s, e) => { if (dir.SelectedIndex >= 0) { zs.Direction = Fx.WaveDirs[dir.SelectedIndex]; Changed(d); } };
            Grid.SetColumn(dir, 5); row.Children.Add(dir);

            Action refresh = () =>
            {
                int id = ids[Math.Max(0, effect.SelectedIndex)];
                swatch.IsVisible = Fx.HasColor(id);
                speed.IsVisible = Fx.HasSpeed(id);
                inten.IsVisible = Fx.HasIntensity(id);
                dir.IsVisible = id == Fx.Wave;
            };
            refresh();
            effect.SelectionChanged += (s, e) =>
            {
                if (effect.SelectedIndex < 0) return;
                int id = ids[effect.SelectedIndex];
                if (isMain) { ds.PerZone = id == PerZoneId; perZoneChanged(ds.PerZone); }
                if (id != PerZoneId) zs.Effect = id;
                refresh(); Changed(d);
            };
            return row;
        }

        static ComboBox Combo(double width) => new ComboBox
        {
            Width = width, VerticalAlignment = VerticalAlignment.Center, Background = Ui.B(Ui.Surface2), BorderBrush = Ui.B(Ui.Border), CornerRadius = new CornerRadius(8)
        };

        static Control SliderSlot(string icon, string tip, int min, int max, int value, Action<int> changed)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            var ic = Ui.Icon(icon, 16, Ui.Sub);
            ToolTip.SetTip(ic, tip);
            sp.Children.Add(ic);
            var sl = new Slider { Minimum = min, Maximum = max, Value = Math.Max(min, Math.Min(max, value)), Width = 112, VerticalAlignment = VerticalAlignment.Center };
            sl.ValueChanged += (s, e) => changed((int)Math.Round(sl.Value));
            sp.Children.Add(sl);
            return sp;
        }

        Control RegionsRow(LedDevice d, DeviceSetting ds)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Height = 42 };
            var label = Ui.Label(L.T("zones15"), 13, Ui.Sub); label.Width = 104; row.Children.Add(label);
            var regions = d.Regions.ToList();
            var faces = new List<Button>();
            for (int i = 0; i < regions.Count; i++)
            {
                var zs = ds.Zone(regions[i].Index);
                faces.Add(Palette.Swatch(zs.Color, 32, c => { zs.Color = c; Changed(d); }));
            }
            foreach (var f in faces) row.Children.Add(f);
            var grad = Ui.IconButton(Ui.IcGradient, L.T("gradient"), Ui.Sub);
            grad.Click += (s, e) =>
            {
                int a = ds.Zone(regions[0].Index).Color, b = ds.Zone(regions[regions.Count - 1].Index).Color;
                for (int i = 0; i < regions.Count; i++) ds.Zone(regions[i].Index).Color = ColorMath.Lerp(a, b, i / (float)Math.Max(1, regions.Count - 1));
                Changed(d); BuildDevices();
            };
            var same = Ui.IconButton(Ui.IcCopy, L.T("copyZone1"), Ui.Sub);
            same.Click += (s, e) =>
            {
                int c = ds.Zone(regions[0].Index).Color;
                foreach (var z in regions) ds.Zone(z.Index).Color = c;
                Changed(d); BuildDevices();
            };
            row.Children.Add(grad); row.Children.Add(same);
            return row;
        }

        // ---------------------------------------------------------------- status, startup

        public void Status(string text, Color color)
        {
            status.Text = text; status.Foreground = Ui.B(color);
            statusReset.Stop(); statusReset.Start();
        }

        void DefaultStatus()
        {
            statusReset.Stop();
            status.Foreground = Ui.B(Ui.Faint);
            status.Text = E.Discovering ? L.T("scan.short") : L.F("status.devices", E.Lit.Count()) + (string.IsNullOrEmpty(Catalog.Source) ? "" : "  ·  " + Catalog.Source);
        }

        void SetStartup(ToggleSwitch t, bool on)
        {
            try
            {
                if (on && Startup.MacNeedsMove) { t.IsChecked = false; Status(L.T("login.move"), Ui.Warn); return; }
                if (on) { Startup.Enable(); Status(L.T("login.on"), Ui.Ok); }
                else { Startup.Disable(); Status(L.T("startup.off"), Ui.Sub); }
            }
            catch (Exception ex) { Status(L.F("startup.err", ex.Message), Ui.Danger); }
        }
    }

    /// <summary>Small modal asking for a preset name.</summary>
    static class NameDialog
    {
        public static System.Threading.Tasks.Task<string> Ask(Window owner, string title, string initial)
        {
            var w = new Window
            {
                Title = title, Width = 380, SizeToContent = SizeToContent.Height, CanResize = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Ui.B(Ui.Surface), ShowInTaskbar = false
            };
            var box = new TextBox { Text = initial, MaxLength = 40 };
            var ok = new Button { Content = L.T("p.save"), Padding = new Thickness(14, 6), Background = Ui.B(Ui.Accent), Foreground = Ui.B(0x06121C) };
            var cancel = new Button { Content = L.T("cancel"), Padding = new Thickness(14, 6) };
            string result = null;
            ok.Click += (s, e) => { result = box.Text; w.Close(); };
            cancel.Click += (s, e) => w.Close();
            box.KeyDown += (s, e) => { if (e.Key == Avalonia.Input.Key.Enter) { result = box.Text; w.Close(); } else if (e.Key == Avalonia.Input.Key.Escape) w.Close(); };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
            buttons.Children.Add(cancel); buttons.Children.Add(ok);
            var col = new StackPanel { Margin = new Thickness(20, 16), Spacing = 12 };
            col.Children.Add(Ui.Label(L.T("p.name"), 13, Ui.Sub)); col.Children.Add(box); col.Children.Add(buttons);
            w.Content = col;
            w.Opened += (s, e) => { box.Focus(); box.SelectAll(); };
            var tcs = new System.Threading.Tasks.TaskCompletionSource<string>();
            w.Closed += (s, e) => tcs.TrySetResult(result);
            w.ShowDialog(owner);
            return tcs.Task;
        }
    }
}
