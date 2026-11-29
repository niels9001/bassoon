using Windows.UI;
using Windows.UI.ViewManagement;

namespace Zune;

/// <summary>Values the shell provides to every screen.</summary>
internal static class ZuneContexts
{
    /// <summary>The palette of the current page mood, or the high-contrast palette.</summary>
    public static readonly Context<ZunePalette> Palette = new(ZunePalette.Dark, "ZunePalette");

    /// <summary>
    /// True when animations should collapse to short fades and the backgrounds should stay
    /// still. Basic graphics, for a remote session or a GPU that is slow at effects, turns it on.
    /// </summary>
    public static readonly Context<bool> ReducedMotion = new(false, "ZuneReducedMotion");

    /// <summary>The loaded music library. Empty until the first load finishes.</summary>
    public static readonly Context<MusicLibrary> Library = new(MusicLibrary.Empty, "ZuneLibrary");

    /// <summary>
    /// The device-pixel grid the content renders on. Read from the content's own XAML root,
    /// which can differ from the window's DPI (see <c>--scale</c>).
    /// </summary>
    public static readonly Context<PixelSnap> Pixels = new(PixelSnap.Unscaled, "ZunePixels");

    /// <summary>
    /// The client area in DIPs. A store rather than a value, so a resize re-renders only the
    /// components that read it, not everything below the shell.
    /// </summary>
    public static readonly Context<ClientArea> Client = new(ClientArea.Detached, "ZuneClient");

    /// <summary>
    /// The music player. A store like <see cref="Client"/>: read it with
    /// <c>UseExternalStore(engine.Subscribe, () => engine.Snapshot)</c>.
    /// </summary>
    public static readonly Context<PlaybackEngine> Playback = new(PlaybackEngine.Detached, "ZunePlayback");

    /// <summary>When the current switch to Now Playing began, so its entry plays in step.</summary>
    public static readonly Context<NowPlayingEntry> NowPlayingEntry = new(Zune.NowPlayingEntry.Settled, "ZuneNowPlayingEntry");

    /// <summary>
    /// Switches to Now Playing with its entry: the page that was showing fades out over the
    /// mosaic. Use it instead of navigating there directly. The action, if any, runs just
    /// before the switch, once the outgoing page has been captured as it looked at the click.
    /// </summary>
    public static readonly Context<Action<Action?>> OpenNowPlaying = new(static then => then?.Invoke(), "ZuneOpenNowPlaying");

    /// <summary>
    /// The last switch between Quickplay and Collection, so the page it opened plays its
    /// entrance in step with the shell. Null until the first switch.
    /// </summary>
    public static readonly Context<PageSwitch?> PageSwitch = new(null, "ZunePageSwitch");

    /// <summary>
    /// Switches between Quickplay and Collection with the page-switch motion. Use it instead of
    /// navigating there directly.
    /// </summary>
    public static readonly Context<Action<ZunePage>> SwitchPage = new(static _ => { }, "ZuneSwitchPage");
}

/// <summary>
/// A switch between Quickplay and Collection. <see cref="Start"/> is the <see cref="MotionClock"/>
/// reading at t0, the frame where the chrome changes mood.
/// </summary>
internal sealed record PageSwitch(long Start, ZunePage From, ZunePage To)
{
    /// <summary>The start if this switch opened <paramref name="page"/>, otherwise null: the settled state.</summary>
    public long? Into(ZunePage page) => To == page ? Start : null;
}

/// <summary>
/// The entry of Now Playing. <see cref="Start"/> is the <see cref="MotionClock"/> reading at
/// the switch, or null when the page shows without an entry (a direct launch).
/// </summary>
internal sealed record NowPlayingEntry(long? Start, bool Active)
{
    /// <summary>No entry running: everything at its end state.</summary>
    public static readonly NowPlayingEntry Settled = new(null, true);
}

/// <summary>Page mood. Collection pages are white; Quickplay and Now Playing are dark.</summary>
internal enum ZuneMood
{
    Dark,
    White,
}

/// <summary>
/// The colour roles one mood paints with. A record so a palette compares by value: it is
/// passed through context and memo dependencies without forcing re-renders. White-page roles
/// are measured; dark-page roles marked "estimate" are not yet measured.
/// </summary>
internal sealed record ZunePalette
{
    public required ZuneMood Mood { get; init; }
    public required bool IsHighContrast { get; init; }

    // Page and text
    public required Color Page { get; init; }
    public required Color Text { get; init; }
    public required Color TextSecondary { get; init; }
    public required Color TextDim { get; init; }
    public required Color Link { get; init; }
    public required Color LinkHover { get; init; }
    public required Color SortLink { get; init; }
    public required Color SortLinkHover { get; init; }
    public required Color ColumnHeader { get; init; }
    public required Color GroupHeader { get; init; }
    public required Color Row { get; init; }
    public required Color RowSelectedText { get; init; }
    public required Color TrackNumber { get; init; }
    public required Color AlbumTitle { get; init; }
    public required Color SubLine { get; init; }
    public required Color AlbumCaptionHover { get; init; }
    public required Color ToastPrimary { get; init; }
    public required Color ToastSecondary { get; init; }
    public required Color VolumeLabel { get; init; }
    public required Color EmptyHeadline { get; init; }
    public required Color EmptyLink { get; init; }
    public required Color DeviceHint { get; init; }

    // Pivots
    public required Color PivotActive { get; init; }
    public required Color PivotInactive { get; init; }
    public required Color PivotInactiveHover { get; init; }
    public required Color SecondLevelSelected { get; init; }
    public required Color SecondLevelUnselected { get; init; }
    public required Color SecondLevelHover { get; init; }
    public required Color ViewPivotSelected { get; init; }
    public required Color ViewPivotUnselected { get; init; }
    public required Color ViewPivotHover { get; init; }

    // Accent
    public required Color Accent { get; init; }
    public required Color OnAccent { get; init; }
    public required Color PlayingRow { get; init; }

    /// <summary>The still bar glyph left of the playing song's title.</summary>
    public required Color PlayingGlyph { get; init; }

    // Window chrome
    public required Color BackRing { get; init; }
    public required Color BackArrow { get; init; }
    public required Color BackHover { get; init; }

    /// <summary>The Back button while there's no history to go back to. It has no hover.</summary>
    public required Color BackDisabledRing { get; init; }
    public required Color BackDisabledArrow { get; init; }
    public required Color CaptionGlyph { get; init; }
    public required Color CaptionHover { get; init; }

    /// <summary>The dimmed back window of the mini-player glyph, at rest and hovered.</summary>
    public required Color CaptionGlyphDim { get; init; }
    public required Color CaptionHoverDim { get; init; }
    public required Color LinkSeparator { get; init; }

    /// <summary>
    /// The window's edge lines. The right and bottom lines are one device pixel at every scale;
    /// dark pages add a line one DIP thick along the top and the left.
    /// </summary>
    public required EdgeSet Edges { get; init; }

    /// <summary>The resize grip's plus signs.</summary>
    public required Color Grip { get; init; }
    public required Color SearchBorder { get; init; }
    public required Color SearchFill { get; init; }
    public required Color SearchPlaceholder { get; init; }
    public required Color SearchGlyph { get; init; }

    // Panes, rows and tiles

    /// <summary>Both pane dividers.</summary>
    public required Color PaneDivider { get; init; }
    public required Color PaneEdge { get; init; }
    public required Color ScrollThumb { get; init; }
    public required Color ScrollArrow { get; init; }
    public required Color HeaderGlyph { get; init; }
    public required Color RowHover { get; init; }
    public required Color RowSelected { get; init; }
    public required Color RowHeart { get; init; }
    public required Color HeaderCell { get; init; }
    public required Color HeaderCellHover { get; init; }
    public required Color HeaderCellSeparator { get; init; }

    // The SONGS table: its column separators, its sort arrow, and the CHOOSE COLUMNS button's
    // border and label. The button's fill is a gradient, or the page in high contrast.
    public required Color TableSeparator { get; init; }
    public required Color SortArrow { get; init; }
    public required Color ButtonBorder { get; init; }
    public required Color ButtonText { get; init; }
    public required Color TileHoverBorder { get; init; }
    public required Color TileSelectedHoverBorder { get; init; }
    public required Color TileSelectionFrame { get; init; }
    public required Color TileNoArt { get; init; }

    /// <summary>A song title under its album header when the songs pane groups by album.</summary>
    public required Color GroupedRow { get; init; }

    // Bottom bar
    public required Color BarTitle { get; init; }
    public required Color BarElapsed { get; init; }
    public required Color BarRemaining { get; init; }
    public required Color BarHeart { get; init; }
    public required Color ProgressTrack { get; init; }
    public required Color ProgressFill { get; init; }

    /// <summary>The 1 DIP column just past the end of the progress fill.</summary>
    public required Color ProgressPlayhead { get; init; }

    // The album art's frame in the bar: top and bottom rows (their end pixels differ), sides and inside
    public required Color ThumbFrameTop { get; init; }
    public required Color ThumbFrameTopEnd { get; init; }
    public required Color ThumbFrameBottom { get; init; }
    public required Color ThumbFrameBottomEnd { get; init; }
    public required Color ThumbFrameLeft { get; init; }
    public required Color ThumbFrameRight { get; init; }
    public required Color ThumbFrameFill { get; init; }
    public required Color ThumbShadow { get; init; }

    public required Color TransportRing { get; init; }
    public required Color TransportGlyph { get; init; }
    public required Color TransportHoverRing { get; init; }
    public required Color TransportHoverGlyph { get; init; }

    /// <summary>A pressed transport button's ring and glyph.</summary>
    public required Color TransportPressed { get; init; }

    /// <summary>A disabled transport button's ring and glyph.</summary>
    public required Color TransportDisabled { get; init; }
    public required Color CornerEqualizer { get; init; }

    /// <summary>Repeat or shuffle while off.</summary>
    public required Color Toggle { get; init; }

    /// <summary>A toggle under the pointer; also an on toggle, unless <see cref="ToggleOn"/> says otherwise.</summary>
    public required Color ToggleHover { get; init; }

    /// <summary>An off toggle held down. Unset, it takes <see cref="ToggleHover"/>.</summary>
    public Color? TogglePressed { get; init; }

    /// <summary>An on toggle at rest, under the pointer and held down. Unset, they take <see cref="ToggleHover"/>.</summary>
    public Color? ToggleOn { get; init; }

    public Color? ToggleOnHover { get; init; }

    public Color? ToggleOnPressed { get; init; }

    /// <summary>The device drop target's outline and dock line.</summary>
    public required Color DropTarget { get; init; }
    public required Color DropTargetHover { get; init; }
    public required Color DiscOuter { get; init; }
    public required Color DiscMiddle { get; init; }
    public required Color DiscInner { get; init; }

    /// <summary>
    /// Each of the playlist's strokes is its own layer in this colour, so a translucent one
    /// darkens where strokes cross.
    /// </summary>
    public required Color PlaylistStroke { get; init; }
    public required Color PlaylistLines { get; init; }

    /// <summary>The glow that rises from the bottom edge with the music.</summary>
    public required Color BottomGlow { get; init; }

    // Tooltips
    public required Color TooltipBorder { get; init; }
    public required Color TooltipFill { get; init; }
    public required Color TooltipText { get; init; }
    public required Color TooltipGlow { get; init; }

    // Shared
    public required Color Rule { get; init; }
    public required Color Hover { get; init; }
    public required Color Pressed { get; init; }
    public required Color FocusRing { get; init; }
    public required Color MenuBackground { get; init; }
    public required Color MenuText { get; init; }
    public required Color MenuHover { get; init; }

    /// <summary>An item's text while it is highlighted.</summary>
    public required Color MenuHoverText { get; init; }
    public required Color MenuTextDisabled { get; init; }
    public required Color MenuBorder { get; init; }
    public required Color MenuRule { get; init; }

    /// <summary>False in high contrast: no glows, sheens or soft shadows.</summary>
    public required bool ShowGlow { get; init; }

    public bool IsDark => Mood == ZuneMood.Dark;

    public static readonly ZunePalette White = new()
    {
        Mood = ZuneMood.White,
        IsHighContrast = false,
        Page = ZuneColors.WhitePage,
        Text = ZuneColors.WhiteText,
        TextSecondary = ZuneColors.WhiteTextSecondary,
        TextDim = ZuneColors.WhiteTextDim,
        Link = ZuneColors.Link,
        LinkHover = ZuneColors.LinkHover,
        SortLink = ZuneColors.SortLink,
        SortLinkHover = ZuneColors.SortLinkHover,
        ColumnHeader = ZuneColors.HeaderCount,
        GroupHeader = ZuneColors.GroupHeader,
        Row = ZuneColors.WhiteRow,
        RowSelectedText = ZuneColors.Black,
        TrackNumber = ZuneColors.TrackNumber,
        AlbumTitle = ZuneColors.AlbumTitle,
        SubLine = ZuneColors.AlbumSubLine,
        AlbumCaptionHover = ZuneColors.Black,
        ToastPrimary = ZuneColors.ToastPrimary,
        ToastSecondary = ZuneColors.ToastSecondary,
        VolumeLabel = ZuneColors.VolumeLabel,
        EmptyHeadline = ZuneColors.Black,
        EmptyLink = ZuneColors.EmptyLink,
        DeviceHint = ZuneColors.DeviceHint,
        PivotActive = ZuneColors.PivotActive,
        PivotInactive = ZuneColors.PivotInactive,
        PivotInactiveHover = ZuneColors.PivotInactiveHover,
        SecondLevelSelected = ZuneColors.SecondLevelSelected,
        SecondLevelUnselected = ZuneColors.SecondLevelUnselected,
        SecondLevelHover = ZuneColors.SecondLevelHover,
        ViewPivotSelected = ZuneColors.ViewPivotSelected,
        ViewPivotUnselected = ZuneColors.ViewPivotUnselected,
        ViewPivotHover = ZuneColors.ViewPivotHover,
        Accent = ZuneColors.Accent,
        OnAccent = ZuneColors.White,
        PlayingRow = ZuneColors.PlayingRow,
        PlayingGlyph = ZuneColors.PlayingGlyph,
        BackRing = ZuneColors.BackRing,
        BackArrow = ZuneColors.BackArrow,
        BackHover = ZuneColors.BackHover,
        BackDisabledRing = ZuneColors.BackDisabledRing,
        BackDisabledArrow = ZuneColors.BackDisabledArrow,
        CaptionGlyph = ZuneColors.WhiteCaptionGlyph,
        CaptionHover = ZuneColors.CaptionHover,
        CaptionGlyphDim = ZuneColors.WithOpacity(ZuneColors.WhiteCaptionGlyph, ZuneColors.CaptionDimOpacity),
        CaptionHoverDim = ZuneColors.WithOpacity(ZuneColors.CaptionHover, ZuneColors.CaptionDimOpacity),
        LinkSeparator = ZuneColors.LinkSeparator,
        Edges = ZuneEdges.White,
        Grip = ZuneColors.Grip,
        SearchBorder = ZuneColors.SearchBorder,
        SearchFill = ZuneColors.WhitePage,
        SearchPlaceholder = ZuneColors.SearchPlaceholder,
        SearchGlyph = ZuneColors.SearchGlyph,
        PaneDivider = ZuneColors.PaneDivider,
        PaneEdge = ZuneColors.PaneEdge,
        ScrollThumb = ZuneColors.ScrollThumbWhite,
        ScrollArrow = ZuneColors.ScrollArrow,
        HeaderGlyph = ZuneColors.Black,
        RowHover = ZuneColors.RowHover,
        RowSelected = ZuneColors.RowSelected,
        RowHeart = ZuneColors.RowHeart,
        HeaderCell = ZuneColors.HeaderCell,
        HeaderCellHover = ZuneColors.HeaderCellHover,
        HeaderCellSeparator = ZuneColors.HeaderCellSeparator,
        TableSeparator = ZuneColors.SongsSeparator,
        SortArrow = ZuneColors.SongsSortArrow,
        ButtonBorder = ZuneColors.ChooseColumnsBorder,
        ButtonText = ZuneColors.WhiteRow,
        TileHoverBorder = ZuneColors.TileHoverBorder,
        TileSelectedHoverBorder = ZuneColors.TileSelectedHoverBorder,
        TileSelectionFrame = ZuneColors.TileSelectionFrame,
        TileNoArt = ZuneColors.TileNoArt,
        GroupedRow = ZuneColors.GroupedRow,
        BarTitle = ZuneColors.WhiteBarTitle,
        BarElapsed = ZuneColors.BarElapsed,
        BarRemaining = ZuneColors.BarRemaining,
        BarHeart = ZuneColors.BarHeart,
        ProgressTrack = ZuneColors.ProgressTrack,
        ProgressFill = ZuneColors.ProgressFill,
        ProgressPlayhead = ZuneColors.ProgressPlayhead,
        ThumbFrameTop = ZuneColors.ThumbFrameTop,
        ThumbFrameTopEnd = ZuneColors.ThumbFrameTopEnd,
        ThumbFrameBottom = ZuneColors.ThumbFrameBottom,
        ThumbFrameBottomEnd = ZuneColors.ThumbFrameBottomEnd,
        ThumbFrameLeft = ZuneColors.ThumbFrameLeft,
        ThumbFrameRight = ZuneColors.ThumbFrameRight,
        ThumbFrameFill = ZuneColors.ThumbFrameFill,
        ThumbShadow = ZuneColors.ThumbShadow,
        TransportRing = ZuneColors.TransportRing,
        TransportGlyph = ZuneColors.TransportGlyph,
        TransportHoverRing = ZuneColors.TransportHoverRing,
        TransportHoverGlyph = ZuneColors.TransportGlyph,
        TransportPressed = ZuneColors.TransportPressed,
        TransportDisabled = ZuneColors.TransportDisabled,
        CornerEqualizer = ZuneColors.CornerEqualizer,
        Toggle = ZuneColors.Toggle,
        ToggleHover = ZuneColors.ToggleHover,
        DropTarget = ZuneColors.DropTarget,
        DropTargetHover = ZuneColors.DropTargetHover,
        DiscOuter = ZuneColors.DiscOuter,
        DiscMiddle = ZuneColors.DiscMiddle,
        DiscInner = ZuneColors.DiscInner,
        PlaylistStroke = ZuneColors.PlaylistStroke,
        PlaylistLines = ZuneColors.PlaylistLines,
        BottomGlow = ZuneColors.BottomGlow,
        TooltipBorder = ZuneColors.TooltipBorder,
        TooltipFill = ZuneColors.TooltipFill,
        TooltipText = ZuneColors.TooltipText,
        TooltipGlow = ZuneColors.TooltipGlow,
        Rule = ZuneColors.Rule,
        Hover = ZuneColors.WhiteText,
        Pressed = ZuneColors.Accent,
        FocusRing = ZuneColors.WhiteText,
        MenuBackground = ZuneColors.Dialog,
        MenuText = ZuneColors.WhiteText,
        MenuHover = ZuneColors.MenuHover,
        MenuHoverText = ZuneColors.WhiteText,
        MenuTextDisabled = ZuneColors.MenuTextDisabled,
        MenuBorder = ZuneColors.MenuBorder,
        MenuRule = ZuneColors.Rule,
        ShowGlow = true,
    };

    /// <summary>
    /// Dark pages. Hover states here are estimates that mirror the white page: hovered
    /// unselected text moves toward the page colour, other hovers brighten.
    /// </summary>
    public static readonly ZunePalette Dark = White with
    {
        Mood = ZuneMood.Dark,
        Page = ZuneColors.DarkBase,
        Text = ZuneColors.DarkText,
        TextSecondary = ZuneColors.DarkTextSecondary,
        TextDim = ZuneColors.DarkTextDim,
        Link = ZuneColors.DarkLink,
        LinkHover = ZuneColors.DarkLinkHover,
        SortLink = ZuneColors.DarkTextSecondary,
        SortLinkHover = ZuneColors.DarkTextDim,
        ColumnHeader = ZuneColors.DarkText,
        GroupHeader = ZuneColors.DarkText,
        Row = ZuneColors.DarkTextSecondary,
        RowSelectedText = ZuneColors.DarkText,
        TrackNumber = ZuneColors.DarkTextSecondary,
        AlbumTitle = ZuneColors.DarkText,
        SubLine = ZuneColors.DarkTextSecondary,
        AlbumCaptionHover = ZuneColors.DarkText,
        ToastPrimary = ZuneColors.DarkText,
        ToastSecondary = ZuneColors.DarkTextSecondary,
        VolumeLabel = ZuneColors.DarkVolumeLabel,
        EmptyHeadline = ZuneColors.DarkText,
        EmptyLink = ZuneColors.DarkTextSecondary,
        DeviceHint = ZuneColors.DarkTextSecondary,
        PivotActive = ZuneColors.DarkText,
        PivotInactive = ZuneColors.DarkTextDim,
        PivotInactiveHover = ZuneColors.DarkTextSecondary,
        SecondLevelSelected = ZuneColors.DarkText,
        SecondLevelUnselected = ZuneColors.DarkTextSecondary,
        SecondLevelHover = ZuneColors.DarkTextDim,
        ViewPivotSelected = ZuneColors.DarkText,
        ViewPivotUnselected = ZuneColors.DarkTextSecondary,
        ViewPivotHover = ZuneColors.DarkTextDim,
        BackRing = ZuneColors.DarkBackRing,
        BackArrow = ZuneColors.DarkBackArrow,
        BackHover = ZuneColors.White,
        BackDisabledRing = ZuneColors.DarkBackDisabledRing,
        BackDisabledArrow = ZuneColors.DarkBackDisabledArrow,
        PlayingGlyph = ZuneColors.DarkEqualizer,
        CornerEqualizer = ZuneColors.DarkEqualizer,
        CaptionGlyph = ZuneColors.DarkCaptionGlyph,
        CaptionHover = ZuneColors.White,
        CaptionGlyphDim = ZuneColors.DarkCaptionGlyphDim,
        CaptionHoverDim = ZuneColors.DarkCaptionGlyph,
        LinkSeparator = ZuneColors.LinkSeparator,
        Edges = ZuneEdges.Dark,
        Grip = ZuneColors.Grip,
        SearchBorder = ZuneColors.DarkTextDim,
        SearchFill = ZuneColors.DarkBase,
        SearchPlaceholder = ZuneColors.DarkTextSecondary,
        SearchGlyph = ZuneColors.DarkTextDim,
        PaneDivider = ZuneColors.DarkRule,
        PaneEdge = ZuneColors.DarkRule,
        ScrollThumb = ZuneColors.ScrollThumbDark,
        ScrollArrow = ZuneColors.DarkTextSecondary,
        HeaderGlyph = ZuneColors.DarkText,
        RowHover = ZuneColors.WithAlpha(ZuneColors.White, 20),
        RowSelected = ZuneColors.WithAlpha(ZuneColors.White, 38),
        RowHeart = ZuneColors.DarkTextSecondary,
        HeaderCell = ZuneColors.WithAlpha(ZuneColors.White, 10),
        HeaderCellHover = ZuneColors.WithAlpha(ZuneColors.White, 20),
        HeaderCellSeparator = ZuneColors.DarkRule,
        TileSelectionFrame = ZuneColors.DarkSelectionFrame,
        TileNoArt = ZuneColors.DarkTileNoArt,
        GroupedRow = ZuneColors.DarkTextSecondary,
        // The dark bar is measured idle only. While playing, the elapsed side of the progress bar
        // is white with a near-black mark at the playhead, and the enabled, hover and pressed
        // transport colours mirror the white page.
        BarTitle = ZuneColors.DarkBarTitle,
        BarElapsed = ZuneColors.DarkText,
        BarRemaining = ZuneColors.DarkTextSecondary,
        BarHeart = ZuneColors.DarkTextDim,
        ProgressTrack = ZuneColors.DarkSeekRemaining,
        ProgressFill = ZuneColors.DarkSeekElapsed,
        ProgressPlayhead = ZuneColors.PlayheadSeparator,
        TransportRing = ZuneColors.DarkTextSecondary,
        TransportGlyph = ZuneColors.DarkText,
        TransportHoverRing = ZuneColors.DarkText,
        TransportHoverGlyph = ZuneColors.DarkText,
        TransportPressed = ZuneColors.DarkTextDim,
        TransportDisabled = ZuneColors.DarkTransportDisabled,
        Toggle = ZuneColors.DarkToggle,
        ToggleHover = ZuneColors.White,
        DropTarget = ZuneColors.DarkDevice,
        DropTargetHover = ZuneColors.White,
        DiscOuter = ZuneColors.DarkDiscOuter,
        DiscMiddle = ZuneColors.DarkDiscInner,
        DiscInner = ZuneColors.DarkDiscInner,
        PlaylistStroke = ZuneColors.DarkPlaylistOutline,
        PlaylistLines = ZuneColors.DarkPlaylistLines,
        Rule = ZuneColors.DarkRule,
        Hover = ZuneColors.DarkText,
        FocusRing = ZuneColors.DarkText,
    };

    public static ZunePalette For(ZuneMood mood, bool highContrast)
        => highContrast ? HighContrast(mood) : mood == ZuneMood.Dark ? Dark : White;

    [ThreadStatic] private static UISettings? t_settings;
    [ThreadStatic] private static ZunePalette? t_hcDark;
    [ThreadStatic] private static ZunePalette? t_hcWhite;
    [ThreadStatic] private static (Color, Color, Color, Color, Color, Color) t_hcSource;

    /// <summary>
    /// The system high-contrast colours, read through <see cref="UISettings"/> rather than the
    /// XAML theme dictionaries. Both moods collapse onto the same system scheme: text, glyphs and
    /// edges use the window text colour, unselected states the grey text colour, and hover,
    /// selection and the accent the highlight colour.
    /// </summary>
    public static ZunePalette HighContrast(ZuneMood mood)
    {
        var settings = t_settings ??= new UISettings();
        var window = settings.UIElementColor(UIElementType.Window);
        var windowText = settings.UIElementColor(UIElementType.WindowText);
        var highlight = settings.UIElementColor(UIElementType.Highlight);
        var highlightText = settings.UIElementColor(UIElementType.HighlightText);
        var grayText = settings.UIElementColor(UIElementType.GrayText);
        var hotlight = settings.UIElementColor(UIElementType.Hotlight);

        var source = (window, windowText, highlight, highlightText, grayText, hotlight);
        if (t_hcDark is null || t_hcSource != source)
        {
            t_hcSource = source;
            t_hcDark = new ZunePalette
            {
                Mood = ZuneMood.Dark,
                IsHighContrast = true,
                Page = window,
                Text = windowText,
                TextSecondary = windowText,
                TextDim = grayText,
                Link = hotlight,
                LinkHover = highlight,
                SortLink = hotlight,
                SortLinkHover = highlight,
                ColumnHeader = windowText,
                GroupHeader = windowText,
                Row = windowText,
                RowSelectedText = highlightText,
                TrackNumber = windowText,
                AlbumTitle = windowText,
                SubLine = windowText,
                AlbumCaptionHover = highlight,
                ToastPrimary = windowText,
                ToastSecondary = windowText,
                VolumeLabel = windowText,
                EmptyHeadline = windowText,
                EmptyLink = hotlight,
                DeviceHint = windowText,
                PivotActive = windowText,
                PivotInactive = grayText,
                PivotInactiveHover = highlight,
                SecondLevelSelected = windowText,
                SecondLevelUnselected = grayText,
                SecondLevelHover = highlight,
                ViewPivotSelected = windowText,
                ViewPivotUnselected = grayText,
                ViewPivotHover = highlight,
                Accent = highlight,
                OnAccent = highlightText,
                PlayingRow = highlight,
                PlayingGlyph = highlight,
                BackRing = windowText,
                BackArrow = windowText,
                BackHover = highlight,
                BackDisabledRing = grayText,
                BackDisabledArrow = grayText,
                CaptionGlyph = windowText,
                CaptionHover = highlight,
                CaptionGlyphDim = windowText,
                CaptionHoverDim = highlight,
                LinkSeparator = windowText,
                Edges = ZuneEdges.HighContrast(windowText),
                Grip = windowText,
                SearchBorder = windowText,
                SearchFill = window,
                SearchPlaceholder = grayText,
                SearchGlyph = windowText,
                PaneDivider = windowText,
                PaneEdge = windowText,
                ScrollThumb = windowText,
                ScrollArrow = windowText,
                HeaderGlyph = windowText,
                RowHover = window,
                RowSelected = highlight,
                RowHeart = windowText,
                HeaderCell = window,
                HeaderCellHover = window,
                HeaderCellSeparator = windowText,
                TableSeparator = windowText,
                SortArrow = windowText,
                ButtonBorder = windowText,
                ButtonText = windowText,
                TileHoverBorder = highlight,
                TileSelectedHoverBorder = highlight,
                TileSelectionFrame = highlight,
                TileNoArt = grayText,
                GroupedRow = windowText,
                BarTitle = windowText,
                BarElapsed = windowText,
                BarRemaining = windowText,
                BarHeart = windowText,
                ProgressTrack = windowText,
                ProgressFill = highlight,
                ProgressPlayhead = window,
                ThumbFrameTop = windowText,
                ThumbFrameTopEnd = windowText,
                ThumbFrameBottom = windowText,
                ThumbFrameBottomEnd = windowText,
                ThumbFrameLeft = windowText,
                ThumbFrameRight = windowText,
                ThumbFrameFill = window,
                ThumbShadow = ZuneColors.Transparent,
                TransportRing = windowText,
                TransportGlyph = windowText,
                TransportHoverRing = highlight,
                TransportHoverGlyph = highlight,
                TransportPressed = highlight,
                TransportDisabled = grayText,
                CornerEqualizer = highlight,
                Toggle = windowText,
                ToggleHover = highlight,
                DropTarget = windowText,
                DropTargetHover = highlight,
                DiscOuter = windowText,
                DiscMiddle = windowText,
                DiscInner = windowText,
                PlaylistStroke = windowText,
                PlaylistLines = windowText,
                BottomGlow = ZuneColors.Transparent,
                TooltipBorder = windowText,
                TooltipFill = window,
                TooltipText = windowText,
                TooltipGlow = ZuneColors.Transparent,
                Rule = windowText,
                Hover = highlight,
                Pressed = highlight,
                FocusRing = windowText,
                MenuBackground = window,
                MenuText = windowText,
                MenuHover = highlight,
                MenuHoverText = highlightText,
                MenuTextDisabled = grayText,
                MenuBorder = windowText,
                MenuRule = windowText,
                ShowGlow = false,
            };
            t_hcWhite = t_hcDark with { Mood = ZuneMood.White };
        }

        return mood == ZuneMood.Dark ? t_hcDark : t_hcWhite!;
    }
}
