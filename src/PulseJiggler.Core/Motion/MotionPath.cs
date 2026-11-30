namespace PulseJiggler.Core;

/// <summary>
/// Closed-loop trajectory sampler shared between the WinUI preview canvas and live Win32 pointer motion.
/// Every path starts and ends cleanly at <c>(0, 0)</c>.
/// </summary>
public static class MotionPath
{
    public static PixelPoint Sample(MotionPattern pattern, double progress, int distance, int seed = 1)
    {
        var point = SampleContinuous(pattern, progress, distance, seed);
        return new PixelPoint((int)Math.Round(point.X), (int)Math.Round(point.Y));
    }

    public static (double X, double Y) SampleContinuous(MotionPattern pattern, double progress, int distance, int seed = 1)
    {
        if (!double.IsFinite(progress) || progress <= 0 || progress >= 1)
        {
            return (0, 0);
        }

        double t = progress;
        double a = t * Math.Tau;
        double r = distance;
        double x = 0;
        double y = 0;

        switch (pattern)
        {
            case MotionPattern.Circle:
                x = r * Math.Sin(a);
                y = r * (1 - Math.Cos(a));
                break;

            case MotionPattern.FigureEight:
                x = r * Math.Sin(a);
                y = r * 0.6 * Math.Sin(2 * a);
                break;

            case MotionPattern.Spiral:
                double envelope = Math.Sin(Math.PI * t);
                x = r * envelope * Math.Cos(a * 2);
                y = r * envelope * Math.Sin(a * 2);
                break;

            case MotionPattern.Diamond:
                PixelPoint[] vertices = [new(), new(distance, 0), new(0, distance), new(-distance, 0), new()];
                int segment = Math.Min(3, (int)(t * 4));
                double u = t * 4 - segment;
                x = vertices[segment].X * (1 - u) + vertices[segment + 1].X * u;
                y = vertices[segment].Y * (1 - u) + vertices[segment + 1].Y * u;
                break;

            case MotionPattern.Wave:
                x = r * Math.Sin(a);
                y = r * 0.5 * Math.Sin(3 * a) * Math.Sin(Math.PI * t);
                break;

            case MotionPattern.RandomWalk:
                x = r * Math.Sin(Math.PI * t) * (0.6 * Math.Sin(2 * a) + 0.4 * Math.Sin(3 * a));
                y = r * Math.Sin(Math.PI * t) * (0.6 * Math.Sin(3 * a) - 0.4 * Math.Sin(4 * a));
                break;

            case MotionPattern.Jump:
                x = t < 0.75 ? r : 0;
                break;

            case MotionPattern.Micro:
                x = t < 0.55 ? 1 : 0;
                break;

            default:
                var rng = new Random(seed);
                double c1x = (0.5 + rng.NextDouble() * 0.5) * (rng.Next(2) == 0 ? -1 : 1);
                double c1y = rng.NextDouble() * 2 - 1;
                double c2x = (0.5 + rng.NextDouble() * 0.5) * (rng.Next(2) == 0 ? -1 : 1);
                double c2y = rng.NextDouble() * 2 - 1;
                double ease = 0.5 - 0.5 * Math.Cos(t * Math.PI);
                double inv = 1 - ease;
                x = r * (3 * inv * inv * ease * c1x + 3 * inv * ease * ease * c2x);
                y = r * (3 * inv * inv * ease * c1y + 3 * inv * ease * ease * c2y);
                break;
        }

        return (x, y);
    }
}
