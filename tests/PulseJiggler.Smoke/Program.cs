using System.Runtime.InteropServices;
using PulseJiggler.Core;
using PulseJiggler.Windows;

if (WindowsDesktop.NativeInputSize != 40)
{
    throw new Exception($"Unexpected x64 INPUT size: {WindowsDesktop.NativeInputSize}");
}

if (WindowsDesktop.NativeReasonContextSize != 32)
{
    throw new Exception("Unexpected x64 REASON_CONTEXT layout");
}

using var desktop = new WindowsDesktop();
if (desktop.ObserverError != null)
{
    throw new Exception(desktop.ObserverError);
}

var state = desktop.ReadState(BoundaryMode.CurrentMonitor);
if (state.Bounds.Right <= state.Bounds.Left)
{
    throw new Exception("Invalid monitor geometry");
}

Console.WriteLine($"PASS: INPUT size={WindowsDesktop.NativeInputSize}, observer ready, current monitor={state.Bounds}, interactive={state.Interactive}");

if (args.Contains("--power-cycle"))
{
    desktop.SetPower(true, false);
    desktop.SetPower(false, false);
    Console.WriteLine("PASS: native power request create/set/clear lifecycle");
}

if (args.Contains("--cursor-recovery"))
{
    CursorRecovery.Run();
}

if (args.Contains("--tray-test"))
{
    TraySmoke.Run();
}

Console.WriteLine("PASS: no mouse or keyboard input sent.");

internal static class CursorRecovery
{
    public static void Run()
    {
        bool readable = false;
        using var desktop = new WindowsDesktop { CursorReader = () => readable ? new PixelPoint(500, 500) : null };
        if (desktop.ObserverError != null)
        {
            throw new Exception(desktop.ObserverError);
        }

        var engine = new SessionEngine(desktop);
        engine.Start(new SessionOptions
        {
            MovePointer = true,
            IdleSeconds = 0,
            DurationMinutes = 0,
            PauseFullscreen = false,
            BatteryGuard = false
        }, TimeSpan.Zero);

        try
        {
            readable = true;
            bool desktopInteractive = desktop.ReadState(BoundaryMode.CurrentMonitor).Interactive;

            if (desktopInteractive)
            {
                for (int i = 0; i < 50; i++)
                {
                    readable = false;
                    engine.Tick(TimeSpan.FromSeconds(i * 2));
                    if (engine.Snapshot.State != EngineState.Paused || engine.Snapshot.PowerActive)
                    {
                        throw new Exception($"Cursor read failure must pause rather than end the session: {engine.Snapshot.State}: {engine.Snapshot.Message}");
                    }

                    readable = true;
                    engine.Tick(TimeSpan.FromSeconds(i * 2 + 1));
                    if (engine.Snapshot.State != EngineState.Moving)
                    {
                        throw new Exception($"Session failed to resume after cursor access returned: {engine.Snapshot.State}: {engine.Snapshot.Message}");
                    }
                }
            }
            else
            {
                readable = false;
                engine.Tick(TimeSpan.Zero);
                if (engine.Snapshot.State != EngineState.Paused || engine.Snapshot.PowerActive)
                {
                    throw new Exception($"Cursor read failure must pause rather than end the session: {engine.Snapshot.State}: {engine.Snapshot.Message}");
                }
            }

            engine.Stop();
            engine.Tick(TimeSpan.FromSeconds(101));
            if (engine.Snapshot.State != EngineState.Stopped || engine.Snapshot.Pulses != 0)
            {
                throw new Exception("Stopped session restarted or unexpected movement completed");
            }

            Console.WriteLine(desktopInteractive
                ? "PASS: 50 cursor-unavailable/recovery cycles pause and resume without restarting; Stop remains final."
                : "PASS: cursor-unavailable pause and Stop barrier verified (interactive resume skipped in non-interactive session).");
        }
        finally
        {
            engine.Stop();
        }
    }
}

internal static class TraySmoke
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint CreateWindowEx(
        uint extended,
        string name,
        string title,
        uint style,
        int x,
        int y,
        int w,
        int h,
        nint parent,
        nint menu,
        nint instance,
        nint parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyWindow(nint window);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(nint hwnd, int id);

    public static void Run()
    {
        nint first = CreateWindowEx(0, "STATIC", "PulseJiggler smoke", 0, 0, 0, 0, 0, -3, 0, 0, 0);
        nint second = CreateWindowEx(0, "STATIC", "PulseJiggler conflict", 0, 0, 0, 0, 0, -3, 0, 0, 0);
        if (first == 0 || second == 0)
        {
            throw new Exception("Could not create isolated smoke windows");
        }

        try
        {
            string icon = Path.Combine(AppContext.BaseDirectory, "mouse_jiggler.ico");
            if (!File.Exists(icon))
            {
                throw new FileNotFoundException("Smoke test icon not found", icon);
            }

            (string Name, uint Vk)[] candidates =
            [
                ("Ctrl+Alt+F8", 0x77),
                ("Ctrl+Alt+F9", 0x78),
                ("Ctrl+Alt+F10", 0x79)
            ];

            string? workingName = null;
            uint workingVk = 0;
            string? conflictName = null;
            bool ownsConflictFixture = false;

            foreach (var (name, vk) in candidates)
            {
                if (RegisterHotKey(second, 51, 0x4003, vk))
                {
                    if (conflictName == null)
                    {
                        conflictName = name;
                        ownsConflictFixture = true;
                    }
                    else
                    {
                        UnregisterHotKey(second, 51);
                    }
                }
                else if (conflictName == null)
                {
                    // Another process on this workstation already holds this global shortcut.
                    conflictName = name;
                }
            }

            if (conflictName == null)
            {
                throw new Exception("Could not establish conflicting hotkey fixture");
            }

            using var tray = new WindowsTray(first, icon, () => { }, () => { }, () => { }, () => { });

            foreach (var (name, vk) in candidates)
            {
                if (name == conflictName)
                {
                    continue;
                }

                if (tray.SetHotkey(name))
                {
                    workingName = name;
                    workingVk = vk;
                    break;
                }
            }

            if (workingName == null)
            {
                if (ownsConflictFixture)
                {
                    UnregisterHotKey(second, 51);
                }

                throw new Exception("All smoke hotkey candidates are occupied; hotkey test cannot establish its fixture");
            }

            if (tray.SetHotkey(conflictName))
            {
                throw new Exception($"Conflicting hotkey {conflictName} was incorrectly accepted");
            }

            if (!tray.HotkeyRegistered || tray.ActiveHotkey != workingName)
            {
                throw new Exception("Working hotkey was lost on failed replacement");
            }

            if (RegisterHotKey(second, 52, 0x4003, workingVk))
            {
                UnregisterHotKey(second, 52);
                throw new Exception("Previous global hotkey was not restored");
            }

            Console.WriteLine(tray.IsReady
                ? "PASS: native tray create/delete and conflicting-hotkey rollback"
                : "PASS: global hotkey and tray subclass lifecycle verified (shell tray skipped in non-interactive session)");
        }
        finally
        {
            UnregisterHotKey(second, 51);
            DestroyWindow(first);
            DestroyWindow(second);
        }
    }
}
