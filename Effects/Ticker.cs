using Microsoft.UI.Dispatching;
using Windows.Foundation;

namespace Bassoon;

/// <summary>
/// A repeating timer on the calling thread's dispatcher, for use inside <c>UseEffect</c>.
/// </summary>
/// <remarks>
/// Start one in an effect and return what <see cref="Start"/> returns, so the timer stops when
/// the effect's dependencies change or the component unmounts. Reactor has no timer hook yet;
/// see docs/missing-features.md. While a sequence capture steps the <see cref="MotionClock"/>,
/// the real timer stays quiet and every tick follows a step instead, so a captured frame
/// never depends on when a timer happened to fire.
/// </remarks>
internal static class Ticker
{
    /// <summary>Calls <paramref name="tick"/> every <paramref name="interval"/> and returns the cleanup that stops it.</summary>
    public static Action Start(TimeSpan interval, Action tick)
    {
        var timer = DispatcherQueue.GetForCurrentThread().CreateTimer();
        timer.Interval = interval;
        timer.IsRepeating = true;
        TypedEventHandler<DispatcherQueueTimer, object> onTick = (_, _) =>
        {
            if (!MotionClock.IsStepped)
            {
                tick();
            }
        };
        timer.Tick += onTick;
        MotionClock.Stepped += tick;
        timer.Start();
        return () =>
        {
            timer.Stop();
            timer.Tick -= onTick;
            MotionClock.Stepped -= tick;
        };
    }
}
