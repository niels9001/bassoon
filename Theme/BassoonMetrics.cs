namespace Bassoon;

/// <summary>
/// Layout metrics in logical pixels, measured on a 1012 × 693 window. Text positions are pens
/// (the TextBlock's left edge) and baselines. Values named <c>...FromRight</c> or
/// <c>...FromBottom</c> are offsets from that window edge; functions of the window width
/// interpolate between anchors and are provisional until a second window size is measured.
/// </summary>
internal static class BassoonMetrics
{
    public const double ReferenceWidth = 1012;
    public const double ReferenceHeight = 693;
    public const double MinWindowWidth = 760;
    public const double MinWindowHeight = 520;

    /// <summary>The left edge of page text.</summary>
    public const double PageLeft = 37;

    // ---------------------------------------------------------------- Window chrome

    public const double DragBandHeight = 48;

    /// <summary>
    /// The hit margin around pivot and link text. Four DIPs is a whole number of device pixels
    /// at 125, 150 and 200 %, so the text's left edge lands on round(pen × scale) at each.
    /// </summary>
    public const double ChromePad = 4;

    public const double AccentBarTop = 32;
    public const double AccentBarWidth = 15;
    public const double AccentBarHeight = 53;

    /// <summary>
    /// The back button's glyph box, centred on the ring at (44, 37). It is a DIP wider on each
    /// side than the ring's 18 DIP, because the ring's outer edge runs a fraction past that.
    /// </summary>
    public const double BackLeft = 34;
    public const double BackTop = 27;
    public const double BackSize = 20;
    public const double BackHitSize = 26;

    // The back ring: an annulus centred in the back box.
    public const double BackRingOuter = 9.085;
    public const double BackRingInner = 7.76;

    /// <summary>The back arrow, in the back box: one filled outline, from the tip round.</summary>
    public static readonly (double X, double Y)[] BackArrowOutline =
    [
        (5.375, 10), (8.875, 6.5), (11.125, 6.5), (8.375, 9.25), (14, 9.25),
        (14, 10.75), (8.375, 10.75), (11.125, 13.5), (8.875, 13.5),
    ];

    public const double SettingsFromRight = 368;
    public const double HelpFromRight = 312;
    public const double LinksBaseline = 17.5;

    /// <summary>The centre line of the 1 DIP rule between SETTINGS and HELP.</summary>
    public const double LinkSeparatorCentreFromRight = 319.5;
    public const double LinkSeparatorTop = 10;
    public const double LinkSeparatorHeight = 8;

    public const double SearchFromRight = 302;
    public const double SearchTop = 58;
    public const double SearchWidth = 226;
    public const double SearchHeight = 24;

    /// <summary>
    /// How strongly the pixels just inside the search box's cut corners take the border's ink,
    /// relative to the border itself.
    /// </summary>
    public const double CutCornerInk = 0.59;

    /// <summary>The SEARCH pen.</summary>
    public const double SearchTextFromRight = 291;
    public const double SearchBaseline = 74.0;
    public const double SearchGlyphFromRight = 98;
    public const double SearchGlyphTop = 60;
    public const double SearchGlyphSize = 18;

    /// <summary>The caption buttons' hit boxes start at the window top and are this tall.</summary>
    public const double CaptionHitHeight = 26;

    public static readonly CaptionSlot MiniPlayerSlot = new(Width: 14, RightMargin: 47, GlyphX: 1, GlyphY: 10);
    public static readonly CaptionSlot MinimizeSlot = new(Width: 12, RightMargin: 35, GlyphX: 1, GlyphY: 17);
    public static readonly CaptionSlot MaximizeSlot = new(Width: 15, RightMargin: 20, GlyphX: 2, GlyphY: 11);

    /// <summary>
    /// Restore, in the maximised window, takes maximise's slot. Its glyph starts a DIP right of
    /// maximise's and a DIP higher.
    /// </summary>
    public static readonly CaptionSlot RestoreSlot = MaximizeSlot with { GlyphX = 3, GlyphY = 10 };
    public static readonly CaptionSlot CloseSlot = new(Width: 20, RightMargin: 0, GlyphX: 1.5, GlyphY: 11);

    /// <summary>
    /// The resize grip: six small plus signs in a 3-2-1 triangle against the bottom-right
    /// corner, the same on both moods. Each is a 1-DIP centre square with its four neighbours.
    /// These are the centre squares' top-left corners, measured from the window's right and
    /// bottom edges, top row first.
    /// </summary>
    public static readonly (double FromRight, double FromBottom)[] GripPluses =
        [(4, 12), (8, 8), (4, 8), (12, 4), (8, 4), (4, 4)];

    /// <summary>The grip's box: wide and tall enough to hold every plus.</summary>
    public const double GripBox = 13;

    // ---------------------------------------------------------------- Pivots

    // Each label's pen is placed directly, and it does not move when the selection changes
    // the label's weight. In the top and view rows each word starts a fixed gap after the
    // previous word's whole-DIP width: 11 on the top row (quickplay is 89 wide, so collection
    // starts at 37 + 89 + 11) and 13 on the view row (62, 58, 64 and 53 wide).
    //
    // The baselines are whole pixels at 100 %. At every scale a row draws on the device row
    // its scaled baseline rounds to, half up; see PixelSnap.TopForBaseline.

    /// <summary>The pens of quickplay and collection.</summary>
    public static readonly double[] TopPivotPens = [37, 137];
    public const double TopPivotBaseline = 69;

    /// <summary>The pens of MUSIC, VIDEOS, PICTURES and PODCASTS.</summary>
    public static readonly double[] SecondLevelPens = [39, 87, 138, 202];
    public const double SecondLevelBaseline = 91;

    /// <summary>The pens of ARTISTS, GENRES, ALBUMS, SONGS and PLAYLISTS, from the right edge.</summary>
    public static readonly double[] ViewPivotPensFromRight = [442, 367, 296, 219, 153];
    public const double ViewPivotBaseline = 120;

    // ---------------------------------------------------------------- Collection panes

    // Every pen, baseline, box edge and 1-DIP line in the panes is a whole DIP at 100 %.

    public const double HeaderBaseline = 175;
    public const double SortLinkGap = 4;

    public const double ArtistsHeaderPen = 57;
    public const double ArtistsRowPen = 57;

    /// <summary>The albums header's pen. Estimate: the slope with the window width.</summary>
    public static double AlbumsHeaderPen(double width) => 280 + (0.12 * (width - ReferenceWidth));

    /// <summary>The songs header's and rows' pen. Estimate: the slope with the window width.</summary>
    public static double SongsPen(double width) => 658 + (0.65 * (width - ReferenceWidth));

    public const double RowBaseline0 = 210;
    public const double RowPitch = 26;

    /// <summary>A row's hover or selection band starts this far above the row's baseline.</summary>
    public const double RowBandAboveBaseline = 18;
    public const double RowBandHeight = 25;
    public const double ArtistsBandLeft = 31;
    public const double ArtistsBandWidth = 228;

    /// <summary>The songs band starts this far right of the songs divider.</summary>
    public const double SongsBandInset = 8;

    /// <summary>The songs band ends this far right of <see cref="SongsListRight"/>.</summary>
    public const double SongsBandRightOverhang = 0;

    // SONGS view: one table across the page. The column positions are fixed at every window
    // width (an estimate); only the separators' bottom, the scrollbar and CHOOSE COLUMNS follow
    // the window's bottom right corner. Not measured in this view: the rows' hover and selection
    // bands (they reuse the other lists' look), a cell's overflow (it fades, as the song pane's
    // titles do) and the thumb once the table scrolls.

    /// <summary>The SONG, SONG ARTIST, ALBUM and GENRE pens, for the header and the rows.</summary>
    public static readonly double[] SongsTablePens = [57, 305, 505, 705];

    /// <summary>
    /// The left edges of the five 1-DIP column separators: after SONG, SONG ARTIST, ALBUM, GENRE
    /// and the rating column. Each pen after the first is its left separator + 14.
    /// </summary>
    public static readonly double[] SongsTableSeparators = [291, 491, 691, 831, 856];

    /// <summary>The separators' bottom edge, up from the window's bottom.</summary>
    public const double SongsTableSeparatorBottomFromBottom = 145;

    /// <summary>The first row's band top. The rows' baselines sit 1 DIP higher than the other lists'.</summary>
    public const double SongsTableWindowTop = 191;

    /// <summary>The list window's bottom, up from the window's bottom: 14 rows at the reference height.</summary>
    public const double SongsTableWindowBottomFromBottom = 139;

    /// <summary>The rows are cut off here, up from the window's bottom: half a DIP below the separators.</summary>
    public const double SongsTableClipFromBottom = 144.5;

    /// <summary>The playing row's bars stand this far below its baseline.</summary>
    public const double SongsTableBarsDrop = 2;

    /// <summary>The sort arrow after SONG: crisp rows 1, 3, 5 and 7 DIP wide, centred on one column.</summary>
    public const double SongsSortArrowLeft = 96;
    public const double SongsSortArrowTop = 169;
    public const double SongsSortArrowWidth = 7;
    public const double SongsSortArrowHeight = 4;

    // The header heart and device glyph sit 9 DIP right of their columns' separators.
    public const double SongsTableHeartLeft = 840;
    public const double SongsTableHeartTop = 167.5;
    public const double SongsTableDeviceLeft = 865;

    /// <summary>The hovered row's heart is centred under the header heart.</summary>
    public const double SongsTableRowHeartCentreX = 845.5;

    /// <summary>Estimate: a row's band ends at the scrollbar's left edge.</summary>
    public const double SongsTableBandRightFromRight = 66;

    // The table's scrollbar ends 41 DIP higher than the other lists', above CHOOSE COLUMNS: the
    // pane edge line, the track and the down arrow, each up from the window's bottom.
    public const double SongsTableEdgeBottomFromBottom = 156;
    public const double SongsTableTrackBottomFromBottom = 167;
    public const double SongsTableDownFromBottom = 163;

    /// <summary>
    /// The thumb's content length is the rows' pitch times their count plus this, as for the
    /// album grids; its visible length is the separators' height. Measured at one window height
    /// only.
    /// </summary>
    public const double SongsTableContentPad = 20;

    // CHOOSE COLUMNS, under the table's bottom right. The label is 8 DIP in from each side.
    public const double ChooseColumnsFromRight = 158;
    public const double ChooseColumnsFromBottom = 133;
    public const double ChooseColumnsWidth = 101;
    public const double ChooseColumnsHeight = 16;
    public const double ChooseColumnsOuterRadius = 4.5;
    public const double ChooseColumnsInnerRadius = 3;
    public const double ChooseColumnsBorder = 1;
    public const double ChooseColumnsLabelInset = 8;
    public const double ChooseColumnsBaselineFromBottom = 122;

    /// <summary>The left edge of the 1-DIP divider between the artists and albums panes.</summary>
    public const double DividerLeftX = 259;

    /// <summary>
    /// The left edge of the 1-DIP divider between the albums and songs panes. Estimate: the
    /// slope with the window width.
    /// </summary>
    public static double DividerRightX(double width) => 624 + (0.65 * (width - ReferenceWidth));

    /// <summary>The dividers' top edge.</summary>
    public const double DividerTop = 192;

    /// <summary>The dividers' bottom edge, up from the window's bottom.</summary>
    public const double DividerBottomFromBottom = 115;

    /// <summary>
    /// The songs list's right edge without a scrollbar. The header icons and the rating and
    /// device columns hang off it.
    /// </summary>
    public const double SongsEdgeFromRight = 55;

    /// <summary>
    /// The left edge of the 1-DIP line at the songs pane's right edge, which the songs scrollbar
    /// also hangs off. It shows only while the songs list has a scrollbar.
    /// </summary>
    public const double SongsEdgeLineFromRight = 55;

    /// <summary>
    /// The right edge of the songs list. The rating and device columns hang off it, so they move
    /// right by the scrollbar's width when the list has no scrollbar.
    /// </summary>
    public static double SongsListRight(double width, bool hasScrollbar)
        => width - SongsEdgeFromRight - (hasScrollbar ? ScrollbarAllowance : 0);

    public const double ScrollbarAllowance = 13;

    // Songs columns, as offsets left of SongsListRight.
    public const double NameCellRightOffset = 51;
    public const double RatingCellLeftOffset = 49;
    public const double RatingCellRightOffset = 26;
    public const double DeviceCellLeftOffset = 24;
    public const double DeviceCellRightOffset = 1;
    // The header icons' boxes are whole DIPs left of SongsListRight. The heart is filled and
    // anti-aliased, with its shape inset a fraction of a DIP in its box; the device is a crisp
    // 1-DIP outline.
    public const double HeaderHeartOffset = 43;
    public const double HeaderHeartTop = 166;
    public const double HeaderHeartInsetX = 0.16;
    public const double HeaderHeartInsetY = 0.05;
    public const double HeaderHeartWidth = 10.42;
    public const double HeaderHeartHeight = 9.74;
    public const double HeaderDeviceOffset = 17;
    public const double HeaderDeviceTop = 166;
    public const double HeaderDeviceWidth = 7;
    public const double HeaderDeviceHeight = 11;

    /// <summary>The device icon's filled pad covers its bottom this many DIP.</summary>
    public const double HeaderDevicePad = 3;

    /// <summary>
    /// The round hole in the device icon's pad, centred across the icon. A radius of 1 leaves
    /// the pixels either side of the hole only 46 % open under exact-area antialiasing; the
    /// original shows them half open, which 1.04 reproduces.
    /// </summary>
    public const double HeaderDeviceHoleRadius = 1.04;

    /// <summary>The hole's centre, down from the icon's top: half a DIP into the pad.</summary>
    public const double HeaderDeviceHoleCentreY = 8.5;

    /// <summary>The device icon's outer corners are rounded just enough to lighten their pixels a little.</summary>
    public const double HeaderDeviceCornerRadius = 0.45;
    public const double RowHeartCentreOffset = 37.5;

    /// <summary>The row heart's centre sits this far above the row baseline.</summary>
    public const double RowHeartAboveBaseline = 4.4;

    public const double SongsNameCellLeftInset = 5;

    // Header hover cells
    public const double HeaderBandTop = 163;
    public const double HeaderBandHeight = 16;
    public const double ArtistsHeaderCellLeft = 31;
    public const double ArtistsHeaderCellRight = 258;

    // List windows. Lists scroll by whole lines and draw only the lines whose band fits between
    // these edges. The bottom edge lets a row show while its baseline is on or above the pane
    // dividers' bottom end: fifteen rows at the reference height, whether the client is 693 or
    // 693.33 DIP tall.
    public static double ListClipTop => RowBaseline0 - RowBandAboveBaseline;
    public const double ListClipBottomFromBottom = DividerBottomFromBottom - (RowBandHeight - RowBandAboveBaseline);

    /// <summary>A row's text fades out this far before its column's right edge.</summary>
    public const double ListTextRightInset = 8;

    // Songs pane, album layout ("by album")
    public const double SongsGroupBaseline0 = 213;
    public const double SongsGroupFirstRow = 28;
    public const double SongsGroupGap = 42;
    public const double SongsTitleAfterNumber = 30;

    // Album tiles
    public const double TileSize = 84;
    public const double TileLeft0 = 287;
    public const double TilePitchX = 106;
    public const double TileTop0 = 193;
    public const double TilePitchY = 136;
    public const double TileCaptionPenOffset = -1;

    /// <summary>The caption title's baseline sits this far below the art's bottom edge, at every tile size.</summary>
    public const double TileTitleBelowArt = 17;
    public const double CaptionLinePitch = 13;

    /// <summary>The caption fades out over this many px before the tile's right edge.</summary>
    public const double CaptionFadeWidth = 32;

    /// <summary>The hover border sits just outside the tile.</summary>
    public const double TileHoverBorder = 1;

    public const double TileSelectionGap = 5;
    public const double TileSelectionFrame = 1;

    /// <summary>Sigma, in DIP, of the soft shadow outside a hovered or selected tile.</summary>
    public const double TileShadowSigma = 2;

    /// <summary>A tile takes pointer input over its art and both caption lines: this far below the art.</summary>
    public const double TileHitBelowArt = 36;

    /// <summary>The grid's clip starts this far above the first tile row, so a selection frame shows.</summary>
    public const double TileClipAbove = 10;

    /// <summary>Estimate: the keyboard focus ring sits 2 DIP outside the selection frame.</summary>
    public const double TileFocusOutset = 8;

    /// <summary>Estimate: one wheel notch scrolls the grid by one tile row.</summary>
    public const int TileRowsPerNotch = 1;

    /// <summary>The tile grid's left edge in the ALBUMS view, where it has the whole pane.</summary>
    public const double AlbumsViewTileLeft0 = 58;
    public const double AlbumsViewHeaderPen = 57;

    // The ALBUMS view's large tiles. Captions and hit areas follow the same rules as the small
    // ones. Estimates: the caption fade at this size, and a grid that keeps its x positions at
    // every window width.
    public const double LargeTileSize = 155;
    public const double LargeTilePitchX = 183;
    public const double LargeTilePitchY = 215;

    /// <summary>
    /// The albums grid's clip ends this far up from the window's bottom, a little below the pane
    /// dividers' bottom end, so the last row's second caption line keeps its descenders.
    /// </summary>
    public const double AlbumsClipBottomFromBottom = 112;

    // Songs pane, the album group's header band (hover and selection)
    public const double SongsGroupBandAbove = 21;
    public const double SongsGroupBandBelow = 9;

    // Scrolling. The thumb is never shorter than ScrollThumbMinimum; the rest of the track is
    // shared out by the visible part of the content: length = min + (track − min) · V / C.
    public const double ScrollTrackBottomFromBottom = 126;
    public const double ScrollThumbMinimum = 27;
    public const int WheelRowsPerNotch = 3;

    /// <summary>
    /// The albums grid's visible height (V) for its thumb length, at the reference height. It
    /// is assumed to grow one for one with the window height.
    /// </summary>
    public const double AlbumsVisibleHeight = 370;

    /// <summary>
    /// The albums grid's content height (C) runs from the first row's top to this far below the
    /// last row's art: (rows − 1) · row pitch + tile size + this.
    /// </summary>
    public const double AlbumsContentBelowArt = 20;

    /// <summary>The pitch of one album group (header plus a single tile row) in the grouped view.</summary>
    public const double AlbumGroupPitch = 169;

    // Albums, grouped view
    public const double GroupHeaderPen = 286;
    public const double GroupBaseline0 = 213;
    public const double GroupTilesBelowHeader = 18;
    public const double GroupNextHeaderBelowCaption = 37;

    // Hovered tile
    public const double TilePlayLeft = 30;
    public const double TilePlayTop = 56;
    public const double TilePlaySize = 25;
    public const double TilePlayCentreX = 12.3;
    public const double TilePlayCentreY = 12.5;
    public const double TilePlayRadius = 11.75;
    public const double TilePlayTriangleLeft = 2.2;
    public const double TilePlayTriangleRight = 3.9;
    public const double TilePlayTriangleHeight = 9.4;
    public const double TileGlowCentreX = 18.85;
    public const double TileGlowCentreY = 18.1;
    public const double TileGlowRadius = 35.2;

    // Scrollbars: crisp, with the thumb and arrows on whole DIPs.
    public const double ScrollThumbWidth = 9;
    public const double ScrollThumbTop = 204;
    public const double ScrollArrowWidth = 5;
    public const double ScrollArrowHeight = 3;

    /// <summary>The arrows' left edge inside the thumb's left edge, which centres them on it.</summary>
    public const double ScrollArrowInset = 2;

    /// <summary>The up arrow's apex.</summary>
    public const double ScrollUpTop = 196;

    /// <summary>The down arrow's base (its top edge), measured up from the window's bottom.</summary>
    public const double ScrollDownFromBottom = 122;

    /// <summary>
    /// The scrollbar column of a pane whose 1-DIP line starts at <paramref name="paneRight"/>:
    /// the 9-DIP thumb ends 1 DIP before the line.
    /// </summary>
    public static double ScrollbarLeft(double paneRight) => paneRight - 10.0;

    // Menus: the sort links' menus and the right-click menu. Not measured yet; the look is a
    // plain light box in the window's own type.
    public const double MenuItemPitch = 19;

    /// <summary>The item text's left edge inside the menu's left edge.</summary>
    public const double MenuTextPen = 24;

    /// <summary>The space after the widest item's text.</summary>
    public const double MenuRightPad = 24;

    public const double MenuMinWidth = 128;

    /// <summary>The space above the first item and below the last.</summary>
    public const double MenuPadY = 3;

    /// <summary>The space above and below a separator's 1-DIP rule.</summary>
    public const double MenuSeparatorGap = 3;

    /// <summary>An item's text baseline below the item's top.</summary>
    public const double MenuBaseline = 14;

    /// <summary>The closest a menu comes to the window's edges.</summary>
    public const double MenuEdgeMargin = 2;

    /// <summary>The dot that marks the current choice: its left edge inside the menu, and its diameter.</summary>
    public const double MenuCheckLeft = 9;
    public const double MenuCheckSize = 5;

    public const double MenuShadowSigma = 4;
    public const double MenuShadowOffset = 1;

    /// <summary>How far the keyboard focus outline reaches past a sort link's text.</summary>
    public const double SortLinkFocusPad = 2;

    // ---------------------------------------------------------------- Now Playing (first survey)

    public const double MosaicTile = 70;
    public const double MosaicOriginX = 64;
    public const double MosaicOriginY = 8;
    public const double NowPlayingSeekOffsetNoThumb = -130;

    public static double NowPlayingTextLeft(double width) => 0.233 * width;

    // ---------------------------------------------------------------- Bottom bar

    public const double BarHeight = 77;

    // Drop targets. x values are from the window's left edge; y values are distances up from
    // its bottom edge.

    // Device: a rounded frame with a dock line near its foot, at its outer edges.
    public const double DeviceLeft = 38;
    public const double DeviceTopFromBottom = 62;
    public const double DeviceWidth = 17;
    public const double DeviceHeight = 35;
    public const double DeviceCornerRadius = 1.73;

    // The dock line: three 1 DIP runs, the middle one a row lower.
    public const double DeviceDockLeft = 39;
    public const double DeviceDockMiddleLeft = 43;
    public const double DeviceDockMiddleRight = 50;
    public const double DeviceDockRight = 54;
    public const double DeviceDockTopFromBottom = 33;
    public const double DeviceDockMiddleTopFromBottom = 32;

    // Disc: three rings on one centre. Radii run to the middle of a 1 DIP stroke.
    public const double DiscCentreX = 91;
    public const double DiscCentreFromBottom = 44;
    public const double DiscOuterRadius = 16.52;
    public const double DiscMiddleRadius = 6.52;
    public const double DiscInnerRadius = 3.4;

    /// <summary>The disc glyphs' square box, centred on the rings.</summary>
    public const double DiscBox = 36;

    // Playlist: a page with a folded top-right corner, at its outer edges (the outline runs
    // 0.5 inside them), and three list lines, each with a bullet.
    public const double PlaylistLeft = 123;
    public const double PlaylistTopFromBottom = 61;
    public const double PlaylistWidth = 26;
    public const double PlaylistHeight = 34;
    public const double PlaylistFold = 7;
    public const double PlaylistCornerRadius = 1.5;
    public const double PlaylistBulletLeft = 127;
    public const double PlaylistBulletWidth = 2;
    public const double PlaylistLineLeft = 131;
    public const double PlaylistLineHeight = 2;
    public static readonly double[] PlaylistLineRights = [144, 146, 142];
    public static readonly double[] PlaylistLineTopsFromBottom = [48, 44, 40];

    // Transport: rings centred on pixel centres, 30 apart on one line. A ring's box is its
    // outer edge, with the stroke inside it.
    public const double TransportCentreFromBottom = 42.5;
    public const double PreviousCentreFromRight = 148.5;
    public const double PlayCentreFromRight = 118.5;
    public const double NextCentreFromRight = 88.5;

    /// <summary>On dark pages the play ring and its glyph sit this much higher.</summary>
    public const double DarkPlayLift = 1;

    /// <summary>The skip rings' outer diameter.</summary>
    public const double SkipSize = 23;
    public const double SkipRingStroke = 1.5;

    /// <summary>The play ring's outer diameter.</summary>
    public const double PlaySize = 33;
    public const double PlayRingStroke = 2;

    // Hit boxes, centred on each transport ring and on the repeat and shuffle glyph boxes.
    public const double SkipHitSize = 27;
    public const double PlayHitSize = 35;
    public const double ToggleHitSize = 20;

    // Skip glyph: two solid triangles, each from its base to its tip, as x offsets from the ring
    // centre for next, which points right. Previous mirrors them.
    public const double SkipBaseA = -4.24;
    public const double SkipTipA = 0.33;
    public const double SkipBaseB = 1.01;
    public const double SkipTipB = 5.48;
    public const double SkipTriangleHeight = 6.88;
    public const double SkipGlyphCentreY = 0;

    // Pause glyph: two bars, as offsets from the ring centre. Their edges are left unsnapped, at
    // the nearest sixteenth: the renderer samples sixteen columns per pixel, so a finer edge
    // would land on the wrong side of a sample.
    public const double PauseBarWidth = 3.5625;
    public const double PauseBarHeight = 12.5;
    public const double PauseBarLeft = -5.25;
    public const double PauseBarPitch = 6.9375;
    public const double PauseBarTop = -6.25;

    // Play glyph, as offsets from the ring centre.
    public const double PlayTriangleLeft = -2.5;
    public const double PlayTriangleRight = 5.86;
    public const double PlayTriangleHalfHeight = 6.31;

    // Repeat: an open ring with an arrowhead at the start of its arc. The radius runs to the
    // middle of the stroke; angles run clockwise from 3 o'clock.
    public const double RepeatCentreFromRight = 201.82;
    public const double RepeatCentreFromBottom = 43.47;
    public const double RepeatRadius = 4.45;
    public const double RepeatStroke = 1.9;
    public const double RepeatArcStart = -61.7;
    public const double RepeatArcSweep = 330.5;

    /// <summary>The repeat arrowhead's corners, as offsets from the ring centre.</summary>
    public static readonly (double X, double Y)[] RepeatHead = [(-5.31, -5.60), (0.05, -5.42), (-1.49, -0.27)];

    // The repeat glyph's box: its left edge in from the window's right edge, its top up from
    // the bottom edge. The ring and head are drawn inside it.
    public const double RepeatBoxFromRight = 208;
    public const double RepeatBoxFromBottom = 50;

    // Shuffle: two arrows that cross and both point up, mirror images about one vertical axis.
    // Points are offsets from where the axis meets the window's bottom edge.
    public const double ShuffleAxisFromRight = 179.5;
    public const double ShuffleStroke = 1.89;

    /// <summary>One arrow's shaft, tail to top, drawn with round caps and joins.</summary>
    public static readonly (double X, double Y)[] ShuffleShaft = [(3.65, -38.63), (-2.77, -42.28), (-3.19, -47.31)];

    /// <summary>That arrow's head: base corner, tip, base corner.</summary>
    public static readonly (double X, double Y)[] ShuffleHead = [(-5.81, -45.95), (-3.19, -49.35), (-0.58, -45.95)];

    // The shuffle glyph's box, placed like the repeat box. The axis runs down its middle.
    public const double ShuffleBoxFromRight = 186;
    public const double ShuffleBoxFromBottom = 50;

    public const double DeviceHintPen = 34;
    public const double DeviceHintBaselineFromBottom = 12;

    public const double VolumeLabelPenFromRight = 140;
    public const double VolumeLabelBaselineFromBottom = 14;

    // Toast above the bar
    public const double ToastPenFromCentre = -133;
    public const double ToastLine1BaselineFromBottom = 52;
    public const double ToastLine2BaselineFromBottom = 37;

    // The playing block. x values are offsets from the window's horizontal centre; y values are
    // distances up from the bottom edge.

    /// <summary>An opaque square frame around the art; the art sits 3 DIP inside it.</summary>
    public const double ThumbFrameLeft = -131;
    public const double ThumbFrameTopFromBottom = 71;
    public const double ThumbFrameSize = 42;
    public const double ThumbLeft = -128;
    public const double ThumbTopFromBottom = 68;
    public const double ThumbSize = 36;

    /// <summary>
    /// The frame's shadow at 100%, per device px: opacity is <see cref="ThumbShadowStrength"/>
    /// times a column factor times a row factor. Outside the frame both factors fall off as
    /// <see cref="ThumbShadowFalloff"/> (1 px out first). Along the frame, the column factor is
    /// <see cref="ThumbShadowEdgeColumn"/> in the frame's end columns, and the row factor runs
    /// through <see cref="ThumbShadowEdgeRows"/> from the frame's end rows inward; both are 1
    /// elsewhere.
    /// </summary>
    public const double ThumbShadowStrength = 0.7265;

    public static readonly double[] ThumbShadowFalloff = [0.404, 0.242, 0.123, 0.039];
    public const double ThumbShadowEdgeColumn = 0.75;
    public static readonly double[] ThumbShadowEdgeRows = [0.695, 0.946];

    /// <summary>At other scales the shadow is the frame grown this much each side, blurred.</summary>
    public const double ThumbShadowGrow = 0.65;
    public const double ThumbShadowBlur = 1.765;
    public const double ThumbShadowOpacity = 0.556;

    public const double BarTitlePen = -79;
    public const double BarTitleBaselineFromBottom = 61;

    /// <summary>How far a long bar title runs before it fades out. Estimated, not measured.</summary>
    public const double BarTitleFadeWidth = 192;
    public const double ElapsedPen = -79;
    public const double RemainingRight = 130;
    public const double TimeBaselineFromBottom = 30;

    // The progress track. Its ends are fractional and drawn where they fall.
    public const double ProgressTrackLeft = -74.9;
    public const double ProgressTrackWidth = 203.96;
    public const double ProgressTopFromBottom = 51;
    public const double ProgressHeight = 3;

    /// <summary>The fill grows in whole DIPs from here, a little left of the track.</summary>
    public const double ProgressFillLeft = -76;

    /// <summary>The fill's length over the whole song, in whole DIPs.</summary>
    public const double ProgressFillTravel = 205;

    /// <summary>The 1 DIP white column at the fill's head.</summary>
    public const double ProgressPlayheadWidth = 1;

    // The bar heart's outer box, left unsnapped.
    public const double BarHeartLeft = 118.88;
    public const double BarHeartTopFromBottom = 69.04;
    public const double BarHeartWidth = 9.8;
    public const double BarHeartHeight = 9;

    // The corner equaliser: five bars that loop through fixed poses while a song plays.
    public const double CornerEqualizerLeftFromRight = 65;
    public const double CornerEqualizerBottomFromBottom = 37;
    public const double EqualizerBarWidth = 2;
    public const double EqualizerBarPitch = 3;

    /// <summary>The corner equaliser's poses, bar heights left to right.</summary>
    public static readonly double[][] CornerEqualizerPoses =
    [
        [4.75, 8.75, 6.5, 10, 7.25],
        [5, 8.25, 5.75, 10.75, 6.75],
        [5.5, 7.5, 5.25, 11.75, 6.25],
        [5.75, 7, 6, 12, 5.75],
        [6.25, 6.25, 6.75, 11.5, 5.5],
        [5.75, 7.25, 7.25, 11, 5.25],
        [5.25, 7.75, 7.75, 10.5, 5.25],
        [4.75, 8.75, 8.25, 10, 5.5],
        [4.5, 9.25, 8.25, 9.5, 5.75],
        [4.25, 9.25, 7, 9.5, 6.5],
    ];

    /// <summary>The still bars beside the playing row's title, left to right.</summary>
    public static readonly double[] PlayingRowBars = [4, 9, 8, 13, 5];

    /// <summary>The playing row's bars start this far left of the title's pen.</summary>
    public const double PlayingRowBarsLeft = 20;

    // ---------------------------------------------------------------- Tooltips

    public const double TooltipHeight = 20;
    public const double TooltipBorder = 1;
    public const double TooltipBaseline = 14;

    /// <summary>The text's pen, from the box's left edge.</summary>
    public const double TooltipTextPen = 3;

    /// <summary>A box is its text's whole-DIP advance plus this much wide.</summary>
    public const double TooltipWidthPad = 7;

    /// <summary>The box's left edge sits this far right of the cursor.</summary>
    public const double TooltipOffsetX = 2;

    /// <summary>The box's top sits this far below the cursor when it fits there.</summary>
    public const double TooltipBelow = 21;

    /// <summary>Otherwise the box's top sits this far above the cursor.</summary>
    public const double TooltipAbove = 23;

    /// <summary>The box stays this far inside the window.</summary>
    public const double TooltipEdgeMargin = 2;

    /// <summary>
    /// The glow is the box's inside, without its border, blurred across and down by these taps
    /// (one per device px at 100%; other scales stretch them). Their running sum is the glow's
    /// ramp: 1, 3, 6, 10, 13, 15 and 16 sixteenths from 2 px outside the box inward, so only
    /// those 2 px show outside the opaque box.
    /// </summary>
    public static readonly double[] TooltipGlowBlur = [1, 2, 3, 4, 3, 2, 1];

    // ---------------------------------------------------------------- Bottom glow

    /// <summary>The glow mirrors about an axis this far right of the window's centre.</summary>
    public const double GlowAxisOffset = 3.67;

    /// <summary>
    /// Bars per side, from the axis outward, touching. The window is <see cref="GlowWidthInBars"/>
    /// bars wide, so all fourteen span a third of it at any width. Each bar runs from far below
    /// the window up to its height.
    /// </summary>
    public const int GlowBars = 7;

    public const double GlowWidthInBars = 41.9;

    /// <summary>
    /// The blur isn't round: across, its standard deviation is this share of the window's width;
    /// up and down, it is <see cref="GlowBlurY"/> DIPs at every width.
    /// </summary>
    public const double GlowBlurXShare = 0.0230;

    public const double GlowBlurY = 8.78;
    public const double GlowOpacity = 0.784;

    /// <summary>Bar j listens to an octave band centred on base · ratio^j Hz.</summary>
    public const double GlowBandBase = 190;

    public const double GlowBandRatio = 1.22;

    /// <summary>A bar rises this many DIP for each dB its band sits above its threshold.</summary>
    public const double GlowGain = 0.92;

    /// <summary>The band levels, in dB, at which each bar's top meets the window's bottom edge.</summary>
    public static readonly double[] GlowThresholds = [-28.0, -32.7, -30.1, -26.3, -17.9, -15.4, -2.0];

    /// <summary>Silence: a bar never sits lower than this.</summary>
    public const double GlowFloorHeight = -60;

    /// <summary>
    /// The glow is drawn into a band this tall at the bottom of the window. A full-scale band
    /// lifts a bar about 30 DIP; the rest leaves room for its blur.
    /// </summary>
    public const double GlowRegionHeight = 150;

    /// <summary>Levels change once per block of this many samples; heights glide between blocks.</summary>
    public const int GlowBlockSamples = 4096;

    /// <summary>Within a block, a Hann-windowed FFT this long every hop samples; the block's power is their mean.</summary>
    public const int GlowFftSize = 2048;

    public const int GlowFftHop = 512;

    /// <summary>A band's level in dB is 10·log10 of its power over this.</summary>
    public const double GlowReferencePower = 393216;

    // ---------------------------------------------------------------- Keyboard focus

    /// <summary>
    /// Not measured: the outline drawn around a control focused from the keyboard. It sits on
    /// the hit box's inside edge, and doubles in high contrast.
    /// </summary>
    public const double FocusRing = 1;

    public const double FocusRingHighContrast = 2;

    /// <summary>
    /// How far a drawing that runs past its button's box may reach on the left, right and
    /// bottom: well past any glyph glow, so in practice only the box's top edge cuts it.
    /// </summary>
    public const double PastBoxReach = 32;
}

/// <summary>A caption button's hit box (right-anchored) and where its glyph sits inside it.</summary>
internal readonly record struct CaptionSlot(double Width, double RightMargin, double GlyphX, double GlyphY);
