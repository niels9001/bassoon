using Windows.UI;

namespace Bassoon;

/// <summary>
/// Now Playing: the album mosaic and its colour wash, the album block, and the track text.
/// Positions are DIPs at the reference client size; the album block and the text are anchored
/// to the bottom-left corner.
/// </summary>
internal static class BassoonNowPlaying
{
    // ── Mosaic grid ──────────────────────────────────────────────────────────────────────────

    /// <summary>Left edge of column 0.</summary>
    public const double GridLeft = 67.02;

    /// <summary>Top edge of row 0.</summary>
    public const double GridTop = 11.0;

    /// <summary>Distance from one column (or row) to the next.</summary>
    public const double Pitch = 70.035;

    /// <summary>Black gap between neighbouring tiles.</summary>
    public const double Gutter = 2;

    /// <summary>Edge length of a tile that spans <paramref name="span"/> cells.</summary>
    public static double TileSize(int span) => Pitch * span - Gutter;

    /// <summary>Left edge of a column.</summary>
    public static double ColumnLeft(int column) => GridLeft + Pitch * column;

    /// <summary>Top edge of a row.</summary>
    public static double RowTop(int row) => GridTop + Pitch * row;

    /// <summary>Generated layouts place about one 4×4 tile per this many cells.</summary>
    public const int CellsPerLargeTile = 165;

    /// <summary>Generated layouts stop adding 3×3 tiles once large tiles cover this share of the grid.</summary>
    public const double LargeTileCoverage = 0.60;

    /// <summary>Brightness of the one dimmed tile in the fixture layout.</summary>
    public const double FixtureDimBrightness = 0.2;

    /// <summary>Seed for every random choice in the fixture layout.</summary>
    public const int FixtureSeed = 1012;

    // ── Colour wash ──────────────────────────────────────────────────────────────────────────
    // Each cover is reduced to one grey level, which picks a colour between a black point and
    // a white point. Both points vary over the window on a grid of nodes and are interpolated
    // bilinearly between them.

    /// <summary>Grey weight on a pixel's blue channel.</summary>
    public const double GreyWeightBlue = 0.299;

    /// <summary>Grey weight on a pixel's green channel.</summary>
    public const double GreyWeightGreen = 0.587;

    /// <summary>Grey weight on a pixel's red channel.</summary>
    public const double GreyWeightRed = 0.114;

    /// <summary>Wash node columns: evenly spaced, plus one on the last pixel column.</summary>
    public const int WashColumns = 6;

    /// <summary>Wash node rows: evenly spaced, plus one on the last pixel row.</summary>
    public const int WashRows = 5;

    /// <summary>The colour a white pixel maps to, per node, row by row from the top.</summary>
    public static readonly uint[] WashWhite =
    [
        0x4C4B1A, 0x534F25, 0x575725, 0x5D6323, 0x6F7728, 0x93943C,
        0x706C26, 0x787030, 0x7B762E, 0x7F7F2B, 0x8C8D2F, 0xA9A242,
        0x8B833A, 0x948841, 0x948B3C, 0x949035, 0x9B9735, 0xB1A444,
        0x9B9253, 0xA39554, 0xA19649, 0x9C963C, 0x9C9636, 0xA89B3E,
        0x9E986C, 0xA49A65, 0x9E9752, 0x93913C, 0x8B8B2D, 0x8D862D,
    ];

    /// <summary>The colour a black pixel maps to, per node, row by row from the top.</summary>
    public static readonly uint[] WashBlack =
    [
        0x050004, 0x060203, 0x080703, 0x090903, 0x080A02, 0x070900,
        0x070504, 0x080704, 0x090A04, 0x0A0B04, 0x0B0C04, 0x0B0B03,
        0x0D0B06, 0x0C0B05, 0x0C0C05, 0x0D0C05, 0x0E0C05, 0x0E0C04,
        0x130F09, 0x100D07, 0x0F0D06, 0x0E0C05, 0x0E0D05, 0x0F0D05,
        0x18120D, 0x120F09, 0x0E0D07, 0x0C0C06, 0x0B0D05, 0x0B0F04,
    ];

    /// <summary>
    /// The DIP positions of the wash nodes along an edge of <paramref name="extent"/> DIPs:
    /// <paramref name="intervals"/> even steps, then the last pixel.
    /// </summary>
    public static double[] WashNodes(double extent, int intervals)
    {
        var nodes = new double[intervals + 1];
        for (var i = 0; i < intervals; i++)
        {
            nodes[i] = Math.Floor(i * extent / intervals);
        }

        nodes[intervals] = Math.Max(nodes[intervals - 1] + 1, extent - 1);
        return nodes;
    }

    // ── Live wash ────────────────────────────────────────────────────────────────────────────
    // The tables above are one moment of the gold palette; --fixture draws them as they are.
    // Live, each node has a white point only: a pixel is that white point times
    // k + (1 − k) · grey. A node's white point is the current palette times the node's shape
    // times a slow drift, e^d(τ), where d is three harmonics of one period.

    /// <summary>The share k of a node's white point that a black cover pixel still shows.</summary>
    public const double WashFloor = 0.083;

    /// <summary>The palettes, as RGB: teal, olive, magenta and gold.</summary>
    public static readonly (double R, double G, double B)[] WashPalettes =
    [
        (92.5, 128.6, 118.6),
        (122.6, 139.3, 53.6),
        (125.5, 72.9, 120.1),
        (137.6, 132.7, 55.4),
    ];

    /// <summary>Seconds between palette changes. The first change comes this long after the entry.</summary>
    public const double WashPaletteEvery = 20;

    /// <summary>Length of the linear RGB cross-fade from one palette to the next.</summary>
    public const double WashPaletteFade = 3.94;

    /// <summary>Period of the drift, in seconds.</summary>
    public const double WashDriftPeriod = 76.7;

    /// <summary>Per-node brightness of the palette, row by row from the top.</summary>
    public static readonly double[] WashShape =
    [
        0.95, 1.01, 0.98, 1.02, 1.00, 0.96,
        0.91, 1.06, 1.12, 1.06, 1.13, 1.08,
        0.88, 1.01, 1.03, 1.08, 1.15, 1.12,
        0.79, 0.90, 1.00, 1.04, 1.09, 1.07,
        0.68, 0.76, 0.89, 0.96, 1.00, 0.94,
    ];

    /// <summary>Drift cosine coefficients: one row per harmonic, one value per node.</summary>
    public static readonly double[][] WashDriftCos =
    [
        [
            -0.08, -0.07, 0.00, 0.08, 0.06, 0.02,
            -0.23, -0.12, 0.01, 0.06, 0.02, -0.02,
            -0.18, -0.10, 0.04, 0.06, 0.01, -0.02,
            -0.16, -0.02, 0.07, 0.10, 0.06, 0.01,
            -0.12, 0.03, 0.15, 0.16, 0.12, 0.05,
        ],
        [
            0.07, 0.10, 0.11, 0.00, -0.14, -0.23,
            0.10, 0.14, 0.12, 0.04, -0.05, -0.11,
            0.10, 0.12, 0.11, 0.08, 0.05, 0.01,
            0.12, 0.08, 0.09, 0.10, 0.12, 0.15,
            0.18, 0.06, 0.00, 0.11, 0.16, 0.17,
        ],
        [
            0.01, 0.17, 0.24, 0.21, 0.12, 0.05,
            -0.03, 0.08, 0.12, 0.12, 0.06, -0.04,
            -0.13, -0.05, 0.01, 0.04, -0.04, -0.09,
            -0.22, -0.19, 0.00, -0.08, -0.06, -0.10,
            -0.16, -0.17, -0.07, -0.02, -0.08, -0.03,
        ],
    ];

    /// <summary>Drift sine coefficients: one row per harmonic, one value per node.</summary>
    public static readonly double[][] WashDriftSin =
    [
        [
            0.34, 0.18, 0.01, -0.17, -0.17, -0.04,
            0.43, 0.27, 0.01, -0.12, -0.05, 0.06,
            0.40, 0.20, -0.05, -0.11, -0.03, 0.03,
            0.36, 0.05, -0.13, -0.20, -0.13, -0.01,
            0.50, -0.05, -0.30, -0.32, -0.28, -0.07,
        ],
        [
            -0.01, 0.09, 0.12, -0.02, -0.16, -0.31,
            0.06, 0.16, 0.09, 0.03, -0.08, -0.15,
            0.12, 0.13, 0.10, 0.05, 0.03, 0.01,
            0.14, 0.10, 0.06, 0.12, 0.10, 0.14,
            0.11, 0.06, 0.01, 0.09, 0.18, 0.17,
        ],
        [
            0.00, -0.02, -0.06, -0.05, -0.06, 0.03,
            -0.02, -0.01, -0.01, -0.03, 0.00, 0.03,
            0.04, 0.02, 0.02, 0.02, 0.02, 0.02,
            0.08, 0.06, 0.02, 0.02, 0.03, 0.06,
            0.16, 0.05, 0.03, 0.02, 0.01, 0.05,
        ],
    ];

    /// <summary>
    /// Spacing of the live wash texture, in DIPs. The wash is smooth, so a coarse texture
    /// stretched with linear filtering draws it at a fraction of the cost.
    /// </summary>
    public const double WashTexelDip = 4;

    /// <summary>How often the live wash and the mosaic animations redraw.</summary>
    public static readonly TimeSpan FrameInterval = TimeSpan.FromMilliseconds(1000.0 / 60);

    // ── Entry ────────────────────────────────────────────────────────────────────────────────
    // Seconds after the click that opens Now Playing. Opening it directly shows the end state.

    // Quickplay leaves as three flattened pictures over a fresh plate. Nothing moves: the grey
    // headings go first on a cubic, the rest of the content on a short linear fade, and the
    // glow on a quarter sine. The page colour underneath stays opaque throughout.

    /// <summary>The grey headings fade out, cubic-in, over this long.</summary>
    public const double ExitHeadingsSeconds = 0.071;

    /// <summary>The rest of Quickplay's content fades out, linearly, over this window.</summary>
    public const double ExitContentFrom = 0.007;
    public const double ExitContentTo = 0.088;

    /// <summary>Quickplay's glow fades out on a quarter sine, from this time, over this long.</summary>
    public const double ExitGlowFrom = 0.015;
    public const double ExitGlowSeconds = 0.25;

    /// <summary>The plate fades in, linearly, over this window.</summary>
    public const double PlateInFrom = 0.031;
    public const double PlateInTo = 0.204;

    /// <summary>When the last of Quickplay is gone.</summary>
    public const double ExitSeconds = ExitGlowFrom + ExitGlowSeconds;

    /// <summary>The grey headings' opacity, <paramref name="seconds"/> after the click.</summary>
    public static double ExitHeadings(double seconds)
    {
        var rest = 1 - Math.Clamp(seconds / ExitHeadingsSeconds, 0, 1);
        return rest * rest * rest;
    }

    /// <summary>The content's opacity, <paramref name="seconds"/> after the click.</summary>
    public static double ExitContent(double seconds)
        => 1 - Math.Clamp((seconds - ExitContentFrom) / (ExitContentTo - ExitContentFrom), 0, 1);

    /// <summary>The glow's opacity, <paramref name="seconds"/> after the click.</summary>
    public static double ExitGlow(double seconds)
        => 1 - SineOut(seconds - ExitGlowFrom, ExitGlowSeconds);

    /// <summary>The plate's opacity, <paramref name="seconds"/> after the click.</summary>
    public static double PlateIn(double seconds)
        => Math.Clamp((seconds - PlateInFrom) / (PlateInTo - PlateInFrom), 0, 1);

    /// <summary>The queue box and its pointer fade in, linearly, over this window.</summary>
    public const double QueueBoxFadeFrom = 0.013;
    public const double QueueBoxFadeTo = 0.31;

    /// <summary>The queue's contents fade in, cubic-out, over this window.</summary>
    public const double QueueContentsFadeFrom = 0.17;
    public const double QueueContentsFadeTo = 1.12;

    /// <summary>The whole wash starts at this per-channel tint and returns to neutral, linearly.</summary>
    public static readonly (double R, double G, double B) EntryTint = (0.737, 0.651, 1.539);
    public const double EntryTintFrom = 0.05;
    public const double EntryTintTo = 0.63;

    /// <summary>Each tile starts at a uniformly random time in this window.</summary>
    public const double TileStartEarliest = 0.23;
    public const double TileStartLatest = 1.31;

    /// <summary>A tile fades in (quad-out) and grows to full size over this long.</summary>
    public const double TileEntrySeconds = 0.33;

    /// <summary>A tile's size when it starts, as a share of its full size.</summary>
    public const double TileStartScale = 0.7;

    /// <summary>
    /// Once it has faded in, and for the rest of the visit, a plate at this grey level fills the
    /// window under the tiles, lit by the wash. Each tile's black backing, this much larger than
    /// the tile on every side, hides the plate, so none of it shows once every tile is in.
    /// </summary>
    public const double PlateGrey = 0.6;
    public const double TileBacking = 1;

    /// <summary>The album block fades in (sine-out) from this time.</summary>
    public const double AlbumFadeFrom = 1.31;
    public const double AlbumFadeSeconds = 0.41;

    /// <summary>The album block grows (sine-out) about the frame's top-left corner.</summary>
    public const double AlbumScaleFrom = 1.33;
    public const double AlbumScaleSeconds = 0.35;
    public const double AlbumStartScale = 0.895;

    /// <summary>The three text lines and the heart fade in (linear) from this time.</summary>
    public const double InfoFadeFrom = 1.29;
    public const double InfoFadeSeconds = 0.40;

    /// <summary>The text and the heart grow (quad-out) about one point.</summary>
    public const double InfoScaleFrom = 1.26;
    public const double InfoScaleSeconds = 0.42;
    public const double InfoStartScale = 0.87;
    public const double InfoCentreX = 275;
    public const double InfoCentreFromBottom = 278;

    /// <summary>Everything in the entry is done by then.</summary>
    public const double EntrySeconds = 1.8;

    // ── Track change ─────────────────────────────────────────────────────────────────────────
    // When the song changes on the page, the old text and heart leave to the right, the new ones
    // follow from the left, and the album block comes in again, even for the same album. The
    // mosaic stays still. t = 0 is the change.

    /// <summary>
    /// The old text, heart and ring move right as one, speeding up (an exponential ease-in with
    /// <see cref="ChangeOutCurve"/>) to this offset at <see cref="ChangeOutKneeSeconds"/>.
    /// </summary>
    public const double ChangeOutKnee = 35.8;
    public const double ChangeOutKneeSeconds = 0.25;
    public const double ChangeOutCurve = 2.3;

    /// <summary>Then they move on at a steady, much slower rate to this offset, and are gone.</summary>
    public const double ChangeOutEnd = 49.6;
    public const double ChangeOutSeconds = 0.49;

    /// <summary>The old group's opacity falls with its offset: this much at the change, less this per DIP.</summary>
    public const double ChangeOutOpacity = 0.954;
    public const double ChangeOutOpacitySlope = 0.0195;

    /// <summary>The new group slides in from this offset and fades in, both linear, from <see cref="ChangeInFrom"/>.</summary>
    public const double ChangeInFrom = 0.51;
    public const double ChangeInOffset = -19.5;
    public const double ChangeInSeconds = 0.70;

    /// <summary>The album block grows (sine-out) about this point, which is not its centre.</summary>
    public const double ChangeStartScale = 0.80;
    public const double ChangeCentreX = 125.0;
    public const double ChangeCentreFromBottom = 212.4;
    public const double ChangeScaleSeconds = 0.40;

    /// <summary>
    /// The block's shadow, frame, backing and art each fade in (sine-out) on their own rather
    /// than as one picture, so the frame shows through the art partway.
    /// </summary>
    public const double ChangeFadeSeconds = 0.43;

    /// <summary>A change is done by then.</summary>
    public const double ChangeSeconds = ChangeInFrom + ChangeInSeconds;

    /// <summary>The old group's offset <paramref name="seconds"/> into a change.</summary>
    public static double ChangeOutOffset(double seconds) => seconds <= ChangeOutKneeSeconds
        ? ChangeOutKnee * FrameClock.ExpIn(Math.Max(0, seconds) / ChangeOutKneeSeconds, ChangeOutCurve)
        : ChangeOutKnee + ((ChangeOutEnd - ChangeOutKnee)
            * Math.Min(1, (seconds - ChangeOutKneeSeconds) / (ChangeOutSeconds - ChangeOutKneeSeconds)));

    /// <summary>The old group's opacity at an offset.</summary>
    public static double ChangeOutAlpha(double offset) => Math.Max(0, ChangeOutOpacity - (ChangeOutOpacitySlope * offset));

    // ── Tile swaps ───────────────────────────────────────────────────────────────────────────
    // Live only. Now and then one tile fades to black, changes album, and fades back in.

    public const double SwapEverySeconds = 6;
    public const double SwapOutSeconds = 0.6;
    public const double SwapInSeconds = 0.8;

    /// <summary>The share of swaps that pick a large tile, when there is one.</summary>
    public const double SwapLargeShare = 0.25;

    // ── Album block ──────────────────────────────────────────────────────────────────────────

    public const double FrameLeft = 104.1;
    public const double FrameFromBottom = 287.8;
    public const double FrameSize = 153.8;
    public static readonly Color Frame = BassoonColors.White;

    public const double ArtLeft = 110.05;
    public const double ArtFromBottom = 281.8;
    public const double ArtSize = 142;

    /// <summary>The black square under the art. It shows when a track has no cover.</summary>
    public static readonly Color ArtBacking = BassoonColors.Black;

    /// <summary>Peak opacity of the soft shadow cast by the frame's outer box.</summary>
    public const double AlbumShadowOpacity = 0.94;

    /// <summary>Gaussian standard deviation of the album shadow, in DIPs.</summary>
    public const double AlbumShadowSigma = 7.9;

    public const double AlbumShadowOffsetX = -0.25;
    public const double AlbumShadowOffsetY = 0.9;

    // ── Text ─────────────────────────────────────────────────────────────────────────────────

    public static readonly Color Text = BassoonColors.White;

    public const double ArtistPen = 275.25;
    public const double AlbumPen = 275.125;
    public const double TrackPen = 275.125;

    public const double ArtistBaselineFromBottom = 246.625;
    public const double AlbumBaselineFromBottom = 219.75;
    public const double TrackBaselineFromBottom = 177.75;

    /// <summary>Text stops this far from the right edge and ends in an ellipsis.</summary>
    public const double TextRightMargin = 37;

    /// <summary>Gaussian standard deviation of the dark glow behind the text, in DIPs.</summary>
    public const double TextShadowSigma = 7.9;

    public const double TextShadowOpacity = 1;

    // ── Chrome ───────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// The Back button's glyph box. Its ring is large and centred near the top edge, so the
    /// window cuts its top off.
    /// </summary>
    public const double BackLeft = 18;
    public const double BackTop = 0;
    public const double BackWidth = 60;
    public const double BackHeight = 49;

    /// <summary>The ring's centre, relative to the box.</summary>
    public const double BackRingCentreX = 30;
    public const double BackRingCentreY = 19;

    /// <summary>
    /// The ring's outer radius and its stroke. The ring touches the box on the left, the right
    /// and the bottom.
    /// </summary>
    public const double BackRingOuter = 30;
    public const double BackRingStroke = 3.82;

    /// <summary>The ring at rest. Hover and press draw it opaque.</summary>
    public static readonly Color BackRing = BassoonColors.WithOpacity(BassoonColors.White, 0.606);
    public static readonly Color BackArrow = BassoonColors.White;
    public static readonly Color BackHover = BassoonColors.White;

    /// <summary>
    /// The arrow's outline, relative to the box, left unsnapped as measured. The lower arm sits a
    /// quarter DIP right of the upper arm's mirror image, so the tip is a little above the
    /// shaft's centre line.
    /// </summary>
    public static readonly (double X, double Y)[] BackArrowOutline =
    [
        (15.25, 18.875), (26.375, 7.75), (32.875, 7.75), (24.125, 16.5), (42.75, 16.5),
        (42.75, 21.5), (24.375, 21.5), (33.125, 30.25), (26.625, 30.25),
    ];

    /// <summary>HELP is the only link left, a little higher than on the other pages.</summary>
    public const double LinksBaseline = 17;

    public static readonly Color Link = BassoonColors.Rgb(0x828689);
    public static readonly Color LinkHover = BassoonColors.DarkLinkHover;

    /// <summary>The caption glyphs sit over the picture at part of white's strength.</summary>
    public static readonly Color CaptionGlyph = BassoonColors.WithOpacity(BassoonColors.White, 0.7);
    public static readonly Color CaptionHover = BassoonColors.White;
    public static readonly Color CaptionGlyphDim = BassoonColors.WithOpacity(BassoonColors.White, 0.4);
    public static readonly Color CaptionHoverDim = BassoonColors.WithOpacity(BassoonColors.White, 0.7);

    // ── Bar ──────────────────────────────────────────────────────────────────────────────────
    // No background, glow or thumbnail: the title, times and progress line move left into the
    // thumbnail's place. Pens are from the window's centre line; the queue toggle, full screen
    // and close sit with the transport, from the right edge.

    public const double BarTitlePen = -133;
    public const double ElapsedPen = -133;

    /// <summary>The title fades where it does on the other pages.</summary>
    public const double BarTitleFadeWidth = BassoonMetrics.BarTitleFadeWidth - (BarTitlePen - BassoonMetrics.BarTitlePen);

    public const double ProgressTrackLeft = -128.89;
    public const double ProgressTrackWidth = 257.79;
    public const double ProgressFillLeft = -130;
    public const double ProgressFillTravel = 258;

    public static readonly Color BarTitle = BassoonColors.WithOpacity(BassoonColors.White, 0.5);
    public static readonly Color BarElapsed = BassoonColors.White;
    public static readonly Color BarRemaining = BassoonColors.WithOpacity(BassoonColors.White, 0.5);
    public static readonly Color VolumeLabel = BassoonColors.WithOpacity(BassoonColors.White, 0.5);
    public static readonly Color ProgressTrack = BassoonColors.Rgb(0x9D9D9D);
    public static readonly Color ProgressFill = BassoonColors.White;
    public static readonly Color ProgressPlayhead = BassoonColors.Black;
    public static readonly Color TransportRing = BassoonColors.WithOpacity(BassoonColors.White, 0.6);
    public static readonly Color TransportGlyph = BassoonColors.White;

    /// <summary>Under the pointer, ring and glyph go opaque; held down, both are white at 70%.</summary>
    public static readonly Color TransportHover = BassoonColors.White;
    public static readonly Color TransportPressed = BassoonColors.WithOpacity(BassoonColors.White, 0.7);

    /// <summary>Not measured: a disabled button dims ring and glyph alike.</summary>
    public static readonly Color TransportDisabled = BassoonColors.WithOpacity(BassoonColors.White, 0.25);

    /// <summary>Repeat and shuffle while off: opaque under the pointer, unchanged while held down.</summary>
    public static readonly Color Toggle = BassoonColors.WithOpacity(BassoonColors.White, 0.7);
    public static readonly Color ToggleHover = BassoonColors.White;
    public static readonly Color TogglePressed = Toggle;

    /// <summary>The queue toggle: three bulleted lines, in the accent.</summary>
    public const double QueueToggleFromRight = 230.82;
    public const double QueueToggleTopFromBottom = 48;
    public const double QueueToggleWidth = 13;
    public const double QueueToggleHeight = 10;
    public const double QueueToggleBullet = 1.82;
    public const double QueueToggleLineGap = 1;
    public const double QueueToggleRowHeight = 2;
    public const double QueueToggleRowPitch = 4;
    public static readonly double[] QueueToggleLineEnds = [11.64, 12.64, 10.64];

    /// <summary>
    /// The queue toggle while the list shows, under the pointer and held down. An on repeat or
    /// shuffle takes the same three colours; only its rest colour is measured.
    /// </summary>
    public static readonly Color QueueToggle = BassoonColors.Rgb(0xDA0D92);
    public static readonly Color QueueToggleHover = BassoonColors.Rgb(0xFA6EC9);
    public static readonly Color QueueTogglePressed = BassoonColors.Rgb(0xB9077B);

    /// <summary>With the list hidden: white at 70%, opaque under the pointer, grey while held down.</summary>
    public static readonly Color QueueToggleOff = BassoonColors.WithOpacity(BassoonColors.White, 0.7);
    public static readonly Color QueueToggleOffPressed = BassoonColors.Rgb(0xB8B7B7);

    /// <summary>Full screen: four corner brackets around a small window outline.</summary>
    public const double FullScreenFromRight = 66;
    public const double FullScreenTopFromBottom = 48;
    public const double FullScreenWidth = 13;
    public const double FullScreenHeight = 10;
    public const double FullScreenArm = 3;
    public const double FullScreenInset = 2;
    public static readonly Color FullScreen = BassoonColors.Rgb(0x8C8C8C);

    /// <summary>Held down, full screen turns light grey and drops its glow.</summary>
    public static readonly Color FullScreenPressed = BassoonColors.Rgb(0xB3B3B3);

    /// <summary>
    /// Close: an X with flat ends, placed by its centre. Each stroke reaches this far along both
    /// axes from the centre, so it is twice the reach times √2 long.
    /// </summary>
    public const double CloseCentreFromRight = 36.5;
    public const double CloseCentreFromBottom = 42.5;
    public const double CloseReach = 4.859;
    public const double CloseStroke = 2.3;
    public const double CloseBox = 12;
    public static readonly Color Close = BassoonColors.Rgb(0xBDBBBB);

    /// <summary>The hit box around each of the three, larger than the glyphs.</summary>
    public const double BarButtonHitSize = 20;

    /// <summary>The three are opaque white under the pointer; close stays white while held down.</summary>
    public static readonly Color BarButtonHover = BassoonColors.White;

    /// <summary>
    /// Under the pointer, the progress line grows a white thumb, 3 × 9 and centred on the
    /// playhead's column, with a 1-DIP black column just after it; the fill stops short of it.
    /// </summary>
    public const double ProgressThumbWidth = 3;
    public const double ProgressThumbHeight = 9;
    public const double ProgressThumbTopFromBottom = 54;

    /// <summary>
    /// Where the progress line hears the pointer: a little wider and taller than the thumb's reach.
    /// Starter values; the area isn't measured.
    /// </summary>
    public const double ProgressHitLeft = -131;
    public const double ProgressHitWidth = 260;
    public const double ProgressHitTopFromBottom = 55;
    public const double ProgressHitHeight = 10;

    /// <summary>
    /// Under the pointer, "VOLUME 50" gives way to a slider: a speaker, a 3-DIP line with a white
    /// fill and thumb, and the value. The speaker's box and the line are placed from the right
    /// and bottom edges.
    /// </summary>
    public const double VolumeSpeakerLeftFromRight = 167;
    public const double VolumeSpeakerTopFromBottom = 26;
    public const double VolumeTrackLeftFromRight = 147;
    public const double VolumeTrackWidth = 59.31;
    public const double VolumeTrackTopFromBottom = 19;
    public const double VolumeTrackHeight = 3;
    public const double VolumeThumbTopFromBottom = 22;
    public const double VolumeThumbWidth = 3;
    public const double VolumeThumbHeight = 9;
    public const double VolumeValuePenFromRight = 75;
    public const double VolumeValueBaselineFromBottom = 14;
    public static readonly Color VolumeHover = BassoonColors.WithOpacity(BassoonColors.White, 0.5);
    public static readonly Color VolumeTrack = BassoonColors.Rgb(0x9D9D9D);

    /// <summary>
    /// Where the volume hears the pointer: the label's row, from the speaker to past the value.
    /// Starter values; the area isn't measured.
    /// </summary>
    public const double VolumeHitLeftFromRight = 170;
    public const double VolumeHitWidth = 110;
    public const double VolumeHitTopFromBottom = 27;
    public const double VolumeHitHeight = 17;

    // ── Scrim ────────────────────────────────────────────────────────────────────────────────
    // Black, deepening towards the bottom edge, so the bar and the queue read over any picture.

    public const double ScrimHeight = 154;

    /// <summary>The scrim's black opacity at offsets down its height.</summary>
    public static readonly (double Offset, double Alpha)[] ScrimStops =
    [
        (0, 0), (0.036, 0.022), (0.088, 0.053), (0.140, 0.089), (0.192, 0.128), (0.244, 0.169),
        (0.295, 0.214), (0.347, 0.259), (0.399, 0.306), (0.451, 0.354), (0.503, 0.401),
        (0.555, 0.448), (0.607, 0.494), (0.659, 0.538), (0.711, 0.581), (0.763, 0.622),
        (0.815, 0.661), (0.867, 0.698), (0.919, 0.733), (0.971, 0.766), (0.990, 0.778), (1, 0.784),
    ];

    // ── Album heart ──────────────────────────────────────────────────────────────────────────
    // A white heart outline in a ring, under the track line. Placed by its centre.

    public const double HeartCentreX = 297;
    public const double HeartCentreFromBottom = 148;

    /// <summary>The ring is centred a little off the heart. Its stroke runs inward from the outer radius.</summary>
    public const double HeartRingCentreX = 297.02;
    public const double HeartRingCentreFromBottom = 147.72;
    public const double HeartRingRadius = 17.22;
    public const double HeartRingSize = 2 * HeartRingRadius;
    public const double HeartRingStroke = 2.28;
    public static readonly Color HeartRing = BassoonColors.WithOpacity(BassoonColors.White, 0.8);

    /// <summary>Under the pointer and held down, the ring goes opaque and glows; the heart and the fill don't change.</summary>
    public static readonly Color HeartRingHover = BassoonColors.White;
    public static readonly Color HeartRingFill = BassoonColors.WithOpacity(BassoonColors.Black, 0.3);
    public static readonly Color Heart = BassoonColors.White;

    /// <summary>The ring's hit box, a little larger than the ring.</summary>
    public const double HeartHitSize = 36;

    /// <summary>The ring's tip. The sample keeps no ratings, so every song reads as unrated.</summary>
    public const string HeartTip = "Unrated";

    /// <summary>The heart's outer edge, from its centre, in order around it from the dip.</summary>
    public static readonly (double X, double Y)[] HeartOutline =
    [
        (0, -3.125), (-2, -5), (-5.5, -5), (-7, -3.5), (-7, 0.375), (-4.875, 3.625), (-0.875, 7),
        (0.875, 7), (4.875, 3.625), (7, 0.375), (7, -3.5), (5.5, -5), (2, -5),
    ];

    /// <summary>The heart's inner edge, cut out of the outline.</summary>
    public static readonly (double X, double Y)[] HeartHole =
    [
        (0, -1.625), (-3.125, -4), (-4.75, -4), (-6, -2.75), (-6, -0.375), (-3, 3.875), (0, 5.75),
        (3, 3.875), (6, -0.375), (6, -2.75), (4.75, -4), (3.125, -4),
    ];

    /// <summary>The heart's box: the outline's extent left of and above its centre.</summary>
    public const double HeartReachLeft = 7;
    public const double HeartReachUp = 5;
    public const double HeartBoxWidth = 14;
    public const double HeartBoxHeight = 12;

    // ── Queue ────────────────────────────────────────────────────────────────────────────────
    // A translucent black box over the bar's right half with the playing song and the next one.
    // It hangs from the queue toggle: a small pointer under the box points down at it. Offsets
    // inside the box are from its top-left corner.

    public const double QueueLeftFromRight = 353;
    public const double QueueTopFromBottom = 250;
    public const double QueueWidth = 318;
    public const double QueueHeight = 174;
    public static readonly Color QueueBox = BassoonColors.WithOpacity(BassoonColors.Black, 0.8);

    /// <summary>The pointer's tip, below the box's bottom edge, centred over the queue toggle.</summary>
    public const double QueuePointerCentre = 127.8;
    public const double QueuePointerHalfWidth = 7.1;
    public const double QueuePointerDepth = 7.1;

    /// <summary>The grey band behind the playing song.</summary>
    public const double QueueBandLeft = 4;
    public const double QueueBandTop = 20;
    public const double QueueBandWidth = 310;
    public const double QueueBandHeight = 50;
    public static readonly Color QueueBand = BassoonColors.WithOpacity(BassoonColors.Rgb(0x808080), 0.3);

    public const double QueuePen = 32;
    public const double QueueTitleBaseline = 44;
    public const double QueueArtistBaseline = 61;
    public const double QueueNextTitleBaseline = 99;
    public const double QueueNextArtistBaseline = 116;

    /// <summary>Not measured: the titles fade out before the playing song's heart.</summary>
    public const double QueueTextWidth = 250;

    public static readonly Color QueuePlaying = BassoonColors.PlayingRow;
    public static readonly Color QueueNextTitle = BassoonColors.White;
    public static readonly Color QueueNextArtist = BassoonColors.Rgb(0x828689);

    /// <summary>The playing song's still bars, left of its title.</summary>
    public const double QueueBarsLeft = 12;
    public const double QueueBarsBottom = 49;

    /// <summary>The playing song's heart: an accent outline in a ring.</summary>
    public const double QueueHeartRingLeft = 290;
    public const double QueueHeartRingTop = 37;
    public const double QueueHeartRingSize = 23;
    public const double QueueHeartRingStroke = 1.5;
    public static readonly Color QueueHeartRing = BassoonColors.WithOpacity(BassoonColors.PlayingRow, 0.82);
    public static readonly Color QueueHeartRingFill = BassoonColors.WithOpacity(BassoonColors.Black, 0.3);
    public const double QueueHeartCentreX = 301.3;
    public const double QueueHeartCentreY = 48.98;
    public const double QueueHeartWidth = 9.8;
    public const double QueueHeartHeight = 9;
    public const double QueueHeartStroke = 1;

    /// <summary>The "save as playlist" pill under the songs.</summary>
    public const double QueuePillLeft = 12;
    public const double QueuePillTop = 132;
    public const double QueuePillWidth = 91;
    public const double QueuePillHeight = 14;
    public const double QueuePillRadius = 3;
    public static readonly Color QueuePillLight = BassoonColors.Rgb(0xF7F7F7);
    public const double QueuePillLightUntil = 0.2;
    public static readonly Color QueuePillDark = BassoonColors.Rgb(0xDDDDDD);
    public const double QueuePillPen = 19;
    public const double QueuePillBaseline = 142;
    public static readonly Color QueuePillText = BassoonColors.Rgb(0x373A3D);

    /// <summary>How long the pointer has to rest before the controls fade away.</summary>
    public const double HideAfterSeconds = 5;

    /// <summary>Back, HELP, the caption glyphs and the bar: a quadratic ease out to nothing.</summary>
    public const double HideFastSeconds = 0.34;

    /// <summary>The queue box and the scrim: a slow exponential fade.</summary>
    public const double HideSlowSeconds = 1;

    /// <summary>The exponent of the slow fade.</summary>
    public const double HideSlowCurve = 2.3;

    /// <summary>The fast group's opacity, <paramref name="seconds"/> after the fade starts.</summary>
    public static double HideFast(double seconds)
    {
        var u = Math.Clamp(seconds / HideFastSeconds, 0, 1);
        return (1 - u) * (1 - u);
    }

    /// <summary>The slow group's opacity, <paramref name="seconds"/> after the fade starts.</summary>
    public static double HideSlow(double seconds)
    {
        var u = Math.Clamp(seconds / HideSlowSeconds, 0, 1);
        return (Math.Exp(HideSlowCurve * (1 - u)) - 1) / (Math.Exp(HideSlowCurve) - 1);
    }

    /// <summary>
    /// Showing the controls from hidden: every group eases out on a quarter sine, all starting
    /// together, the queue's songs with no stagger. The queue button shows the queue on the
    /// box and songs curves, and hides it with the songs going at once and the box on the slow
    /// fade.
    /// </summary>
    public const double ShowFastSeconds = 0.33;
    public const double ShowBoxSeconds = 0.41;
    public const double ShowScrimSeconds = 0.97;
    public const double ShowContentsSeconds = 0.97;

    /// <summary>
    /// An input while the controls fade turns them round from where they are: the fast group on
    /// a quarter sine, the scrim on one after a short hold, the queue box on a half cosine, and
    /// the queue's songs again from nothing.
    /// </summary>
    public const double ReverseFastSeconds = 0.33;
    public const double ReverseScrimHoldSeconds = 0.2;
    public const double ReverseScrimSeconds = 0.8;
    public const double ReverseBoxSeconds = 0.37;
    public const double ReverseContentsSeconds = 0.95;

    /// <summary>An input this soon after the fade starts turns it round; a later one shows the controls from nothing.</summary>
    public const double ReversalWindowSeconds = 1;

    /// <summary>
    /// A pointer move counts as input once it ends more than this many DIPs, in x or in y, from
    /// where the last move that counted ended. A move that doesn't count neither shows the
    /// controls nor restarts the wait.
    /// </summary>
    public const double HideMoveThreshold = 2;

    /// <summary>A quarter-sine ease out, <paramref name="seconds"/> into a move of <paramref name="duration"/> seconds.</summary>
    public static double SineOut(double seconds, double duration)
        => Math.Sin(Math.PI / 2 * Math.Clamp(seconds / duration, 0, 1));

    /// <summary>A half-cosine ease in and out, <paramref name="seconds"/> into a move of <paramref name="duration"/> seconds.</summary>
    public static double SineInOut(double seconds, double duration)
        => (1 - Math.Cos(Math.PI * Math.Clamp(seconds / duration, 0, 1))) / 2;
}
