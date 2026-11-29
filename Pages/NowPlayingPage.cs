using System.Numerics;
using static Microsoft.UI.Reactor.Factories;

namespace Zune;

/// <summary>
/// Now Playing: the playing album in full-window form. The cover mosaic and its wash fill
/// the window, and the framed album and the track text sit in the bottom-left corner.
/// High contrast drops the mosaic and the shadows and draws the text and frame in the
/// system colours.
/// </summary>
internal sealed class NowPlayingPage : Component
{
    public override Element Render()
    {
        var palette = UseContext(ZuneContexts.Palette);
        var library = UseContext(ZuneContexts.Library);
        var reduced = UseContext(ZuneContexts.ReducedMotion);
        var options = FidelityOptions.Current;
        var px = UseContext(ZuneContexts.Pixels);
        var client = UseContext(ZuneContexts.Client);
        var (windowWidth, windowHeight) = UseExternalStore(client.Subscribe, () => client.Size);
        var (size, setSize) = UseState((Width: 0.0, Height: 0.0));
        var width = size.Width > 0 ? size.Width : windowWidth;
        var height = size.Height > 0 ? size.Height : windowHeight;

        // One layout per library: the mosaic keeps its arrangement while the window resizes.
        var layout = UseMemo(() => MosaicLayout.For(library, options.UseFixture), library);
        var engine = UseContext(ZuneContexts.Playback);
        var playback = UseExternalStore(engine.Subscribe, () => engine.Snapshot);
        var track = playback.Track ?? DemoLibrary.DefaultTrack(library) ?? library.Tracks.FirstOrDefault();

        var highContrast = palette.IsHighContrast;
        var noShadow = options.NoShadows || highContrast;
        var foreground = highContrast ? palette.Text : ZuneNowPlaying.Text;

        // The entry and the track change. Every render reads the motion clock, and the frame
        // effect re-renders until the last of them ends.
        var entry = UseContext(ZuneContexts.NowPlayingEntry);
        var lastTrack = UseRef<Track?>(null);
        var leaving = UseRef<Track?>(null);
        var changeAt = UseRef<long?>(null);
        if (track?.Id != lastTrack.Current?.Id)
        {
            // Only once the info group has started to grow: before that the entry shows the new song anyway.
            if (lastTrack.Current is not null
                && entry.Active
                && FrameClock.Since(entry.Start) >= ZuneNowPlaying.InfoScaleFrom)
            {
                changeAt.Current = MotionClock.Now;
                leaving.Current = lastTrack.Current;
            }

            lastTrack.Current = track;
        }

        var (_, bump) = UseReducer(0);
        var end = Later(
            entry.Start + MotionClock.Ticks(ZuneNowPlaying.EntrySeconds),
            changeAt.Current + MotionClock.Ticks(ZuneNowPlaying.ChangeSeconds));
        UseEffect(FrameClock.Until(end, () => bump(static n => n + 1)), end);

        // A fixture can hold the ring's tip open, placed for a pointer resting on the ring's centre.
        var tips = UseContext(ZuneTooltipService.Context);
        var forcedHeart = options.Tooltip == "heart";
        UseEffect(() =>
        {
            if (tips is null || !forcedHeart)
            {
                return () => { };
            }

            tips.Show(ZuneNowPlaying.HeartTip, new Windows.Foundation.Point(
                Math.Floor(ZuneNowPlaying.HeartRingCentreX),
                Math.Floor(height - ZuneNowPlaying.HeartRingCentreFromBottom)));
            return () => { };
        }, forcedHeart, height);

        var sinceEntry = FrameClock.Since(entry.Start);
        var sinceChange = FrameClock.Since(changeAt.Current);
        var changing = sinceChange < ZuneNowPlaying.ChangeSeconds;

        // The entry fades the block as one picture and grows it about the frame's top-left
        // corner. A track change brings it in again, even for the same album: it grows about a
        // point below and left of its centre, and each layer fades in on its own.
        float albumOpacity;
        float albumScale;
        double layerOpacity = 1;
        Vector3 albumCentre;
        if (changing)
        {
            albumOpacity = 1;
            layerOpacity = Settle(0, FrameClock.SineOut(
                FrameClock.Progress(sinceChange, 0, ZuneNowPlaying.ChangeFadeSeconds)));
            albumScale = reduced ? 1f : Settle(ZuneNowPlaying.ChangeStartScale, FrameClock.SineOut(
                FrameClock.Progress(sinceChange, 0, ZuneNowPlaying.ChangeScaleSeconds)));
            albumCentre = new Vector3(
                (float)ZuneNowPlaying.ChangeCentreX,
                (float)(height - ZuneNowPlaying.ChangeCentreFromBottom),
                0);
        }
        else
        {
            albumOpacity = Settle(0, FrameClock.SineOut(
                FrameClock.Progress(sinceEntry, ZuneNowPlaying.AlbumFadeFrom, ZuneNowPlaying.AlbumFadeSeconds)));
            albumScale = Settle(ZuneNowPlaying.AlbumStartScale, FrameClock.SineOut(
                FrameClock.Progress(sinceEntry, ZuneNowPlaying.AlbumScaleFrom, ZuneNowPlaying.AlbumScaleSeconds)));
            albumCentre = new Vector3(
                (float)ZuneNowPlaying.FrameLeft,
                (float)(height - ZuneNowPlaying.FrameFromBottom),
                0);
        }

        // The text and the heart. In the entry they grow and fade in. In a change the old ones
        // leave to the right, fading as they go, and the new ones follow from the left once
        // they are gone. Reduced motion keeps the fades and drops the movement.
        double infoOpacity;
        float infoScale;
        double infoOffset;
        if (changing)
        {
            var arrive = FrameClock.Progress(sinceChange, ZuneNowPlaying.ChangeInFrom, ZuneNowPlaying.ChangeInSeconds);
            infoOpacity = Settle(0, arrive);
            infoScale = 1f;
            infoOffset = reduced ? 0 : ZuneNowPlaying.ChangeInOffset * (1 - arrive);
        }
        else
        {
            infoOpacity = Settle(0,
                FrameClock.Progress(sinceEntry, ZuneNowPlaying.InfoFadeFrom, ZuneNowPlaying.InfoFadeSeconds));
            infoScale = reduced ? 1f : Settle(ZuneNowPlaying.InfoStartScale, FrameClock.QuadOut(
                FrameClock.Progress(sinceEntry, ZuneNowPlaying.InfoScaleFrom, ZuneNowPlaying.InfoScaleSeconds)));
            infoOffset = 0;
        }

        Element? mosaic = highContrast
            ? null
            : Component<NowPlayingMosaic, NowPlayingMosaicProps>(new NowPlayingMosaicProps
                {
                    Layout = layout,
                    Albums = library.AlbumsByDateAdded,
                    Width = width,
                    Height = height,
                    Scale = px.Scale,
                    Fixture = options.UseFixture,
                    EntryStart = entry.Start,
                    Active = entry.Active,
                    Still = reduced,
                })
                .WithKey("mosaic");

        var album = Component<AlbumBlock, AlbumBlockProps>(new AlbumBlockProps
            {
                Album = track?.Album,
                Height = height,
                NoShadow = noShadow,
                FrameColor = highContrast ? palette.Text : ZuneNowPlaying.Frame,

                // One picture while the entry fades and grows it, so the fade doesn't show the
                // layers through each other. The live layers take over once it is at rest. A
                // track change fades the live layers one by one instead.
                Flatten = !changing && (albumOpacity < 1 || albumScale < 1),
                LayerOpacity = layerOpacity,
            })
            .WithKey("album");
        var albumGroup = Grid([GridSize.Star()], [GridSize.Star()], album)
            .Opacity(albumOpacity)
            .Scale(albumScale)
            .CenterPoint(albumCentre)
            .WithKey("album-group");

        var heartColor = highContrast ? palette.Text : ZuneNowPlaying.Heart;
        var heartX = ZuneNowPlaying.HeartCentreX;
        var heartY = height - ZuneNowPlaying.HeartCentreFromBottom;
        var ringLeft = ZuneNowPlaying.HeartRingCentreX - ZuneNowPlaying.HeartRingRadius;
        var ringTop = height - ZuneNowPlaying.HeartRingCentreFromBottom - ZuneNowPlaying.HeartRingRadius;
        var (ringMargin, ringContent, ringX, ringY) = ZuneBar.Place(
            ringLeft, ringTop, ZuneNowPlaying.HeartRingSize, ZuneNowPlaying.HeartRingSize, ZuneNowPlaying.HeartHitSize, px);
        var infoCentre = new Vector3(
            (float)ZuneNowPlaying.InfoCentreX,
            (float)(height - ZuneNowPlaying.InfoCentreFromBottom),
            0);

        // The song's text and its heart move as one group. Each song has its own, so in a change
        // the old group keeps its text and shadow while it leaves and the new one is drawn fresh.
        Element InfoGroup(Track? shown, bool current, double opacity, float scale, double offset)
        {
            var text = Component<NowPlayingText, NowPlayingTextProps>(new NowPlayingTextProps
                {
                    Track = shown,
                    Width = width,
                    Height = height,
                    NoShadow = noShadow,
                    Foreground = foreground,
                })
                .WithKey("text");

            // The ring is the button: it hears the pointer, glows and holds the tip. The heart
            // and the dark fill inside the ring never change. A leaving ring hears nothing.
            var ring = Component<ChromeButton, ChromeButtonProps>(new ChromeButtonProps
                {
                    Name = "Rating",
                    Tooltip = ZuneNowPlaying.HeartTip,
                    ItemStatus = ZuneNowPlaying.HeartTip,
                    Glyph = ZuneGlyph.AlbumHeartRing,
                    UnderGlyph = ZuneGlyph.AlbumHeartDisc,
                    UnderRest = highContrast ? palette.Page : ZuneNowPlaying.HeartRingFill,
                    Page = ZuneColors.Transparent,
                    Rest = highContrast ? palette.Text : ZuneNowPlaying.HeartRing,
                    Hover = highContrast ? palette.Text : ZuneNowPlaying.HeartRingHover,
                    GlowHover = GlyphGlow.Of(ZuneGlows.HeartHover, px, new GlowSource(ZuneGlyph.AlbumHeartRing, ringX, ringY, 1)),
                    GlowPressed = GlyphGlow.Of(ZuneGlows.HeartPressed, px, new GlowSource(ZuneGlyph.AlbumHeartRing, ringX, ringY, 1)),
                    OnClick = static () => { },
                    ExternalHover = current && forcedHeart,
                    IsEnabled = current,
                    IsTabStop = current,
                    Inert = !current,
                    Width = ZuneNowPlaying.HeartHitSize,
                    Height = ZuneNowPlaying.HeartHitSize,
                    Margin = ringMargin,
                    ContentMargin = ringContent,
                    GlyphOffsetX = ringX,
                    GlyphOffsetY = ringY,
                    ContentAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Left,
                    ContentVerticalAlignment = Microsoft.UI.Xaml.VerticalAlignment.Top,
                })
                .WithKey("heart-ring");
            var heart = Canvas(
                    ZuneGlyphs.At(ZuneGlyph.AlbumHeart, px,
                        heartX - ZuneNowPlaying.HeartReachLeft, heartY - ZuneNowPlaying.HeartReachUp, heartColor).WithKey("heart"))
                .IsHitTestVisible(false)
                .AccessibilityHidden()
                .WithKey("album-heart");
            var group = Grid([GridSize.Star()], [GridSize.Star()], text, ring, heart)
                .Opacity(opacity)
                .Scale(scale)
                .CenterPoint(infoCentre)
                .Translation((float)offset, 0, 0)
                .WithKey("info:" + (shown?.Id ?? string.Empty));
            return current ? group : group.IsHitTestVisible(false).AccessibilityHidden();
        }

        // The old group speeds up to the right and then drifts on, fading with the distance, and
        // is gone before the new one starts in. Reduced motion keeps the fade.
        Element? leavingGroup = null;
        if (leaving.Current is { } gone
            && gone.Id != track?.Id
            && sinceChange < ZuneNowPlaying.ChangeOutSeconds)
        {
            var travelled = ZuneNowPlaying.ChangeOutOffset(sinceChange);
            leavingGroup = InfoGroup(gone, current: false, ZuneNowPlaying.ChangeOutAlpha(travelled), 1f, reduced ? 0 : travelled);
        }

        var info = InfoGroup(track, current: true, infoOpacity, infoScale, infoOffset);

        // The page colour shows until the mosaic's first frame is up, and wherever it has no plate
        // or tile, as in a library with no covers.
        return Grid([GridSize.Star()], [GridSize.Star()], mosaic, albumGroup, leavingGroup, info)
            .Bg(highContrast ? palette.Page : ZuneColors.DarkBase)
            .OnSizeChanged((_, e) => setSize((e.NewSize.Width, e.NewSize.Height)));
    }

    private static long? Later(long? a, long? b) => a is null ? b : b is null ? a : Math.Max(a.Value, b.Value);

    /// <summary>Eases from <paramref name="from"/> to 1 by <paramref name="u"/>, landing on exactly 1 when done.</summary>
    private static float Settle(double from, double u) => u >= 1 ? 1f : (float)(from + ((1 - from) * u));
}
