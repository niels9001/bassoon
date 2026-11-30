using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

/// <summary>Props for <see cref="QueueOverlay"/>.</summary>
internal sealed record QueueOverlayProps
{
    /// <summary>The box and its pointer.</summary>
    public double BoxOpacity { get; init; } = 1;

    /// <summary>Everything inside the box.</summary>
    public double ContentOpacity { get; init; } = 1;

    /// <summary>When Now Playing's entry began, a <see cref="MotionClock"/> reading; null shows the queue at once.</summary>
    public long? EntryStart { get; init; }
}

/// <summary>
/// Now Playing's queue: a dark box over the picture that points down at the bar's queue
/// button. The playing song sits on a lighter band with an equaliser and a heart; the song
/// after it follows, then a save-as-playlist pill. Nothing in it takes input yet.
/// </summary>
internal sealed class QueueOverlay : Component<QueueOverlayProps>
{
    public override Element Render()
    {
        var p = Props;
        var px = UseContext(BassoonContexts.Pixels);
        var library = UseContext(BassoonContexts.Library);
        var engine = UseContext(BassoonContexts.Playback);
        var client = UseContext(BassoonContexts.Client);
        var snap = UseExternalStore(engine.Subscribe, () => engine.Snapshot);
        var (width, height) = UseExternalStore(client.Subscribe, () => client.Size);

        // The entry: the box fades in first, then its contents.
        var (_, bump) = UseReducer(0);
        var end = p.EntryStart + MotionClock.Ticks(BassoonNowPlaying.QueueContentsFadeTo);
        UseEffect(FrameClock.Until(end, () => bump(static n => n + 1)), end);
        var t = FrameClock.Since(p.EntryStart);
        var boxFade = FrameClock.Progress(t, BassoonNowPlaying.QueueBoxFadeFrom,
            BassoonNowPlaying.QueueBoxFadeTo - BassoonNowPlaying.QueueBoxFadeFrom);
        var contentsFade = FrameClock.CubicOut(FrameClock.Progress(t, BassoonNowPlaying.QueueContentsFadeFrom,
            BassoonNowPlaying.QueueContentsFadeTo - BassoonNowPlaying.QueueContentsFadeFrom));

        // The box is anchored to the bottom-right corner, over the bar's queue button.
        var left = width - BassoonNowPlaying.QueueLeftFromRight;
        var top = height - BassoonNowPlaying.QueueTopFromBottom;
        var box = BassoonGlyphs.At(BassoonGlyph.QueueBox, px, left, top, BassoonNowPlaying.QueueBox)
            .Opacity(p.BoxOpacity * boxFade)
            .WithKey("box");

        var track = snap.Track ?? DemoLibrary.DefaultTrack(library) ?? library.Tracks.FirstOrDefault();
        var contents = p.ContentOpacity <= 0 || track is null
            ? null
            : Contents(px, left, top, track, Next(snap)).Opacity(p.ContentOpacity * contentsFade).WithKey("contents");

        return Canvas(box, contents)
            .IsHitTestVisible(false)
            .AccessibilityHidden();
    }

    /// <summary>The song after the playing one, if the queue has one.</summary>
    private static Track? Next(PlaybackSnapshot snap)
    {
        var count = snap.Queue.Count;
        if (snap.Index < 0 || count == 0)
        {
            return null;
        }

        var next = snap.Index + 1;
        if (next < count)
        {
            return snap.Queue[next];
        }

        return snap.Repeat && count > 1 ? snap.Queue[0] : null;
    }

    private static Element Contents(PixelSnap px, double left, double top, Track track, Track? next)
    {
        var pen = left + BassoonNowPlaying.QueuePen;
        var fade = BassoonNowPlaying.QueueTextWidth;

        Element Line(string text, TypeRole role, Windows.UI.Color color, double baseline, string key)
            => BassoonType.Text(text, role, color, fade)
                .Canvas(pen, px.TopForBaseline(role, top + baseline))
                .WithKey(key);

        var band = BassoonGlyphs.ExactRect(
            px,
            left + BassoonNowPlaying.QueueBandLeft,
            top + BassoonNowPlaying.QueueBandTop,
            BassoonNowPlaying.QueueBandWidth,
            BassoonNowPlaying.QueueBandHeight,
            BassoonNowPlaying.QueueBand).WithKey("band");

        var bars = BassoonGlyphs.Bars(
            px,
            left + BassoonNowPlaying.QueueBarsLeft,
            top + BassoonNowPlaying.QueueBarsBottom,
            BassoonMetrics.PlayingRowBars,
            BassoonColors.OverlayEqualizer).WithKey("bars");

        var ringLeft = left + BassoonNowPlaying.QueueHeartRingLeft;
        var ringTop = top + BassoonNowPlaying.QueueHeartRingTop;
        var disc = BassoonGlyphs.At(BassoonGlyph.QueueHeartDisc, px, ringLeft, ringTop, BassoonNowPlaying.QueueHeartRingFill)
            .WithKey("heart-disc");
        var ring = BassoonGlyphs.At(BassoonGlyph.QueueHeartRing, px, ringLeft, ringTop, BassoonNowPlaying.QueueHeartRing)
            .WithKey("heart-ring");

        // The heart's box is centred on the measured centre; the glyph keeps half its stroke
        // clear on every side.
        var heartLeft = left + BassoonNowPlaying.QueueHeartCentreX - (BassoonNowPlaying.QueueHeartWidth / 2) - (BassoonNowPlaying.QueueHeartStroke / 2);
        var heartTop = top + BassoonNowPlaying.QueueHeartCentreY - (BassoonNowPlaying.QueueHeartHeight / 2) - (BassoonNowPlaying.QueueHeartStroke / 2);
        var heart = BassoonGlyphs.At(BassoonGlyph.QueueHeart, px, heartLeft, heartTop, BassoonNowPlaying.QueuePlaying)
            .WithKey("heart");

        var pillLeft = left + BassoonNowPlaying.QueuePillLeft;
        var pillTop = top + BassoonNowPlaying.QueuePillTop;
        var pill = BassoonGlyphs.At(BassoonGlyph.QueuePill, px, pillLeft, pillTop, BassoonBrushes.QueuePill).WithKey("pill");
        var pillText = BassoonType.Text("Save as playlist", BassoonType.QueuePill, BassoonNowPlaying.QueuePillText)
            .Canvas(left + BassoonNowPlaying.QueuePillPen, px.TopForBaseline(BassoonType.QueuePill, top + BassoonNowPlaying.QueuePillBaseline))
            .WithKey("pill-text");

        return Canvas(
            band,
            bars,
            Line(track.Title, BassoonType.QueueSongTitle, BassoonNowPlaying.QueuePlaying, BassoonNowPlaying.QueueTitleBaseline, "title"),
            Line(track.Artist.Name, BassoonType.QueueArtist, BassoonNowPlaying.QueuePlaying, BassoonNowPlaying.QueueArtistBaseline, "artist"),
            disc,
            ring,
            heart,
            next is null
                ? null
                : Line(next.Title, BassoonType.QueueSongTitle, BassoonNowPlaying.QueueNextTitle, BassoonNowPlaying.QueueNextTitleBaseline, "next-title"),
            next is null
                ? null
                : Line(next.Artist.Name, BassoonType.QueueArtist, BassoonNowPlaying.QueueNextArtist, BassoonNowPlaying.QueueNextArtistBaseline, "next-artist"),
            pill,
            pillText);
    }
}
