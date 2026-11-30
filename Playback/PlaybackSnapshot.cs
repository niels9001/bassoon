using System.Diagnostics;
using System.Globalization;

namespace Bassoon;

/// <summary>What the player is doing.</summary>
internal enum PlaybackState
{
    /// <summary>Nothing is queued. The bar shows its idle face.</summary>
    Idle,

    /// <summary>A song is opening. The bar already shows it, with the pause glyph.</summary>
    Loading,

    Playing,
    Paused,

    /// <summary>
    /// The song was stopped. The bar shows it at 0:00 with the play glyph; Previous and Next
    /// are off. Play starts it again.
    /// </summary>
    Stopped,

    /// <summary>
    /// The queue ran out. The bar shows the last song at its end with the play glyph; Previous
    /// and Next are off. Play starts the queue again.
    /// </summary>
    Ended,
}

/// <summary>A short message the bar shows in its toast slot.</summary>
internal enum PlaybackHint
{
    None,

    /// <summary>The song's file isn't on disk, as in the demo library before its audio is fetched.</summary>
    MissingAudio,

    /// <summary>The file is there but couldn't be played.</summary>
    CantPlay,
}

/// <summary>
/// One immutable reading of the player, published by <see cref="PlaybackEngine"/> and read
/// through <c>UseExternalStore</c>.
/// </summary>
/// <remarks>
/// The position isn't republished every frame. <see cref="Position"/> is exact at
/// <see cref="PositionStamp"/>, a <see cref="Stopwatch"/> timestamp, and <see cref="PositionAt"/>
/// carries it forward while the song plays. A pinned reading (<c>--playing</c>) never moves, so
/// the playing state captures the same way every time.
/// </remarks>
internal sealed record PlaybackSnapshot
{
    public static readonly PlaybackSnapshot None = new();

    public Track? Track { get; init; }

    /// <summary>The songs queued, in album or list order. <see cref="Index"/> is the current one.</summary>
    public IReadOnlyList<Track> Queue { get; init; } = [];

    public int Index { get; init; } = -1;
    public PlaybackState State { get; init; }

    /// <summary>The position at <see cref="PositionStamp"/>.</summary>
    public TimeSpan Position { get; init; }

    public long PositionStamp { get; init; }

    /// <summary>True when <c>--playing</c> froze the player at a fixed song and position.</summary>
    public bool Pinned { get; init; }

    public TimeSpan Duration { get; init; }

    /// <summary>Volume, 0 to 100.</summary>
    public int Volume { get; init; } = 50;

    public bool Shuffle { get; init; }
    public bool Repeat { get; init; }
    public PlaybackHint Hint { get; init; }

    /// <summary>When the current song started, as a <see cref="Stopwatch"/> timestamp. The bar title cycles from here.</summary>
    public long TrackStarted { get; init; }

    /// <summary>
    /// When the song last started opening, as a <see cref="Stopwatch"/> timestamp. Usually
    /// <see cref="TrackStarted"/>; a song remembered from the last run opens again later, while
    /// its title cycle carries on.
    /// </summary>
    public long OpeningStarted { get; init; }

    /// <summary>
    /// The albums played, as ids, the last played first and each once. Quickplay shows them in
    /// its history column. A new list is published whenever it changes, so equality stays cheap.
    /// </summary>
    public IReadOnlyList<string> History { get; init; } = [];

    /// <summary>
    /// What is pinned to Quickplay, the last pinned first, at most <see cref="PlaybackEngine.MaxPins"/>.
    /// Like <see cref="History"/>, a new list is published whenever it changes.
    /// </summary>
    public IReadOnlyList<QuickplayPin> QuickplayPins { get; init; } = [];

    /// <summary>The bar title shown when the song changed, which the new title fades in over.</summary>
    public string? FadeFrom { get; init; }

    /// <summary>
    /// Play time banked at <see cref="PlayClockStamp"/>: the time spent playing or opening, over
    /// every song so far. The corner equaliser steps on it, so it freezes on pause.
    /// </summary>
    public TimeSpan PlayClock { get; init; }

    public long PlayClockStamp { get; init; }

    /// <summary>True when a song comes before this one in the play order, counting the wrap when repeat is on.</summary>
    public bool HasPrevious { get; init; }

    /// <summary>True while a song plays or opens. The bar shows the pause glyph.</summary>
    public bool IsActive => State is PlaybackState.Playing or PlaybackState.Loading;

    /// <summary>The play clock runs while a song plays or opens. A pinned reading never moves.</summary>
    public bool ClockRuns => IsActive && !Pinned;

    /// <summary>Play and pause act whenever there is a song.</summary>
    public bool CanPlay => Track is not null && State != PlaybackState.Idle;

    /// <summary>Previous acts while a song plays or opens, or when paused with a song before this one.</summary>
    public bool CanPrevious => IsActive || (State == PlaybackState.Paused && HasPrevious);

    /// <summary>Next acts while a song plays, opens or is paused.</summary>
    public bool CanNext => State is PlaybackState.Playing or PlaybackState.Loading or PlaybackState.Paused;

    /// <summary>The play clock at <paramref name="now"/>, a <see cref="Stopwatch"/> timestamp.</summary>
    public TimeSpan PlayClockAt(long now) => ClockRuns ? PlayClock + Stopwatch.GetElapsedTime(PlayClockStamp, now) : PlayClock;

    /// <summary>
    /// True when the bar shows "Opening..." in place of the elapsed time at
    /// <paramref name="now"/>: the song is still opening <see cref="BassoonMotion.OpeningAfter"/>
    /// after it started.
    /// </summary>
    public bool IsOpeningAt(long now) =>
        State == PlaybackState.Loading && !Pinned && Stopwatch.GetElapsedTime(OpeningStarted, now) >= BassoonMotion.OpeningAfter;

    /// <summary>The position at <paramref name="now"/>, a <see cref="Stopwatch"/> timestamp.</summary>
    public TimeSpan PositionAt(long now)
    {
        if (State != PlaybackState.Playing || Pinned)
        {
            return Position;
        }

        var position = Position + Stopwatch.GetElapsedTime(PositionStamp, now);
        return Duration > TimeSpan.Zero && position > Duration ? Duration : position;
    }

    /// <summary>
    /// The bar's times at <paramref name="now"/>: elapsed (or "Opening..."), remaining with its
    /// minus sign, and how far through the song it is, 0 to 1. Both times are whole seconds,
    /// rounded down.
    /// </summary>
    public (string Elapsed, string Remaining, double Progress) TimesAt(long now)
    {
        var duration = Duration > TimeSpan.Zero ? Duration : TimeSpan.Zero;
        var position = PositionAt(now);
        position = position < TimeSpan.Zero ? TimeSpan.Zero : position > duration ? duration : position;
        var elapsed = IsOpeningAt(now) ? "Opening..." : Clock(position);
        var progress = duration > TimeSpan.Zero ? position / duration : 0;
        return (elapsed, "-" + Clock(duration - position), progress);
    }

    /// <summary>The bar title's text in <paramref name="stage"/>: 0 the song, 1 the artist, 2 the album.</summary>
    public string TitleStage(int stage) => Track is null ? "" : stage switch
    {
        0 => Track.Title,
        1 => Track.Artist.Name,
        _ => Track.Album.Title,
    };

    /// <summary>The bar title's text at <paramref name="now"/>.</summary>
    public string TitleAt(long now) => TitleStage((int)((long)(CycleAt(now) / BassoonMotion.BarTitleStage) % 3));

    /// <summary>
    /// The bar title at <paramref name="now"/>: the current text, the text it is fading from
    /// (null when there is none) and the current text's opacity. The old text fades out as the
    /// new one fades in.
    /// </summary>
    public (string Text, string? From, double Opacity) BarTitleAt(long now)
    {
        if (Track is null)
        {
            return ("", null, 0);
        }

        var cycle = CycleAt(now);
        var stageIndex = (long)(cycle / BassoonMotion.BarTitleStage);
        var stage = (int)(stageIndex % 3);
        var into = cycle - (stageIndex * BassoonMotion.BarTitleStage);
        var from = stageIndex == 0 ? FadeFrom : TitleStage((stage + 2) % 3);
        return (TitleStage(stage), from, BassoonMotion.BarTitleFade(into.TotalSeconds));
    }

    /// <summary>
    /// The corner equaliser's pose, 0 to 9, at <paramref name="now"/>. It steps on the play
    /// clock, so it moves while a song plays or opens and holds its pose otherwise.
    /// </summary>
    public int PoseAt(long now)
    {
        var clock = Pinned ? Position : PlayClockAt(now);
        return (int)(clock.Ticks / BassoonMotion.EqualizerPose.Ticks % 10);
    }

    // Time into the title cycle, which starts at the track change. A pinned reading uses its fixed
    // position plus the cycle's lead on the song, so a capture shows the same stage every time.
    private TimeSpan CycleAt(long now) => Pinned ? Position + BassoonMotion.BarTitleLead : Stopwatch.GetElapsedTime(TrackStarted, now);

    // m:ss, whole seconds rounded down.
    private static string Clock(TimeSpan time)
    {
        var seconds = (long)Math.Floor(time.TotalSeconds);
        return string.Create(CultureInfo.InvariantCulture, $"{seconds / 60}:{seconds % 60:00}");
    }
}
