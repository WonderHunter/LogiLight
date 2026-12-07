<div align="center">

# LogiLight

**Logitech G lighting, without G HUB.**
A single ~170 KB `.exe` to set the RGB lighting of your Logitech G mouse and keyboard, save looks as presets
and switch them from the notification area.

**English** · [Français](README.fr.md)

![Windows 10 / 11](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D4)
![.NET Framework 4](https://img.shields.io/badge/.NET%20Framework-4.x-512BD4)
![Size](https://img.shields.io/badge/size-~170%20KB-00A8FF)
![License: MIT](https://img.shields.io/badge/license-MIT-3DDC84)

<img src="docs/hero-en.png" alt="LogiLight window and quick panel" width="880">

</div>

## Why

G HUB is a large always-running suite for something as simple as "make my mouse purple".
LogiLight talks to the devices directly over Logitech's HID++ protocol: no service, no account, no
installer, no admin rights.

## Features

- **Live control.** Each compatible device gets a card with an animated preview of its zones. Changes
  apply instantly and are saved automatically.
- **Effects.** Off, static colour, breathing, colour cycle, wave (with direction) and per-zone colours,
  with speed and brightness, depending on what the device supports.
- **Your presets.** Set up your lights, click **Save my lighting**, give it any name. One click brings it
  back; right-click to replace, rename or delete it.
- **Inspiration.** Ready-made looks (Rainbow, Breathing, Sunset, Aurora, Neon, White) that adapt to each
  device's zones.
- **Quick panel.** Click the tray icon for a small panel: live device previews, your presets, the looks,
  and a switch to turn every light off and back on.
- **Start with Windows.** Applies your lighting at sign-in, re-applies it when a device is plugged back in
  or the PC wakes from sleep, then stays quietly in the notification area.
- **6 languages.** English, Français, Español, Deutsch, Italiano, Português, picked from the flag menu
  (defaults to your Windows language).
- **Finds your devices** using G HUB's own device catalogue (read live if G HUB is installed, otherwise
  an embedded copy), plus a direct HID++ probe. Devices behind Lightspeed / Unifying / Bolt receivers are
  detected too.

## Download

Grab `LogiLight.exe` from the [latest release](../../releases/latest) and run it. That's it.

Windows SmartScreen may warn about an unknown publisher since the exe is not signed: choose
**More info → Run anyway**, or [build it yourself](#build-from-source) in a few seconds.

## Supported devices

LogiLight controls any Logitech device that exposes the HID++ **`0x8070` Color LED Effects** feature.

| Device | Status |
| --- | --- |
| G502 HERO / G502 HERO SE | Tested: DPI strip and logo, each with its own effect |
| G213 Prodigy | Tested: whole-keyboard effects, or 5 zones with gradient helpers |
| Other `0x8070` mice and keyboards | Should work, not tested |
| Wireless devices behind a receiver | Detected, not tested (no hardware) |
| Devices using other lighting features (e.g. `0x8071`, per-key RGB) | Listed as detected, not controllable yet |

Ran it on another device? Reports are very welcome in the issues, including the output of
`LogiLight.exe --probe`.

## Using it

| | |
| --- | --- |
| **Window** | Launch `LogiLight.exe`. Closing the window keeps LogiLight in the notification area. |
| **Quick panel** | Left-click the tray icon. Right-click it for *Open* / *Quit*. |
| **Presets** | *Save my lighting* stores the current look of every device under a name of your choice. |
| **One colour** | Puts a single colour on every device in one click. |
| **Language** | Flag menu at the top of the window. |

### Start with Windows

When the option is on, the exe copies itself to `%LOCALAPPDATA%\Programs\LogiLight\` and registers that
copy (current user only, no admin) to run at sign-in with `--tray`. You can move or delete the file you
downloaded. Turning the option off removes the copy and the registration.

### Where your data lives

Everything is in `%APPDATA%\LogiLight\`: `settings.ini` (current lighting), `presets.ini` (your presets),
`ui.ini` (language). Delete the folder to reset.

### G HUB and Windows Dynamic Lighting

If G HUB is running it may overwrite the lighting: the window shows a banner with a **Quit G HUB**
button. To drop it for good, disable its autostart or uninstall it. If Windows **Dynamic Lighting**
(Settings › Personalization › Dynamic Lighting) is on, turn it off for these devices as well.

### Command line

| | |
| --- | --- |
| `LogiLight.exe` | Window + tray icon. A second launch just brings the window back. |
| `LogiLight.exe --tray` | Apply the saved lighting and stay in the tray (used at sign-in). |
| `LogiLight.exe --apply` | Apply the saved lighting and exit. |
| `LogiLight.exe --probe` | Write a diagnostic dump of the detected devices to `%APPDATA%\LogiLight\probe.txt`. |

## Build from source

No SDK or IDE needed: the script uses the C# compiler that ships with Windows (.NET Framework 4.x).

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

The exe lands in `dist\`. To refresh the embedded device catalogue from an installed G HUB:
`python tools/gen_catalog.py`.

## How it works

- **HID++ 2.0** over the vendor HID collections (`FF00`, `FF43`), using Windows' own HID API through
  P/Invoke, with overlapped I/O.
- Feature **`0x8070`**: `getZoneInfo` / `getZoneEffectInfo` discover the zones and the effects each one
  supports; `setZoneEffect` applies them (non-persistent, so the onboard profile stays untouched).
- Receivers are queried through HID++ 1.0 registers to identify the paired devices.
- G HUB's catalogue: only its plain JSON files are read. The encrypted ones are left alone.

```
src/
  App.cs        entry point, single instance, startup registration, --tray / --apply / --probe
  Engine.cs     shared state: devices, settings, presets, on/off, debounced writes
  MainForm.cs   the window            Tray.cs     tray icon, quick panel, hotplug and resume
  Lighting.cs   discovery, effect encoding, settings
  Hid.cs        Windows HID + HID++ transport
  Catalog.cs    device catalogue      Json.cs     minimal JSON parser
  Presets.cs    built-in looks, user presets, preview simulation
  Controls.cs   owner-drawn dark controls
  Lang.cs       translations and drawn flags
```

## Disclaimer

LogiLight is an independent project. It is **not affiliated with, endorsed or supported by Logitech**.
Logitech, Logitech G, G HUB, LIGHTSYNC and the product names are trademarks of Logitech. Use at your own
risk: the app only sends the same lighting commands G HUB does, and does not write to the devices'
onboard memory.

## License

[MIT](LICENSE)
