<div align="center">

# LogiLight

**Logitech G lighting, without G HUB.**
A single ~170 KB `.exe` (plus Linux and macOS builds) to set the RGB lighting of your Logitech G mouse and
keyboard, save looks as presets and switch them from the notification area.

**English** · [Français](README.fr.md)

![Windows 10 / 11](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D4)
![Linux and macOS](https://img.shields.io/badge/Linux%20%C2%B7%20macOS-beta-F5A623)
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

From the [latest release](../../releases/latest):

| Platform | File | |
| --- | --- | --- |
| Windows 10 / 11 | `LogiLight.exe` | ~170 KB, just run it |
| Linux (x64) | `LogiLight-linux-x64.tar.gz` | ~38 MB, self-contained |
| macOS, Apple Silicon | `LogiLight-macos-arm64.zip` | ~40 MB |
| macOS, Intel | `LogiLight-macos-x64.zip` | ~42 MB |

**Windows:** SmartScreen may warn about an unknown publisher since the exe is not signed: choose
**More info → Run anyway**, or [build it yourself](#build-from-source) in a few seconds.

**Antivirus warning?** Some antivirus tools with machine-learning detection (Malwarebytes reports
`MachineLearning/Anomalous`, for example) may flag `LogiLight.exe`. It is a false positive: the app
talks directly to HID devices, can start with Windows and hides in the tray, which is also what spyware
does, and it is not code-signed, so it has no reputation yet. The full source is here, and you can check
that your file is the one built for the release: its SHA-256 is listed in the
[release notes](../../releases/latest) and next to each file on the release page.

```powershell
Get-FileHash .\LogiLight.exe -Algorithm SHA256
```

**Linux and macOS** need a one-time setup, see below. These builds are new: they are built and their
window is checked automatically on GitHub, but they have **not been tested with real devices yet**.

## Linux and macOS

Same window, same presets and looks, built with [Avalonia](https://avaloniaui.net) on .NET 8 and sharing
the lighting code with the Windows version. The quick panel becomes a tray / menu bar menu: open the
window, lights on/off, presets, quit.

<img src="docs/cross-en.png" alt="LogiLight on Linux and macOS" width="640">

### Linux

```sh
tar xzf LogiLight-linux-x64.tar.gz && cd LogiLight
# once: let your user talk to Logitech devices
sudo cp 70-logilight.rules /etc/udev/rules.d/
sudo udevadm control --reload-rules && sudo udevadm trigger
./LogiLight
```

Without the udev rule the devices can't be opened: the window then shows the command to copy. The tray
icon needs a StatusNotifier host (KDE, Cinnamon, XFCE… on GNOME, the *AppIndicator* extension).
**Start at login** copies the app to `~/.local/share/LogiLight/` and adds
`~/.config/autostart/logilight.desktop`. Settings and presets live in `~/.config/LogiLight/`.

### macOS

1. Unzip and move **LogiLight.app** to **Applications**.
2. The app is not notarized. The first time, run `xattr -cr /Applications/LogiLight.app` in Terminal
   (or right-click the app → **Open**).
3. If no device shows up, allow LogiLight in **System Settings › Privacy & Security › Input Monitoring**,
   then open it again.

LogiLight lives in the menu bar, without a Dock icon. **Start at login** adds a LaunchAgent
(`~/Library/LaunchAgents/io.github.wonderhunter.logilight.plist`). Settings and presets live in
`~/.config/LogiLight/`. On both systems, `./LogiLight --probe` prints the diagnostic to the terminal.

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

Linux and macOS (needs the .NET 8 SDK):

```sh
dotnet publish cross/LogiLight.csproj -c Release -r linux-x64     # or osx-arm64, osx-x64
```

GitHub Actions builds, packages and screenshots both on every push (`.github/workflows/cross.yml`).
The Windows exe of each release is built by GitHub Actions too (`.github/workflows/windows.yml`).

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
  Lang.cs       translations         LangFlags.cs  drawn flags
cross/          Linux and macOS (Avalonia, .NET 8), reusing the shared files of src/
  App.cs        entry point, single instance, start at login    TrayMenu.cs  tray / menu bar menu
  MainWindow.cs the window            Ui.cs       theme, icons, preview, palette
  Hid.cs        HID + HID++ transport through HidSharp (hidraw / IOKit)
```

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by
[SignPath Foundation](https://signpath.org).

- Only the Windows exe of a release is signed (`LogiLight.exe`). It is built from this repository by
  GitHub Actions ([`windows.yml`](.github/workflows/windows.yml)), never on a personal machine.
- Committers and reviewers: [WonderHunter](https://github.com/WonderHunter)
- Approvers: [WonderHunter](https://github.com/WonderHunter). Every signing request is approved by hand.
- Signing is being set up: until it is active, releases are unsigned and their SHA-256 is listed in the
  release notes.

**Privacy:** this program will not transfer any information to other networked systems. It only talks
to your Logitech devices over USB / the wireless receiver, and keeps its settings and presets on your
computer.

## Disclaimer

LogiLight is an independent project. It is **not affiliated with, endorsed or supported by Logitech**.
Logitech, Logitech G, G HUB, LIGHTSYNC and the product names are trademarks of Logitech. Use at your own
risk: the app only sends the same lighting commands G HUB does, and does not write to the devices'
onboard memory.

## License

[MIT](LICENSE)
