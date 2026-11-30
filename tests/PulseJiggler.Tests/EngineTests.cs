using PulseJiggler.Core;
using Xunit;

namespace PulseJiggler.Tests;

public sealed class FakeDesktop : IDesktop
{
    public DesktopState State = new(new PixelPoint(100, 100), new ScreenArea(-1920, -1080, 1920, 1080), TimeSpan.FromHours(1));
    public List<PixelPoint> Moves { get; } = [];
    public List<KeyPulse> Keys { get; } = [];
    public (bool System, bool Display) Power;
    public bool FailMove;

    public DesktopState ReadState(BoundaryMode boundary) => State;

    public void Move(PixelPoint p)
    {
        if (FailMove)
        {
            throw new InvalidOperationException("Input failed");
        }

        Moves.Add(p);
        State = State with
        {
            Cursor = p
        };
    }

    public void Tap(KeyPulse key) => Keys.Add(key);

    public void SetPower(bool system, bool display) => Power = (system, display);
}

public class EngineTests
{
    private static readonly SessionOptions Motion = new()
    {
        MovePointer = true,
        IntervalSeconds = 0,
        MotionSeconds = 1,
        IdleSeconds = 3,
        KeyboardPulse = KeyPulse.F15
    };

    [Fact]
    public void Start_DoesNotMoveUntilTick()
    {
        var desktop = new FakeDesktop();
        var engine = new SessionEngine(desktop);
        engine.Start(Motion, TimeSpan.Zero);

        Assert.Equal(EngineState.Waiting, engine.Snapshot.State);
        Assert.Empty(desktop.Moves);
    }

    [Fact]
    public void Stop_ActsAsAbsoluteWriteBarrier()
    {
        var desktop = new FakeDesktop();
        var engine = new SessionEngine(desktop);
        engine.Start(Motion, TimeSpan.Zero);
        engine.Tick(TimeSpan.Zero);
        engine.Tick(TimeSpan.FromMilliseconds(200));
        Assert.NotEmpty(desktop.Moves);

        engine.Stop();
        int count = desktop.Moves.Count;
        engine.Tick(TimeSpan.FromSeconds(100));

        Assert.Equal(count, desktop.Moves.Count);
        Assert.Empty(desktop.Keys);
        Assert.Equal((false, false), desktop.Power);
        Assert.Equal(EngineState.Stopped, engine.Snapshot.State);
    }

    [Fact]
    public void HumanHandoff_DoesNotSnapBackOrSendAbortedKey()
    {
        var desktop = new FakeDesktop();
        var engine = new SessionEngine(desktop);
        engine.Start(Motion, TimeSpan.Zero);
        engine.Tick(TimeSpan.Zero);
        engine.Tick(TimeSpan.FromMilliseconds(200));
        int count = desktop.Moves.Count;

        desktop.State = desktop.State with
        {
            Cursor = new PixelPoint(600, 700),
            InputSerial = 1,
            HumanIdle = TimeSpan.Zero
        };
        engine.Tick(TimeSpan.FromMilliseconds(300));
        engine.Tick(TimeSpan.FromSeconds(1));

        Assert.Equal(count, desktop.Moves.Count);
        Assert.Empty(desktop.Keys);
        Assert.Equal(new PixelPoint(600, 700), desktop.State.Cursor);
        Assert.Equal(EngineState.Paused, engine.Snapshot.State);
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void Guards_BlockInitialMovementAndReleasePower(bool fullscreen, bool battery, bool locked)
    {
        var desktop = new FakeDesktop();
        desktop.State = desktop.State with
        {
            Fullscreen = fullscreen,
            OnBattery = battery,
            BatteryPercent = 10,
            Interactive = !locked
        };
        var engine = new SessionEngine(desktop);
        engine.Start(Motion, TimeSpan.Zero);
        engine.Tick(TimeSpan.Zero);
        engine.Tick(TimeSpan.FromSeconds(1));

        Assert.Empty(desktop.Moves);
        Assert.Equal(EngineState.Paused, engine.Snapshot.State);
        Assert.Equal((false, false), desktop.Power);
    }

    [Fact]
    public void ExternalBreak_PausesPowerAndMotion()
    {
        var desktop = new FakeDesktop();
        var engine = new SessionEngine(desktop);
        engine.Start(Motion, TimeSpan.Zero);
        engine.Tick(TimeSpan.Zero, ["Scheduled break"]);

        Assert.Empty(desktop.Moves);
        Assert.Equal((false, false), desktop.Power);
        Assert.Contains("Scheduled break", engine.Snapshot.Message);
    }

    [Fact]
    public void SimultaneousPauseReasons_RemainAccurateAsOneClears()
    {
        var desktop = new FakeDesktop();
        desktop.State = desktop.State with
        {
            Fullscreen = true,
            OnBattery = true,
            BatteryPercent = 5
        };
        var engine = new SessionEngine(desktop);
        engine.Start(Motion, TimeSpan.Zero);
        engine.Tick(TimeSpan.Zero);

        Assert.Contains("Fullscreen", engine.Snapshot.Message);
        Assert.Contains("battery", engine.Snapshot.Message);

        desktop.State = desktop.State with
        {
            Fullscreen = false
        };
        engine.Tick(TimeSpan.FromSeconds(1));

        Assert.Equal(EngineState.Paused, engine.Snapshot.State);
        Assert.Contains("battery", engine.Snapshot.Message);
    }

    [Fact]
    public void HeldInput_PreventsMovementEvenWhenIdleWaitIsZero()
    {
        var desktop = new FakeDesktop();
        desktop.State = desktop.State with
        {
            InputHeld = true
        };
        var engine = new SessionEngine(desktop);
        engine.Start(Motion with
        {
            IdleSeconds = 0
        }, TimeSpan.Zero);
        engine.Tick(TimeSpan.FromSeconds(1));

        Assert.Empty(desktop.Moves);
        Assert.Equal(EngineState.Paused, engine.Snapshot.State);
    }

    [Fact]
    public void DurationExpiry_StopsSessionAndReleasesPower()
    {
        var desktop = new FakeDesktop();
        var engine = new SessionEngine(desktop);
        engine.Start(new SessionOptions { DurationMinutes = 1 }, TimeSpan.Zero);
        engine.Tick(TimeSpan.Zero);
        Assert.True(desktop.Power.System);

        engine.Tick(TimeSpan.FromSeconds(60));
        Assert.Equal(EngineState.Stopped, engine.Snapshot.State);
        Assert.Equal((false, false), desktop.Power);
    }

    [Fact]
    public void NativeFailure_TransitionsToErrorAndReleasesPower()
    {
        var desktop = new FakeDesktop { FailMove = true };
        var engine = new SessionEngine(desktop);
        engine.Start(Motion, TimeSpan.Zero);
        engine.Tick(TimeSpan.Zero);
        engine.Tick(TimeSpan.FromMilliseconds(100));

        Assert.Equal(EngineState.Error, engine.Snapshot.State);
        Assert.Contains("Input failed", engine.Snapshot.Message);
        Assert.Equal((false, false), desktop.Power);
    }

    [Fact]
    public void CompletedMotion_ReturnsToOriginThenSendsOptInKey()
    {
        var desktop = new FakeDesktop();
        var engine = new SessionEngine(desktop);
        engine.Start(Motion, TimeSpan.Zero);
        engine.Tick(TimeSpan.Zero);
        engine.Tick(TimeSpan.FromMilliseconds(400));
        engine.Tick(TimeSpan.FromSeconds(1));

        Assert.Equal(new PixelPoint(100, 100), desktop.State.Cursor);
        Assert.Equal([KeyPulse.F15], desktop.Keys);
        Assert.Equal(1, engine.Snapshot.Pulses);
    }

    [Fact]
    public void DefaultMode_KeepsAwakeWithoutInjectingInput()
    {
        var desktop = new FakeDesktop();
        var engine = new SessionEngine(desktop);
        engine.Start(new SessionOptions(), TimeSpan.Zero);
        engine.Tick(TimeSpan.Zero);
        engine.Tick(TimeSpan.FromSeconds(5));

        Assert.True(desktop.Power.System);
        Assert.Empty(desktop.Moves);
        Assert.Empty(desktop.Keys);
    }

    [Fact]
    public void LiveUpdate_IntervalChangesCountdownWithoutResettingSession()
    {
        var desktop = new FakeDesktop();
        var engine = new SessionEngine(desktop);
        var initial = Motion with
        {
            IntervalSeconds = 30,
            JitterPercent = 0,
            DurationMinutes = 1
        };
        engine.Start(initial, TimeSpan.Zero);
        engine.Tick(TimeSpan.Zero);
        engine.Tick(TimeSpan.FromSeconds(1));

        engine.UpdateOptions(initial with
        {
            IntervalSeconds = 2
        }, TimeSpan.FromSeconds(2));
        engine.Tick(TimeSpan.FromSeconds(3));

        Assert.Equal(EngineState.Waiting, engine.Snapshot.State);
        Assert.Equal(1, engine.Snapshot.Pulses);
        Assert.Equal(57, engine.Snapshot.RemainingSeconds);
        Assert.Equal(1, engine.Snapshot.NextSeconds);

        engine.Tick(TimeSpan.FromSeconds(4));
        Assert.Equal(EngineState.Moving, engine.Snapshot.State);
    }

    [Fact]
    public void LiveUpdate_WhilePausedPreservesPausedState()
    {
        var desktop = new FakeDesktop();
        desktop.State = desktop.State with
        {
            Fullscreen = true
        };
        var engine = new SessionEngine(desktop);
        engine.Start(Motion, TimeSpan.Zero);
        engine.Tick(TimeSpan.Zero);
        Assert.Equal(EngineState.Paused, engine.Snapshot.State);

        engine.UpdateOptions(Motion with
        {
            Distance = 80
        }, TimeSpan.FromSeconds(1));
        Assert.Equal(EngineState.Paused, engine.Snapshot.State);
        Assert.Contains("Fullscreen", engine.Snapshot.Message);
    }

    [Fact]
    public void LiveUpdate_PatternChangeAbortsOldPathCleanly()
    {
        var desktop = new FakeDesktop();
        var engine = new SessionEngine(desktop);
        engine.Start(Motion, TimeSpan.Zero);
        engine.Tick(TimeSpan.Zero);
        engine.Tick(TimeSpan.FromMilliseconds(300));
        var position = desktop.State.Cursor;
        int count = desktop.Moves.Count;

        engine.UpdateOptions(Motion with
        {
            Pattern = MotionPattern.Circle,
            Distance = 100
        }, TimeSpan.FromMilliseconds(300));
        Assert.Equal(position, desktop.State.Cursor);
        Assert.Equal(count, desktop.Moves.Count);
        Assert.Empty(desktop.Keys);

        engine.Tick(TimeSpan.FromMilliseconds(400));
        engine.Tick(TimeSpan.FromMilliseconds(650));
        Assert.Equal(new PixelPoint(position.X + 80, position.Y + 39), desktop.State.Cursor);
    }

    [Fact]
    public void UpdatingStoppedOptions_NeverStartsMotion()
    {
        var desktop = new FakeDesktop();
        var engine = new SessionEngine(desktop);
        engine.UpdateOptions(Motion, TimeSpan.Zero);
        engine.Tick(TimeSpan.FromSeconds(5));

        Assert.Equal(EngineState.Stopped, engine.Snapshot.State);
        Assert.Empty(desktop.Moves);
    }

    [Fact]
    public void RejectsSessionWithoutAnyActiveBehavior()
    {
        var engine = new SessionEngine(new FakeDesktop());
        Assert.Throws<ArgumentException>(() =>
            engine.Start(new SessionOptions { KeepAwake = false, KeepDisplayOn = false, MovePointer = false }, TimeSpan.Zero));
    }

    [Fact]
    public async Task ConcurrentStop_WaitsForInFlightMoveThenBlocksFurtherWrites()
    {
        var desktop = new BlockingDesktop();
        var engine = new SessionEngine(desktop);
        engine.Start(Motion, TimeSpan.Zero);
        engine.Tick(TimeSpan.Zero);

        var tick = Task.Run(() => engine.Tick(TimeSpan.FromMilliseconds(300)));
        Assert.True(desktop.Entered.Wait(TimeSpan.FromSeconds(3)));

        var stopTask = Task.Run(() => engine.Stop());
        await Task.Delay(50);
        Assert.False(stopTask.IsCompleted);

        desktop.Release.Set();
        await Task.WhenAll(tick, stopTask).WaitAsync(TimeSpan.FromSeconds(3));

        int writes = desktop.Writes;
        engine.Tick(TimeSpan.FromSeconds(5));
        Assert.Equal(writes, desktop.Writes);
        Assert.Equal(EngineState.Stopped, engine.Snapshot.State);
    }

    private sealed class BlockingDesktop : IDesktop
    {
        public ManualResetEventSlim Entered { get; } = new();
        public ManualResetEventSlim Release { get; } = new();
        public int Writes;

        public DesktopState ReadState(BoundaryMode mode) =>
            new(new PixelPoint(100, 100), new ScreenArea(0, 0, 1920, 1080), TimeSpan.FromHours(1));

        public void Move(PixelPoint p)
        {
            Entered.Set();
            if (!Release.Wait(TimeSpan.FromSeconds(3)))
            {
                throw new TimeoutException();
            }

            Interlocked.Increment(ref Writes);
        }

        public void Tap(KeyPulse key) => Interlocked.Increment(ref Writes);

        public void SetPower(bool system, bool display)
        {
        }
    }
}
