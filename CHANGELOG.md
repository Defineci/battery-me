# Changelog

## 3.2 (2026-12)

- The app is now called Battery Me (it was Pil Göstergesi) and the file is BatteryMe.exe.
- Settings, history and "Start with Windows" carry over. Version 3.1 can update itself to it.

## 3.1 (2026-12)

- Fixed "100 %, 10 days left": time the computer was off, and time a battery sat at 100 %, no longer count
  as use without drain. A full battery now says "Full" instead of a time estimate.
- Update check once a day (can be switched off) and one-click self-update, verified by SHA-256.
- Colour follows the charge everywhere: green, amber, red on cards, bars, sparklines and the tray panel.
- New tray panel layout; redrawn refresh and settings icons.
- The history chart shows where the low battery alert starts.
- The project now lives at github.com/Defineci/battery-me.

## 3.0 (2026-12)

- Dashboard window: a banner for the device to charge next, a card per device with its last 24 hours,
  a detail page with a 24 hour / 7 day chart, drain rate, time-left estimate, last charge, rename,
  per-device alert level, hide and forget.
- Own look: custom-drawn dark and light interface, line icons, themed tray menu, new app icon.
- Low battery notifications.
- New device families: PlayStation, Xbox, Logitech (HID++), Razer wireless.
- Set-up wizard for unsupported devices that report their battery on their own.
- English and Turkish, chosen from the Windows language; light and dark theme.
- Headset: shows charging / full. Mouse: ignores the false 100 % it can report on the charger.
- Split from one file into `src/`, with tests and a Windows build workflow.
- The fixed "Keyboard: cannot be read on a dongle" row of 2.5 is gone.

## 2.5

- Tray icon with the headset (MCHOSE X9), the mouse (Delux M800 Pro) and Bluetooth devices.
