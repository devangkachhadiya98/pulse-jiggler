namespace PulseJiggler.Core;

/// <summary>
/// Thread-safe session state machine coordinating power requests, human input hand-off,
/// guard checks, and closed-loop pointer motion.
/// </summary>
public sealed class SessionEngine(IDesktop desktop)
{
    private readonly object gate = new();
    private SessionOptions options = new();
    private EngineSnapshot snapshot = new();
    private bool running;
    private bool moving;
    private TimeSpan started;
    private TimeSpan motionStarted;
    private TimeSpan next;
    private PixelPoint origin;
    private long inputSerial;
    private int seed;

    public EngineSnapshot Snapshot
    {
        get
        {
            lock (gate)
            {
                return snapshot;
            }
        }
    }

    public void UpdateOptions(SessionOptions value, TimeSpan now)
    {
        SettingsValidation.Validate(value);
        lock (gate)
        {
            if (value == options)
            {
                return;
            }

            bool cadenceChanged = value.IntervalSeconds != options.IntervalSeconds ||
                                  value.JitterPercent != options.JitterPercent;
            bool pathChanged = value.Pattern != options.Pattern ||
                               value.Distance != options.Distance ||
                               value.MotionSeconds != options.MotionSeconds ||
                               value.Boundary != options.Boundary ||
                               value.MovePointer != options.MovePointer;

            options = value;
            if (!running)
            {
                return;
            }

            if (moving && pathChanged)
            {
                moving = false;
                next = now;
            }

            if (!moving && cadenceChanged)
            {
                next = now + NextDelay();
            }

            if (snapshot.State == EngineState.Paused)
            {
                return;
            }

            snapshot = snapshot with
            {
                State = moving ? EngineState.Moving : EngineState.Waiting,
                Message = (pathChanged || cadenceChanged) ? "Motion settings applied" : snapshot.Message,
                NextSeconds = moving ? 0 : Math.Max(0, (next - now).TotalSeconds)
            };
        }
    }

    private TimeSpan NextDelay()
    {
        double variance = options.IntervalSeconds * options.JitterPercent / 100.0 * (Random.Shared.NextDouble() * 2 - 1);
        return TimeSpan.FromSeconds(Math.Max(0.04, options.IntervalSeconds + variance));
    }

    public void Start(SessionOptions value, TimeSpan now)
    {
        SettingsValidation.Validate(value);
        lock (gate)
        {
            desktop.SetPower(false, false);
            options = value;
            running = true;
            moving = false;
            started = now;
            next = now;
            snapshot = new EngineSnapshot(EngineState.Waiting, "Session ready; checking safeguards");
        }
    }

    public void Stop(string reason = "Stopped by you")
    {
        lock (gate)
        {
            running = false;
            moving = false;
            try
            {
                desktop.SetPower(false, false);
                snapshot = snapshot with
                {
                    State = EngineState.Stopped,
                    Message = reason,
                    PowerActive = false,
                    DisplayActive = false,
                    NextSeconds = 0,
                    RemainingSeconds = 0
                };
            }
            catch (Exception ex)
            {
                snapshot = snapshot with
                {
                    State = EngineState.Error,
                    Message = $"Could not release power request: {ex.Message}"
                };
            }
        }
    }

    public void Tick(TimeSpan now, IReadOnlyCollection<string>? externalPauses = null)
    {
        lock (gate)
        {
            if (!running)
            {
                return;
            }

            try
            {
                double remaining = options.DurationMinutes == 0
                    ? 0
                    : options.DurationMinutes * 60 - (now - started).TotalSeconds;
                if (options.DurationMinutes > 0 && remaining <= 0)
                {
                    Stop("Session complete");
                    return;
                }

                var state = desktop.ReadState(options.Boundary);
                List<string> reasons = externalPauses?.ToList() ?? [];

                if (!state.Interactive)
                {
                    reasons.Add("Windows session locked or unavailable");
                }

                if (options.PauseFullscreen && state.Fullscreen)
                {
                    reasons.Add("Fullscreen application");
                }

                if (options.BatteryGuard && state.OnBattery && state.BatteryPercent >= 0 && state.BatteryPercent < options.MinimumBattery)
                {
                    reasons.Add("Low battery");
                }

                if (options.MovePointer && state.InputHeld)
                {
                    reasons.Add("You are holding an input control");
                }

                if (options.MovePointer && state.HumanIdle.TotalSeconds < options.IdleSeconds)
                {
                    reasons.Add("Waiting for you to finish interacting");
                }

                if (moving && state.InputSerial != inputSerial)
                {
                    reasons.Add("Hand-off: you have control");
                }

                if (reasons.Count > 0)
                {
                    if (moving)
                    {
                        next = now;
                    }

                    moving = false;
                    desktop.SetPower(false, false);
                    snapshot = snapshot with
                    {
                        State = EngineState.Paused,
                        Message = string.Join(" · ", reasons.Distinct()),
                        PowerActive = false,
                        DisplayActive = false,
                        NextSeconds = 0,
                        RemainingSeconds = remaining
                    };
                    return;
                }

                bool requestSystemPower = options.KeepAwake || options.KeepDisplayOn;
                desktop.SetPower(requestSystemPower, options.KeepDisplayOn);
                snapshot = snapshot with
                {
                    PowerActive = requestSystemPower,
                    DisplayActive = options.KeepDisplayOn,
                    RemainingSeconds = remaining
                };

                if (!options.MovePointer)
                {
                    snapshot = snapshot with
                    {
                        State = EngineState.Waiting,
                        Message = options.KeepDisplayOn ? "Keeping computer and display awake" : "Keeping computer awake",
                        NextSeconds = 0
                    };
                    return;
                }

                if (!moving && now >= next)
                {
                    moving = true;
                    motionStarted = now;
                    origin = state.Cursor;
                    inputSerial = state.InputSerial;
                    seed = Random.Shared.Next();
                }

                if (moving)
                {
                    double p = Math.Clamp((now - motionStarted).TotalSeconds / options.MotionSeconds, 0, 1);
                    if (p > 0)
                    {
                        double eased = 0.5 - 0.5 * Math.Cos(Math.PI * p);
                        var offset = MotionPath.Sample(options.Pattern, eased, options.Distance, seed);
                        desktop.Move(state.Bounds.Clamp(new PixelPoint(origin.X + offset.X, origin.Y + offset.Y)));
                    }

                    if (p >= 1)
                    {
                        var latest = desktop.ReadState(options.Boundary);
                        if (options.KeyboardPulse != KeyPulse.None &&
                            latest.Interactive &&
                            !latest.InputHeld &&
                            latest.InputSerial == inputSerial)
                        {
                            desktop.Tap(options.KeyboardPulse);
                        }

                        moving = false;
                        next = now + NextDelay();
                        snapshot = snapshot with
                        {
                            Pulses = snapshot.Pulses + 1
                        };
                    }
                }

                snapshot = snapshot with
                {
                    State = moving ? EngineState.Moving : EngineState.Waiting,
                    Message = moving ? "Moving pointer · your input takes priority" : "Waiting for next movement",
                    NextSeconds = moving ? 0 : Math.Max(0, (next - now).TotalSeconds)
                };
            }
            catch (Exception ex)
            {
                running = false;
                moving = false;
                try
                {
                    desktop.SetPower(false, false);
                }
                catch
                {
                    // Preserve original error diagnostics if cleanup also fails.
                }

                snapshot = snapshot with
                {
                    State = EngineState.Error,
                    Message = ex.Message,
                    PowerActive = false,
                    DisplayActive = false
                };
            }
        }
    }
}
