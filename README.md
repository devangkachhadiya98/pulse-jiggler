# PulseJiggler

Native WinUI 3 utility for kernel power-request management, smooth closed-loop pointer trajectories, human-input hand-off, and weekly scheduling.

[![CI](https://img.shields.io/github/actions/workflow/status/devangkachhadiya98/pulse-jiggler/ci.yml?branch=main&style=flat-square&label=CI)](https://github.com/devangkachhadiya98/pulse-jiggler/actions/workflows/ci.yml)
[![Release](https://img.shields.io/badge/release-v1.0.0-2563eb?style=flat-square)](https://github.com/devangkachhadiya98/pulse-jiggler/releases/tag/v1.0.0)
[![Stack](https://img.shields.io/badge/.NET_8-WinUI_3_%C2%B7_Win32-1e293b?style=flat-square)](Directory.Build.props)
[![Platform](https://img.shields.io/badge/platform-Windows_10%2F11_x64-334155?style=flat-square)](https://github.com/devangkachhadiya98/pulse-jiggler/releases)

[Capabilities](#capabilities) · [Architecture](#architecture) · [Download](#download--install) · [Build](#build--verify) · [Docs](#documentation)

![PulseJiggler Desktop Studio and Compact Monitor](docs/screenshots/hero-showcase.png)

## Capabilities

| Capability | Details |
| :--- | :--- |
| **Kernel Power Requests** | Uses `PowerCreateRequest` (`SystemRequired` / `DisplayRequired`) with guaranteed cleanup on `Stop()`, `Dispose()`, and crash teardown |
| **9 Closed-Loop Trajectories** | Synthesizes `Bezier`, `Circle`, `FigureEight`, `Spiral`, `Diamond`, `Wave`, `RandomWalk`, `Jump`, and `Micro` paths with live preview before moving the pointer |
| **Human Input Hand-Off** | `WH_MOUSE_LL` and `WH_KEYBOARD_LL` hooks filter out tagged `SendInput` events, pause immediately on physical input, and resume after an idle cooldown |
| **Weekly Scheduler** | Recurring Session windows and Break exclusions in local time, including overnight windows and manual `Stop` suppression for active runs |
| **Themes & Compact HUD** | Live hex gauge, duration pills (`15m`..`8h` / infinity), quick profiles, 4 themes (`Obsidian`, `Aurora`, `OLED`, `Daylight`, plus `System`), and always-on-top compact HUD |
| **Offline-First Packaging** | Self-contained .NET 8 + WinUI 3 `win-x64` package with atomic JSON persistence and opt-in HTTPS-only GitHub release checks |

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

```mermaid
flowchart LR
    UI["PulseJiggler.App (WinUI 3)"] --> Runtime["AppRuntime"]
    Tray["WindowsTray + Hotkey"] --> UI
    Runtime --> Engine["SessionEngine + MotionPath"]
    Runtime --> Planner["SchedulePlanner"]
    Engine --> Win32["PulseJiggler.Windows<br/>PowerCreateRequest, Hooks, SendInput"]
    Runtime --> Store["SettingsStore (Atomic JSON)"]
```

Platform-neutral engine logic (`PulseJiggler.Core`) is decoupled from Win32 interop (`PulseJiggler.Windows`) and the WinUI 3 UI (`PulseJiggler.App`), enabling Linux CI testing (**52 xUnit tests**) alongside Windows Win32 smoke verification. See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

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
