using static Microsoft.UI.Reactor.Factories;

namespace Zune;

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
        var px = UseContext(ZuneContexts.Pixels);
        var pagePalette = UseContext(ZuneContexts.Palette);
        var palette = p.NowPlaying ? ZuneBar.OverPicture(pagePalette) : pagePalette;
        var reduced = UseContext(ZuneContexts.ReducedMotion);
        var engine = UseContext(ZuneContexts.Playback);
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

            return Ticker.Start(ZuneMotion.BarFrame, () => setNow(MotionClock.Now));
        }, ticking);

        var now = MotionClock.Now;
        var cx = p.CentreX;
        var h = p.Height;
        var np = p.NowPlaying;
        var (elapsed, remaining, progress) = snap.TimesAt(now);
        var (title, from, opacity) = snap.BarTitleAt(now);

        var pen = cx + (np ? ZuneNowPlaying.BarTitlePen : ZuneMetrics.BarTitlePen);
        var titleTop = px.TopForBaseline(ZuneType.BarTitle, h - ZuneMetrics.BarTitleBaselineFromBottom);
        var fade = np ? ZuneNowPlaying.BarTitleFadeWidth : ZuneMetrics.BarTitleFadeWidth;
        var fromText = from is null || opacity >= 1
            ? null
            : ZuneType.Text(from, ZuneType.BarTitle, palette.BarTitle, fade)
                .Canvas(pen, titleTop).Opacity(1 - opacity).WithKey("from");
        var titleText = string.IsNullOrEmpty(title)
            ? null
            : ZuneType.Text(title, ZuneType.BarTitle, palette.BarTitle, fade)
                .Canvas(pen, titleTop).Opacity(opacity).HoldsChrome(hold).WithKey("title");

        var timeBaseline = h - ZuneMetrics.TimeBaselineFromBottom;
        var elapsedText = string.IsNullOrEmpty(elapsed)
            ? null
            : ZuneType.Text(elapsed, ZuneType.BarElapsed, palette.BarElapsed)
                .Canvas(cx + (np ? ZuneNowPlaying.ElapsedPen : ZuneMetrics.ElapsedPen),
                    px.TopForBaseline(ZuneType.BarElapsed, timeBaseline))
                .WithKey("elapsed");
        var remainingText = string.IsNullOrEmpty(remaining)
            ? null
            : ZuneType.Text(remaining, ZuneType.BarRemaining, palette.BarRemaining)
                .Canvas(
                    cx + ZuneMetrics.RemainingRight - TextMeasure.Width(remaining, ZuneType.BarRemaining),
                    px.TopForBaseline(ZuneType.BarRemaining, timeBaseline))
                .WithKey("remaining");

        var lineTop = h - ZuneMetrics.ProgressTopFromBottom;
        var lineHeight = ZuneMetrics.ProgressHeight;
        var track = ZuneGlyphs.ExactRect(
            px, cx + (np ? ZuneNowPlaying.ProgressTrackLeft : ZuneMetrics.ProgressTrackLeft), lineTop,
            np ? ZuneNowPlaying.ProgressTrackWidth : ZuneMetrics.ProgressTrackWidth, lineHeight,
            palette.ProgressTrack).HoldsChrome(hold).WithKey("track");
        var fillLeft = cx + (np ? ZuneNowPlaying.ProgressFillLeft : ZuneMetrics.ProgressFillLeft);
        var travel = np ? ZuneNowPlaying.ProgressFillTravel : ZuneMetrics.ProgressFillTravel;
        var fraction = Math.Clamp(progress, 0, 1);
        var fillWidth = Math.Floor(travel * fraction);
        Element? fill;
        Element? playhead;
        Element? thumb = null;
        if (np && p.Hover)
        {
            // Under the pointer a white thumb covers the playhead's column and one either side.
            // The fill stops short of it and the black column moves to just past it.
            var thumbLeft = Math.Floor(fillLeft + (travel * fraction)) - Math.Floor(ZuneNowPlaying.ProgressThumbWidth / 2);
            var thumbTop = h - ZuneNowPlaying.ProgressThumbTopFromBottom;
            var hoverFill = thumbLeft - fillLeft;
            fill = hoverFill < 1
                ? null
                : ZuneGlyphs.ExactRect(px, fillLeft, lineTop, hoverFill, lineHeight, palette.ProgressFill).WithKey("fill");
            thumb = ZuneGlyphs.ExactRect(
                px, thumbLeft, thumbTop, ZuneNowPlaying.ProgressThumbWidth, ZuneNowPlaying.ProgressThumbHeight,
                palette.ProgressFill).WithKey("thumb");
            playhead = ZuneGlyphs.ExactRect(
                px, thumbLeft + ZuneNowPlaying.ProgressThumbWidth, thumbTop, ZuneMetrics.ProgressPlayheadWidth,
                ZuneNowPlaying.ProgressThumbHeight, palette.ProgressPlayhead).WithKey("playhead");
        }
        else
        {
            fill = fillWidth < 1
                ? null
                : ZuneGlyphs.ExactRect(px, fillLeft, lineTop, fillWidth, lineHeight, palette.ProgressFill).WithKey("fill");
            playhead = fillWidth < 1
                ? null
                : ZuneGlyphs.ExactRect(
                    px, fillLeft + fillWidth, lineTop, ZuneMetrics.ProgressPlayheadWidth, lineHeight,
                    palette.ProgressPlayhead).WithKey("playhead");
        }

        // Reduced motion holds the equaliser on its first pose.
        var equalizer = !np && snap.State is PlaybackState.Playing or PlaybackState.Paused or PlaybackState.Loading
            ? ZuneGlyphs.Bars(
                px,
                p.Width - ZuneMetrics.CornerEqualizerLeftFromRight,
                h - ZuneMetrics.CornerEqualizerBottomFromBottom,
                ZuneMetrics.CornerEqualizerPoses[reduced ? 0 : snap.PoseAt(now)],
                palette.CornerEqualizer).WithKey("equalizer")
            : null;

        return Canvas(fromText, titleText, elapsedText, remainingText, track, fill, playhead, thumb, equalizer)
            .IsHitTestVisible(false);
    }
}
