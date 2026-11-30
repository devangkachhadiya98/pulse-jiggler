# Contributing

Thank you for your interest in contributing to **PulseJiggler**.

---

## Development Guidelines

1. **Maintain Architecture Boundaries:**
   - Keep `PulseJiggler.Core` pure `net8.0` with zero Win32 P/Invoke or WinUI dependencies so Linux CI and Docker verification remain fast and portable.
   - Confine Win32 API calls (`SendInput`, `PowerCreateRequest`, hooks, tray, registry) strictly inside `PulseJiggler.Windows`.
2. **Treat Warnings as Errors:** All projects enforce `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` and `.editorconfig` rules.
3. **Preserve Privacy & Offline Defaults:** Never add telemetry, background network calls enabled by default, or keystroke/input logging.
4. **Add Tests for Behavioral Changes:**
   - Add deterministic xUnit tests in `tests/PulseJiggler.Tests/` using `IDesktopBridge` fakes and fixed clocks (`DateTimeOffset`).
   - If modifying Win32 power, tray, hotkey, or hook logic, run `PulseJiggler.Smoke`.

---

## Verification Checklist Before Opening a PR

```powershell
# Verify formatting
dotnet format whitespace .\PulseJiggler.sln --verify-no-changes

# Clean Release build (x64 & Any CPU)
dotnet build .\PulseJiggler.sln -c Release

# Unit tests
dotnet test .\tests\PulseJiggler.Tests\PulseJiggler.Tests.csproj -c Release --no-build

# Win32 smoke verification
dotnet run --project .\tests\PulseJiggler.Smoke\PulseJiggler.Smoke.csproj -c Release --no-build -- --power-cycle --cursor-recovery --tray-test
```
