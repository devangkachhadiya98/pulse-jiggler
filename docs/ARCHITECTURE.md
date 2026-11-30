# Architecture

PulseJiggler separates deterministic state management and geometry math (`PulseJiggler.Core`), Win32 OS interop (`PulseJiggler.Windows`), and UI rendering (`PulseJiggler.App`) across explicit interfaces so core logic is testable headless on Linux while hardware behavior is verifiable in isolation on Windows.

---

## 1. Module Topology

```mermaid
flowchart LR
    subgraph App["PulseJiggler.App (WinUI 3)"]
        MW["MainWindow & Pages"]
        TrayView["Compact / Tray Surface"]
    end

    subgraph Win["PulseJiggler.Windows (Win32)"]
        WD["WindowsDesktop : IDesktopBridge"]
        WT["WindowsTray (NotifyIcon + Hotkey)"]
        AR["AppRuntime (Mutex + Startup + Crash Safe)"]
    end

    subgraph Core["PulseJiggler.Core (net8.0)"]
        SE["SessionEngine"]
        MP["MotionPath"]
        SP["SchedulePlanner"]
        SS["SettingsStore"]
        UC["UpdateChecker"]
    end

    MW --> SE
    MW --> SS
    MW --> UC
    TrayView --> WT
    WT --> MW
    SE --> WD
    SE --> MP
    SE --> SP
    MW --> AR
```

---

## 2. Session State Machine

Every transition passes through a synchronized `SessionEngine` state gate with a cancellation token and stop-barrier check so stale timer ticks or in-flight pointer segments can never leave an orphan power request or move the cursor after `Stop()`.

```mermaid
stateDiagram-v2
    [*] --> Stopped
    Stopped --> Running: "Start() / Active Schedule Window"
    Running --> Paused: "Pause(duration) / Break Window"
    Running --> HumanCooldown: "Physical Input (WH_MOUSE_LL / WH_KEYBOARD_LL)"
    HumanCooldown --> Running: "Cooldown Elapsed (No Physical Activity)"
    HumanCooldown --> WaitingMonitor: "Interactive Desktop Unavailable"
    Running --> WaitingMonitor: "Locked / No Cursor Bounds"
    WaitingMonitor --> Running: "Desktop & Monitor Bounds Restored"
    Paused --> Running: "Resume() / Pause Expired"
    Running --> Stopped: "Stop() / Session Duration Elapsed / Schedule End"
    Paused --> Stopped: "Stop() / Schedule End"
    HumanCooldown --> Stopped: "Stop()"
    WaitingMonitor --> Stopped: "Stop()"
```

---

## 3. Human Input Hand-Off Sequence

When **Move pointer** is enabled, PulseJiggler pairs closed-loop `SendInput` deltas with low-level hooks and timestamped suppression so synthetic motion never triggers a false human-activity pause, while physical mouse or keyboard input yields immediately.

```mermaid
sequenceDiagram
    participant Engine as SessionEngine
    participant Path as MotionPath
    participant Win as WindowsDesktop (Win32)
    participant User as Physical Mouse / Keyboard

    Engine->>Win: SetPowerState(keepSystem, keepDisplay)
    Engine->>Path: SampleClosedPath(pattern, amplitude, duration)
    loop Interpolated Sub-Steps
        Engine->>Win: Check Stop Barrier & Desktop Interactive
        Win-->>Engine: ScreenArea Bounds (Clamped 2px Safe Margin)
        Engine->>Win: SendPointerDelta(dx, dy) [tags LLMHF_INJECTED ignore]
        alt Physical User Activity Detected
            User->>Win: WH_MOUSE_LL / WH_KEYBOARD_LL Event
            Win-->>Engine: OnHumanActivity()
            Engine->>Engine: Transition -> HumanCooldown
        end
    end
```

---

## Technical Notes

- **Multi-Monitor Coordinate Safety (`ScreenArea.Clamp`):** Target waypoints are clamped inside `(Left + 2, Top + 2)` to `(Right - 2, Bottom - 2)` of the monitor currently hosting the pointer. When width or height is degenerate (`<= 4` px), `Clamp` falls back to `[Left, Right]` safely without inverting `Math.Clamp` bounds.
- **No Sensitive Input Logging:** `WH_KEYBOARD_LL` checks only `wmKey` (`WM_KEYDOWN` / `WM_SYSKEYDOWN`) and injected-event flags inside `WindowsDesktop.cs` to compute an idle timestamp. Virtual key codes, scan codes, and text are never stored, surfaced in UI, or written to disk.
- **Atomic Persistence (`SettingsStore`):** Saves write to a temporary file inside `%LOCALAPPDATA%\PulseJiggler`, validate JSON serialization, and swap into place cleanly, preserving `.bak` recovery if an interrupted write leaves malformed JSON.
- **Single-Instance & `--smoke-test` Isolation:** Production launches synchronize on `Local\PulseJiggler_SingleInstance_V5` via `AppRuntime.TryAcquireSingleInstance`. Smoke runs (`--smoke-test`) isolate settings and mutex names in temporary per-run paths so automated verification never mutates user preferences.
- **Clean Power Request Cleanup:** `WindowsDesktop.TryCleanup()` clears `PowerCreateRequest` locks (`PowerRequestExecutionRequired` and `PowerRequestDisplayRequired`) during orderly shutdown and unhandled exception teardown.
