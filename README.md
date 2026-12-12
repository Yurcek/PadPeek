<div align="center">

<img src="design/logo/exports/icon/icon-256.png" width="112" alt="PadPeek icon" />

# PadPeek

**Battery, stats and stick health for PlayStation, Xbox and Xiaomi controllers on Windows.**<br/>
Press the **PS** button (or **Xbox**, or **Mi**) and a status card slides into the corner of your screen.

[![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows11&logoColor=white)](#install)
[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![8 languages](https://img.shields.io/badge/languages-8-4C8DFF)](#languages)
[![MIT license](https://img.shields.io/badge/license-MIT-30D158)](LICENSE)
[![Support on Ko-fi](https://img.shields.io/badge/Ko--fi-support-FF5E5B?logo=kofi&logoColor=white)](https://ko-fi.com/yurcek)

<img src="docs/images/hero.png" alt="PadPeek main window and the status popup" width="100%" />

</div>

PadPeek is a small tray app that does for **DualSense**, **DualSense Edge** and **DualShock 4** what the
AirPods card does on a phone: a glance at the battery without leaving your game. Behind the popup there's a
full dashboard with play-time statistics, a live input tester, a drift check and an experimental stick
calibration. It also reads **Xbox controllers** and the **Xiaomi Mi Gamepad**, and can make the Xiaomi pad
work in games as an Xbox controller. No account, no telemetry, and no drivers for the core features.

## Highlights

- **Home-button popup** (PS, Xbox or Mi) that never steals focus from your game: single press, double press or
  hold, your choice.
- **Real battery estimates**, learned from how *your* controller drains and charges, not a guess.
- **3D view of your controller**: DualSense, DualShock 4 and Xbox pads are shown as rendered models whose buttons
  light up as you press them, with the light bar glowing in the color you picked.
- **Tray icon with a status light**: amber below 40%, red below 20%, green while charging.
- **Works over USB and Bluetooth**, notices disconnects within seconds, can turn idle Bluetooth pads off.
- **Stick analysis and calibration**: measure drift and circularity, recalibrate, all behind clear risk warnings.
- **8 languages**, switchable on the fly.
- **One-click updates**: when a new release is out, PadPeek tells you and installs it in a few seconds.

## A closer look

<p align="center">
  <img src="docs/images/demo.gif" alt="Pressing PS shows the PadPeek card with the controller's battery" width="720" /><br/>
  <sub>Press PS: the card slides in with the battery level, then gets out of the way.</sub>
</p>

<table>
  <tr>
    <td width="50%" valign="top">
      <img src="docs/images/overview.png" alt="Overview page" />
      <p><b>Overview</b><br/>Battery ring with time left or time to full, connection, report rate, audio jack,
      firmware. Rename each controller, pick the light bar color (previewed on the 3D model) and the player LEDs.</p>
    </td>
    <td width="50%" valign="top">
      <img src="docs/images/stats.png" alt="Statistics page" />
      <p><b>Statistics</b><br/>Current session, total play time, longest session, a 24-hour battery chart,
      average drain and charging speed, and the buttons you press the most.</p>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <img src="docs/images/input.png" alt="Input test page" />
      <p><b>Input test</b><br/>A live 3D view of the controller: pressed buttons light up, sticks move,
      triggers fill and touchpad fingers show up, plus a drift readout for each stick.</p>
    </td>
    <td width="50%" valign="top">
      <img src="docs/images/calibration.png" alt="Calibration page" />
      <p><b>Calibration</b><br/>Three steps with increasing risk, each clearly labelled: a read-only
      analysis, a temporary calibration undone by a restart, and an opt-in permanent save.</p>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <img src="docs/images/settings.png" alt="Settings page" />
      <p><b>Settings</b><br/>Language, popup gesture, position and duration, low-battery alerts,
      extended Bluetooth mode, auto power-off, start with Windows.</p>
    </td>
    <td width="50%" valign="top" align="center">
      <br/><br/>
      <img src="docs/images/popup.png" alt="Status popup" width="85%" />
      <p align="left"><b>The popup</b><br/>Shows up on the PS button, when a controller connects or when
      the battery runs low. Stays while your mouse is over it, closes with <kbd>Esc</kbd>.</p>
    </td>
  </tr>
</table>

## Supported controllers

| Controller | USB | Bluetooth | Battery | Light bar | Player LEDs | Calibration |
| --- | :---: | :---: | :---: | :---: | :---: | :---: |
| DualSense | ✅ | ✅ | ✅ | ✅ | ✅ | 🧪 USB |
| DualSense Edge | ✅ | ✅ | ✅ | ✅ | ✅ | — |
| DualShock 4 (v1, v2) | ✅ | ✅ | ✅ | ✅ | — | 🧪 USB |
| Xbox Series, Xbox One, Elite, Xbox 360 | 🧪 | 🧪 | 🧪 4 levels | — | — | — |
| Xiaomi Mi Gamepad | — | ✅ | ✅ | — | — | — |

🧪 experimental (Xbox support hasn't been tested on a real controller yet: feedback welcome)

Every controller gets the popup, stats, the input test and the stick check (drift and circularity). Light bar,
player LEDs and calibration are PlayStation-only. DualSense, DualSense Edge, DualShock 4 and Xbox controllers are
drawn as 3D models; the Xiaomi pad uses a flat drawing, or the Xbox model while Xbox mode is on.

### Xbox controllers

PadPeek reads Xbox controllers through XInput, the same Windows API games use, so it works with USB, Bluetooth and
the Xbox Wireless adapter and needs no driver. The Xbox button opens the popup.

- **Battery**: XInput only reports four levels (empty, low, medium, full), so the card shows an approximate value
  and the estimates are rough. A wired controller shows *Wired, no battery*.
- **Xbox button**: Windows opens the Xbox Game Bar with it. Use *Double press* or *Hold* as the gesture, or turn
  off *Open Xbox Game Bar using this button on a controller* in **Windows Settings → Gaming → Xbox Game Bar**.
- **Steam Input** and PadPeek's own Xbox mode create virtual Xbox controllers: PadPeek recognises and skips them.
  Other emulators (DS4Windows and the like) show up as an extra Xbox 360 controller.
- XInput gives no serial number, so two controllers of the same model share their stats.

### Xiaomi Mi Gamepad

PadPeek reads the Xiaomi pad's battery (it runs on two AA cells), buttons, sticks and triggers over Bluetooth. The
Mi button works like PS. When the batteries run low, the popup reminds you to replace them. PadPeek never sends
the pad configuration commands: the one thing it ever sends to it is rumble, in Xbox mode.

#### Xbox mode

Windows sees the Xiaomi pad as a generic DirectInput controller, so games that only support Xbox controllers
ignore it. Turn on **Xbox mode** on its overview page and PadPeek mirrors it onto a virtual Xbox 360 controller,
with the game's rumble sent back to the pad. The Mi button isn't passed to games: it keeps opening PadPeek.

- It needs the free [ViGEmBus](https://github.com/nefarius/ViGEmBus/releases/latest) driver. PadPeek tells you
  when it's missing and starts Xbox mode as soon as it's installed. ViGEmBus is no longer developed, but its last
  release (1.22) works on Windows 10 and 11, x64, x86 and ARM64.
- Some games read both controllers and see every press twice. **Hide the real controller from games** fixes that
  with [HidHide](https://github.com/nefarius/HidHide/releases/latest) (x64 only): PadPeek hides the pad from every
  other app and adds itself to HidHide's allowed apps. Changing it asks for administrator permission. If you
  uninstall PadPeek, make the pad visible again first (the switch, or **Settings → Hidden controllers**).

## Install

**Requirements:** Windows 10 or 11, on x64, ARM64 or x86. The installer is self-contained, so no .NET runtime is needed.

Download the installer for your PC from the [latest release](https://github.com/Yurcek/PadPeek/releases/latest)
and run it:

| Your Windows | File |
|---|---|
| 64-bit, Intel or AMD (most PCs) | `PadPeek-Setup-<version>-x64.exe` |
| ARM (Snapdragon, e.g. Copilot+ PCs) | `PadPeek-Setup-<version>-arm64.exe` |
| 32-bit | `PadPeek-Setup-<version>-x86.exe` |

Not sure? Take x64: it also runs on ARM PCs. Settings → System → About → *System type* tells you which you have.

It installs per user, without administrator rights, to `%LocalAppData%\Programs\PadPeek`, in the same
8 languages as the app. *Start PadPeek with Windows* is checked by default and can be changed later in Settings.

From then on PadPeek keeps itself up to date: a banner offers each new version, and **Update now** downloads it,
checks it and restarts into it, keeping your settings and statistics.

To build the installer yourself you need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
and [Inno Setup 6](https://jrsoftware.org/isinfo.php):

```powershell
winget install JRSoftware.InnoSetup
```

```powershell
.\installer\build.ps1
```

This creates `publish\installer\PadPeek-Setup-<version>-x64.exe`. Add `-Arch x64,arm64,x86` for all three.

## Languages

English · Italiano · Français · Español · Deutsch · 简体中文 · 日本語 · Русский

PadPeek follows the Windows display language, or pick one in **Settings → Language**: it switches instantly.

**Found a mistake or missing your language?** [Report it in two minutes](https://github.com/Yurcek/PadPeek/issues/new?template=translation.yml)
or fix it yourself: every language is a single JSON file, and [TRANSLATING.md](TRANSLATING.md) explains how.
No C# needed.

## Good to know

- **Steam**: if Steam Input already uses the PS button for Big Picture, set the gesture to *Double press* or *Hold*.
- **Bluetooth battery**: in basic mode the controller doesn't report its battery. *Extended Bluetooth mode* turns
  it on, but a few old DirectInput games may stop seeing the controller until you turn it off and on again.
- **Light bar**: games and Steam can override the colors and LEDs set by PadPeek.
- **Battery precision**: PlayStation controllers report charge in 10% steps and Xbox controllers in four
  levels, so estimates start rough and improve with use. The Xiaomi pad reports single percents.
- **Calibration** is experimental and works over USB only, on genuine controllers. It can't fix a worn-out stick:
  when the analysis says *likely faulty*, the controller needs a repair. Read the warnings in the app before the
  permanent save.
- **Updates**: the only connection PadPeek makes is a check of this repository's latest release on GitHub, at
  startup and every 6 hours. Nothing about you or your controllers is sent. Turn it off in **Settings → Updates**.
  See [Privacy](#privacy).
- **Your data** stays on your PC in `%AppData%\PadPeek` (`settings.json`, `profiles.json`).

## Build from source

```powershell
dotnet build -c Release
```

```powershell
dotnet run --project src/PadPeek
```

Run it minimized to the tray with `PadPeek.exe --tray`. A self-contained single file:

```powershell
dotnet publish src/PadPeek -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publish
```

<details>
<summary><b>Project layout</b></summary>

```
src/PadPeek/
  Core/        HID and XInput reading, report parsing, output (light bar, LEDs), Bluetooth, calibration
  Services/    settings, profiles and stats, battery estimates, Xbox mode, startup, localization
  ViewModels/  state exposed to the UI
  UI/          main window, popup, tray icon, custom-drawn controls
  Lang/        one JSON file per language
  Assets/      app icon; Renders/ holds the layered 3D controller pictures (base, button masks, sticks, light)
design/logo/   logo, icons and brand guidelines (generated by build.py)
docs/images/   README screenshots
installer/     Inno Setup script and build script
tools/         check-translations.ps1
```

</details>

## Releasing

1. Bump `<Version>` in `src/PadPeek/PadPeek.csproj` (optional: the tag wins in CI).
2. On GitHub, [draft a new release](https://github.com/Yurcek/PadPeek/releases/new) with a tag named `vX.Y.Z`
   and publish it.
3. The [Release workflow](.github/workflows/release.yml) builds the three installers and attaches them as
   `PadPeek-Setup-X.Y.Z-x64.exe`, `-arm64.exe` and `-x86.exe` (about 5 minutes). Installed copies offer the update on their next check.
4. Once code signing is set up, the workflow pauses twice for approval in SignPath: once for the app exes, once
   for the installers.

Drafts and pre-releases are ignored by the in-app check. To rebuild the installer of an existing release, run
the workflow by hand from the Actions tab with its tag.

## Privacy

PadPeek has no account, no telemetry and no analytics. It connects to the internet only to look for updates:

- **What**: one anonymous request to the GitHub API for this repository's latest release, at startup and every
  6 hours. Like any web request it carries your IP address and a `PadPeek/<version>` user agent; nothing about
  you, your PC or your controllers is sent. GitHub's [privacy statement](https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement) applies.
- **Downloads** happen only when you click **Update now**: the installer comes from this repository's releases
  and is checked (size, SHA-256 published by GitHub) before it runs.
- **Turn it off** in **Settings → Updates**. Links such as *Ko-fi* or *Contribute* open your browser only when
  you click them.

Settings and statistics stay on your PC in `%AppData%\PadPeek`.

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

- **Committers and reviewers:** [Yurcek](https://github.com/Yurcek)
- **Approvers:** [Yurcek](https://github.com/Yurcek)

Installers are built from this repository by the [Release workflow](.github/workflows/release.yml) on
GitHub-hosted runners, and each release is signed only after manual approval. Signing is being set up:
releases up to 1.0.0 are not signed yet.

See [Privacy](#privacy) for what the app sends over the network.

## Support PadPeek

PadPeek is free, open source and ad-free. If it saves you from a dead controller mid-game, you can
[buy me a coffee on Ko-fi](https://ko-fi.com/yurcek) ☕. It's entirely optional, and a star on GitHub helps too.

## Contributing

Bug reports and pull requests are welcome. Translations are the easiest way to help: see
[TRANSLATING.md](TRANSLATING.md).

## Credits

- Report formats follow the Linux kernel driver [`hid-playstation`](https://github.com/torvalds/linux/blob/master/drivers/hid/hid-playstation.c).
- The calibration protocol comes from the community project [dualshock-tools](https://github.com/dualshock-tools) (MIT).
- The Xiaomi Mi Gamepad mapping and rumble report were checked against [mi-360](https://github.com/dancol90/mi-360) (BSD-3-Clause).
- The controller pictures are renders of these 3D models, all [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/):
  - DualShock 4: "[DualShock 4 PlayStation Controller](https://sketchfab.com/3d-models/dualshock-4-playstation-controller-e3c2f0dc16524fc19cdde45bad1de1a9)" by [shaielwolf](https://sketchfab.com/shaielwolf)
  - DualSense: "[Playstation 5 Dualsense](https://sketchfab.com/3d-models/playstation-5-dualsense-878c1f882808477ab81c2fe86d5a3936)" by [AHarmlessPotato](https://sketchfab.com/AHarmlessPotato)
  - Xbox: "[Xbox Inalambric Controller (Black)](https://sketchfab.com/3d-models/xbox-inalambric-controller-black-29cc9624894a4f2cae7d2a675044db45)" by [DogexorRexUwU](https://sketchfab.com/oscar.lopez.riviello)
- Xbox mode uses [ViGEm.NET](https://github.com/nefarius/ViGEm.NET) (MIT) and the ViGEmBus driver by Nefarius.
- Inspired by [WPods](https://github.com/FPNDev/wpods).

## License

[MIT](LICENSE). PadPeek is an independent project, not affiliated with or endorsed by Sony Interactive
Entertainment, Microsoft or Xiaomi. DualSense, DualShock, PlayStation, Xbox and Xiaomi are trademarks of their
respective owners.

The controller pictures are rendered from 3D models licensed under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/):
"[DualShock 4 PlayStation Controller](https://sketchfab.com/3d-models/dualshock-4-playstation-controller-e3c2f0dc16524fc19cdde45bad1de1a9)" by
[shaielwolf](https://sketchfab.com/shaielwolf),
"[Playstation 5 Dualsense](https://sketchfab.com/3d-models/playstation-5-dualsense-878c1f882808477ab81c2fe86d5a3936)" by
[AHarmlessPotato](https://sketchfab.com/AHarmlessPotato) and
"[Xbox Inalambric Controller (Black)](https://sketchfab.com/3d-models/xbox-inalambric-controller-black-29cc9624894a4f2cae7d2a675044db45)" by
[DogexorRexUwU](https://sketchfab.com/oscar.lopez.riviello).
