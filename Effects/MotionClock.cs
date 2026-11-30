using System.Diagnostics;

namespace Bassoon;

/// <summary>
/// The one clock every animation in the sample reads. Live, it is real time. A sequence
/// capture freezes it and then sets it to exact times, so the same animation code renders
/// each frame at a known instant.
/// </summary>
/// <remarks>
/// Time is in <see cref="Stopwatch"/> ticks, so code that read
/// <see cref="Stopwatch.GetTimestamp"/> switches to <see cref="Now"/> with no other change.
/// Reactor has no shared animation clock yet; see docs/missing-features.md.
/// </remarks>
internal static class MotionClock
{
    private static long s_base = -1;
    private static long s_offset;

    /// <summary>Raised on the stepping thread each time <see cref="SetElapsed"/> moves a frozen clock.</summary>
    public static event Action? Stepped;

    /// <summary>True while a sequence capture drives the clock.</summary>
    public static bool IsStepped => Volatile.Read(ref s_base) >= 0;

    /// <summary>The current time, in <see cref="Stopwatch"/> ticks.</summary>
    public static long Now
    {
        get
        {
            var frozenAt = Volatile.Read(ref s_base);
            return frozenAt >= 0 ? frozenAt + Volatile.Read(ref s_offset) : Stopwatch.GetTimestamp();
        }
    }

    /// <summary>The current time in milliseconds, on the same time base as <see cref="Now"/>.</summary>
    public static long Milliseconds => (long)(Now * 1000.0 / Stopwatch.Frequency);

    /// <summary>Seconds from <paramref name="from"/> (a <see cref="Now"/> reading) to now.</summary>
    public static double SecondsSince(long from) => (Now - from) / (double)Stopwatch.Frequency;

    /// <summary>A duration in clock ticks.</summary>
    public static long Ticks(double seconds) => (long)Math.Round(seconds * Stopwatch.Frequency);

    /// <summary>Stops the clock at the current instant. From then on only <see cref="SetElapsed"/> moves it.</summary>
    public static void Freeze()
    {
        Volatile.Write(ref s_offset, 0);
        Interlocked.CompareExchange(ref s_base, Stopwatch.GetTimestamp(), -1);
    }

    /// <summary>
    /// Sets a frozen clock to <paramref name="seconds"/> after the instant it froze, then raises
    /// <see cref="Stepped"/>. Times are absolute, so a long run of steps never drifts.
    /// </summary>
    public static void SetElapsed(double seconds)
    {
        if (!IsStepped)
        {
            throw new InvalidOperationException("Freeze the clock before stepping it.");
        }

        Volatile.Write(ref s_offset, Ticks(seconds));
        Stepped?.Invoke();
    }
}
