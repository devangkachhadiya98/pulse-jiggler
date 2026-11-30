using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace PulseJiggler.Windows;

/// <summary>Subclassed Win32 notification-area icon and global hotkey controller.</summary>
public sealed class WindowsTray : IDisposable
{
    private readonly nint hwnd;
    private readonly nint icon;
    private readonly Native.SubclassProc proc;
    private readonly Action show;
    private readonly Action toggle;
    private readonly Action exit;
    private readonly Action mini;
    private readonly uint taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
    private bool disposed;
    private string activeHotkey = "None";
    private Native.NotifyIcon data;

    public string ActiveHotkey => activeHotkey;
    public bool IsReady
    {
        get; private set;
    }
    public bool HotkeyRegistered
    {
        get; private set;
    }

    public WindowsTray(nint window, string iconPath, Action show, Action toggle, Action exit, Action mini)
    {
        hwnd = window;
        this.show = show;
        this.toggle = toggle;
        this.exit = exit;
        this.mini = mini;
        proc = WndProc;

        if (!Native.SetWindowSubclass(hwnd, proc, 42, 0))
        {
            throw new InvalidOperationException("Could not attach Windows tray controller");
        }

        icon = Native.LoadImage(0, iconPath, 1, 32, 32, 0x10);
        data = new Native.NotifyIcon
        {
            Size = (uint)Marshal.SizeOf<Native.NotifyIcon>(),
            Hwnd = hwnd,
            Id = 1,
            Flags = 7,
            Message = 0x8029,
            Icon = icon,
            Tip = "PulseJiggler · Stopped",
            Info = "",
            Title = ""
        };
        IsReady = icon != 0 && Native.Shell_NotifyIcon(0, ref data);
    }

    public void Update(string status)
    {
        string text = "PulseJiggler · " + status;
        data.Tip = text[..Math.Min(127, text.Length)];
        if (IsReady && !Native.Shell_NotifyIcon(1, ref data))
        {
            IsReady = false;
        }
    }

    public bool SetHotkey(string hotkey)
    {
        if (hotkey == activeHotkey)
        {
            return true;
        }

        string previous = activeHotkey;
        Native.UnregisterHotKey(hwnd, 50);

        bool Register(string key) =>
            key == "None" ||
            Native.RegisterHotKey(
                hwnd,
                50,
                0x4003,
                key.EndsWith("F8", StringComparison.Ordinal) ? 0x77u :
                key.EndsWith("F10", StringComparison.Ordinal) ? 0x79u : 0x78u);

        if (Register(hotkey))
        {
            activeHotkey = hotkey;
            HotkeyRegistered = hotkey != "None";
            return true;
        }

        HotkeyRegistered = previous != "None" && Register(previous);
        return false;
    }

    public void Restore()
    {
        show();
        Native.SetForegroundWindow(hwnd);
    }

    private nint WndProc(nint window, uint message, nuint wParam, nint lParam, nuint id, nuint extra)
    {
        if (taskbarCreated != 0 && message == taskbarCreated)
        {
            IsReady = icon != 0 && Native.Shell_NotifyIcon(0, ref data);
            return 0;
        }

        if (message == 0x312 && wParam == 50)
        {
            toggle();
            return 0;
        }

        if (message == 0x8029)
        {
            if ((long)lParam is 0x202 or 0x203)
            {
                Restore();
            }
            else if ((long)lParam == 0x205)
            {
                nint menu = Native.CreatePopupMenu();
                try
                {
                    Native.AppendMenu(menu, 0, 1, "Open PulseJiggler");
                    Native.AppendMenu(menu, 0, 2, "Start / Stop");
                    Native.AppendMenu(menu, 0, 3, "Compact window");
                    Native.AppendMenu(menu, 0x800, 0, null);
                    Native.AppendMenu(menu, 0, 4, "Exit completely");
                    Native.GetCursorPos(out var point);
                    Native.SetForegroundWindow(hwnd);
                    uint command = Native.TrackPopupMenuEx(menu, 0x102, point.X, point.Y, hwnd, 0);
                    Native.PostMessage(hwnd, 0, 0, 0);
                    switch (command)
                    {
                        case 1:
                            Restore();
                            break;
                        case 2:
                            toggle();
                            break;
                        case 3:
                            mini();
                            break;
                        case 4:
                            exit();
                            break;
                    }
                }
                finally
                {
                    Native.DestroyMenu(menu);
                }
            }

            return 0;
        }

        return Native.DefSubclassProc(window, message, wParam, lParam);
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        Native.UnregisterHotKey(hwnd, 50);
        Native.Shell_NotifyIcon(2, ref data);
        Native.RemoveWindowSubclass(hwnd, proc, 42);
        if (icon != 0)
        {
            Native.DestroyIcon(icon);
        }
    }
}

public static class StartupRegistration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "PulseJiggler";

    public static bool IsEnabled
    {
        get
        {
            string? exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe))
            {
                return false;
            }

            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) is string value &&
                   value.Contains(exe, StringComparison.OrdinalIgnoreCase);
        }
    }

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled && !string.IsNullOrEmpty(Environment.ProcessPath))
        {
            key.SetValue(ValueName, $"\"{Environment.ProcessPath}\" --minimized");
        }
        else
        {
            key.DeleteValue(ValueName, false);
        }
    }
}
