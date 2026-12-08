<div align="center">

<img src="design/logo/exports/icon/icon-256.png" width="112" alt="PadPeek icon" />

# PadPeek

**Battery, stats and stick health for PlayStation controllers on Windows.**<br/>
Press the **PS** button and a status card slides into the corner of your screen.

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
calibration. No drivers, no account, no telemetry.

## Highlights

- **PS-button popup** that never steals focus from your game: single press, double press or hold, your choice.
- **Real battery estimates**, learned from how *your* controller drains and charges, not a guess.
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
      firmware. Rename each controller, pick the light bar color and the player LEDs.</p>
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
      <p><b>Input test</b><br/>A live drawing of the controller: buttons, sticks, triggers and touchpad
      fingers, plus a drift readout for each stick.</p>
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

🧪 experimental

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
- **Battery precision**: controllers report charge in 10% steps, so estimates start rough and improve with use.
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
  Core/        HID reading, report parsing, output (light bar, LEDs), Bluetooth, calibration
  Services/    settings, profiles and stats, battery estimates, startup, localization
  ViewModels/  state exposed to the UI
  UI/          main window, popup, tray icon, custom-drawn controls
  Lang/        one JSON file per language
  Assets/      app icon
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
- Inspired by [WPods](https://github.com/FPNDev/wpods).

## License

[MIT](LICENSE). PadPeek is an independent project, not affiliated with or endorsed by Sony Interactive
Entertainment. DualSense, DualShock and PlayStation are trademarks of their respective owners.
