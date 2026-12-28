# PulseJiggler

A lightweight, native WinUI 3 keep-awake utility combining kernel power requests, smooth closed-loop pointer trajectories, instant human-input hand-off, and weekly schedules.

[![CI](https://img.shields.io/github/actions/workflow/status/devangkachhadiya98/pulse-jiggler/ci.yml?branch=main&style=flat-square&label=CI)](https://github.com/devangkachhadiya98/pulse-jiggler/actions/workflows/ci.yml)
[![Release](https://img.shields.io/badge/release-v1.0.0-2563eb?style=flat-square)](https://github.com/devangkachhadiya98/pulse-jiggler/releases/tag/v1.0.0)
[![Stack](https://img.shields.io/badge/.NET_8-WinUI_3_%C2%B7_Win32-1e293b?style=flat-square)](Directory.Build.props)
[![Platform](https://img.shields.io/badge/platform-Windows_10%2F11_x64-334155?style=flat-square)](https://github.com/devangkachhadiya98/pulse-jiggler/releases)

[Visual Tour](#visual-tour) · [Architecture](#architecture) · [Download](#download--install) · [Build](#build--verify) · [Docs](#documentation)

![PulseJiggler Desktop Studio and Compact Monitor](docs/screenshots/hero-showcase.png)

## Why I Built It

PulseJiggler began as a personal tool to keep my workstation awake during long simulations, builds, and downloads without fighting scripts that jerk the cursor while I work. Over time it evolved into a polished WinUI 3 studio with live trajectory previews, weekly scheduling, themes, and a compact monitor.

- **Kernel power requests first:** Uses `PowerCreateRequest` (`SystemRequired` / `DisplayRequired`) with guaranteed cleanup on `Stop()`, `Dispose()`, and crash teardown.
- **Instant human-input hand-off:** Low-level `WH_MOUSE_LL` / `WH_KEYBOARD_LL` hooks ignore tagged `SendInput` events, so physical mouse or keyboard input always pauses automation immediately until an idle cooldown passes.
- **9 closed-loop trajectories:** Synthesizes `Bezier`, `Circle`, `FigureEight`, `Spiral`, `Diamond`, `Wave`, `RandomWalk`, `Jump`, and `Micro` paths that return smoothly to origin, previewed live before moving the pointer.
- **Per-user & offline-first:** Installs without admin rights, ships with SHA-256 checksums and build attestations, and makes zero network requests unless you manually check for updates.

## Visual Tour

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/motion-preview.png" alt="Motion Preview" /><p align="center"><sub>Motion Studio · 9 closed-loop paths previewed safely before moving the cursor</sub></p></td>
    <td width="50%"><img src="docs/screenshots/schedule.png" alt="Weekly Schedule" /><p align="center"><sub>Weekly Scheduler · Session windows, Break exclusions & overnight support</sub></p></td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/screenshots/settings.png" alt="Settings" /><p align="center"><sub>Themes & Safeguards · Obsidian, Aurora, OLED, Daylight, hotkey & opt-in updates</sub></p></td>
    <td width="50%"><img src="docs/screenshots/home-light.png" alt="Daylight Theme" /><p align="center"><sub>Daylight Theme · clean adaptive WinUI 3 home deck</sub></p></td>
  </tr>
</table>

## Architecture

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/architecture-dark.svg" />
  <source media="(prefers-color-scheme: light)" srcset="docs/assets/architecture-light.svg" />
  <img alt="PulseJiggler decoupled WinUI 3 and Win32 architecture" src="docs/assets/architecture-light.svg" />
</picture>

- `PulseJiggler.Core` (`net8.0`) decouples motion math, scheduling, and atomic JSON state from Win32 interop (`PulseJiggler.Windows`) and WinUI 3 (`PulseJiggler.App`).
- Linux CI and Docker run **52 xUnit tests**; Windows CI adds non-destructive Win32 smoke checks (`--power-cycle`, `--cursor-recovery`, `--tray-test`).
- **Next up:** Per-app fullscreen pause rules, laptop battery guardrails, and signed MSIX packaging.

## Download & Install

- **Installer (Recommended):** `PulseJiggler-Setup-1.0.0.exe` from [GitHub Releases](https://github.com/devangkachhadiya98/pulse-jiggler/releases) (per-user, no admin rights required, optional unchecked-by-default startup task).
- **Portable ZIP:** `PulseJiggler-1.0.0-win-x64.zip` (extract and run `PulseJiggler.App.exe`).

<details>
<summary>Prerequisites, verification & SmartScreen notes</summary>

- **VC++ Redistributable:** Clean Windows 10/11 systems need Microsoft Visual C++ 2015-2022 (x64); Setup checks for it automatically.
- **Checksums & Provenance:** Verify with `SHA256SUMS.txt` (`Get-FileHash .\PulseJiggler-Setup-1.0.0.exe -Algorithm SHA256`) or `gh attestation verify PulseJiggler-Setup-1.0.0.exe --owner devangkachhadiya98`.
- **SmartScreen / Smart App Control:** Release binaries are currently unsigned. Click **More info -> Run anyway** after verifying checksums, or build from source below.

</details>

## Build & Verify

```powershell
dotnet build .\PulseJiggler.sln -c Release
dotnet test .\tests\PulseJiggler.Tests\PulseJiggler.Tests.csproj -c Release

# Non-destructive Win32 smoke checks
dotnet run --project .\tests\PulseJiggler.Smoke\PulseJiggler.Smoke.csproj -c Release --no-build -- --power-cycle --cursor-recovery --tray-test

# Package Setup EXE + portable ZIP + SHA256SUMS.txt (or Docker Core tests)
.\scripts\Publish-Release.ps1
docker build -t pulsejiggler-tests .
```

## Documentation

[Architecture](docs/ARCHITECTURE.md) · [Changelog](CHANGELOG.md) · [Security](SECURITY.md) · [Contributing](CONTRIBUTING.md) · [License](LICENSE) (All Rights Reserved)
