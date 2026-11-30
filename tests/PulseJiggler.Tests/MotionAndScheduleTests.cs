using System.Globalization;
using PulseJiggler.Core;
using Xunit;

namespace PulseJiggler.Tests;

public class MotionAndScheduleTests
{
    [Fact]
    public void ContinuousSampler_PreservesSubpixelGeometry()
    {
        var point = MotionPath.SampleContinuous(MotionPattern.Circle, 0.001, 1);
        Assert.InRange(point.X, 0.006, 0.007);
        Assert.InRange(point.Y, 0.00001, 0.00003);
    }

    [Theory]
    [InlineData(MotionPattern.Circle, 0.25, 100, 100)]
    [InlineData(MotionPattern.Circle, 0.5, 0, 200)]
    [InlineData(MotionPattern.Diamond, 0.25, 100, 0)]
    [InlineData(MotionPattern.Diamond, 0.5, 0, 100)]
    [InlineData(MotionPattern.Micro, 0.25, 1, 0)]
    public void Sample_FollowsExpectedGeometry(MotionPattern pattern, double t, int x, int y) =>
        Assert.Equal(new PixelPoint(x, y), MotionPath.Sample(pattern, t, 100));

    [Fact]
    public void EveryPattern_StartsEndsAtOriginAndRemainsFinite()
    {
        foreach (var pattern in Enum.GetValues<MotionPattern>())
        {
            Assert.Equal(new PixelPoint(0, 0), MotionPath.Sample(pattern, 0, 100));
            Assert.Equal(new PixelPoint(0, 0), MotionPath.Sample(pattern, 1, 100));
            for (int i = 1; i < 100; i++)
            {
                var point = MotionPath.Sample(pattern, i / 100.0, 100);
                Assert.InRange(point.X, -200, 200);
                Assert.InRange(point.Y, -200, 200);
            }
        }
    }

    [Fact]
    public void ScreenAreaClamp_HandlesNegativeAndDegenerateBounds()
    {
        var negative = new ScreenArea(-1920, -1080, 0, 0);
        Assert.Equal(new PixelPoint(-1919, -1), negative.Clamp(new PixelPoint(-1919, 50)));

        var degenerate = new ScreenArea(100, 200, 100, 200);
        Assert.Equal(new PixelPoint(100, 200), degenerate.Clamp(new PixelPoint(500, 500)));
    }

    [Fact]
    public void SchedulePlanner_StartsOncePerOccurrenceAndHonorsManualStop()
    {
        var planner = new SchedulePlanner();
        var rule = new ScheduleRule { Enabled = true };
        var now = new DateTime(2026, 11, 4, 9, 0, 1);

        Assert.NotNull(planner.NextStart([rule], now));
        Assert.Null(planner.NextStart([rule], now.AddSeconds(5)));
        Assert.NotNull(planner.NextStart([rule], now.AddDays(1)));

        var suppressNow = new DateTime(2026, 11, 5, 10, 0, 0);
        planner.Suppress([rule], suppressNow);
        Assert.Null(planner.NextStart([rule], suppressNow));
    }

    [Fact]
    public void SchedulePlanner_SupportsOvernightAndBreakWindows()
    {
        var planner = new SchedulePlanner();
        var overnight = new ScheduleRule
        {
            Enabled = true,
            Start = "22:00",
            End = "06:00",
            Days = [DayOfWeek.Wednesday]
        };

        var occurrence = planner.NextStart([overnight], new DateTime(2026, 11, 5, 1, 0, 0));
        Assert.NotNull(occurrence);
        Assert.Equal(new DateTime(2026, 11, 5, 6, 0, 0), occurrence!.EndsAt);

        var brk = new ScheduleRule
        {
            Enabled = true,
            IsBreak = true,
            Name = "Lunch",
            Start = "12:00",
            End = "13:00"
        };
        var noon = new DateTime(2026, 11, 4, 12, 30, 0);
        Assert.Null(planner.NextStart([brk], noon));
        Assert.Contains("Lunch", planner.Pauses([brk], noon));
    }

    [Fact]
    public void SchedulePlannerAndValidation_WorkAcrossNonColonTimeCultures()
    {
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            foreach (string name in new[] { "fi-FI", "th-TH" })
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);
                var rule = new ScheduleRule
                {
                    Enabled = true,
                    Start = "09:00",
                    End = "17:00"
                };

                var settings = new AppSettings { Schedules = [rule] };
                SettingsValidation.Validate(settings);

                var planner = new SchedulePlanner();
                var now = new DateTime(2026, 11, 4, 9, 30, 0);
                var occurrence = planner.NextStart([rule], now);
                Assert.NotNull(occurrence);
                Assert.EndsWith(":2026-11-04", occurrence!.Key, StringComparison.Ordinal);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }
}
