using System.Globalization;
using Windows.UI;
using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

/// <summary>
/// Collection > Music: the media row, the view pivots and the selected view under them.
/// ARTISTS has three panes that narrow each other: selecting an artist shows only that artist's
/// albums and songs, and selecting an album shows its songs under one header. ALBUMS and SONGS
/// give one pane the whole width. The page owns its state and takes no props, so a cached copy
/// never shows stale values.
/// </summary>
internal sealed class CollectionPage : Component
{
    private sealed record Selection
    {
        public MusicView View { get; init; }

        public string? ArtistId { get; init; }

        public string? AlbumId { get; init; }

        public IReadOnlySet<string> Songs { get; init; } = ListPane.NoSelection;

        public int ArtistOffset { get; init; }

        public int AlbumOffset { get; init; }

        public int SongOffset { get; init; }
    }

    private enum SortPane
    {
        Artists,
        Albums,
        Songs,
        AlbumsView,
    }

    // The order each header's menu last picked. Null keeps the pane's default order.
    private sealed record Sorts
    {
        public SortOrder? Artists { get; init; }

        public SortOrder? Albums { get; init; }

        public SortOrder? Songs { get; init; }

        public SortOrder? AlbumsView { get; init; }
    }

    private static readonly Sorts NoSorts = new();

    public override Element Render()
    {
        var palette = UseContext(BassoonContexts.Palette);
        var library = UseContext(BassoonContexts.Library);
        var px = UseContext(BassoonContexts.Pixels);
        var client = UseContext(BassoonContexts.Client);
        var (windowWidth, windowHeight) = UseExternalStore(client.Subscribe, () => client.Size);
        var engine = UseContext(BassoonContexts.Playback);
        var playback = UseExternalStore(engine.Subscribe, () => engine.Snapshot);
        var pageSwitch = UseContext(BassoonContexts.PageSwitch);
        var menus = UseContext(BassoonMenuService.Context);
        var openNowPlaying = UseContext(BassoonContexts.OpenNowPlaying);
        var playingId = playback.Track?.Id;
        var (size, setSize) = UseState((Width: 0.0, Height: 0.0));
        var width = size.Width > 0 ? size.Width : windowWidth;
        var height = size.Height > 0 ? size.Height : windowHeight;
        var initialSelection = UseMemo(() => new Selection { View = StartView() }, []);
        var (state, setState) = UseState(initialSelection);
        var (sorts, setSorts) = UseState(NoSorts);
        var noShadow = FidelityOptions.Current.NoShadows || palette.IsHighContrast;

        var artist = state.ArtistId is { } artistId ? library.FindArtist(artistId) : null;
        var album = state.AlbumId is { } albumId ? library.FindAlbum(albumId) : null;

        // Each header's sort link names the order its pane is in, and a pick from its menu
        // re-sorts the pane and scrolls it back to the top. An order the pane doesn't offer in
        // its current context, such as "by artist" for one artist's albums, falls back to the
        // pane's default.
        var artistOrder = LibrarySort.Effective(sorts.Artists, LibrarySort.ArtistOrders);
        var albumOffered = artist is null ? LibrarySort.AlbumOrders : LibrarySort.ArtistAlbumOrders;
        var albumOrder = LibrarySort.Effective(sorts.Albums, albumOffered);
        var songOffered = album is null ? LibrarySort.SongOrders : LibrarySort.AlbumSongOrders;
        var songOrder = LibrarySort.Effective(sorts.Songs, songOffered);
        var albumsViewOrder = LibrarySort.Effective(sorts.AlbumsView, LibrarySort.AlbumOrders);
        var groupedSongs = album is not null && songOrder == SortOrder.ByAlbum;

        var artistLines = UseMemo(
            () => ArtistLines(LibrarySort.Artists(library.Artists, artistOrder, LibrarySort.ArtistOrders)),
            library,
            artistOrder);
        var paneAlbums = UseMemo(
            () => LibrarySort.Albums(artist?.Albums ?? library.AlbumsByDateAdded, albumOrder, albumOffered),
            library,
            state.ArtistId ?? string.Empty,
            albumOrder);
        var viewAlbums = UseMemo(
            () => LibrarySort.Albums(library.AlbumsByDateAdded, albumsViewOrder, LibrarySort.AlbumOrders),
            library,
            albumsViewOrder);
        var defaultSongs = UseMemo(() => SongLines(library.Tracks), library);
        var songLines = UseMemo(
            () => groupedSongs ? AlbumLines(album!)
                : album is not null ? SongLines(LibrarySort.Songs(album.Tracks, songOrder, songOffered))
                : artist is not null ? SongLines(LibrarySort.Songs([.. library.Tracks.Where(t => t.Artist == artist)], songOrder, songOffered))
                : songOrder == LibrarySort.SongOrders[0] ? defaultSongs
                : SongLines(LibrarySort.Songs(library.Tracks, songOrder, songOffered)),
            library,
            state.ArtistId ?? string.Empty,
            state.AlbumId ?? string.Empty,
            songOrder);
        var tableSongs = UseMemo(() => SongsTable.Lines(library.Tracks), library);
        var artistSelected = UseMemo(
            () => artist is null ? ListPane.NoSelection : new HashSet<string> { artist.Id },
            state.ArtistId ?? string.Empty);

        // The menu items are memoised per order; their picks go through a ref, so a pick always
        // acts on the latest render's state.
        var pick = UseRef<Action<SortPane, SortOrder>?>(null);
        pick.Current = (pane, order) =>
        {
            setSorts(pane switch
            {
                SortPane.Artists => sorts with { Artists = order },
                SortPane.Albums => sorts with { Albums = order },
                SortPane.AlbumsView => sorts with { AlbumsView = order },
                _ => sorts with { Songs = order },
            });
            setState(pane switch
            {
                SortPane.Artists => state with { ArtistOffset = 0 },
                SortPane.Albums or SortPane.AlbumsView => state with { AlbumOffset = 0 },
                _ => state with { SongOffset = 0 },
            });
        };
        var artistMenu = UseMemo(
            () => SortMenu(LibrarySort.ArtistOrders, artistOrder, o => pick.Current!(SortPane.Artists, o)),
            artistOrder);
        var albumMenu = UseMemo(
            () => SortMenu(albumOffered, albumOrder, o => pick.Current!(SortPane.Albums, o)),
            albumOffered,
            albumOrder);
        var songMenu = UseMemo(
            () => SortMenu(songOffered, songOrder, o => pick.Current!(SortPane.Songs, o)),
            songOffered,
            songOrder);
        var albumsViewMenu = UseMemo(
            () => SortMenu(LibrarySort.AlbumOrders, albumsViewOrder, o => pick.Current!(SortPane.AlbumsView, o)),
            albumsViewOrder);

        void SelectView(MusicView view)
        {
            if (view != state.View)
            {
                setState(new Selection { View = view });
            }
        }

        void SelectArtist(ListLine line) => setState(state with
        {
            ArtistId = line.Id,
            AlbumId = null,
            Songs = ListPane.NoSelection,
            AlbumOffset = 0,
            SongOffset = 0,
        });

        void SelectAlbum(Album selected) => setState(state with
        {
            AlbumId = selected.Id,
            Songs = ListPane.NoSelection,
            SongOffset = 0,
        });

        void SelectSong(IReadOnlyList<ListLine> lines, ListLine line) => setState(state with { Songs = SongSelection(lines, line) });

        // Double-click or Enter. A song plays the list it is in, from that song on.
        void PlayLines(IReadOnlyList<ListLine> lines, ListLine from)
        {
            var queue = new List<Track>(lines.Count);
            var start = 0;
            foreach (var line in lines)
            {
                if (line.Kind == ListLineKind.GroupHeader || library.FindTrack(line.Id) is not { } track)
                {
                    continue;
                }

                if (line.Id == from.Id)
                {
                    start = queue.Count;
                }

                queue.Add(track);
            }

            engine.PlayNow(queue, start);
        }

        void PlayAlbum(Album played) => engine.PlayNow(played.Tracks, 0);

        void PlayArtist(ListLine line)
        {
            if (library.FindArtist(line.Id) is { } played)
            {
                engine.PlayNow(played.Albums.SelectMany(a => a.Tracks).ToArray(), 0);
            }
        }

        // A right-click, the menu key or Shift+F10 on a row or tile. The menu's Play does what a
        // double-click on that item does.
        var contextMenus = new ContextMenus(menus, engine, library, openNowPlaying);

        void AlbumMenu(Album target, ContextAnchor anchor) => contextMenus.ForAlbum(target, () => PlayAlbum(target), anchor);

        void ArtistMenu(ListLine line, ContextAnchor anchor)
        {
            if (library.FindArtist(line.Id) is { } target)
            {
                contextMenus.ForArtist(target, () => PlayArtist(line), anchor);
            }
        }

        void SongMenu(IReadOnlyList<ListLine> lines, ListLine line, ContextAnchor anchor)
        {
            if (library.FindTrack(line.Id) is { } target)
            {
                contextMenus.ForTrack(target, () => PlayLines(lines, line), anchor);
            }
        }

        var children = new List<Element?>(12);

        // The songs pane right of the albums divider, which the ARTISTS and ALBUMS views share
        // unchanged. The dividers draw over the panes, so a row band never covers them; each
        // sits on a whole DIP. The songs edge line shows only while the songs list has a
        // scrollbar.
        void AddSongsPane(double dividerRight, bool artistsDivider)
        {
            var songsPen = BassoonMetrics.SongsPen(width);
            var songsScroll = ListPane.Overflows(songLines, height);
            var listRight = BassoonMetrics.SongsListRight(width, songsScroll);
            var bottom = height - BassoonMetrics.DividerBottomFromBottom;
            children.Add(SongsHeader(
                    Counted(album?.Tracks.Count ?? songLines.Count, "song", "songs"),
                    LibrarySort.Label(songOrder),
                    songsPen,
                    songsPen - BassoonMetrics.SongsNameCellLeftInset,
                    listRight,
                    songMenu,
                    "Sort songs",
                    "songs")
                .WithKey("songs-header"));
            children.Add(Component<ListPane, ListPaneProps>(
                    SongsList(songLines, songsPen, groupedSongs, dividerRight + BassoonMetrics.SongsBandInset, listRight, width, height) with
                    {
                        Offset = state.SongOffset,
                        Selected = state.Songs,
                        PlayingId = playingId,
                        OnScroll = offset => setState(state with { SongOffset = offset }),
                        OnSelect = line => SelectSong(songLines, line),
                        OnActivate = line => PlayLines(songLines, line),
                        OnContext = (line, anchor) => SongMenu(songLines, line, anchor),
                    })
                .WithKey("songs"));
            children.Add(Canvas(
                    artistsDivider
                        ? Rule(px, palette, palette.PaneDivider, BassoonMetrics.DividerLeftX + 0.5, BassoonMetrics.DividerTop, bottom)
                        : null,
                    Rule(px, palette, palette.PaneDivider, dividerRight + 0.5, BassoonMetrics.DividerTop, bottom),
                    songsScroll
                        ? Rule(px, palette, palette.PaneEdge, width - BassoonMetrics.SongsEdgeLineFromRight + 0.5, BassoonMetrics.DividerTop, bottom)
                        : null)
                .IsHitTestVisible(false)
                .WithKey("rules"));
        }

        if (state.View == MusicView.Albums)
        {
            // No artists pane: large tiles fill the area left of the albums divider, and the
            // songs pane is the ARTISTS view's.
            var dividerRight = BassoonMetrics.DividerRightX(width);
            children.Add(Header(
                    Counted(viewAlbums.Count, "album", "albums"),
                    LibrarySort.Label(albumsViewOrder),
                    BassoonMetrics.AlbumsViewHeaderPen,
                    albumsViewMenu,
                    "Sort albums",
                    "albums-view")
                .WithKey("albums-view-header"));
            children.Add(Component<AlbumGrid, AlbumGridProps>(new AlbumGridProps
                {
                    Albums = viewAlbums,
                    Name = "Albums",
                    Left0 = BassoonMetrics.AlbumsViewTileLeft0,
                    PaneRight = dividerRight,
                    Height = height,
                    Offset = state.AlbumOffset,
                    SelectedId = state.AlbumId,
                    SecondLine = TileSecondLine.ArtistAndYear,
                    Geometry = TileGeometry.Large,
                    NoShadow = noShadow,
                    OnScroll = offset => setState(state with { AlbumOffset = offset }),
                    OnSelect = SelectAlbum,
                    OnActivate = PlayAlbum,
                    OnContext = AlbumMenu,
                })
                .WithKey("albums-view-grid"));
            AddSongsPane(dividerRight, artistsDivider: false);
        }
        else if (state.View == MusicView.Songs)
        {
            // Every song in one table, by title. Its rows sit a DIP higher than the other
            // lists', and the list and its scrollbar stop short of the CHOOSE COLUMNS button.
            var scrolls = ListPane.Overflows(
                tableSongs,
                BassoonMetrics.SongsTableWindowTop,
                height - BassoonMetrics.SongsTableWindowBottomFromBottom);
            children.Add(SongsTable.Chrome(px, palette, width, height, scrolls).WithKey("songs-view-chrome"));
            children.Add(Component<ListPane, ListPaneProps>(new ListPaneProps
                {
                    Lines = tableSongs,
                    Name = "Songs",
                    Pen = BassoonMetrics.SongsTablePens[0],
                    NumberPen = BassoonMetrics.SongsTablePens[0],
                    HeaderPen = BassoonMetrics.SongsTablePens[0],
                    Columns = SongsTable.Columns,
                    TextRight = SongsTable.TitleRight,
                    BandLeft = BassoonMetrics.ArtistsBandLeft,
                    BandRight = width - BassoonMetrics.SongsTableBandRightFromRight,
                    HeartCentreX = BassoonMetrics.SongsTableRowHeartCentreX,
                    ScrollbarPaneRight = width - BassoonMetrics.SongsEdgeLineFromRight,
                    Height = height,
                    WindowTop = BassoonMetrics.SongsTableWindowTop,
                    WindowBottomFromBottom = BassoonMetrics.SongsTableWindowBottomFromBottom,
                    ClipBottomFromBottom = BassoonMetrics.SongsTableClipFromBottom,
                    BarsDrop = BassoonMetrics.SongsTableBarsDrop,
                    LengthVisible = height - BassoonMetrics.SongsTableSeparatorBottomFromBottom - BassoonMetrics.DividerTop,
                    LengthContent = (tableSongs.Count * BassoonMetrics.RowPitch) + BassoonMetrics.SongsTableContentPad,
                    ScrollTrackBottomFromBottom = BassoonMetrics.SongsTableTrackBottomFromBottom,
                    ScrollDownFromBottom = BassoonMetrics.SongsTableDownFromBottom,
                    Offset = state.SongOffset,
                    Selected = state.Songs,
                    PlayingId = playingId,
                    OnScroll = offset => setState(state with { SongOffset = offset }),
                    OnSelect = line => SelectSong(tableSongs, line),
                    OnActivate = line => PlayLines(tableSongs, line),
                    OnContext = (line, anchor) => SongMenu(tableSongs, line, anchor),
                })
                .WithKey("songs-view-list"));
        }
        else
        {
            var dividerRight = BassoonMetrics.DividerRightX(width);
            children.Add(Component<HeaderRow, HeaderRowProps>(new HeaderRowProps
                {
                    Count = Counted(library.Artists.Count, "artist", "artists"),
                    SortLink = LibrarySort.Label(artistOrder),
                    Pen = BassoonMetrics.ArtistsHeaderPen,
                    CellsLeft = BassoonMetrics.ArtistsHeaderCellLeft,
                    CellRights = [BassoonMetrics.ArtistsHeaderCellRight],
                    SortItems = artistMenu,
                    SortName = "Sort artists",
                    MenuId = "artists",
                })
                .WithKey("artists-header"));
            children.Add(Component<ListPane, ListPaneProps>(new ListPaneProps
                {
                    Lines = artistLines,
                    Name = "Artists",
                    Pen = BassoonMetrics.ArtistsRowPen,
                    BandLeft = BassoonMetrics.ArtistsBandLeft,
                    BandRight = BassoonMetrics.ArtistsBandLeft + BassoonMetrics.ArtistsBandWidth,
                    TextRight = BassoonMetrics.DividerLeftX - BassoonMetrics.ListTextRightInset,
                    ScrollbarPaneRight = BassoonMetrics.DividerLeftX,
                    Height = height,
                    Offset = state.ArtistOffset,
                    Selected = artistSelected,
                    OnScroll = offset => setState(state with { ArtistOffset = offset }),
                    OnSelect = SelectArtist,
                    OnActivate = PlayArtist,
                    OnContext = ArtistMenu,
                })
                .WithKey("artists"));

            children.Add(Header(
                    Counted(paneAlbums.Count, "album", "albums"),
                    LibrarySort.Label(albumOrder),
                    BassoonMetrics.AlbumsHeaderPen(width),
                    albumMenu,
                    "Sort albums",
                    "albums")
                .WithKey("albums-header"));
            children.Add(Component<AlbumGrid, AlbumGridProps>(new AlbumGridProps
                {
                    Albums = paneAlbums,
                    Name = "Albums",
                    Left0 = BassoonMetrics.TileLeft0,
                    PaneRight = dividerRight,
                    Height = height,
                    Offset = state.AlbumOffset,
                    SelectedId = state.AlbumId,
                    SecondLine = artist is not null ? TileSecondLine.Year : TileSecondLine.Artist,
                    NoShadow = noShadow,
                    OnScroll = offset => setState(state with { AlbumOffset = offset }),
                    OnSelect = SelectAlbum,
                    OnActivate = PlayAlbum,
                    OnContext = AlbumMenu,
                })
                .WithKey("albums"));
            AddSongsPane(dividerRight, artistsDivider: true);
        }

        // On a switch to Collection the panes slide in from the left and fade in; the second-level
        // and view pivots enter item by item on their own clocks. At rest nothing moves.
        var entering = pageSwitch?.Into(BassoonPage.Collection);
        var panes = children;
        return Grid([GridSize.Star()], [GridSize.Star()],
            [
                Component<Clocked, ClockedProps>(new ClockedProps
                {
                    Start = entering,
                    EndMs = BassoonMotion.PaneSlide.EndMs,
                    Content = t => Grid([GridSize.Star()], [GridSize.Star()], [.. panes])
                        .Opacity(SwitchMotion.Opacity(BassoonMotion.PaneFade, t))
                        .Translation((float)SwitchMotion.Slide(BassoonMotion.PaneSlide, t), 0, 0),
                }).WithKey("panes"),
                Component<Clocked, ClockedProps>(new ClockedProps
                {
                    Start = entering,
                    EndMs = BassoonMotion.SecondLevelFade(BassoonPivots.SecondLevelCount - 1).EndMs,
                    Content = t => BassoonPivots.SecondLevel(palette, px, i => (
                        SwitchMotion.Slide(BassoonMotion.SecondLevelSlide(i), t),
                        SwitchMotion.Progress(BassoonMotion.SecondLevelFade(i), t))),
                }).WithKey("media"),
                Component<Clocked, ClockedProps>(new ClockedProps
                {
                    Start = entering,
                    EndMs = BassoonMotion.ViewItemFade(BassoonPivots.ViewPivotCount - 1).EndMs,
                    Content = t => BassoonPivots.ViewPivots(state.View, SelectView, palette, px, i => (
                        SwitchMotion.Slide(BassoonMotion.ViewRowSlide, t) + SwitchMotion.Slide(BassoonMotion.ViewItemSlide(i), t),
                        SwitchMotion.Progress(BassoonMotion.ViewItemFade(i), t))),
                }).WithKey("views"),
            ])
            .OnSizeChanged((_, e) => setSize((e.NewSize.Width, e.NewSize.Height)));
    }

    // Only the built views can be selected; any other start view falls back to Artists.
    private static MusicView StartView()
        => FidelityOptions.Current.View is MusicView.Albums or MusicView.Songs
            ? FidelityOptions.Current.View.Value
            : MusicView.Artists;

    private static string Counted(int count, string one, string many)
        => string.Create(CultureInfo.CurrentCulture, $"{count:N0} {(count == 1 ? one : many)}");

    private static Element Header(
        string count, string link, double pen, IReadOnlyList<BassoonMenuItem> sortItems, string sortName, string menuId)
        => Component<HeaderRow, HeaderRowProps>(new HeaderRowProps
        {
            Count = count,
            SortLink = link,
            Pen = pen,
            SortItems = sortItems,
            SortName = sortName,
            MenuId = menuId,
        });

    // The songs header: name, rating and device cells, with the heart and device glyphs over
    // the last two. All three hang off the list's right edge.
    private static Element SongsHeader(
        string count,
        string link,
        double pen,
        double cellsLeft,
        double listRight,
        IReadOnlyList<BassoonMenuItem> sortItems,
        string sortName,
        string menuId)
        => Component<HeaderRow, HeaderRowProps>(new HeaderRowProps
        {
            Count = count,
            SortLink = link,
            Pen = pen,
            CellsLeft = cellsLeft,
            CellRights =
            [
                listRight - BassoonMetrics.NameCellRightOffset,
                listRight - BassoonMetrics.RatingCellRightOffset,
                listRight - BassoonMetrics.DeviceCellRightOffset,
            ],
            HeartLeft = listRight - BassoonMetrics.HeaderHeartOffset,
            DeviceLeft = listRight - BassoonMetrics.HeaderDeviceOffset,
            SortItems = sortItems,
            SortName = sortName,
            MenuId = menuId,
        });

    // A header's sort menu: every order its pane offers, with a check on the current one.
    private static IReadOnlyList<BassoonMenuItem> SortMenu(
        IReadOnlyList<SortOrder> offered, SortOrder current, Action<SortOrder> pick)
        => offered
            .Select(order => new BassoonMenuItem(LibrarySort.Label(order), () => pick(order)) { Checked = order == current })
            .ToArray();

    private static ListPaneProps SongsList(
        IReadOnlyList<ListLine> lines, double pen, bool grouped, double bandLeft, double listRight, double width, double height)
        => new()
        {
            Lines = lines,
            Name = "Songs",
            Pen = grouped ? pen + BassoonMetrics.SongsTitleAfterNumber : pen,
            NumberPen = pen,
            HeaderPen = pen,
            BandLeft = bandLeft,
            BandRight = listRight + BassoonMetrics.SongsBandRightOverhang,
            TextRight = listRight - BassoonMetrics.NameCellRightOffset,
            HeartCentreX = listRight - BassoonMetrics.RowHeartCentreOffset,
            ScrollbarPaneRight = width - BassoonMetrics.SongsEdgeLineFromRight,
            Height = height,
        };

    private static IReadOnlyList<ListLine> ArtistLines(IReadOnlyList<Artist> artists)
        => artists
            .Select((artist, i) => new ListLine { Id = artist.Id, Text = artist.Name, Baseline = i * BassoonMetrics.RowPitch })
            .ToArray();

    private static IReadOnlyList<ListLine> SongLines(IEnumerable<Track> tracks)
        => tracks
            .Select((track, i) => new ListLine { Id = track.Id, Text = track.Title, Baseline = i * BassoonMetrics.RowPitch })
            .ToArray();

    // One album's songs, under a header with the album's title.
    private static IReadOnlyList<ListLine> AlbumLines(Album album)
    {
        var lines = new List<ListLine>(album.Tracks.Count + 1)
        {
            new() { Id = "album:" + album.Id, Text = album.Title, Kind = ListLineKind.GroupHeader },
        };
        var baseline = BassoonMetrics.SongsGroupFirstRow;
        foreach (var track in album.Tracks)
        {
            lines.Add(new ListLine { Id = track.Id, Text = track.Title, Number = track.Number, Baseline = baseline });
            baseline += BassoonMetrics.RowPitch;
        }

        return lines;
    }

    // A row selects itself. A group header selects itself and every row under it.
    private static IReadOnlySet<string> SongSelection(IReadOnlyList<ListLine> lines, ListLine line)
    {
        var selected = new HashSet<string> { line.Id };
        if (line.Kind != ListLineKind.GroupHeader)
        {
            return selected;
        }

        var start = 0;
        while (start < lines.Count && lines[start].Id != line.Id)
        {
            start++;
        }

        for (var i = start + 1; i < lines.Count && lines[i].Kind == ListLineKind.Row; i++)
        {
            selected.Add(lines[i].Id);
        }

        return selected;
    }

    // A 1-DIP vertical hairline, placed by its centre and drawn at the device-pixel ink.
    internal static Element Rule(PixelSnap px, BassoonPalette palette, Color color, double centre, double top, double bottom)
    {
        var y0 = px.Snap(top);
        var y1 = px.Snap(bottom);
        var ink = palette.IsHighContrast ? 1 : px.StrokeInk(1);
        return Rectangle()
            .Paint(BassoonBrushes.Solid(BassoonColors.Ink(color, palette.Page, ink)))
            .Width(px.StrokeWidth(1))
            .Height(Math.Max(0, y1 - y0))
            .Canvas(px.StrokeStart(centre, 1), y0)
            .IsHitTestVisible(false);
    }
}
