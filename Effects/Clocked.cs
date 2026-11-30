using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

/// <summary>Props for <see cref="Clocked"/>.</summary>
internal sealed record ClockedProps
{
    /// <summary>When the motion starts, a <see cref="MotionClock"/> reading. Null renders the settled state.</summary>
    public long? Start { get; init; }

    /// <summary>How long after <see cref="Start"/> the content keeps changing, in milliseconds.</summary>
    public double EndMs { get; init; }

    /// <summary>
    /// Builds the content for a time in milliseconds after <see cref="Start"/>. Without a start the
    /// time is +∞, which every <see cref="SwitchMotion"/> evaluator reads as the settled state. Null
    /// renders nothing.
    /// </summary>
    public required Func<double, Element?> Content { get; init; }
}

/// <summary>
/// Content that is a pure function of the <see cref="MotionClock"/>: it re-renders every frame
/// from <see cref="ClockedProps.Start"/> until <see cref="ClockedProps.EndMs"/> has passed, so a
/// sequence capture renders each frame at its exact instant.
/// </summary>
internal sealed class Clocked : Component<ClockedProps>
{
    public override Element Render()
    {
        var p = Props;
        var (_, bump) = UseReducer(0);
        long? end = p.Start is { } start ? start + MotionClock.Ticks(p.EndMs / 1000) : null;
        UseEffect(FrameClock.Until(end, () => bump(static n => n + 1)), end);
        var t = FrameClock.Since(p.Start) * 1000;
        return p.Content(t) ?? Border(null);
    }
}
