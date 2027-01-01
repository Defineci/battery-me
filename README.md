# Battery Me

**English** · [Türkçe](README.tr.md)

A small Windows tray app that shows the battery of wireless headsets, mice, keyboards and controllers.
One native executable of plain C# / WinForms: no Electron, no installer, no runtime to add. The only thing
it fetches from the internet is this page's latest release, to offer updates.

**[Download BatteryMe.exe](https://github.com/Defineci/battery-me/releases/latest)**

![Dashboard](docs/dashboard-en.png)

| Device page | Tray panel |
|---|---|
| ![History chart](docs/history-en.png) | ![Tray panel](docs/panel-en.png) |

<sub>Screenshots show sample data.</sub>

## Features

- Tray icon with the lowest percentage, or one bar per device; a quick panel on click.
- Dashboard with a banner for the device to charge next, a card per device, a 24 hour and 7 day history
  chart, drain rate and time-left estimate. The colour follows the charge: green, amber, red.
- Checks for a new version once a day and updates itself with one click: nothing to install, and the
  download is checked against its SHA-256 before it replaces the exe. The check can be switched off.
- Low battery notifications, with an alert level per device.
- Set-up wizard for devices that are not supported yet.
- English and Turkish (follows Windows, English for any other language), light and dark theme.

## Supported devices

| Family | Connection | Tested on real hardware |
|---|---|---|
| MCHOSE X9 headset | USB dongle | Yes, with version 2.5 (same query) |
| Delux M800 Pro mouse | USB receiver | Yes, with version 2.5 (same query) |
| Devices that give Windows a battery level | Bluetooth | Used by version 2.5 |
| PlayStation DualSense, DualSense Edge, DualShock 4 | USB; Bluetooth if switched on | **No** |
| Xbox controllers (4 coarse steps) | wireless | **No** |
| Logitech HID++ 2.0 mice and keyboards | Bolt, Unifying, Lightspeed, direct | **No** |
| Razer wireless mice and keyboards | receiver, cable | **No** |
| Anything else that sends its battery on its own | USB / receiver | through the wizard |

**Not every device can be read.** Windows does not pass on a battery level for most USB-receiver devices;
each family needs its own protocol. A "No" above means the code follows the documented protocol and its
logic is tested with simulated devices, but nobody has run it against that hardware yet. Reports are welcome.

The wizard only listens, so it cannot support a device that answers only when it is asked.

## Install

1. Download `BatteryMe.exe` from [Releases](https://github.com/Defineci/battery-me/releases/latest).
2. If the old Pil Göstergesi is running, quit it from the tray.
3. Put the exe in a folder where it can stay and run it. Then switch on "Start with Windows" in the settings.

The exe is not code-signed, so Windows SmartScreen may warn the first time: **More info → Run anyway**.

Windows 10 or 11 with .NET Framework 4 (already there).

To build it yourself instead, download the repository and double-click `derle.bat`: it uses the C#
compiler that is part of Windows.

## How to use

**Tray icon.** It sits next to the clock and shows the lowest battery. If you cannot see it, open the `^` arrow
and drag it onto the taskbar.

| Action | Result |
|---|---|
| Left click | Quick panel with your devices |
| Double click | Dashboard |
| Right click | Menu: **Open dashboard**, **Refresh now**, **Tray icon** (lowest percentage or one bar per device), **Devices**, **Add device**, **Start with Windows**, **Settings**, **Quit** |

**A device page.** Click a device to see its 24 hour or 7 day history, time left, drain per hour, last charge and
last reading. There you can rename it, set **Alert below (%)**, hide it or forget it (which also deletes its history).

**Settings.** Start with Windows, low battery notifications and the default alert level, how often batteries are
read, tray icon style, language, theme, which device families are read, update check, and **Copy reading log** /
**Copy diagnostics** for bug reports.

**Adding an unsupported device**

1. Choose **Add device**, pick the device and its type, type its current battery % if you know it, and press **Start**.
2. Turn the device off and on while the app listens.
3. Pick the value that matches the real battery level and press **Save**.

If nothing is found, press **Copy report** and attach it to an issue.

## What it writes and sends

- Files in `%APPDATA%\BatteryMe\`: settings, history (last 8 days), known devices, a reading log.
- To read a battery it sends short query reports to the X9, Delux, Logitech and Razer devices. Each family
  can be switched off in the settings.
- Bluetooth levels come from a PowerShell query of Windows' device properties.
- Once a day it asks github.com which release is the latest, and downloads it only when you press Update.
  Nothing about you or your devices is sent; "Check for updates" in the settings switches this off.

## Tests

`tests\run-tests.bat` on Windows, `tests/run-tests.sh` with Mono. `tests\screens.bat` draws every window
with sample data into `build\screens`.

## Credits and licence

MIT. Modelled on and partly adapted from [Battery Hub](https://github.com/battery-hub/battery-hub); see
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). If you want many more devices than this app has, use
Battery Hub.
