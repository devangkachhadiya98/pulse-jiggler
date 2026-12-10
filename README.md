# PulseJiggler

<!-- After pushing to GitHub, uncomment and replace <your-github-username> with your GitHub handle:
[![CI](https://img.shields.io/github/actions/workflow/status/<your-github-username>/pulse-jiggler/ci.yml?branch=main&label=CI)](.github/workflows/ci.yml)
-->
[![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-0f172a)](.github/workflows/release.yml)
[![.NET](https://img.shields.io/badge/.NET-8.0%20WinUI%203-10b981)](Directory.Build.props)
[![Offline](https://img.shields.io/badge/telemetry-100%25%20offline%20by%20default-1e293b)](SECURITY.md)

**PulseJiggler** is a native Windows desktop utility for keeping a workstation awake and delivering smooth, human-like pointer motion during long-running builds, transfers, renders, or presentations. It combines kernel power requests (`PowerCreateRequest`), closed-loop trajectory synthesis, low-level human-input hand-off hooks, and weekly scheduling inside a quiet WinUI 3 studio.

![PulseJiggler Desktop Studio and Compact Monitor](docs/screenshots/hero-showcase.png)

---

## Key Capabilities

| Capability | Design Details |
| :--- | :--- |
| **Windows Power Management** | Uses `PowerCreateRequest` (`PowerRequestSystemRequired` and `PowerRequestDisplayRequired`) instead of legacy sleep-timer overrides, paired with guaranteed cleanup on `Stop()`, `Dispose()`, and unhandled UI crash teardown. |
| **Live Trajectory Studio** | Synthesizes 9 closed-loop paths (`Bezier`, `Circle`, `FigureEight`, `Spiral`, `Diamond`, `Wave`, `RandomWalk`, `Jump`, and `Micro`) via one-click pattern chips and a live trajectory scope before any pointer motion occurs. |
| **Human Input Hand-Off** | Low-level `WH_MOUSE_LL` and `WH_KEYBOARD_LL` hooks detect physical user activity (filtering out tagged `SendInput` events), pause immediately on input or held keys, and resume after a configurable idle cooldown within a strict `Stop` barrier. |
| **Weekly Scheduler** | Define recurring Session windows and Break exclusions by weekday and local clock, including overnight windows belonging to their starting weekday, with manual `Stop` suppression for the active occurrence. |
| **Multi-Theme Studio & Compact HUD** | Includes a sculpted icon rail, live hexagonal telemetry gauge, one-click duration pills (`15m`..`8h` / infinity), quick profile chips (**Keep awake**, **Gentle motion**, **Continuous motion**), 4 instant visual themes (`Obsidian`, `Aurora`, `OLED`, `Daylight`, plus `System`), and an always-on-top compact HUD. |
| **Offline-First & Self-Contained** | Ships as a standalone WinUI 3 + .NET 8 x64 executable with zero external runtime prerequisites, atomic temp-and-replace settings persistence, and opt-in GitHub Releases version checks (`CheckForUpdatesOnStartup = false` by default). |

---

## Interface Overview

<table>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/motion-preview.png" alt="Live Bezier trajectory preview and motion controls" />
      <p align="center"><em>Live closed-loop trajectory preview across 9 motion patterns without moving the live pointer</em></p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/schedule.png" alt="Weekly session windows and break exclusion cards" />
      <p align="center"><em>Weekly session windows and midday break rules using local time</em></p>
    </td>
  </tr>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/settings.png" alt="Multi-palette theme swatches, hotkey, startup, and opt-in update settings" />
      <p align="center"><em>Obsidian, Aurora, OLED, and Daylight swatches, global hotkey, and opt-in release checks</em></p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/home-light.png" alt="PulseJiggler Daylight light theme home deck" />
      <p align="center"><em>Daylight theme featuring one-click duration pills, hex gauge, and live trajectory scope</em></p>
    </td>
  </tr>
</table>

---

## Architecture Overview

PulseJiggler cleanly isolates deterministic engine logic (`PulseJiggler.Core`) from Win32 desktop interop (`PulseJiggler.Windows`) and the WinUI 3 shell (`PulseJiggler.App`).

```mermaid
flowchart TD
    UI["PulseJiggler.App<br/>MainWindow & Compact Studio"] --> Runtime["AppRuntime<br/>Worker Loop & Schedule Dispatch"]
    Tray["WindowsTray<br/>NotifyIcon, Menu & Hotkey"] --> UI
    Runtime --> Engine["SessionEngine<br/>State Machine & Step Loop"]
    Engine --> Path["MotionPath<br/>9 Closed-Loop Trajectories"]
    Runtime --> Planner["SchedulePlanner<br/>Session Windows & Breaks"]
    Engine --> Desktop["IDesktop / WindowsDesktop<br/>PowerCreateRequest, Hooks & SendInput"]
    Runtime --> Store["SettingsStore<br/>Atomic %LOCALAPPDATA% JSON"]
    UI --> Updater["UpdateChecker<br/>Opt-In GitHub Releases Check (HTTPS Only)"]
```

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for the `EngineState` state machine, human-input hand-off sequence diagram, multi-monitor `ScreenArea.Clamp` guarantees, and thread safety model.

---

## Download & Install (Windows)

End users do not need .NET SDKs, Visual Studio, or the Windows App SDK Runtime pre-installed. All runtime dependencies are bundled inside both distribution packages.

### Option A: Windows Installer (`PulseJiggler-Setup-1.0.0.exe`, Recommended)

1. Download **`PulseJiggler-Setup-1.0.0.exe`** and **`SHA256SUMS.txt`** from the [Releases](https://github.com/<your-github-username>/pulse-jiggler/releases) page.
2. *(Optional)* Verify the download checksum in PowerShell:
   ```powershell
   Get-FileHash .\PulseJiggler-Setup-1.0.0.exe -Algorithm SHA256
   ```
3. Run the installer (`x64`, Windows 10 2004 / build 19041 or Windows 11):
   - Choose install location (defaults to per-user `%LOCALAPPDATA%\Programs\PulseJiggler`, no admin rights required).
   - Select Desktop icon (checked by default) and optional **Launch PulseJiggler automatically when signing in to Windows (starts stopped)** (unchecked by default).
   - Uninstall anytime via **Settings -> Apps -> Installed apps -> PulseJiggler** (prompts before removing `%LOCALAPPDATA%\PulseJiggler` settings and removes the startup entry cleanly).

### Option B: Portable Archive (`PulseJiggler-1.0.0-win-x64.zip`)

1. Download and extract **`PulseJiggler-1.0.0-win-x64.zip`** to any folder.
2. Run **`PulseJiggler.App.exe`**.

> [!NOTE]
> On a brand-new Windows 10/11 install, unpackaged WinUI 3 apps require the standard **Microsoft Visual C++ 2015-2022 Redistributable (x64)** (`https://aka.ms/vs/17/release/vc_redist.x64.exe`). The Setup wizard checks for it automatically.

> [!NOTE]
> PulseJiggler makes **zero network connections** unless you manually click **Check for updates** in **Settings -> Updates** or enable opt-in startup checks. Automated update downloads never run silently.

### Windows SmartScreen & Verification

Pre-built GitHub Release binaries are currently **unsigned** (no commercial Authenticode certificate). On another PC:

- **Checksum & Provenance:** Verify downloads against `SHA256SUMS.txt` or check the GitHub build provenance (`gh attestation verify PulseJiggler-Setup-1.0.0.exe --owner <your-github-username>`).
- **Windows Defender SmartScreen:** If Windows shows *"Windows protected your PC"*, click **More info -> Run anyway** after verifying the checksum/attestation.
- **Windows 11 Smart App Control:** On clean Windows 11 installations with Smart App Control in **Evaluation** or **On** mode, unsigned executables may be blocked outright. In that case, build and run directly from source with `dotnet run --project src/PulseJiggler.App/PulseJiggler.App.csproj -c Release`.

---

## Build, Test & Packaging (From Source)

### Prerequisites

- **Windows build & UI packaging:** [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) and optional [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`ISCC.exe`) for building `PulseJiggler-Setup-*.exe`.
- **Cross-platform Core verification (Linux / macOS / Docker):** .NET 8 SDK or Docker only (`PulseJiggler.Core` and `PulseJiggler.Tests` target platform-neutral `net8.0`).

### Common Commands

```powershell
# 1. Build entire solution in Release mode (all warnings treated as errors)
dotnet build .\PulseJiggler.sln -c Release

# 2. Run xUnit test suite (52 tests across engine, motion, schedules, storage, updater)
dotnet test .\tests\PulseJiggler.Tests\PulseJiggler.Tests.csproj -c Release

# 3. Run Win32 native smoke checks (PowerCreateRequest, cursor recovery, hotkey rollback)
dotnet run --project .\tests\PulseJiggler.Smoke\PulseJiggler.Smoke.csproj -c Release --no-build -- --power-cycle --cursor-recovery --tray-test

# 4. Build, verify, self-contain publish, compile Setup EXE & portable ZIP + SHA256SUMS.txt
.\scripts\Publish-Release.ps1
```

### Containerized Core Verification (Linux / CI)

```bash
docker build -t pulsejiggler-tests .
```

---

## Project Structure

```text
PulseJiggler/
|-- .github/
|   |-- workflows/
|   |   |-- ci.yml                 # Ubuntu Core tests + Windows build/smoke/installer pipeline
|   |   `-- release.yml            # Tagged v* builds attached to GitHub Releases
|   |-- ISSUE_TEMPLATE/
|   |-- dependabot.yml
|   `-- pull_request_template.md
|-- docs/
|   |-- ARCHITECTURE.md            # Topology, state machine & human-input sequence diagrams
|   `-- screenshots/               # Showcase and UI preview captures
|-- installer/
|   `-- PulseJiggler.iss           # Inno Setup 6 x64 wizard & clean uninstaller
|-- scripts/
|   `-- Publish-Release.ps1        # End-to-end build, test, publish, ZIP, Setup & SHA256 script
|-- src/
|   |-- PulseJiggler.Core/         # Cross-platform engine, motion math, scheduler, settings, updater
|   |-- PulseJiggler.Windows/      # Win32 SendInput, WH_MOUSE_LL/WH_KEYBOARD_LL, PowerCreateRequest, Tray
|   `-- PulseJiggler.App/          # WinUI 3 Desktop Studio UI, theme resources & XAML presentation
|-- tests/
|   |-- PulseJiggler.Tests/        # xUnit unit & property tests for PulseJiggler.Core
|   `-- PulseJiggler.Smoke/        # Non-destructive Win32 desktop & hotkey verification harness
|-- Directory.Build.props          # Centralized version (1.0.0), analyzers & warnings-as-errors
|-- Dockerfile                     # Reproducible Linux container test verification
|-- PulseJiggler.sln               # Visual Studio / MSBuild solution (x64 & Any CPU mappings)
|-- CHANGELOG.md
|-- CONTRIBUTING.md
|-- SECURITY.md
`-- LICENSE                        # All Rights Reserved copyright notice
```

---

## License

Copyright (c) 2026 Devang Kachhadiya. All Rights Reserved. See [LICENSE](LICENSE) for details.
