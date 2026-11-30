using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

/// <summary>Where the bar's moving parts go: the bar's centre line and the client size.</summary>
internal sealed record BarClockProps
{
    /// <summary>The window's horizontal centre, in DIPs. Not snapped.</summary>
    public double CentreX { get; init; }

    /// <summary>The client width, in DIPs.</summary>
    public double Width { get; init; }

    /// <summary>The client height, in DIPs.</summary>
    public double Height { get; init; }

    /// <summary>Now Playing's layout: the text and line start further left, with no equaliser.</summary>
    public bool NowPlaying { get; init; }

    /// <summary>Whether the pointer is over Now Playing's progress line, which then shows a thumb.</summary>
    public bool Hover { get; init; }
}

/// <summary>
/// The bar's moving parts: the cycling title, the elapsed and remaining times, the progress
/// line and the corner equaliser. It redraws every frame while a song is loaded, and stays
/// still when the fixture pins the clock.
/// </summary>
internal sealed class BarClock : Component<BarClockProps>
{
    public override Element Render()
    {
        var p = Props;
        var px = UseContext(BassoonContexts.Pixels);
        var pagePalette = UseContext(BassoonContexts.Palette);
        var palette = p.NowPlaying ? BassoonBar.OverPicture(pagePalette) : pagePalette;
        var reduced = UseContext(BassoonContexts.ReducedMotion);
        var engine = UseContext(BassoonContexts.Playback);
        var hold = UseContext(ChromeHold.Context);
        var snap = UseExternalStore(engine.Subscribe, () => engine.Snapshot);
        var (_, setNow) = UseState(0L, threadSafe: true);
        var ticking = snap.Track is not null && !snap.Pinned;
        UseEffect(() =>
        {
            if (!ticking)
            {
                return () => { };
            }

            return Ticker.Start(BassoonMotion.BarFrame, () => setNow(MotionClock.Now));
        }, ticking);

        var now = MotionClock.Now;
        var cx = p.CentreX;
        var h = p.Height;
        var np = p.NowPlaying;
        var (elapsed, remaining, progress) = snap.TimesAt(now);
        var (title, from, opacity) = snap.BarTitleAt(now);

        var pen = cx + (np ? BassoonNowPlaying.BarTitlePen : BassoonMetrics.BarTitlePen);
        var titleTop = px.TopForBaseline(BassoonType.BarTitle, h - BassoonMetrics.BarTitleBaselineFromBottom);
        var fade = np ? BassoonNowPlaying.BarTitleFadeWidth : BassoonMetrics.BarTitleFadeWidth;
        var fromText = from is null || opacity >= 1
            ? null
            : BassoonType.Text(from, BassoonType.BarTitle, palette.BarTitle, fade)
                .Canvas(pen, titleTop).Opacity(1 - opacity).WithKey("from");
        var titleText = string.IsNullOrEmpty(title)
            ? null
            : BassoonType.Text(title, BassoonType.BarTitle, palette.BarTitle, fade)
                .Canvas(pen, titleTop).Opacity(opacity).HoldsChrome(hold).WithKey("title");

        var timeBaseline = h - BassoonMetrics.TimeBaselineFromBottom;
        var elapsedText = string.IsNullOrEmpty(elapsed)
            ? null
            : BassoonType.Text(elapsed, BassoonType.BarElapsed, palette.BarElapsed)
                .Canvas(cx + (np ? BassoonNowPlaying.ElapsedPen : BassoonMetrics.ElapsedPen),
                    px.TopForBaseline(BassoonType.BarElapsed, timeBaseline))
                .WithKey("elapsed");
        var remainingText = string.IsNullOrEmpty(remaining)
            ? null
            : BassoonType.Text(remaining, BassoonType.BarRemaining, palette.BarRemaining)
                .Canvas(
                    cx + BassoonMetrics.RemainingRight - TextMeasure.Width(remaining, BassoonType.BarRemaining),
                    px.TopForBaseline(BassoonType.BarRemaining, timeBaseline))
                .WithKey("remaining");

        var lineTop = h - BassoonMetrics.ProgressTopFromBottom;
        var lineHeight = BassoonMetrics.ProgressHeight;
        var track = BassoonGlyphs.ExactRect(
            px, cx + (np ? BassoonNowPlaying.ProgressTrackLeft : BassoonMetrics.ProgressTrackLeft), lineTop,
            np ? BassoonNowPlaying.ProgressTrackWidth : BassoonMetrics.ProgressTrackWidth, lineHeight,
            palette.ProgressTrack).HoldsChrome(hold).WithKey("track");
        var fillLeft = cx + (np ? BassoonNowPlaying.ProgressFillLeft : BassoonMetrics.ProgressFillLeft);
        var travel = np ? BassoonNowPlaying.ProgressFillTravel : BassoonMetrics.ProgressFillTravel;
        var fraction = Math.Clamp(progress, 0, 1);
        var fillWidth = Math.Floor(travel * fraction);
        Element? fill;
        Element? playhead;
        Element? thumb = null;
        if (np && p.Hover)
        {
            // Under the pointer a white thumb covers the playhead's column and one either side.
            // The fill stops short of it and the black column moves to just past it.
            var thumbLeft = Math.Floor(fillLeft + (travel * fraction)) - Math.Floor(BassoonNowPlaying.ProgressThumbWidth / 2);
            var thumbTop = h - BassoonNowPlaying.ProgressThumbTopFromBottom;
            var hoverFill = thumbLeft - fillLeft;
            fill = hoverFill < 1
                ? null
                : BassoonGlyphs.ExactRect(px, fillLeft, lineTop, hoverFill, lineHeight, palette.ProgressFill).WithKey("fill");
            thumb = BassoonGlyphs.ExactRect(
                px, thumbLeft, thumbTop, BassoonNowPlaying.ProgressThumbWidth, BassoonNowPlaying.ProgressThumbHeight,
                palette.ProgressFill).WithKey("thumb");
            playhead = BassoonGlyphs.ExactRect(
                px, thumbLeft + BassoonNowPlaying.ProgressThumbWidth, thumbTop, BassoonMetrics.ProgressPlayheadWidth,
                BassoonNowPlaying.ProgressThumbHeight, palette.ProgressPlayhead).WithKey("playhead");
        }
        else
        {
            fill = fillWidth < 1
                ? null
                : BassoonGlyphs.ExactRect(px, fillLeft, lineTop, fillWidth, lineHeight, palette.ProgressFill).WithKey("fill");
            playhead = fillWidth < 1
                ? null
                : BassoonGlyphs.ExactRect(
                    px, fillLeft + fillWidth, lineTop, BassoonMetrics.ProgressPlayheadWidth, lineHeight,
                    palette.ProgressPlayhead).WithKey("playhead");
        }

        // Reduced motion holds the equaliser on its first pose.
        var equalizer = !np && snap.State is PlaybackState.Playing or PlaybackState.Paused or PlaybackState.Loading
            ? BassoonGlyphs.Bars(
                px,
                p.Width - BassoonMetrics.CornerEqualizerLeftFromRight,
                h - BassoonMetrics.CornerEqualizerBottomFromBottom,
                BassoonMetrics.CornerEqualizerPoses[reduced ? 0 : snap.PoseAt(now)],
                palette.CornerEqualizer).WithKey("equalizer")
            : null;

        return Canvas(fromText, titleText, elapsedText, remainingText, track, fill, playhead, thumb, equalizer)
            .IsHitTestVisible(false);
    }
}
