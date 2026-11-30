namespace PulseJiggler.Core;

public enum EngineState
{
    Stopped,
    Waiting,
    Moving,
    Paused,
    Error
}

public enum MotionPattern
{
    Bezier,
    Circle,
    FigureEight,
    Spiral,
    Diamond,
    Wave,
    RandomWalk,
    Jump,
    Micro
}

public enum BoundaryMode
{
    CurrentMonitor,
    EntireDesktop
}

public enum KeyPulse
{
    None,
    F15,
    F16
}

public readonly record struct PixelPoint(int X, int Y);

/// <summary>Screen coordinate bounds with safe clamping for multi-monitor or transient desktop geometry.</summary>
public readonly record struct ScreenArea(int Left, int Top, int Right, int Bottom)
{
    public PixelPoint Clamp(PixelPoint point)
    {
        int maxX = Math.Max(Left, Right - 1);
        int maxY = Math.Max(Top, Bottom - 1);
        return new PixelPoint(
            Math.Clamp(point.X, Left, maxX),
            Math.Clamp(point.Y, Top, maxY));
    }
}

public sealed record DesktopState(
    PixelPoint Cursor,
    ScreenArea Bounds,
    TimeSpan HumanIdle,
    long InputSerial = 0,
    bool InputHeld = false,
    bool Interactive = true,
    bool Fullscreen = false,
    bool OnBattery = false,
    int BatteryPercent = 100);

/// <summary>Hardware/OS abstraction enabling deterministic headless testing of <see cref="SessionEngine"/>.</summary>
public interface IDesktop
{
    DesktopState ReadState(BoundaryMode boundary);
    void Move(PixelPoint point);
    void Tap(KeyPulse key);
    void SetPower(bool keepAwake, bool keepDisplayOn);
}

public sealed record SessionOptions
{
    public bool MovePointer { get; init; } = false;
    public bool KeepAwake { get; init; } = true;
    public bool KeepDisplayOn { get; init; } = false;
    public MotionPattern Pattern { get; init; } = MotionPattern.Bezier;
    public BoundaryMode Boundary { get; init; } = BoundaryMode.CurrentMonitor;
    public KeyPulse KeyboardPulse { get; init; } = KeyPulse.None;
    public double IntervalSeconds { get; init; } = 15;
    public double MotionSeconds { get; init; } = 1.2;
    public int Distance { get; init; } = 40;
    public int JitterPercent { get; init; } = 10;
    public int IdleSeconds { get; init; } = 3;
    public int DurationMinutes { get; init; } = 30;
    public bool PauseFullscreen { get; init; } = true;
    public bool BatteryGuard { get; init; } = true;
    public int MinimumBattery { get; init; } = 20;
}

public sealed record EngineSnapshot(
    EngineState State = EngineState.Stopped,
    string Message = "Ready when you are",
    int Pulses = 0,
    double NextSeconds = 0,
    double RemainingSeconds = 0,
    bool PowerActive = false,
    bool DisplayActive = false);
