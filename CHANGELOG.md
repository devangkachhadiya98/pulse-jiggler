# Changelog

All notable changes to PulseJiggler are documented in this file.

## [1.0.0] - 2026-12-01

### Added
- Native **WinUI 3 Desktop Studio** (`PulseJiggler.App`) with Light/Dark/System theme matching, compact controller window, and Windows notification tray integration.
- Deterministic `SessionEngine` (`PulseJiggler.Core`) supporting independent toggles for system sleep prevention, display keep-awake, and synthetic pointer movement.
- Closed-loop trajectory synthesis (`MicroNudge`, `Bezier`, `Circle`, `Lissajous`) with live non-intrusive canvas preview and multi-monitor coordinate clamping.
- Physical human-input hand-off (`WH_MOUSE_LL` and `WH_KEYBOARD_LL`) that yields immediately on user activity and resumes after configurable cooldown.
- Weekly recurring `SchedulePlanner` with Session windows, Break exclusions, overnight boundaries, and per-occurrence manual Stop suppression.
- Atomic `%LOCALAPPDATA%\PulseJiggler\settings.json` persistence with backup recovery and named user profiles.
- Opt-in read-only GitHub Releases `UpdateChecker` (disabled by default for offline privacy).
- Self-contained Windows x64 Inno Setup 6 installer (`PulseJiggler-Setup-1.0.0.exe`), portable ZIP archive, `SHA256SUMS.txt` verification, Linux Docker test container, and dual-OS GitHub Actions workflows.
