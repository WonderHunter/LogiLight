// Tray icon (Linux) / menu bar icon (macOS): open the window, lights on/off, presets, quit.
using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace LogiLight
{
    class TrayMenu : IDisposable
    {
        readonly Engine E = Engine.I;
        readonly TrayIcon icon;
        readonly Action rebuild;

        public TrayMenu()
        {
            icon = new TrayIcon { Icon = new WindowIcon(Ui.AppIcon(64)), ToolTipText = "LogiLight", IsVisible = true };
            icon.Clicked += (s, e) => App.Me.ShowMain();
            TrayIcon.SetIcons(Application.Current, new TrayIcons { icon });
            rebuild = () => Dispatcher.UIThread.Post(Rebuild);
            E.DevicesChanged += rebuild; E.SettingsReplaced += rebuild; E.PresetsChanged += rebuild;
            Rebuild();
        }

        public void Rebuild()
        {
            var m = new NativeMenu();
            m.Add(Item(L.T("tray.open"), () => App.Me.ShowMain()));
            m.Add(new NativeMenuItemSeparator());

            bool any = E.Lit.Any();
            var lights = new NativeMenuItem(L.T("tray.lights") + " : " + (E.IsOff ? L.T("tray.off") : L.T("tray.on")))
            {
                ToggleType = NativeMenuItemToggleType.CheckBox, IsChecked = any && !E.IsOff, IsEnabled = any
            };
            lights.Click += (s, e) => { if (E.IsOff) E.TurnOn(); else E.TurnOff(); };
            m.Add(lights);
            if (!any) m.Add(new NativeMenuItem(E.Discovering ? L.T("scan.short") : L.T("tray.noDevices")) { IsEnabled = false });
            m.Add(new NativeMenuItemSeparator());

            var mine = new NativeMenu();
            if (E.User.Count == 0) mine.Add(new NativeMenuItem(L.T("tray.noPresets")) { IsEnabled = false });
            foreach (var p in E.User) mine.Add(PresetItem(p, any));
            m.Add(new NativeMenuItem(L.T("menu.mine")) { Menu = mine });

            var looks = new NativeMenu();
            foreach (var p in E.BuiltIns) looks.Add(PresetItem(p, any));
            m.Add(new NativeMenuItem(L.T("menu.looks")) { Menu = looks });

            m.Add(new NativeMenuItemSeparator());
            m.Add(Item(L.T("tray.quit"), () => App.Me.Quit()));
            icon.Menu = m;
        }

        NativeMenuItem PresetItem(Preset p, bool enabled)
        {
            var it = new NativeMenuItem(p.Name)
            {
                ToggleType = NativeMenuItemToggleType.Radio, IsChecked = p.Name == E.ActivePreset, IsEnabled = enabled
            };
            it.Click += (s, e) => E.ApplyPresetMessage(p, out Tone _);
            return it;
        }

        static NativeMenuItem Item(string text, Action click)
        {
            var it = new NativeMenuItem(text);
            it.Click += (s, e) => click();
            return it;
        }

        public void Dispose()
        {
            E.DevicesChanged -= rebuild; E.SettingsReplaced -= rebuild; E.PresetsChanged -= rebuild;
            icon.IsVisible = false;
            icon.Dispose();
        }
    }
}
