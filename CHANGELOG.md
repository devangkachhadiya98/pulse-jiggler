# Changelog

All notable changes to PulseJiggler are documented in this file.

## [1.0.0] - 2026-12-01

### Added
- Native **WinUI 3 Desktop Studio** (`PulseJiggler.App`) with Light/Dark/System theme matching, always-on-top compact controller window, and Windows notification tray integration.
- Deterministic `SessionEngine` (`PulseJiggler.Core`) supporting independent toggles for `PowerRequestSystemRequired` / `PowerRequestDisplayRequired` sleep prevention and synthetic pointer movement.
- Nine closed-loop pointer trajectories (`Bezier`, `Circle`, `FigureEight`, `Spiral`, `Diamond`, `Wave`, `RandomWalk`, `Jump`, and `Micro`) with live non-intrusive canvas preview and multi-monitor coordinate clamping.
- Physical human-input hand-off (`WH_MOUSE_LL` and `WH_KEYBOARD_LL` with `Native.InputTag` filtering) that yields immediately on user activity and resumes after configurable cooldown.
- Weekly recurring `SchedulePlanner` with Session windows, Break exclusions, overnight boundaries, and per-occurrence manual Stop suppression.
- Atomic `%LOCALAPPDATA%\PulseJiggler\settings.json` persistence with backup recovery and named user profiles.
- Opt-in read-only GitHub Releases `UpdateChecker` (disabled by default for offline privacy).
- Self-contained Windows x64 Inno Setup 6 installer (`PulseJiggler-Setup-1.0.0.exe`), portable ZIP archive, `SHA256SUMS.txt` verification, Linux Docker test container, and dual-OS GitHub Actions workflows.
