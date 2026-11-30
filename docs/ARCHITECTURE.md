# Architecture

PulseJiggler separates deterministic state management and geometry math (`PulseJiggler.Core`), Win32 OS interop (`PulseJiggler.Windows`), and UI rendering (`PulseJiggler.App`) across explicit interfaces so core logic is testable headless on Linux while hardware behavior is verifiable in isolation on Windows.

---

## 1. Module Topology

```mermaid
flowchart LR
    subgraph App["PulseJiggler.App (WinUI 3)"]
        AP["App (Mutex + EmergencyStop)"]
        MW["MainWindow & Compact Studio"]
    end

    subgraph Win["PulseJiggler.Windows (Win32)"]
        AR["AppRuntime (Worker Loop + Schedules)"]
        WD["WindowsDesktop : IDesktop"]
        WT["WindowsTray (NotifyIcon + Hotkey)"]
        SR["StartupRegistration (HKCU Run)"]
    end

    subgraph Core["PulseJiggler.Core (net8.0)"]
        SE["SessionEngine"]
        MP["MotionPath"]
        SP["SchedulePlanner"]
        SS["SettingsStore"]
        UC["UpdateChecker"]
    end

    AP --> MW
    MW --> AR
    MW --> WT
    MW --> SR
    MW --> UC
    AR --> SE
    AR --> SP
    AR --> SS
    AR --> WD
    SE --> WD
    SE --> MP
```

---

## 2. EngineState Lifecycle

Every transition passes through a synchronized `SessionEngine` state gate with a strict stop barrier so background loop ticks or in-flight pointer segments can never leave an orphan power request or move the cursor after `Stop()`.

```mermaid
stateDiagram-v2
    [*] --> Stopped
    Stopped --> Waiting: "Start() / Active Schedule Window"
    Waiting --> Moving: "MovePointer Enabled & Interval Elapsed"
    Moving --> Waiting: "Closed Loop Complete"
    Waiting --> Paused: "Fullscreen, Low Battery, Break, Input Held, Cooldown, or Non-Interactive"
    Moving --> Paused: "Physical Input, Break, Lock, or Guard Triggered"
    Paused --> Waiting: "All Safeguards & Breaks Cleared"
    Waiting --> Stopped: "Stop() / Duration Expired / Schedule End"
    Moving --> Stopped: "Stop() / Schedule End"
    Paused --> Stopped: "Stop() / Duration Expired / Schedule End"
    Waiting --> Error: "Win32 Power or SendInput Failure"
    Moving --> Error: "Win32 Power or SendInput Failure"
    Error --> Waiting: "Start() Recovery"
```

---

## 3. Human Input Hand-Off Sequence

When **Move pointer** is enabled, `WindowsDesktop` tags synthetic `SendInput` events with `Native.InputTag` (`0x50554C53`) while monitoring physical mouse/keyboard hooks so synthetic motion never triggers a false cooldown, and physical input yields immediately without snapping the cursor back.

```mermaid
sequenceDiagram
    participant Engine as SessionEngine
    participant Path as MotionPath
    participant Win as WindowsDesktop (Win32)
    participant User as Physical Mouse / Keyboard

    Engine->>Win: SetPower(keepAwake, keepDisplayOn)
    Engine->>Win: ReadState(boundary)
    Win-->>Engine: DesktopState (Cursor, Bounds, HumanIdle, InputSerial)
    loop While Paused Reasons Empty & Progress < 1.0
        Engine->>Path: Sample(pattern, easedProgress, distance, seed)
        Engine->>Win: Move(bounds.Clamp(origin + offset)) [Extra = InputTag]
        alt Physical User Activity Detected
            User->>Win: WH_MOUSE_LL / WH_KEYBOARD_LL (Extra != InputTag)
            Win->>Win: Increment InputSerial & Update HumanIdle
            Engine->>Win: ReadState(boundary)
            Win-->>Engine: InputSerial Changed / InputHeld / Cooldown Active
            Engine->>Win: SetPower(false, false)
        end
    end
    opt Loop Complete (p >= 1.0) & No Physical Input
        Engine->>Win: Tap(KeyboardPulse)
    end
```

---

## Technical Notes

- **Multi-Monitor Coordinate Safety (`WindowsDesktop.Bounds` + `ScreenArea.Clamp`):** `WindowsDesktop.Bounds` returns the active monitor rectangle inset by a 2-pixel safe margin when monitor width and height exceed 4 pixels (or virtual desktop bounds when `BoundaryMode.EntireDesktop` is selected). `ScreenArea.Clamp` clamps target waypoints into `[Left, Math.Max(Left, Right - 1)]` and `[Top, Math.Max(Top, Bottom - 1)]` so degenerate bounds never invert `Math.Clamp` limits.
- **No Keystroke or Content Logging:** Inside `WindowsDesktop.KeyCallback`, `WH_KEYBOARD_LL` records only whether a physical key is currently held in a private transient in-memory `HashSet<uint>` (reconciled on key-up and `GetAsyncKeyState` polling) and updates an idle timestamp/serial. Virtual key codes, scan codes, and typed characters are never logged, persisted, or displayed.
- **Atomic Persistence (`SettingsStore`):** Saves serialize to a temporary `.tmp` file inside `%LOCALAPPDATA%\PulseJiggler`, validate JSON serialization, rotate a known-good primary file to `settings.json.bak`, and atomically swap into place so corrupt writes recover cleanly.
- **Single-Instance & `--smoke-test` Isolation:** Normal launches coordinate on `Local\PulseJiggler.Instance` and `Local\PulseJiggler.Restore` inside `App.xaml.cs`. Verification runs (`--smoke-test` or `--test`) switch to `Local\PulseJiggler.Smoke` and an isolated temporary data directory that is deleted on exit.
- **Guaranteed Power Request Cleanup:** `WindowsDesktop.SetPower` manages kernel `PowerCreateRequest` locks (`PowerRequestSystemRequired` and `PowerRequestDisplayRequired`), which are explicitly cleared in `SessionEngine.Stop()`, `WindowsDesktop.Dispose()`, and `App.UnhandledException` (`MainWindow.EmergencyStop()`).
