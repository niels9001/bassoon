using static Microsoft.UI.Reactor.Factories;

namespace Zune;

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
        var px = UseContext(ZuneContexts.Pixels);
        var library = UseContext(ZuneContexts.Library);
        var engine = UseContext(ZuneContexts.Playback);
        var client = UseContext(ZuneContexts.Client);
        var snap = UseExternalStore(engine.Subscribe, () => engine.Snapshot);
        var (width, height) = UseExternalStore(client.Subscribe, () => client.Size);

        // The entry: the box fades in first, then its contents.
        var (_, bump) = UseReducer(0);
        var end = p.EntryStart + MotionClock.Ticks(ZuneNowPlaying.QueueContentsFadeTo);
        UseEffect(FrameClock.Until(end, () => bump(static n => n + 1)), end);
        var t = FrameClock.Since(p.EntryStart);
        var boxFade = FrameClock.Progress(t, ZuneNowPlaying.QueueBoxFadeFrom,
            ZuneNowPlaying.QueueBoxFadeTo - ZuneNowPlaying.QueueBoxFadeFrom);
        var contentsFade = FrameClock.CubicOut(FrameClock.Progress(t, ZuneNowPlaying.QueueContentsFadeFrom,
            ZuneNowPlaying.QueueContentsFadeTo - ZuneNowPlaying.QueueContentsFadeFrom));

        // The box is anchored to the bottom-right corner, over the bar's queue button.
        var left = width - ZuneNowPlaying.QueueLeftFromRight;
        var top = height - ZuneNowPlaying.QueueTopFromBottom;
        var box = ZuneGlyphs.At(ZuneGlyph.QueueBox, px, left, top, ZuneNowPlaying.QueueBox)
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
        var pen = left + ZuneNowPlaying.QueuePen;
        var fade = ZuneNowPlaying.QueueTextWidth;

        Element Line(string text, TypeRole role, Windows.UI.Color color, double baseline, string key)
            => ZuneType.Text(text, role, color, fade)
                .Canvas(pen, px.TopForBaseline(role, top + baseline))
                .WithKey(key);

        var band = ZuneGlyphs.ExactRect(
            px,
            left + ZuneNowPlaying.QueueBandLeft,
            top + ZuneNowPlaying.QueueBandTop,
            ZuneNowPlaying.QueueBandWidth,
            ZuneNowPlaying.QueueBandHeight,
            ZuneNowPlaying.QueueBand).WithKey("band");

        var bars = ZuneGlyphs.Bars(
            px,
            left + ZuneNowPlaying.QueueBarsLeft,
            top + ZuneNowPlaying.QueueBarsBottom,
            ZuneMetrics.PlayingRowBars,
            ZuneColors.OverlayEqualizer).WithKey("bars");

        var ringLeft = left + ZuneNowPlaying.QueueHeartRingLeft;
        var ringTop = top + ZuneNowPlaying.QueueHeartRingTop;
        var disc = ZuneGlyphs.At(ZuneGlyph.QueueHeartDisc, px, ringLeft, ringTop, ZuneNowPlaying.QueueHeartRingFill)
            .WithKey("heart-disc");
        var ring = ZuneGlyphs.At(ZuneGlyph.QueueHeartRing, px, ringLeft, ringTop, ZuneNowPlaying.QueueHeartRing)
            .WithKey("heart-ring");

        // The heart's box is centred on the measured centre; the glyph keeps half its stroke
        // clear on every side.
        var heartLeft = left + ZuneNowPlaying.QueueHeartCentreX - (ZuneNowPlaying.QueueHeartWidth / 2) - (ZuneNowPlaying.QueueHeartStroke / 2);
        var heartTop = top + ZuneNowPlaying.QueueHeartCentreY - (ZuneNowPlaying.QueueHeartHeight / 2) - (ZuneNowPlaying.QueueHeartStroke / 2);
        var heart = ZuneGlyphs.At(ZuneGlyph.QueueHeart, px, heartLeft, heartTop, ZuneNowPlaying.QueuePlaying)
            .WithKey("heart");

        var pillLeft = left + ZuneNowPlaying.QueuePillLeft;
        var pillTop = top + ZuneNowPlaying.QueuePillTop;
        var pill = ZuneGlyphs.At(ZuneGlyph.QueuePill, px, pillLeft, pillTop, ZuneBrushes.QueuePill).WithKey("pill");
        var pillText = ZuneType.Text("Save as playlist", ZuneType.QueuePill, ZuneNowPlaying.QueuePillText)
            .Canvas(left + ZuneNowPlaying.QueuePillPen, px.TopForBaseline(ZuneType.QueuePill, top + ZuneNowPlaying.QueuePillBaseline))
            .WithKey("pill-text");

        return Canvas(
            band,
            bars,
            Line(track.Title, ZuneType.QueueSongTitle, ZuneNowPlaying.QueuePlaying, ZuneNowPlaying.QueueTitleBaseline, "title"),
            Line(track.Artist.Name, ZuneType.QueueArtist, ZuneNowPlaying.QueuePlaying, ZuneNowPlaying.QueueArtistBaseline, "artist"),
            disc,
            ring,
            heart,
            next is null
                ? null
                : Line(next.Title, ZuneType.QueueSongTitle, ZuneNowPlaying.QueueNextTitle, ZuneNowPlaying.QueueNextTitleBaseline, "next-title"),
            next is null
                ? null
                : Line(next.Artist.Name, ZuneType.QueueArtist, ZuneNowPlaying.QueueNextArtist, ZuneNowPlaying.QueueNextArtistBaseline, "next-artist"),
            pill,
            pillText);
    }
}
