## Summary

Describe what changed and why.

## Verification

- [ ] `dotnet format whitespace PulseJiggler.sln --verify-no-changes`
- [ ] `dotnet test tests/PulseJiggler.Tests/PulseJiggler.Tests.csproj -c Release`
- [ ] `PulseJiggler.Smoke --power-cycle --cursor-recovery --tray-test`
- [ ] Self-contained `PulseJiggler.App.exe --smoke-test` (Windows x64)
- [ ] Verified changes do not log sensitive input, widen network scope, or regress offline defaults
