using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PulseJiggler.Core;

public sealed record AppSettings
{
    public int SchemaVersion { get; init; } = 1;
    public SessionOptions Session { get; init; } = new();
    public string Theme { get; init; } = "System";
    public string Animation { get; init; } = "System";
    public bool CloseToTray { get; init; } = true;
    public bool LaunchAtLogin
    {
        get; init;
    }
    public bool CheckForUpdatesOnStartup
    {
        get; init;
    }
    public string Hotkey { get; init; } = "Ctrl+Alt+F9";
    public List<ScheduleRule> Schedules { get; init; } = [];
    public Dictionary<string, SessionOptions> Profiles { get; init; } = [];
}

/// <summary>Atomic JSON settings persistence with backup snapshot failover and strict schema validation.</summary>
public sealed class SettingsStore(string path)
{
    public string? RecoveryMessage
    {
        get; private set;
    }

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public AppSettings Load()
    {
        RecoveryMessage = null;
        foreach (var candidate in new[] { path, path + ".bak" })
        {
            if (!File.Exists(candidate))
            {
                continue;
            }

            try
            {
                var result = Import(File.ReadAllText(candidate));
                if (candidate != path)
                {
                    RecoveryMessage = "Recovered settings from the last valid backup";
                }

                return result;
            }
            catch (Exception ex) when (ex is JsonException or IOException or ArgumentException or InvalidOperationException or FormatException)
            {
                RecoveryMessage = "Settings could not be read; using safe defaults";
            }
        }

        return new AppSettings();
    }

    public void Save(AppSettings settings)
    {
        SettingsValidation.Validate(settings);
        string? directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, settings, JsonOptions);
                stream.Flush(true);
            }

            if (File.Exists(path))
            {
                try
                {
                    Import(File.ReadAllText(path));
                    File.Copy(path, path + ".bak", true);
                }
                catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException or FormatException)
                {
                    // Skip rotating an already corrupt primary file into .bak.
                }
            }

            File.Move(temp, path, true);
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }

    public static AppSettings Import(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException("Settings must be a JSON object");
        }

        var root = doc.RootElement;
        AppSettings settings;
        if (root.TryGetProperty("pattern", out var pattern))
        {
            var mapped = pattern.GetString() switch
            {
                "figure8" => MotionPattern.FigureEight,
                "random_walk" => MotionPattern.RandomWalk,
                "zen" => MotionPattern.Micro,
                "circle" => MotionPattern.Circle,
                "diamond" => MotionPattern.Diamond,
                "spiral" => MotionPattern.Spiral,
                "wave" => MotionPattern.Wave,
                "jump" => MotionPattern.Jump,
                _ => MotionPattern.Bezier
            };

            int ReadInt(string key, int fallback) =>
                root.TryGetProperty(key, out var element) ? element.GetInt32() : fallback;

            settings = new AppSettings
            {
                Session = new SessionOptions
                {
                    MovePointer = true,
                    Pattern = mapped,
                    IntervalSeconds = ReadInt("interval", 15),
                    Distance = ReadInt("distance", 40),
                    MotionSeconds = Math.Clamp(2.5 - ReadInt("speed", 70) * 0.02, 0.2, 2.5),
                    JitterPercent = ReadInt("jitter_pct", 10),
                    IdleSeconds = ReadInt("smart_idle_threshold", 3),
                    DurationMinutes = ReadInt("timer_minutes", 30)
                }
            };
        }
        else
        {
            settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions)
                       ?? throw new ArgumentException("Empty settings");
        }

        SettingsValidation.Validate(settings);
        return settings;
    }
}

public static class SettingsValidation
{
    public static AppSettings PrepareImport(AppSettings settings)
    {
        Validate(settings);
        return settings with
        {
            LaunchAtLogin = false,
            Schedules = settings.Schedules.Select(r => r with { Enabled = false }).ToList()
        };
    }

    public static void Validate(SessionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!options.MovePointer && !options.KeepAwake && !options.KeepDisplayOn)
        {
            throw new ArgumentException("Choose at least one action: keep awake, keep display on, or move pointer");
        }

        if (!double.IsFinite(options.IntervalSeconds) || options.IntervalSeconds < 0 || options.IntervalSeconds > 3600)
        {
            throw new ArgumentException("Interval must be between 0 and 3600 seconds");
        }

        if (!double.IsFinite(options.MotionSeconds) || options.MotionSeconds < 0.15 || options.MotionSeconds > 20)
        {
            throw new ArgumentException("Motion duration must be between 0.15 and 20 seconds");
        }

        if (options.Distance < 1 || options.Distance > 500 ||
            options.IdleSeconds < 0 || options.IdleSeconds > 300 ||
            options.DurationMinutes < 0 || options.DurationMinutes > 1440 ||
            options.JitterPercent < 0 || options.JitterPercent > 50 ||
            options.MinimumBattery < 5 || options.MinimumBattery > 95)
        {
            throw new ArgumentException("A setting is outside its supported range");
        }

        if (!Enum.IsDefined(options.Pattern) || !Enum.IsDefined(options.Boundary) || !Enum.IsDefined(options.KeyboardPulse))
        {
            throw new ArgumentException("Unknown motion or input mode");
        }
    }

    public static void Validate(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.SchemaVersion != 1)
        {
            throw new ArgumentException("Unsupported settings version");
        }

        Validate(settings.Session);

        if (settings.Theme is not ("System" or "Obsidian" or "Aurora" or "OLED" or "Daylight" or "Light" or "Dark") ||
            settings.Animation is not ("System" or "Full" or "Reduced" or "Off"))
        {
            throw new ArgumentException("Unknown appearance option");
        }

        if (settings.Hotkey is not ("Ctrl+Alt+F9" or "Ctrl+Alt+F8" or "Ctrl+Alt+F10" or "None"))
        {
            throw new ArgumentException("Unknown hotkey");
        }

        if (settings.Schedules == null || settings.Profiles == null ||
            settings.Schedules.Count > 100 || settings.Profiles.Count > 100)
        {
            throw new ArgumentException("Invalid schedules or profiles");
        }

        var ids = new HashSet<string>();
        foreach (var rule in settings.Schedules)
        {
            if (rule == null ||
                string.IsNullOrWhiteSpace(rule.Id) ||
                !ids.Add(rule.Id) ||
                string.IsNullOrWhiteSpace(rule.Name) ||
                rule.Name.Length > 80 ||
                rule.Days == null ||
                rule.Days.Length == 0 ||
                rule.Days.Any(d => !Enum.IsDefined(d)) ||
                !TimeOnly.TryParseExact(rule.Start, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start) ||
                !TimeOnly.TryParseExact(rule.End, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end) ||
                start == end)
            {
                throw new ArgumentException("Schedule needs valid days and distinct HH:mm start/end times");
            }
        }

        foreach (var pair in settings.Profiles)
        {
            if (string.IsNullOrWhiteSpace(pair.Key) || pair.Key.Length > 60)
            {
                throw new ArgumentException("Profile name must be 1 to 60 characters");
            }

            Validate(pair.Value);
        }
    }
}
