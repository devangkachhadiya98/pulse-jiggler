using System.Collections.Concurrent;
using System.Diagnostics;
using PulseJiggler.Core;

namespace PulseJiggler.Windows;

/// <summary>Coordinates the background scheduler loop, settings store, and temporary smoke/test runs.</summary>
public sealed class AppRuntime : IDisposable
{
    private readonly object gate = new();
    private readonly WindowsDesktop desktop = new();
    private readonly SessionEngine engine;
    private readonly SchedulePlanner planner = new();
    private readonly SettingsStore store;
    private readonly CancellationTokenSource cancellation = new();
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly Task worker;
    private AppSettings settings;
    private DateTime? scheduleEnd;
    private DateTimeOffset? pauseUntil;
    private string previous = "";

    public ConcurrentQueue<string> Events { get; } = new();
    public string DataDirectory
    {
        get;
    }
    public string? ObserverError => desktop.ObserverError;

    public AppSettings Settings
    {
        get
        {
            lock (gate)
            {
                return settings;
            }
        }
    }

    public bool IsManuallyPaused
    {
        get
        {
            lock (gate)
            {
                return pauseUntil.HasValue && pauseUntil.Value > DateTimeOffset.UtcNow;
            }
        }
    }

    public DateTime? ScheduleEnd
    {
        get
        {
            lock (gate)
            {
                return scheduleEnd;
            }
        }
    }

    public EngineSnapshot Snapshot => engine.Snapshot;

    public AppRuntime(string? dataDirectoryOverride = null)
    {
        DataDirectory = string.IsNullOrWhiteSpace(dataDirectoryOverride)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PulseJiggler")
            : dataDirectoryOverride;
        store = new SettingsStore(Path.Combine(DataDirectory, "settings.json"));
        settings = store.Load();
        engine = new SessionEngine(desktop);
        Log(store.RecoveryMessage ?? "Ready · session is stopped");
        if (ObserverError != null)
        {
            Log(ObserverError);
        }

        worker = Task.Run(Loop);
    }

    public void UpdateSettings(AppSettings value)
    {
        bool sessionChanged;
        lock (gate)
        {
            sessionChanged = value.Session != settings.Session;
            store.Save(value);
            var engineOptions = scheduleEnd != null
                ? value.Session with
                {
                    DurationMinutes = 0
                }
                : value.Session;
            engine.UpdateOptions(engineOptions, clock.Elapsed);
            settings = value;
        }

        Log(sessionChanged
            ? "Preferences saved · motion settings applied live"
            : "Preferences saved");
    }

    public void ImportSettings(AppSettings value)
    {
        var incoming = SettingsValidation.PrepareImport(value) with
        {
            LaunchAtLogin = StartupRegistration.IsEnabled
        };
        lock (gate)
        {
            engine.Stop("Preferences imported · review schedules before enabling");
            scheduleEnd = null;
            pauseUntil = null;
            store.Save(incoming);
            settings = incoming;
            planner.Suppress(incoming.Schedules, DateTime.Now);
        }

        Log("Imported preferences · schedules disabled for review · session stopped");
    }

    public void Start()
    {
        lock (gate)
        {
            planner.Suppress(settings.Schedules, DateTime.Now);
            pauseUntil = null;
            scheduleEnd = null;
            engine.Start(settings.Session, clock.Elapsed);
        }

        Log("Session started by you");
    }

    /// <summary>Starts a temporary verification run without mutating saved user preferences.</summary>
    public void StartTemporaryTest(SessionOptions testOptions)
    {
        SettingsValidation.Validate(testOptions);
        lock (gate)
        {
            planner.Suppress(settings.Schedules, DateTime.Now);
            pauseUntil = null;
            scheduleEnd = null;
            engine.Start(testOptions, clock.Elapsed);
        }

        Log($"Started {testOptions.DurationMinutes}-minute temporary motion check (saved settings unchanged)");
    }

    public void Stop()
    {
        lock (gate)
        {
            planner.Suppress(settings.Schedules, DateTime.Now);
            pauseUntil = null;
            scheduleEnd = null;
            engine.Stop();
        }

        Log("Stopped by you · current schedule suppressed");
    }

    public void Toggle()
    {
        if (Snapshot.State is EngineState.Stopped or EngineState.Error)
        {
            Start();
        }
        else
        {
            Stop();
        }
    }

    public void PauseFor(int minutes)
    {
        lock (gate)
        {
            pauseUntil = DateTimeOffset.UtcNow.AddMinutes(minutes);
        }

        Log($"Paused for {minutes} minutes");
    }

    public void Resume()
    {
        lock (gate)
        {
            pauseUntil = null;
        }

        Log("Manual pause cleared");
    }

    public void Log(string message)
    {
        Events.Enqueue($"{DateTime.Now:HH:mm:ss}  {message}");
        while (Events.Count > 300)
        {
            Events.TryDequeue(out _);
        }
    }

    private async Task Loop()
    {
        try
        {
            while (!cancellation.IsCancellationRequested)
            {
                int delay;
                lock (gate)
                {
                    var now = DateTime.Now;
                    if (engine.Snapshot.State is EngineState.Stopped or EngineState.Error)
                    {
                        scheduleEnd = null;
                    }

                    if (engine.Snapshot.State == EngineState.Stopped)
                    {
                        var occurrence = planner.NextStart(settings.Schedules, now);
                        if (occurrence != null)
                        {
                            scheduleEnd = occurrence.EndsAt;
                            engine.Start(settings.Session with
                            {
                                DurationMinutes = 0
                            }, clock.Elapsed);
                            Log($"Scheduled session: {occurrence.Rule.Name} until {scheduleEnd:HH:mm}");
                        }
                    }

                    if (scheduleEnd != null && now >= scheduleEnd)
                    {
                        engine.Stop("Scheduled window complete");
                        scheduleEnd = null;
                    }

                    var pauses = planner.Pauses(settings.Schedules, now).ToList();
                    if (pauseUntil > DateTimeOffset.UtcNow)
                    {
                        pauses.Add($"Manual pause until {pauseUntil.Value.ToLocalTime():HH:mm}");
                    }

                    engine.Tick(clock.Elapsed, pauses);
                    var snapshot = engine.Snapshot;
                    if (snapshot.State == EngineState.Error)
                    {
                        scheduleEnd = null;
                    }
                    string status = $"{snapshot.State}: {snapshot.Message}";
                    if (status != previous)
                    {
                        Log(status);
                        previous = status;
                    }

                    delay = snapshot.State == EngineState.Moving ? 16 :
                        snapshot.State == EngineState.Stopped ? 500 : 80;
                }

                await Task.Delay(delay, cancellation.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            engine.Stop("Background engine stopped");
            Log($"Engine error: {ex.Message}");
        }
    }

    public void Export(string path) => File.WriteAllLines(path, Events.ToArray());

    public void Dispose()
    {
        cancellation.Cancel();
        try
        {
            worker.Wait(TimeSpan.FromSeconds(2));
        }
        catch
        {
            // Timed out waiting for loop exit; force final stop barrier below.
        }

        engine.Stop("Application closed");
        desktop.Dispose();
        cancellation.Dispose();
    }
}
