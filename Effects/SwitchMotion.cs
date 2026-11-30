namespace Bassoon;

/// <summary>A cubic Bézier timing curve from (0, 0) to (1, 1), defined as in CSS and Windows.</summary>
internal readonly record struct Bezier(double X1, double Y1, double X2, double Y2)
{
    /// <summary>The curve's value at progress <paramref name="p"/>, from 0 to 1.</summary>
    public double At(double p)
    {
        if (p <= 0)
        {
            return 0;
        }

        if (p >= 1)
        {
            return 1;
        }

        // x(s) rises monotonically for control points inside the unit square, so bisection finds s.
        double lo = 0, hi = 1;
        for (var i = 0; i < 40; i++)
        {
            var s = (lo + hi) / 2;
            if (Coordinate(s, X1, X2) < p)
            {
                lo = s;
            }
            else
            {
                hi = s;
            }
        }

        return Coordinate((lo + hi) / 2, Y1, Y2);
    }

    private static double Coordinate(double s, double a, double b)
    {
        var r = 1 - s;
        return (3 * r * r * s * a) + (3 * r * s * s * b) + (s * s * s);
    }
}

/// <summary>
/// The page-switch tokens of <see cref="BassoonMotion"/> as values at one moment. Each method takes
/// the milliseconds since the switch and returns what to draw, so every frame of a switch is a
/// function of the <see cref="MotionClock"/> alone and a sequence capture can step it.
/// </summary>
/// <remarks>+∞ reads as the settled state everywhere, which is what <see cref="Clocked"/> passes without a start.</remarks>
internal static class SwitchMotion
{
    /// <summary>A settle's offset: <c>From</c> until it starts, then From·e^(−t/τ), and 0 once it has run 5τ.</summary>
    public static double Slide(BassoonMotion.Settle s, double tMs) =>
        tMs < s.StartMs ? s.From
        : tMs >= s.EndMs ? 0
        : s.From * Math.Exp(-(tMs - s.StartMs) / s.TauMs);

    /// <summary>An opacity that rises as 1 − e^(−t/τ): 0 until the settle starts, 1 once it has run 5τ.</summary>
    public static double Opacity(BassoonMotion.Settle s, double tMs) =>
        tMs < s.StartMs ? 0
        : tMs >= s.EndMs ? 1
        : 1 - Math.Exp(-(tMs - s.StartMs) / s.TauMs);

    /// <summary>A fade's progress along its curve: 0 until it starts, 1 once it ends.</summary>
    public static double Progress(BassoonMotion.Fade f, double tMs)
    {
        var p = Math.Clamp((tMs - f.StartMs) / f.DurationMs, 0, 1);
        return f.Curve is { } curve ? curve.At(p) : p;
    }

    /// <summary>Linear interpolation from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public static double Lerp(double from, double to, double p) => from + ((to - from) * p);

    /// <summary>An offset that runs from <paramref name="distance"/> to 0 along a fade's curve.</summary>
    public static double CurveSlide(double distance, BassoonMotion.Fade f, double tMs) => distance * (1 - Progress(f, tMs));
}
