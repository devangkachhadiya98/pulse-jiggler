using System.ComponentModel;
using System.Runtime.InteropServices;
using PulseJiggler.Core;

namespace PulseJiggler.Windows;

/// <summary>
/// Native Win32 desktop adapter providing low-level human input observation,
/// tagged <c>SendInput</c> injection, monitor bounds resolution, and <c>PowerCreateRequest</c> power management.
/// </summary>
public sealed class WindowsDesktop : IDesktop, IDisposable
{
    private readonly Thread observer;
    private readonly ManualResetEventSlim ready = new();
    private readonly Native.HookProc mouseProc;
    private readonly Native.HookProc keyProc;
    private readonly HashSet<uint> held = [];
    private long lastHuman = Environment.TickCount64;
    private long serial;
    private long readSerial;
    private uint threadId;
    private nint mouseHook;
    private nint keyHook;
    private nint power;
    private bool systemPower;
    private bool displayPower;
    private bool disposed;
    private long sampledAt;
    private bool interactive = true;
    private bool fullscreen;
    private Native.Point lastCursor;

    public string? ObserverError
    {
        get; private set;
    }
    internal Func<PixelPoint?> CursorReader
    {
        get; init;
    } =
        () => Native.GetCursorPos(out var p) ? new PixelPoint(p.X, p.Y) : null;

    public WindowsDesktop()
    {
        var lastInput = new Native.LastInput { Size = (uint)Marshal.SizeOf<Native.LastInput>() };
        if (Native.GetLastInputInfo(ref lastInput))
        {
            lastHuman = Environment.TickCount64 - unchecked((uint)Environment.TickCount - lastInput.Time);
        }

        mouseProc = MouseCallback;
        keyProc = KeyCallback;
        observer = new Thread(Observe)
        {
            IsBackground = true,
            Name = "PulseJiggler input observer"
        };
        observer.Start();

        if (!ready.Wait(TimeSpan.FromSeconds(3)))
        {
            ObserverError = "Input observer did not initialize";
        }
    }

    private void Observe()
    {
        try
        {
            threadId = Native.GetCurrentThreadId();
            Native.PeekMessage(out _, 0, 0, 0, 0);
            nint module = Native.GetModuleHandle(null);
            mouseHook = Native.SetWindowsHookEx(14, mouseProc, module, 0);
            keyHook = Native.SetWindowsHookEx(13, keyProc, module, 0);
            if (mouseHook == 0 || keyHook == 0)
            {
                ObserverError = $"Input observation unavailable ({Marshal.GetLastWin32Error()})";
            }

            ready.Set();
            while (Native.GetMessage(out var message, 0, 0, 0) > 0)
            {
                Native.TranslateMessage(ref message);
                Native.DispatchMessage(ref message);
            }
        }
        catch (Exception ex)
        {
            ObserverError = ex.Message;
            ready.Set();
        }
        finally
        {
            if (mouseHook != 0)
            {
                Native.UnhookWindowsHookEx(mouseHook);
            }

            if (keyHook != 0)
            {
                Native.UnhookWindowsHookEx(keyHook);
            }
        }
    }

    private void MarkHuman()
    {
        Interlocked.Exchange(ref lastHuman, Environment.TickCount64);
        Interlocked.Increment(ref serial);
    }

    private nint MouseCallback(int code, nuint wParam, nint ptr)
    {
        if (code >= 0 && Marshal.PtrToStructure<Native.MouseHook>(ptr).Extra != Native.InputTag)
        {
            MarkHuman();
        }

        return Native.CallNextHookEx(0, code, wParam, ptr);
    }

    private nint KeyCallback(int code, nuint wParam, nint ptr)
    {
        if (code >= 0)
        {
            var data = Marshal.PtrToStructure<Native.KeyHook>(ptr);
            if (data.Extra != Native.InputTag)
            {
                lock (held)
                {
                    if (wParam is 0x100 or 0x104)
                    {
                        held.Add(data.Vk);
                    }
                    else if (wParam is 0x101 or 0x105)
                    {
                        held.Remove(data.Vk);
                    }
                }

                MarkHuman();
            }
        }

        return Native.CallNextHookEx(0, code, wParam, ptr);
    }

    public DesktopState ReadState(BoundaryMode boundary)
    {
        if (CursorReader() is not { } cursor)
        {
            // Transient cursor-read unavailability (e.g., UAC/desktop switch) pauses safely.
            sampledAt = 0;
            return new DesktopState(
                new PixelPoint(lastCursor.X, lastCursor.Y),
                Bounds(lastCursor, boundary),
                TimeSpan.Zero,
                Interlocked.Read(ref serial),
                Interactive: false);
        }

        var point = lastCursor = new Native.Point { X = cursor.X, Y = cursor.Y };
        var bounds = Bounds(point, boundary);

        if (Environment.TickCount64 - sampledAt > 200)
        {
            sampledAt = Environment.TickCount64;
            nint desktopHandle = Native.OpenInputDesktop(0, false, 0x100);
            interactive = desktopHandle != 0 && Native.SwitchDesktop(desktopHandle);
            if (desktopHandle != 0)
            {
                Native.CloseDesktop(desktopHandle);
            }

            nint hwnd = Native.GetForegroundWindow();
            fullscreen = false;
            if (hwnd != 0 &&
                hwnd != Native.GetShellWindow() &&
                hwnd != Native.GetDesktopWindow() &&
                Native.GetWindowRect(hwnd, out var rect))
            {
                var mi = new Native.MonitorInfo { Size = (uint)Marshal.SizeOf<Native.MonitorInfo>() };
                var center = new Native.Point
                {
                    X = (rect.Left + rect.Right) / 2,
                    Y = (rect.Top + rect.Bottom) / 2
                };
                if (Native.GetMonitorInfo(Native.MonitorFromPoint(center, 2), ref mi))
                {
                    fullscreen = rect.Left <= mi.Monitor.Left &&
                                 rect.Top <= mi.Monitor.Top &&
                                 rect.Right >= mi.Monitor.Right &&
                                 rect.Bottom >= mi.Monitor.Bottom;
                }
            }
        }

        bool inputHeld;
        lock (held)
        {
            held.RemoveWhere(k => (Native.GetAsyncKeyState((int)k) & 0x8000) == 0);
            inputHeld = held.Count > 0;
        }

        for (int key = 1; key < 255 && !inputHeld; key++)
        {
            inputHeld = (Native.GetAsyncKeyState(key) & 0x8000) != 0;
        }

        readSerial = Interlocked.Read(ref serial);
        bool onBattery = false;
        int percent = 100;
        if (Native.GetSystemPowerStatus(out var status))
        {
            onBattery = status.AC == 0;
            percent = status.Percent <= 100 ? status.Percent : -1;
        }

        return new DesktopState(
            new PixelPoint(point.X, point.Y),
            bounds,
            TimeSpan.FromMilliseconds(Math.Max(0, Environment.TickCount64 - Interlocked.Read(ref lastHuman))),
            readSerial,
            inputHeld,
            interactive && ObserverError == null,
            fullscreen,
            onBattery,
            percent);
    }

    private static ScreenArea Bounds(Native.Point point, BoundaryMode mode)
    {
        if (mode == BoundaryMode.CurrentMonitor)
        {
            var info = new Native.MonitorInfo { Size = (uint)Marshal.SizeOf<Native.MonitorInfo>() };
            if (Native.GetMonitorInfo(Native.MonitorFromPoint(point, 2), ref info) &&
                info.Monitor.Right > info.Monitor.Left + 4 &&
                info.Monitor.Bottom > info.Monitor.Top + 4)
            {
                return new ScreenArea(
                    info.Monitor.Left + 2,
                    info.Monitor.Top + 2,
                    info.Monitor.Right - 2,
                    info.Monitor.Bottom - 2);
            }
        }

        int x = Native.GetSystemMetrics(76);
        int y = Native.GetSystemMetrics(77);
        int width = Math.Max(1, Native.GetSystemMetrics(78));
        int height = Math.Max(1, Native.GetSystemMetrics(79));
        return new ScreenArea(x, y, x + width, y + height);
    }

    public void Move(PixelPoint point)
    {
        if (Interlocked.Read(ref serial) != readSerial)
        {
            return;
        }

        var area = Bounds(default, BoundaryMode.EntireDesktop);
        var input = new Native.Input
        {
            Type = 0,
            Data = new Native.InputUnion
            {
                Mouse = new Native.MouseInput
                {
                    X = (int)Math.Round((point.X - area.Left) * 65535.0 / Math.Max(1, area.Right - area.Left - 1)),
                    Y = (int)Math.Round((point.Y - area.Top) * 65535.0 / Math.Max(1, area.Bottom - area.Top - 1)),
                    Flags = 0x8001 | 0x4000,
                    Extra = Native.InputTag
                }
            }
        };
        Send([input]);
    }

    public void Tap(KeyPulse key)
    {
        if (key == KeyPulse.None || Interlocked.Read(ref serial) != readSerial)
        {
            return;
        }

        ushort vk = (ushort)(key == KeyPulse.F15 ? 0x7E : 0x7F);
        if ((Native.GetAsyncKeyState(vk) & 0x8000) != 0)
        {
            return;
        }

        Send([
            new Native.Input
            {
                Type = 1,
                Data = new Native.InputUnion
                {
                    Keyboard = new Native.KeyboardInput { Vk = vk, Extra = Native.InputTag }
                }
            },
            new Native.Input
            {
                Type = 1,
                Data = new Native.InputUnion
                {
                    Keyboard = new Native.KeyboardInput { Vk = vk, Flags = 2, Extra = Native.InputTag }
                }
            }
        ]);
    }

    private static void Send(Native.Input[] inputs)
    {
        if (Native.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Native.Input>()) != inputs.Length)
        {
            throw new Win32Exception(
                Marshal.GetLastWin32Error(),
                "Windows could not deliver input; the foreground application may have higher privileges");
        }
    }

    public void SetPower(bool system, bool display)
    {
        if (systemPower == system && displayPower == display)
        {
            return;
        }

        if (power == 0)
        {
            nint reason = Marshal.StringToHGlobalUni("PulseJiggler: user-started awake session");
            try
            {
                var context = new Native.ReasonContext { Version = 0, Flags = 1, Reason = reason };
                power = Native.PowerCreateRequest(ref context);
                if (power == 0 || power == -1)
                {
                    power = 0;
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "Cannot create Windows power request");
                }
            }
            finally
            {
                Marshal.FreeHGlobal(reason);
            }
        }

        ChangePower(1, ref systemPower, system);
        ChangePower(0, ref displayPower, display);
    }

    private void ChangePower(int type, ref bool current, bool desired)
    {
        if (current == desired)
        {
            return;
        }

        bool ok = desired ? Native.PowerSetRequest(power, type) : Native.PowerClearRequest(power, type);
        if (!ok)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Windows power request failed");
        }

        current = desired;
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        try
        {
            SetPower(false, false);
        }
        finally
        {
            if (power != 0)
            {
                Native.CloseHandle(power);
                power = 0;
            }

            if (threadId != 0)
            {
                Native.PostThreadMessage(threadId, 0x12, 0, 0);
            }

            observer.Join(2000);
            ready.Dispose();
        }
    }

    public static int NativeInputSize => Marshal.SizeOf<Native.Input>();
    public static int NativeReasonContextSize => Marshal.SizeOf<Native.ReasonContext>();
}
