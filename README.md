# PulseJiggler

A lightweight, native WinUI 3 keep-awake desktop utility built around clean Windows power requests, natural closed-loop pointer paths, instant human-input hand-off, and weekly schedules.

[![CI](https://img.shields.io/github/actions/workflow/status/devangkachhadiya98/pulse-jiggler/ci.yml?branch=main&style=flat-square&label=CI)](https://github.com/devangkachhadiya98/pulse-jiggler/actions/workflows/ci.yml)
[![Release](https://img.shields.io/badge/release-v1.0.0-2563eb?style=flat-square)](https://github.com/devangkachhadiya98/pulse-jiggler/releases/tag/v1.0.0)
[![Stack](https://img.shields.io/badge/.NET_8-WinUI_3_%C2%B7_Win32-1e293b?style=flat-square)](Directory.Build.props)
[![Platform](https://img.shields.io/badge/platform-Windows_10%2F11_x64-334155?style=flat-square)](https://github.com/devangkachhadiya98/pulse-jiggler/releases)

[The Story](#the-story--why-it-exists) · [Why PulseJiggler](#why-pulsejiggler-over-typical-jigglers) · [Features](#what-it-can-do) · [Architecture](#architecture) · [Download](#download--install) · [Build](#build--verify)

![PulseJiggler Desktop Studio and Compact Monitor](docs/screenshots/hero-showcase.png)

## The Story & Why It Exists

PulseJiggler started as a personal tool for keeping my own workstation awake during long simulations, builds, presentations, and downloads without constantly digging into Windows power settings or fighting a cheap script that jerks the cursor while I'm trying to click something.

As I kept using it, it expanded far beyond a simple on/off toggle: I added nine smooth closed-loop motion patterns with a live preview, automatic detection of physical mouse and keyboard activity, weekly session windows with break exclusions, a compact always-on-top monitor, themes, and a global hotkey. It is an evolving personal project shaped by real everyday ergonomics and clean Win32 engineering.

## Why PulseJiggler Over Typical Jigglers

- **Proper Windows kernel APIs first:** Uses `PowerCreateRequest` (`SystemRequired` and `DisplayRequired`) with guaranteed cleanup on `Stop()`, `Dispose()`, and crash teardown instead of leaving system settings stuck.
- **Never fights your hand:** Low-level `WH_MOUSE_LL` / `WH_KEYBOARD_LL` hooks ignore PulseJiggler's own tagged `SendInput` events, so the instant you touch your mouse or keyboard, automation yields cleanly and waits for an idle cooldown before resuming.
- **Zero drift, zero guesswork:** Every one of the 9 motion trajectories is a closed loop that returns cleanly to where it started, with a live preview so you can inspect the exact path before activating it.
- **Offline, per-user, and transparent:** Installs without admin rights, stays offline unless you click update check, ships with SHA-256 checksums and build attestations, and runs automated Win32 smoke checks.

## What It Can Do

| Capability | How You Use It |
| :--- | :--- |
| **Keep-Awake Modes** | Choose pure kernel power requests (zero pointer motion) or combine with subtle pointer paths for scenarios that also monitor cursor activity |
| **9 Closed-Loop Paths** | Pick `Bezier`, `Circle`, `FigureEight`, `Spiral`, `Diamond`, `Wave`, `RandomWalk`, `Jump`, or `Micro` with adjustable amplitude, cadence, and live canvas preview |
| **Human Input Hand-Off** | Physical mouse movement or typing pauses automation automatically and resumes only after your chosen idle delay |
| **Weekly Scheduler** | Configure recurring Session windows and Break exclusions in local time, including overnight windows; hitting `Stop` manually suppresses the current window cleanly |
| **Themes & Compact HUD** | Work from the live hex gauge, duration pills (`15m`..`8h` / infinity), quick profiles, 4 themes (`Obsidian`, `Aurora`, `OLED`, `Daylight`, plus `System`), or shrink to the always-on-top compact monitor |
| **Tray & Hotkey Control** | Start, pause, switch profiles, or exit directly from the system tray or a customizable global keyboard shortcut |

<details>
<summary>More screenshots (Motion Preview, Weekly Schedule, Settings, Daylight theme)</summary>

<br/>

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/motion-preview.png" alt="Motion Preview" /><p align="center"><sub>Live Closed-Loop Trajectory Preview</sub></p></td>
    <td width="50%"><img src="docs/screenshots/schedule.png" alt="Weekly Schedule" /><p align="center"><sub>Weekly Session Windows & Break Rules</sub></p></td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/screenshots/settings.png" alt="Settings" /><p align="center"><sub>Theme Swatches, Hotkey & Opt-In Updates</sub></p></td>
    <td width="50%"><img src="docs/screenshots/home-light.png" alt="Daylight Theme" /><p align="center"><sub>Daylight Theme Home Deck</sub></p></td>
  </tr>
</table>

</details>

## Architecture

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/architecture-dark.svg" />
  <source media="(prefers-color-scheme: light)" srcset="docs/assets/architecture-light.svg" />
  <img alt="PulseJiggler decoupled WinUI 3 and Win32 architecture" src="docs/assets/architecture-light.svg" />
</picture>

- **Three clean layers:** `PulseJiggler.Core` (`net8.0`) handles trajectories, scheduling, and atomic JSON state; `PulseJiggler.Windows` isolates Win32 power requests, hooks, and tray APIs; `PulseJiggler.App` renders the WinUI 3 studio.
- **Cross-platform verification:** **52 xUnit tests** verify motion math, schedules, and persistence on Linux CI and Docker, while Windows CI runs non-destructive Win32 smoke checks (`--power-cycle`, `--cursor-recovery`, `--tray-test`).
- **Safe defaults:** Starts with zero automatic startup entry and zero background network activity. See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Where It's Heading

- Per-app pause rules (automatically yield when specific fullscreen apps or games are active).
- Battery-aware guardrails (pause keep-awake automatically below a user-chosen charge threshold on laptops).
- Signed Microsoft Store / MSIX packaging to avoid SmartScreen prompts on fresh Windows 11 systems.

## Download & Install

- **Installer (Recommended):** Download `PulseJiggler-Setup-1.0.0.exe` from [GitHub Releases](https://github.com/devangkachhadiya98/pulse-jiggler/releases) (per-user install, no admin rights required, optional unchecked-by-default startup task, clean uninstaller).
- **Portable ZIP:** Download `PulseJiggler-1.0.0-win-x64.zip`, extract, and run `PulseJiggler.App.exe`.

<details>
<summary>Prerequisites, checksum verification & Windows SmartScreen notes</summary>

- **VC++ Redistributable:** Clean Windows 10/11 installs require the Microsoft Visual C++ 2015-2022 Redistributable (x64); the Setup wizard checks for it automatically.
- **SHA-256 & Provenance:** Verify against `SHA256SUMS.txt` (`Get-FileHash .\PulseJiggler-Setup-1.0.0.exe -Algorithm SHA256`) or GitHub attestations (`gh attestation verify PulseJiggler-Setup-1.0.0.exe --owner devangkachhadiya98`).
- **SmartScreen / Smart App Control:** Release binaries are currently unsigned. Click **More info -> Run anyway** after verifying checksums, or build from source on strict Windows 11 Smart App Control installs.
- **Offline by default:** Makes zero network connections unless you manually check for updates in **Settings -> Updates**.

</details>

## Build & Verify

Requires [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) and optionally [Inno Setup 6](https://jrsoftware.org/isinfo.php) (Linux/Docker can build and test `PulseJiggler.Core`).

```powershell
dotnet build .\PulseJiggler.sln -c Release
dotnet test .\tests\PulseJiggler.Tests\PulseJiggler.Tests.csproj -c Release

# Non-destructive Win32 smoke verification
dotnet run --project .\tests\PulseJiggler.Smoke\PulseJiggler.Smoke.csproj -c Release --no-build -- --power-cycle --cursor-recovery --tray-test

# Package self-contained ZIP + Setup EXE + SHA256SUMS.txt
.\scripts\Publish-Release.ps1

# Core tests in Docker (Linux)
docker build -t pulsejiggler-tests .
```

## Documentation

[Architecture](docs/ARCHITECTURE.md) · [Changelog](CHANGELOG.md) · [Security Policy](SECURITY.md) · [Contributing](CONTRIBUTING.md) · [License](LICENSE) (All Rights Reserved)
