using System.Diagnostics;

namespace Bassoon;

/// <summary>
/// Where Quickplay's strip sits and how it glides there. At rest the strip's left edge is a whole
/// DIP chosen by where the pointer is across the window (<see cref="BassoonQuickplay.RestLeftFor"/>).
/// Each new target restarts the glide from wherever the strip is: at a speed proportional to the
/// whole move at first, then slowing exponentially as it closes in.
/// </summary>
/// <remarks>
/// The page lays its content out once per rest position (<see cref="LayoutLeft"/>), and while the
/// strip glides it moves that layout as one layer by <see cref="Position"/> − <see cref="LayoutLeft"/>,
/// so frames of the glide never lay the page out again. It lays out afresh when the strip comes
/// to rest.
/// </remarks>
internal sealed class QuickplayPan : IDisposable
{
    private Action _stopTicker = static () => { };
    private IDisposable? _busy;
    private Action? _positionChanged;
    private Action? _layoutChanged;
    private double _distance;
    private long _stamp;

    /// <summary>The strip's left edge now, in window DIPs. It is fractional while the strip glides.</summary>
    public double Position { get; private set; }

    /// <summary>Where the strip is heading, or where it rests.</summary>
    public double Target { get; private set; }

    /// <summary>The left edge the page's content is laid out for: where the strip last came to rest.</summary>
    public double LayoutLeft { get; private set; }

    /// <summary>The last pointer x that counted, as a fraction of the window's width.</summary>
    public double Fraction { get; set; } = 0.5;

    /// <summary>True once the page has placed the strip for the first time.</summary>
    public bool Placed { get; private set; }

    /// <summary>False while another page covers Quickplay. A hidden strip jumps instead of gliding.</summary>
    public bool Visible { get; set; } = true;

    /// <summary>True while the strip glides.</summary>
    public bool Moving { get; private set; }

    /// <summary>Calls <paramref name="listener"/> whenever <see cref="Position"/> changes. Returns the unsubscribe.</summary>
    public Action SubscribePosition(Action listener)
    {
        _positionChanged += listener;
        return () => _positionChanged -= listener;
    }

    /// <summary>Calls <paramref name="listener"/> whenever <see cref="LayoutLeft"/> changes. Returns the unsubscribe.</summary>
    public Action SubscribeLayout(Action listener)
    {
        _layoutChanged += listener;
        return () => _layoutChanged -= listener;
    }

    /// <summary>
    /// Puts the strip at <paramref name="left"/> without notifying anyone, for the page's first
    /// render, which reads the result itself.
    /// </summary>
    public void Place(double left)
    {
        Position = left;
        Target = left;
        LayoutLeft = left;
        Placed = true;
    }

    /// <summary>Moves the strip to <paramref name="left"/> at once, ending any glide.</summary>
    public void Jump(double left)
    {
        StopTicker();
        Target = left;
        Settle();
    }

    /// <summary>
    /// Glides the strip to <paramref name="left"/> from wherever it is now, or jumps there when
    /// <paramref name="animate"/> is false or the page is hidden.
    /// </summary>
    public void GlideTo(double left, bool animate)
    {
        if (!animate || !Visible)
        {
            Jump(left);
            return;
        }

        if (left == Target)
        {
            return;
        }

        Target = left;
        _distance = Math.Abs(left - Position);
        if (Moving)
        {
            return;
        }

        Moving = true;
        _stamp = MotionClock.Now;
        _busy = FidelityGate.Begin();
        _stopTicker = Ticker.Start(BassoonMotion.BarFrame, Tick);
    }

    public void Dispose() => StopTicker();

    private void Tick()
    {
        var now = MotionClock.Now;
        var dt = Stopwatch.GetElapsedTime(_stamp, now).TotalSeconds;
        _stamp = now;

        var remaining = Target - Position;
        var step = Math.Min(
            BassoonQuickplay.PanSpeed * _distance * dt,
            Math.Abs(remaining) * (1 - Math.Exp(-dt / BassoonQuickplay.PanEase)));
        Position += Math.Sign(remaining) * step;
        if (Math.Abs(Target - Position) < BassoonQuickplay.PanSnap)
        {
            StopTicker();
            Settle();
            return;
        }

        _positionChanged?.Invoke();
    }

    /// <summary>Brings the strip to rest on its target and lays the page out there.</summary>
    private void Settle()
    {
        var moved = Position != Target;
        var relaid = LayoutLeft != Target;
        Position = Target;
        LayoutLeft = Target;
        if (relaid)
        {
            _layoutChanged?.Invoke();
        }

        if (moved || relaid)
        {
            _positionChanged?.Invoke();
        }
    }

    private void StopTicker()
    {
        if (!Moving)
        {
            return;
        }

        Moving = false;
        _stopTicker();
        _stopTicker = static () => { };
        _busy?.Dispose();
        _busy = null;
    }
}
