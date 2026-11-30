using System.Globalization;

namespace PulseJiggler.Core;

public sealed record ScheduleRule
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string Name { get; init; } = "Workday";
    public bool Enabled
    {
        get; init;
    }
    public string Start { get; init; } = "09:00";
    public string End { get; init; } = "17:00";
    public DayOfWeek[] Days
    {
        get; init;
    } =
    [
        DayOfWeek.Monday,
        DayOfWeek.Tuesday,
        DayOfWeek.Wednesday,
        DayOfWeek.Thursday,
        DayOfWeek.Friday
    ];
    public bool IsBreak
    {
        get; init;
    }
}

public sealed record ScheduleOccurrence(string Key, DateTime EndsAt, ScheduleRule Rule);

/// <summary>Evaluates weekday and overnight session windows and scheduled breaks in local wall-clock time.</summary>
public sealed class SchedulePlanner
{
    private readonly Dictionary<string, DateTime> seen = [];

    public ScheduleOccurrence? NextStart(IEnumerable<ScheduleRule> rules, DateTime now)
    {
        foreach (var key in seen.Where(p => p.Value < now.Date.AddDays(-7)).Select(p => p.Key).ToArray())
        {
            seen.Remove(key);
        }

        foreach (var rule in rules.Where(r => !r.IsBreak))
        {
            var occurrence = Active(rule, now);
            if (occurrence != null && seen.TryAdd(occurrence.Key, now.Date))
            {
                return occurrence;
            }
        }

        return null;
    }

    public void Suppress(IEnumerable<ScheduleRule> rules, DateTime now)
    {
        foreach (var rule in rules)
        {
            var occurrence = Active(rule, now);
            if (occurrence != null)
            {
                seen[occurrence.Key] = now.Date;
            }
        }
    }

    public IReadOnlyCollection<string> Pauses(IEnumerable<ScheduleRule> rules, DateTime now)
    {
        return rules
            .Where(r => r.IsBreak && Active(r, now) != null)
            .Select(r => r.Name)
            .ToArray();
    }

    public static ScheduleOccurrence? Active(ScheduleRule rule, DateTime now)
    {
        if (!rule.Enabled)
        {
            return null;
        }

        if (!TimeOnly.TryParseExact(rule.Start, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start) ||
            !TimeOnly.TryParseExact(rule.End, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end) ||
            start == end)
        {
            return null;
        }

        var date = now.Date;
        if (end < start && TimeOnly.FromDateTime(now) < end)
        {
            date = date.AddDays(-1);
        }

        var begins = date + start.ToTimeSpan();
        var ends = date + end.ToTimeSpan();
        if (end < start)
        {
            ends = ends.AddDays(1);
        }

        if (!rule.Days.Contains(date.DayOfWeek) || now < begins || now >= ends)
        {
            return null;
        }

        return new ScheduleOccurrence($"{rule.Id}:{date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}", ends, rule);
    }
}
