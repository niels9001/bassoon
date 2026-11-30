using Microsoft.UI.Xaml;
using Windows.Foundation;
using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

/// <summary>
/// Quickplay: the pins slots, the welcome block, the newest albums and the history column on one
/// strip that pans sideways with the pointer, so the pointer's side of the strip is on screen. The
/// shell draws the glow under every page and the edge fades over this one, so both can follow a
/// page switch and stay put while the strip moves. The page paints no background of its own.
/// </summary>
/// <remarks>
/// Everything on the strip is placed for the strip's first-run left edge
/// (<see cref="BassoonQuickplay.FirstRunLeft"/>) and moved right by how far the strip's rest is from
/// it. Without the welcome block, new and history move a further welcome's width left.
/// </remarks>
internal sealed partial class QuickplayPage : Component
{
    public override Element Render()
    {
        var palette = UseContext(BassoonContexts.Palette);
        var library = UseContext(BassoonContexts.Library);
        var px = UseContext(BassoonContexts.Pixels);
        var client = UseContext(BassoonContexts.Client);
        var engine = UseContext(BassoonContexts.Playback);
        var nav = UseNavigation<BassoonPage>();
        var openNowPlaying = UseContext(BassoonContexts.OpenNowPlaying);
        var menus = UseContext(BassoonMenuService.Context);
        var switchPage = UseContext(BassoonContexts.SwitchPage);
        var pageSwitch = UseContext(BassoonContexts.PageSwitch);
        var options = FidelityOptions.Current;
        var (windowWidth, windowHeight) = UseExternalStore(client.Subscribe, () => client.Size);
        var history = UseExternalStore(engine.Subscribe, () => engine.Snapshot.History);
        var played = UseMemo<IReadOnlyList<Album>>(
            () => [.. history.Select(library.FindAlbum).OfType<Album>().Take(BassoonQuickplay.HistoryTiles.Length)],
            history,
            library);
        var pins = UseExternalStore(engine.Subscribe, () => engine.Snapshot.QuickplayPins);
        var pinned = UseMemo(() => Pinned(library, pins), pins, library);
        var (size, setSize) = UseState((Width: 0.0, Height: 0.0));
        var width = size.Width > 0 ? size.Width : windowWidth;
        var height = size.Height > 0 ? size.Height : windowHeight;
        var welcome = !options.NoWelcome && SavedState.Startup.Welcome;
        var (pan, pointer) = UsePan(width, height, BassoonQuickplay.StripWidth(played.Count, welcome));
        var layoutLeft = UseExternalStore(pan.SubscribeLayout, () => pan.LayoutLeft);
        var dx = layoutLeft - BassoonQuickplay.FirstRunLeft;
        var columnDx = welcome ? dx : dx - BassoonQuickplay.WelcomeWidth;

        void PlayTracks(IReadOnlyList<Track> tracks)
        {
            if (tracks.Count == 0)
            {
                return;
            }

            if (nav.CurrentRoute == BassoonPage.NowPlaying)
            {
                engine.PlayNow(tracks, 0);
                return;
            }

            openNowPlaying(() => engine.PlayNow(tracks, 0));
        }

        // A right-click, the menu key or Shift+F10 on a tile. The menu's Play does what a click
        // on the tile does.
        var contextMenus = new ContextMenus(menus, engine, library, openNowPlaying);

        void AlbumMenu(Album album, ContextAnchor anchor) =>
            contextMenus.ForAlbum(album, () => PlayTracks(album.Tracks), anchor);

        void PinTileMenu(PinnedTile tile, ContextAnchor anchor) =>
            PinMenu(contextMenus, library, tile, () => PlayTracks(tile.Tracks), anchor);

        var newest = library.AlbumsByDateAdded;
        var entrance = BassoonMotion.PivotIn;

        // The strip's content at a time t ms into its entrance, or settled at t = +∞: the grey
        // headings rise and fade in, and the new and history tiles fade in one by one. Pinned
        // tiles, the slots and the welcome block only move with the strip.
        List<Element?> Strip(double t)
        {
            var moving = t < entrance.EndMs;
            Func<int, double>? TileOpacity(bool fades) =>
                moving && fades ? i => SwitchMotion.Progress(entrance.Tile(i), t) : null;
            var headingDy = moving ? SwitchMotion.CurveSlide(entrance.RiseDistance, entrance.Rise, t) : 0;
            var headingOpacity = moving ? SwitchMotion.Progress(entrance.Headings, t) : 1;

            var strip = new List<Element?>
            {
                pinned.Count > 0
                    ? Component<QuickplayTiles, QuickplayTilesProps>(new QuickplayTilesProps
                    {
                        Boxes = BassoonQuickplay.PinTiles,
                        Albums = pinned.Covers,
                        Titles = pinned.Titles,
                        OffsetX = dx,
                        Name = "pins",
                        RightToLeft = true,
                        OnPlay = i => PlayTracks(pinned.Items[i].Tracks),
                        OnContext = (i, anchor) => PinTileMenu(pinned.Items[i], anchor),
                        ForcedHover = options.LitTile("pins"),
                        ForcedPress = options.PressedTile("pins"),
                    }).WithKey("pins-tiles")
                    : Slots(px, palette, BassoonQuickplay.PinSlots, dx).WithKey("pin-slots"),
                Copy(px, palette, dx, columnDx, welcome, played.Count == 0, pinned.Count > 0, headingDy, headingOpacity)
                    .WithKey("copy"),
            };
            if (welcome)
            {
                strip.Add(GoToIcon(px, palette, dx).WithKey("goto-icon"));
            }

            strip.Add(Component<QuickplayTiles, QuickplayTilesProps>(new QuickplayTilesProps
            {
                Boxes = BassoonQuickplay.NewTiles,
                Albums = newest,
                OffsetX = columnDx,
                Name = "new",
                OnPlay = i => PlayTracks(newest[i].Tracks),
                OnContext = (i, anchor) => AlbumMenu(newest[i], anchor),
                ForcedHover = options.LitTile("new"),
                ForcedPress = options.PressedTile("new"),
                TileOpacity = TileOpacity(fades: true),
            }).WithKey("tiles"));
            strip.Add(played.Count > 0
                ? Component<QuickplayTiles, QuickplayTilesProps>(new QuickplayTilesProps
                {
                    Boxes = BassoonQuickplay.HistoryTiles,
                    Albums = played,
                    OffsetX = columnDx,
                    Name = "history",
                    OnPlay = i => PlayTracks(played[i].Tracks),
                    OnContext = (i, anchor) => AlbumMenu(played[i], anchor),
                    ForcedHover = options.LitTile("history"),
                    ForcedPress = options.PressedTile("history"),
                    TileOpacity = TileOpacity(entrance.HistoryFades),
                }).WithKey("history-tiles")
                : Slots(px, palette, BassoonQuickplay.HistoryPlaceholderSlots, columnDx).WithKey("history-slots"));
            if (welcome)
            {
                strip.Add(GoToButton(dx, () => switchPage(BassoonPage.Collection)).WithKey("goto-hit"));
            }

            return strip;
        }

        // On a switch back to Quickplay the whole strip slides in from the right on top of its
        // own parts' entrance. At rest it sits still, and nothing on it carries a modifier.
        var children = new List<Element?>
        {
            Component<Clocked, ClockedProps>(new ClockedProps
            {
                Start = pageSwitch?.Into(BassoonPage.Quickplay),
                EndMs = entrance.EndMs,
                Content = t =>
                {
                    var stripElement = Component<QuickplayStrip, QuickplayStripProps>(new QuickplayStripProps
                    {
                        Pan = pan,
                        LayoutLeft = layoutLeft,
                        Content = Strip(t),
                    }).WithKey("strip");
                    var holder = Grid([GridSize.Star()], [GridSize.Star()], [stripElement]);
                    return t < entrance.EndMs
                        ? holder.Translation((float)SwitchMotion.CurveSlide(entrance.Distance, entrance.Slide, t), 0, 0)
                        : holder;
                },
            }).WithKey("strip-entrance"),
        };

        // The transparent fill lets pointer moves over empty space steer the strip. The strip runs
        // past the window's edges and is cut at the window, as in the original; a render copy
        // would otherwise grow to include it.
        return Grid([GridSize.Star()], [GridSize.Star()], [.. children])
            .Bg(BassoonColors.Transparent)
            .ClipTo(new Rect(0, 0, width, height))
            .OnSizeChanged((_, e) => setSize((e.NewSize.Width, e.NewSize.Height)))
            .OnMount(fe =>
            {
                if (!options.IgnorePointer)
                {
                    pointer.Attach(fe);
                }
            })
            .OnUnmount(fe => pointer.Detach(fe));
    }
}
