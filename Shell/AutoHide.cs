namespace Bassoon;

/// <summary>The opacity of each group of Now Playing's controls at one instant.</summary>
/// <param name="Fast">Back, HELP, the caption glyphs, the bar's contents and the bottom glow.</param>
/// <param name="Box">The queue's box and its triangle.</param>
/// <param name="Scrim">The dark ramp behind the bar.</param>
/// <param name="Contents">The queue's songs.</param>
internal readonly record struct ChromeOpacity(double Fast, double Box, double Scrim, double Contents)
{
    public static ChromeOpacity Shown => new(1, 1, 1, 1);

    public static ChromeOpacity None => new(0, 0, 0, 0);
}

/// <summary>
/// Now Playing's controls hiding once the pointer rests and coming back on input, as a function
/// of the motion clock. The shell reports each input that counts and asks for the opacities at a
/// time, so a stepped clock lands every frame exactly.
/// </summary>
/// <remarks>
/// The hide is due five seconds after the controls show, and every input that counts restarts
/// the wait. The fast group eases out quickly, the scrim and the queue box take a second, and
/// the queue's songs go at once. An input in the first second of the hide turns each group round
/// from where it is; a later one shows them from nothing.
/// </remarks>
internal sealed class AutoHide
{
    private enum Phase
    {
        Visible,
        Showing,
        Hiding,
        Reversing,
        Hidden,
    }

    private Phase _phase;
    private long _since;
    private ChromeOpacity _from = ChromeOpacity.Shown;
    private long? _deadline;
    private long? _scripted;
    private bool _timed;

    /// <summary>When the hide is due, or null when nothing will hide the controls on its own.</summary>
    public long? Deadline => _deadline;

    /// <summary>
    /// Shows the controls, settled, as Now Playing opens at <paramref name="shownAt"/>. With
    /// <paramref name="timed"/> false, as in a capture, they never hide on their own.
    /// </summary>
    public void Reset(long shownAt, bool timed)
    {
        _phase = Phase.Visible;
        _from = ChromeOpacity.Shown;
        _timed = timed;
        _deadline = timed ? shownAt + MotionClock.Ticks(BassoonNowPlaying.HideAfterSeconds) : null;
        _scripted = null;
    }

    /// <summary>Hides the controls outright, as if the hide had finished long ago, and stops the timer.</summary>
    public void SetHidden()
    {
        _phase = Phase.Hidden;
        _from = ChromeOpacity.None;
        _deadline = null;
        _scripted = null;
    }

    /// <summary>An input that counts, at <paramref name="at"/>: restarts the wait and brings the controls back.</summary>
    public void Input(long at)
    {
        switch (_phase)
        {
            case Phase.Hiding when Seconds(at - _since) < BassoonNowPlaying.ReversalWindowSeconds:
                _from = Evaluate(at);
                _phase = Phase.Reversing;
                _since = at;
                break;
            case Phase.Hiding or Phase.Hidden:
                _from = ChromeOpacity.None;
                _phase = Phase.Showing;
                _since = at;
                break;
        }

        _deadline = _timed ? at + MotionClock.Ticks(BassoonNowPlaying.HideAfterSeconds) : null;
    }

    /// <summary>Queues an input that counts for <paramref name="at"/>, applied once the clock reaches it.</summary>
    public void ScriptInput(long at) => _scripted = at;

    /// <summary>Whether the hide is due at <paramref name="now"/>.</summary>
    public bool Due(long now)
        => _deadline is { } deadline && now >= deadline && _phase is not (Phase.Hiding or Phase.Hidden);

    /// <summary>The pointer rests on a control that holds them, so the controls stay and the wait starts again.</summary>
    public void Rearm()
    {
        if (_deadline is { } deadline)
        {
            _deadline = deadline + MotionClock.Ticks(BassoonNowPlaying.HideAfterSeconds);
        }
    }

    /// <summary>Starts the hide at <paramref name="at"/>, from wherever each group is then.</summary>
    public void HideAt(long at)
    {
        _from = Evaluate(at);
        _phase = Phase.Hiding;
        _since = at;
        _deadline = null;
    }

    /// <summary>Applies a scripted input that has come due and settles a finished move, so the state stays small.</summary>
    public void Advance(long now)
    {
        if (_scripted is { } at && now >= at)
        {
            _scripted = null;
            Input(at);
        }

        var seconds = Seconds(now - _since);
        switch (_phase)
        {
            case Phase.Showing when seconds >= BassoonNowPlaying.ShowContentsSeconds:
            case Phase.Reversing when seconds >= ReversalSeconds:
                _phase = Phase.Visible;
                _from = ChromeOpacity.Shown;
                break;
            case Phase.Hiding when seconds >= BassoonNowPlaying.HideSlowSeconds:
                _phase = Phase.Hidden;
                _from = ChromeOpacity.None;
                break;
        }
    }

    /// <summary>Each group's opacity at <paramref name="now"/>.</summary>
    public ChromeOpacity Evaluate(long now)
    {
        var s = Seconds(now - _since);
        return _phase switch
        {
            Phase.Showing => new ChromeOpacity(
                BassoonNowPlaying.SineOut(s, BassoonNowPlaying.ShowFastSeconds),
                BassoonNowPlaying.SineOut(s, BassoonNowPlaying.ShowBoxSeconds),
                BassoonNowPlaying.SineOut(s, BassoonNowPlaying.ShowScrimSeconds),
                BassoonNowPlaying.SineOut(s, BassoonNowPlaying.ShowContentsSeconds)),
            Phase.Hiding => new ChromeOpacity(
                _from.Fast * BassoonNowPlaying.HideFast(s),
                _from.Box * BassoonNowPlaying.HideSlow(s),
                _from.Scrim * BassoonNowPlaying.HideSlow(s),
                0),
            Phase.Reversing => new ChromeOpacity(
                Toward(_from.Fast, BassoonNowPlaying.SineOut(s, BassoonNowPlaying.ReverseFastSeconds)),
                Toward(_from.Box, BassoonNowPlaying.SineInOut(s, BassoonNowPlaying.ReverseBoxSeconds)),
                Toward(_from.Scrim, BassoonNowPlaying.SineOut(s - BassoonNowPlaying.ReverseScrimHoldSeconds, BassoonNowPlaying.ReverseScrimSeconds)),
                BassoonNowPlaying.SineOut(s, BassoonNowPlaying.ReverseContentsSeconds)),
            Phase.Hidden => ChromeOpacity.None,
            _ => ChromeOpacity.Shown,
        };
    }

    private static double ReversalSeconds => Math.Max(
        Math.Max(BassoonNowPlaying.ReverseFastSeconds, BassoonNowPlaying.ReverseBoxSeconds),
        Math.Max(BassoonNowPlaying.ReverseScrimHoldSeconds + BassoonNowPlaying.ReverseScrimSeconds, BassoonNowPlaying.ReverseContentsSeconds));

    private static double Toward(double from, double progress) => from + ((1 - from) * progress);

    private static double Seconds(long ticks) => ticks / (double)System.Diagnostics.Stopwatch.Frequency;
}

/// <summary>
/// The queue button's show and hide of the queue, on the motion clock. Hiding drops the songs at
/// once and fades the box slowly; showing eases both in, the box sooner than the songs. A press
/// mid-fade turns it round from where it is.
/// </summary>
internal sealed class QueueToggle
{
    private long _since;
    private double _box = 1;
    private double _contents = 1;
    private bool _moving;

    /// <summary>Whether the queue is showing or on its way in.</summary>
    public bool Open { get; private set; } = true;

    /// <summary>Opens the queue, settled, as Now Playing opens.</summary>
    public void Reset()
    {
        Open = true;
        _box = _contents = 1;
        _moving = false;
    }

    /// <summary>Hides the queue, settled, as if its button had been pressed long ago.</summary>
    public void SetClosed()
    {
        Open = false;
        _box = _contents = 0;
        _moving = false;
    }

    /// <summary>Hides a showing queue, or shows a hidden one, from <paramref name="at"/>.</summary>
    public void Toggle(long at)
    {
        (_box, _contents) = Evaluate(at);
        Open = !Open;
        _since = at;
        _moving = true;
    }

    /// <summary>Settles a finished fade.</summary>
    public void Advance(long now)
    {
        var done = Open ? BassoonNowPlaying.ShowContentsSeconds : BassoonNowPlaying.HideSlowSeconds;
        if (_moving && Seconds(now - _since) >= done)
        {
            _moving = false;
            _box = _contents = Open ? 1 : 0;
        }
    }

    /// <summary>The box's and the songs' opacity at <paramref name="now"/>, before the controls' own hide.</summary>
    public (double Box, double Contents) Evaluate(long now)
    {
        if (!_moving)
        {
            return (_box, _contents);
        }

        var s = Seconds(now - _since);
        return Open
            ? (_box + ((1 - _box) * BassoonNowPlaying.SineOut(s, BassoonNowPlaying.ShowBoxSeconds)),
               _contents + ((1 - _contents) * BassoonNowPlaying.SineOut(s, BassoonNowPlaying.ShowContentsSeconds)))
            : (_box * BassoonNowPlaying.HideSlow(s), 0);
    }

    private static double Seconds(long ticks) => ticks / (double)System.Diagnostics.Stopwatch.Frequency;
}
