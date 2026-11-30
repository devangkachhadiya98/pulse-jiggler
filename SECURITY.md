# Security Policy

## Local-First Security Posture

PulseJiggler is designed as a single-user Windows desktop utility with zero background network requirements:

- **Offline by Default:** Automated update checks are disabled (`CheckForUpdatesOnStartup = false`). Network I/O only occurs when a user explicitly enables startup checks or triggers **Check for updates now** in **Settings -> Updates**.
- **HTTPS-Only Release Queries:** `UpdateChecker` queries the read-only GitHub Releases API exclusively over HTTPS with a bounded timeout (`TimeSpan.FromSeconds(10)`), validates semantic versions, and rejects non-HTTPS download or release page URLs. No telemetry, analytics, or silent binary self-updaters exist.
- **No Keystroke or Input Content Capture:** Although `WindowsDesktop` installs a low-level input hook (`WH_MOUSE_LL` / `WH_KEYBOARD_LL`) solely to detect physical idle-reset events and yield immediately to the user, key codes, characters, mouse coordinates outside active clamp math, window titles, and clipboard contents are never recorded or exported.
- **Minimal File Footprint:** All runtime state resides under `%LOCALAPPDATA%\PulseJiggler` (`settings.json` and optional manually exported diagnostic logs). Registry changes are confined to `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` only when launch-at-startup is explicitly enabled.

---

## Supported Versions

| Version | Supported |
| :--- | :--- |
| `1.0.x` | Yes |

---

## Reporting a Vulnerability

If you discover a security issue, unsafe OS privilege handling, or data-exposure risk:

1. **Do not open a public issue with exploit details.**
2. Contact the maintainer privately via GitHub Security Advisories (**Security -> Advisories -> Report a vulnerability**) on this repository.
3. Include the affected component (`PulseJiggler.Core`, `PulseJiggler.Windows`, `PulseJiggler.App`, or `installer/PulseJiggler.iss`), PulseJiggler version, Windows build, and minimal reproduction steps.

You can expect an initial acknowledgement within 7 days and a coordinated fix plan once the issue is reproduced.
