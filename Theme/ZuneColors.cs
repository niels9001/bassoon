using Windows.UI;

namespace Zune;

/// <summary>
/// The raw colour values. Screens never use these directly: they read the role names on
/// <see cref="ZunePalette"/>, which maps each role to a value per mood. White-page values are
/// measured against the reference app at 1:1; dark-page values not yet measured carry over
/// from the first survey.
/// </summary>
internal static class ZuneColors
{
    public static Color Rgb(uint rgb) => Color.FromArgb(0xFF, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    public static Color WithAlpha(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);

    /// <summary>A colour at <paramref name="opacity"/> (0 to 1) of full strength.</summary>
    public static Color WithOpacity(Color color, double opacity)
        => WithAlpha(color, (byte)Math.Round(Math.Clamp(opacity, 0, 1) * 255));

    /// <summary>
    /// The solid colour a stroke inks onto <paramref name="page"/> at <paramref name="strength"/>
    /// (see <see cref="PixelSnap.StrokeInk"/>). The colour's own alpha scales the strength, and
    /// strengths above 1 push past the colour, away from the page. Each channel rounds once.
    /// </summary>
    public static Color Ink(Color color, Color page, double strength)
    {
        var t = color.A / 255.0 * strength;
        return Color.FromArgb(0xFF, Mix(page.R, color.R, t), Mix(page.G, color.G, t), Mix(page.B, color.B, t));

        static byte Mix(byte page, byte ink, double t)
            => (byte)Math.Clamp(Math.Round(page + ((ink - page) * t), MidpointRounding.AwayFromZero), 0, 255);
    }

    /// <summary>
    /// Like <see cref="Ink"/>, but a translucent colour stays translucent: its alpha is scaled
    /// by <paramref name="strength"/> instead, so whatever lies under the stroke still shows
    /// through it. Opaque colours ink exactly as <see cref="Ink"/> does.
    /// </summary>
    public static Color StrokeColor(Color color, Color page, double strength)
    {
        if (color.A == 0xFF)
        {
            return Ink(color, page, strength);
        }

        var alpha = Math.Clamp(Math.Round(color.A * strength, MidpointRounding.AwayFromZero), 0, 255);
        return WithAlpha(color, (byte)alpha);
    }

    public static readonly Color Transparent = Color.FromArgb(0, 0, 0, 0);
    public static readonly Color White = Rgb(0xFFFFFF);
    public static readonly Color Black = Rgb(0x000000);

    // Accent
    public static readonly Color Accent = Rgb(0xE81095);

    /// <summary>
    /// The accent bar's colours, evenly spaced from its top to its bottom. The nine stops trace
    /// a gentle S-curve from magenta to orange, which a two-stop line can't. The same on both
    /// moods.
    /// </summary>
    public static readonly Color[] AccentStops =
    [
        Rgb(0xF10DA2), Rgb(0xF01296), Rgb(0xEF1A86), Rgb(0xEE2472), Rgb(0xED2F5C),
        Rgb(0xEC3A46), Rgb(0xEB4431), Rgb(0xEA4D20), Rgb(0xE95313),
    ];

    public static readonly Color AvatarTile = Rgb(0xF10EA2);
    public static readonly Color SelectionBand = Rgb(0xE71AA0);

    /// <summary>The title of the playing song in a list.</summary>
    public static readonly Color PlayingRow = Rgb(0xF10DA2);

    /// <summary>The still bar glyph left of the playing song's title.</summary>
    public static readonly Color PlayingGlyph = Rgb(0xEF21A7);

    /// <summary>The looping equaliser in the bar's bottom-right corner while a song plays.</summary>
    public static readonly Color CornerEqualizer = Rgb(0xF225AB);

    /// <summary>The mini-player glyph's back window is the caption glyph at this strength.</summary>
    public const double CaptionDimOpacity = 0.5;

    // Dark pages
    public static readonly Color DarkBase = Rgb(0x11090F);

    /// <summary>Every equaliser is the accent at this strength over whatever it sits on.</summary>
    public const double EqualizerStrength = 0.9;

    /// <summary>An equaliser on a dark page.</summary>
    public static readonly Color DarkEqualizer = Ink(PlayingRow, DarkBase, EqualizerStrength);

    /// <summary>An equaliser over a picture, where there is no single colour to blend with.</summary>
    public static readonly Color OverlayEqualizer = WithOpacity(PlayingRow, EqualizerStrength);
    public static readonly Color DarkText = Rgb(0xFFFFFF);
    public static readonly Color DarkTextSecondary = Rgb(0x9A9A9A);
    public static readonly Color DarkTextDim = Rgb(0x5D5A5D);
    public static readonly Color DarkCaptionGlyph = Rgb(0xB8B6B7);

    /// <summary>The mini player glyph's back window on dark pages.</summary>
    public static readonly Color DarkCaptionGlyphDim = Rgb(0x706B6F);
    public static readonly Color DarkBackRing = Rgb(0xB8B6B7);
    public static readonly Color DarkBackArrow = Rgb(0xFFFFFF);
    public static readonly Color DarkLink = Rgb(0x828689);

    /// <summary>SETTINGS and HELP under the pointer on a dark page: the colour only, no glow.</summary>
    public static readonly Color DarkLinkHover = Rgb(0xB1B4B6);

    /// <summary>The frame around a selected tile on dark pages.</summary>
    public static readonly Color DarkSelectionFrame = Rgb(0xEBEAE7);

    // The Back button while there is no history to go back to: ring and arrow alike.
    public static readonly Color DarkBackDisabledRing = Rgb(0x413A3F);
    public static readonly Color DarkBackDisabledArrow = Rgb(0x413A3F);

    // Not measured yet on white pages: an estimate that mirrors the dark page's dimming.
    public static readonly Color BackDisabledRing = Rgb(0xDDDDDD);
    public static readonly Color BackDisabledArrow = Rgb(0xC8C8C8);
    public static readonly Color DarkSeekElapsed = Rgb(0xFFFFFF);
    public static readonly Color DarkSeekRemaining = Rgb(0x9B9A9A);
    public static readonly Color PlayheadSeparator = Rgb(0x000100);
    public static readonly Color DarkBarTitle = Rgb(0xF4F4F4);
    public static readonly Color DarkRule = Rgb(0x3A3238);
    public static readonly Color ScrollThumbDark = Rgb(0x4A4248);

    // White pages: text
    public static readonly Color WhitePage = Rgb(0xFFFFFF);
    public static readonly Color WhiteText = Rgb(0x000000);
    public static readonly Color WhiteTextSecondary = Rgb(0x828689);
    public static readonly Color WhiteTextDim = Rgb(0xAFAFB0);
    public static readonly Color PivotActive = Rgb(0x525252);
    public static readonly Color PivotInactive = Rgb(0xC8C8C8);
    public static readonly Color PivotInactiveHover = Rgb(0x83878A);
    public static readonly Color SecondLevelSelected = Rgb(0x000000);
    public static readonly Color SecondLevelUnselected = Rgb(0x84878A);
    public static readonly Color SecondLevelHover = Rgb(0xABAEB0);
    public static readonly Color ViewPivotSelected = Rgb(0x101010);
    public static readonly Color ViewPivotUnselected = Rgb(0x919598);
    public static readonly Color ViewPivotHover = Rgb(0xB6B8BA);
    public static readonly Color HeaderCount = Rgb(0x000000);
    public static readonly Color SortLink = Rgb(0x878B8E);
    public static readonly Color SortLinkHover = Rgb(0xB0B3B5);
    public static readonly Color Link = Rgb(0x96999C);
    public static readonly Color LinkHover = Rgb(0xB6B9BB);
    public static readonly Color WhiteRow = Rgb(0x3A3D40);
    public static readonly Color TrackNumber = Rgb(0x414447);
    public static readonly Color AlbumTitle = Rgb(0x46494C);
    public static readonly Color AlbumSubLine = Rgb(0x929597);
    public static readonly Color GroupHeader = Rgb(0x3D4043);

    /// <summary>A song title under its album header when the songs pane groups by album.</summary>
    public static readonly Color GroupedRow = Rgb(0x323538);
    public static readonly Color SearchPlaceholder = Rgb(0x8B8F92);
    public static readonly Color ToastPrimary = Rgb(0x34373A);
    public static readonly Color ToastSecondary = Rgb(0x828689);
    public static readonly Color VolumeLabel = Rgb(0x373A3D);
    public static readonly Color DarkVolumeLabel = Rgb(0x888487);
    public static readonly Color EmptyLink = Rgb(0x3F4245);
    public static readonly Color DeviceHint = Rgb(0x818588);
    public static readonly Color WhiteBarTitle = Rgb(0x828689);
    public static readonly Color BarElapsed = Rgb(0x373A3D);
    public static readonly Color BarRemaining = Rgb(0x828689);
    public static readonly Color ProgressTrack = Rgb(0x9D9D9D);
    public static readonly Color ProgressFill = Rgb(0x000000);
    public static readonly Color BarHeart = Rgb(0x999999);

    /// <summary>The 1 DIP column just right of the progress fill.</summary>
    public static readonly Color ProgressPlayhead = White;

    // The bar's album art sits in an opaque frame: grey top and bottom rows (a touch lighter at
    // their ends), near-white sides, white inside.
    public static readonly Color ThumbFrameTop = Rgb(0x9B9B9B);
    public static readonly Color ThumbFrameTopEnd = Rgb(0x979797);
    public static readonly Color ThumbFrameBottom = Rgb(0x9C9C9C);
    public static readonly Color ThumbFrameBottomEnd = Rgb(0x989898);
    public static readonly Color ThumbFrameLeft = Rgb(0xF8F8F8);
    public static readonly Color ThumbFrameRight = Rgb(0xF9F9F9);
    public static readonly Color ThumbFrameFill = White;
    public static readonly Color ThumbShadow = Rgb(0x000A11);

    // White pages: chrome
    public static readonly Color BackRing = Rgb(0x999999);
    public static readonly Color BackArrow = Rgb(0x000000);
    public static readonly Color BackHover = Rgb(0x000000);
    public static readonly Color WhiteCaptionGlyph = Rgb(0x999999);
    public static readonly Color CaptionHover = Rgb(0x010101);
    public static readonly Color LinkSeparator = Rgb(0x828689);
    public static readonly Color SearchBorder = Rgb(0xCCCCCC);
    public static readonly Color SearchGlyph = Rgb(0xEBEBEB);

    /// <summary>The resize grip, the same on both moods.</summary>
    public static readonly Color Grip = Rgb(0x939598);

    // White pages: lists and panes

    /// <summary>Both pane dividers.</summary>
    public static readonly Color PaneDivider = Rgb(0xA7A9AC);
    public static readonly Color PaneEdge = Rgb(0xB9B9B9);
    public static readonly Color ScrollThumbWhite = Rgb(0xB9B9B9);
    public static readonly Color ScrollArrow = Rgb(0x828689);
    public static readonly Color RowHover = Rgb(0xE7E8E8);
    public static readonly Color RowSelected = Rgb(0xD8D8D9);
    public static readonly Color RowHeart = Rgb(0x6C6C6C);
    public static readonly Color HeaderCell = Rgb(0xF6F6F6);
    public static readonly Color HeaderCellHover = Rgb(0xEDEDED);
    public static readonly Color HeaderCellSeparator = Rgb(0xC9C9CA);

    // SONGS view: the table's column separators, its sort arrow and the CHOOSE COLUMNS button's
    // border and vertical fill.
    public static readonly Color SongsSeparator = Rgb(0xC4C4C5);
    public static readonly Color SongsSortArrow = Rgb(0x8F897F);
    public static readonly Color ChooseColumnsBorder = Rgb(0xC2C2C2);

    /// <summary>The CHOOSE COLUMNS fill's stops, down the button's height.</summary>
    public static readonly (double Offset, Color Color)[] ChooseColumnsStops =
    [
        (0, Rgb(0xEBEBEB)),
        (0.3125, Rgb(0xE9E9E9)),
        (0.75, Rgb(0xD8D8D8)),
        (1, Rgb(0xD2D2D2)),
    ];
    public static readonly Color TileHoverBorder = Rgb(0x1E1E1E);
    public static readonly Color TileSelectedHoverBorder = Rgb(0xA6A6A6);
    public static readonly Color TileSelectionFrame = Rgb(0x1A1A1A);
    public static readonly Color TileNoArt = Rgb(0xE8E8E8);
    public static readonly Color DarkTileNoArt = Rgb(0x2B2329);

    /// <summary>The darken over hovered album art (the art shows at 55%).</summary>
    public static readonly Color TileOverlay = WithAlpha(Black, 115);

    /// <summary>
    /// The centre of the white spot on hovered album art (45% white), fading in a straight line
    /// to nothing at <see cref="ZuneMetrics.TileGlowRadius"/>. It sits at a fixed point on the
    /// art and doesn't follow the pointer.
    /// </summary>
    public static readonly Color TileGlow = WithAlpha(White, 115);

    /// <summary>The play button drawn over a hovered album tile.</summary>
    public static readonly Color TilePlay = White;

    /// <summary>Peak opacity of the soft shadow outside a hovered or selected tile.</summary>
    public const double TileShadowOpacity = 0.67;

    /// <summary>The pressed-tile sheen: white opacity by position along the diagonal.</summary>
    public static readonly (double Offset, double Opacity)[] PressWashStops =
    [
        (0.00, 0.02), (0.10, 0.12), (0.20, 0.23), (0.30, 0.34), (0.40, 0.39), (0.45, 0.40),
        (0.55, 0.39), (0.65, 0.36), (0.75, 0.30), (0.85, 0.24), (0.95, 0.19), (1.00, 0.17),
    ];

    // White pages: the bottom bar. Ring and glyph share one colour while pressed or disabled.
    public static readonly Color TransportRing = Rgb(0x999999);
    public static readonly Color TransportGlyph = Rgb(0x000000);
    public static readonly Color TransportHoverRing = Rgb(0x373A3D);
    public static readonly Color TransportPressed = Rgb(0xCCCCCC);
    public static readonly Color TransportDisabled = Rgb(0xD9D9D9);
    public static readonly Color DarkTransportDisabled = Rgb(0x352E33);
    public static readonly Color Toggle = Rgb(0x999999);
    public static readonly Color ToggleHover = Rgb(0x000000);
    public static readonly Color DropTarget = Rgb(0x999999);
    public static readonly Color DropTargetHover = Rgb(0x050505);

    // The disc's three rings each have their own grey.
    public static readonly Color DiscOuter = Rgb(0x929292);
    public static readonly Color DiscMiddle = Rgb(0xA3A3A3);
    public static readonly Color DiscInner = Rgb(0x919191);

    /// <summary>Each of the playlist's strokes is its own translucent layer, so they darken where they cross.</summary>
    public static readonly Color PlaylistStroke = WithAlpha(Black, 0x66);

    public static readonly Color PlaylistLines = Rgb(0xA6A6A6);

    // Dark pages: the bottom bar's drop targets and toggles
    public static readonly Color DarkDevice = Rgb(0xA09D9F);
    public static readonly Color DarkPlaylistOutline = Rgb(0x9D9A9D);
    public static readonly Color DarkDiscOuter = Rgb(0xB9B7B8);
    public static readonly Color DarkDiscInner = Rgb(0xA5A2A4);
    public static readonly Color DarkPlaylistLines = Rgb(0xB0AEB0);
    public static readonly Color DarkToggle = Rgb(0xB8B6B7);

    /// <summary>
    /// The red glow that rises from the bottom edge with the music. The original's hue leans a
    /// little pinker where the glow is faint and oranger where it is strong; one colour is close.
    /// </summary>
    public static readonly Color BottomGlow = Rgb(0xEF4548);

    // Tooltips: the same box on every page.
    public static readonly Color TooltipBorder = Rgb(0xC1BFB9);
    public static readonly Color TooltipFill = Rgb(0xF6F6F6);
    public static readonly Color TooltipText = Rgb(0x8F7F89);

    /// <summary>The soft glow around a tooltip's box, at <see cref="TooltipGlowOpacity"/> where it is full.</summary>
    public static readonly Color TooltipGlow = Rgb(0x3A311D);

    public const double TooltipGlowOpacity = 0.79;

    // Menus and dialogs
    public static readonly Color Dialog = Rgb(0xF4F4F4);
    public static readonly Color Rule = Rgb(0xD8D8D8);
    public static readonly Color MenuHover = Rgb(0xE6E6E6);
    public static readonly Color MenuBorder = Rgb(0xA7A9AC);
    public static readonly Color MenuTextDisabled = Rgb(0xA0A3A6);

    /// <summary>The menu's soft shadow, black at this opacity where it is full.</summary>
    public const double MenuShadowOpacity = 0.18;
}
