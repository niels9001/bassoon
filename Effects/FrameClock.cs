namespace Bassoon;

/// <summary>
/// Animations that render their values straight from the <see cref="MotionClock"/>: the
/// component re-renders every frame until a set moment, and each render reads the clock.
/// </summary>
/// <remarks>
/// Pair it with a counter:
/// <code>
/// var (_, bump) = UseReducer(0);
/// UseEffect(FrameClock.Until(end, () =&gt; bump(n =&gt; n + 1)), end);
/// var t = FrameClock.Since(start);
/// </code>
/// Live, a 60 Hz timer drives the frames. Under a sequence capture every clock step is a
/// frame, so the values match the captured instant exactly. Reactor has no animation-frame
/// hook yet; see docs/missing-features.md.
/// </remarks>
internal static class FrameClock
{
    /// <summary>
    /// An effect body that calls <paramref name="invalidate"/> every frame until
    /// <paramref name="end"/>, a <see cref="MotionClock.Now"/> reading. It does nothing when
    /// <paramref name="end"/> is null or already past.
    /// </summary>
    public static Func<Action> Until(long? end, Action invalidate) => () =>
    {
        if (end is not { } stop || MotionClock.Now > stop)
        {
            return static () => { };
        }

        Action? cancel = null;
        cancel = Ticker.Start(BassoonNowPlaying.FrameInterval, () =>
        {
            invalidate();
            if (MotionClock.Now > stop)
            {
                cancel?.Invoke();
                cancel = null;
            }
        });
        return () =>
        {
            cancel?.Invoke();
            cancel = null;
        };
    };

    /// <summary>Seconds from <paramref name="start"/> to now; +∞ without a start, which reads as the end state.</summary>
    public static double Since(long? start) => start is { } from ? MotionClock.SecondsSince(from) : double.PositiveInfinity;

    /// <summary>How far <paramref name="t"/> is through the window that opens at <paramref name="from"/>, from 0 to 1.</summary>
    public static double Progress(double t, double from, double seconds) => Math.Clamp((t - from) / seconds, 0, 1);

    public static double SineOut(double p) => Math.Sin(p * Math.PI / 2);

    public static double QuadOut(double p) => 1 - ((1 - p) * (1 - p));

    public static double CubicOut(double p) => 1 - ((1 - p) * (1 - p) * (1 - p));

    /// <summary>An exponential ease-in: (e^(k·p) − 1) / (e^k − 1), slow at first and steepening.</summary>
    public static double ExpIn(double p, double k) => (Math.Exp(k * p) - 1) / (Math.Exp(k) - 1);
}
