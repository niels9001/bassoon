using Windows.UI;

namespace Bassoon;

/// <summary>
/// The Quickplay page: the glow behind it, the empty pins slots, the tiles of the newest albums,
/// the headings, the two blocks of copy, the "go to your collection" button and the history
/// column. Positions are DIPs at 100% from the top-left corner of the window's client area, as
/// the page sits at first run with the welcome block shown: everything but the glow and the edge
/// fades is one strip, wider than the window, whose left edge is then at
/// <see cref="FirstRunLeft"/>. The strip pans sideways under the pointer (see
/// <see cref="RestLeftFor"/>); at any other left edge L every strip position moves by
/// L − <see cref="FirstRunLeft"/>.
/// </summary>
internal static class BassoonQuickplay
{
    /// <summary>A box by its top-left corner and size.</summary>
    public readonly record struct Box(double Left, double Top, double Width, double Height)
    {
        public double Right => Left + Width;

        public double Bottom => Top + Height;
    }

    /// <summary>A line of text by its pen position (left edge of the first glyph) and baseline.</summary>
    public readonly record struct Line(string Text, double Pen, double Baseline);

    // ---------------------------------------------------------------- Glow

    /// <summary>
    /// One soft blob of the glow: a Gaussian ellipse with peak <see cref="Strength"/> and standard
    /// deviations <see cref="SigmaX"/> and <see cref="SigmaY"/> along its own axes, turned
    /// clockwise by <see cref="AngleDegrees"/>.
    /// </summary>
    public readonly record struct GlowBlob(
        double Strength, double CentreX, double CentreY, double SigmaX, double SigmaY, double AngleDegrees);

    /// <summary>The grey level that every channel of the glow mixes the page colour towards.</summary>
    public const double GlowGrey = 110.69;

    /// <summary>
    /// The blobs, stacked like translucent layers: the share of <see cref="GlowGrey"/> at a point
    /// is 1 − Π(1 − strength × falloff).
    /// </summary>
    public static readonly GlowBlob[] GlowBlobs =
    [
        new(0.394, 435.5, 299.9, 114.6, 69.4, 7.6),
        new(0.227, 461.4, 218.6, 114.6, 55.4, 1.6),
        new(0.208, 668.6, 232.5, 68.6, 78.9, 118.5),
        new(0.195, 784.0, 334.8, 49.3, 92.8, -103.7),
        new(0.192, 591.0, 331.1, 72.5, 103.8, 13.5),
        new(0.129, 437.8, 444.6, 80.6, 109.9, -22.9),
    ];

    /// <summary>
    /// How many standard deviations from its centre a blob is still drawn. Past this its share
    /// is far below a twentieth of a colour level.
    /// </summary>
    public const double GlowReach = 3.5;

    /// <summary>
    /// The glow runs on under the bottom bar and fades out towards the window's bottom edge. Its
    /// share is multiplied by (H + <see cref="GlowFadeBelowBottom"/> − y) / <see cref="GlowFadeLength"/>,
    /// clamped to 0…1, where H is the window height: full strength down to H − 117, then a
    /// straight ramp that reaches about a sixth at the bottom edge.
    /// </summary>
    public const double GlowFadeBelowBottom = 23;

    /// <summary>The length of that fade, in DIPs. See <see cref="GlowFadeBelowBottom"/>.</summary>
    public const double GlowFadeLength = 140;

    // ---------------------------------------------------------------- Pins slots

    /// <summary>
    /// The empty pins slots, laid out for the strip's first-run left edge, so the first two start
    /// left of the window.
    /// </summary>
    public static readonly Box[] PinSlots =
    [
        new(-76, 185, 84, 84),
        new(-76, 273, 84, 84),
        new(12, 185, 84, 84),
        new(12, 273, 84, 84),
        new(100, 185, 235, 132),
        new(223, 321, 112, 84),
    ];

    /// <summary>The slot outline, drawn just inside each box.</summary>
    public static readonly Color SlotOutline = Color.FromArgb(0x2B, 0xFF, 0xFF, 0xFF);

    public const double SlotStroke = 1;

    /// <summary>The faint fill inside the outline.</summary>
    public static readonly Color SlotFill = Color.FromArgb(0x04, 0xFF, 0xFF, 0xFF);

    /// <summary>
    /// Tiles for the pinned items, newest first, once anything is pinned; they replace the slots
    /// and the pins copy. Laid out like <see cref="NewTiles"/> but mirrored: the large tile ends
    /// where the slots end, and the small ones run leftwards from it, a column at a time.
    /// </summary>
    public static readonly Box[] PinTiles = MirroredColumn(335);

    // ---------------------------------------------------------------- New

    /// <summary>
    /// Square tiles for the six newest albums, newest first: the large tile, then five small ones
    /// in a grid of three columns and two rows, filled a column at a time, so the last cell (the
    /// third column's lower one) stays empty. The cover fills each tile edge to edge. The small
    /// tiles sit on half DIPs, so their edge pixels are only half covered.
    /// </summary>
    public static readonly Box[] NewTiles = Column(682);

    // ---------------------------------------------------------------- History

    /// <summary>
    /// The history column, laid out like <see cref="NewTiles"/>: the album played last in the
    /// large tile, then the ones before it, at most six.
    /// </summary>
    public static readonly Box[] HistoryTiles = Column(1130);

    /// <summary>
    /// What the history column shows before anything has been played: two slots, the first with
    /// a line of copy in it, and four empty ones to their right, in the pins slots' style.
    /// </summary>
    public static readonly Box[] HistoryPlaceholderSlots =
    [
        new(1127, 185, 235, 132),
        new(1127, 321, 150, 84),
        new(1366, 185, 84, 84),
        new(1366, 273, 84, 84),
        new(1454, 185, 112, 84),
        new(1454, 273, 112, 84),
    ];

    /// <summary>The copy in the first placeholder slot, left-aligned, in the pins copy's type and colour.</summary>
    public static readonly Line[] HistoryPlaceholderCopy =
    [
        new("Here\u2019s where you\u2019ll", 1148, 219),
        new("see things you\u2019ve", 1148, 240),
        new("played recently", 1148, 261),
    ];

    /// <summary>The large tile at <paramref name="left"/>, then the five small ones to its right, a column at a time.</summary>
    private static Box[] Column(double left) => Column(left, left + LargeTile + SmallGap, TilePitch);

    /// <summary>
    /// The large tile ending at <paramref name="right"/>, then the five small ones to its left, a
    /// column at a time.
    /// </summary>
    private static Box[] MirroredColumn(double right) =>
        Column(right - LargeTile, right - LargeTile - SmallGap - SmallTile, -TilePitch);

    private static Box[] Column(double left, double smallLeft, double pitch) =>
    [
        new(left, 185, LargeTile, LargeTile),
        new(smallLeft, SmallTop, SmallTile, SmallTile),
        new(smallLeft, SmallTop + TilePitch, SmallTile, SmallTile),
        new(smallLeft + pitch, SmallTop, SmallTile, SmallTile),
        new(smallLeft + pitch, SmallTop + TilePitch, SmallTile, SmallTile),
        new(smallLeft + (2 * pitch), SmallTop, SmallTile, SmallTile),
    ];

    private const double LargeTile = 148;

    private const double SmallTile = 83;

    private const double SmallTop = 184.5;

    /// <summary>The gap between the large tile and the nearest small tile's art (a whole 5 DIPs between their cells).</summary>
    private const double SmallGap = 5.5;

    // ---------------------------------------------------------------- Pan

    /// <summary>The strip's left edge at first run, which every strip position here assumes.</summary>
    public const double FirstRunLeft = -76;

    /// <summary>The width of the welcome block. Without it, new and history sit this much further left.</summary>
    public const double WelcomeWidth = 307;

    /// <summary>The strip's width without the welcome block: with nothing in history (the placeholder shows).</summary>
    public const double StripWidthEmpty = 1440;

    /// <summary>The strip's width without the welcome block: one album in history.</summary>
    public const double StripWidthOne = 1149.92;

    /// <summary>The strip's width without the welcome block: two albums in history, plus <see cref="TilePitch"/> per extra column.</summary>
    public const double StripWidthTwo = 1237.92;

    /// <summary>The pitch of the small tiles, across and down.</summary>
    public const double TilePitch = 88;

    /// <summary>The constant in <see cref="RestLeftFor"/>.</summary>
    public const double RestOffset = 50.45;

    /// <summary>Pointer moves only pan the strip this far in from the left and right window edges…</summary>
    public const double PanZoneSide = 55;

    /// <summary>…and between this y…</summary>
    public const double PanZoneTop = 102;

    /// <summary>…and this far above the window's bottom edge.</summary>
    public const double PanZoneFromBottom = 90;

    /// <summary>The pan's top speed, per second, as a multiple of the whole move.</summary>
    public const double PanSpeed = 5.9;

    /// <summary>The time constant, in seconds, of the pan's slow-down as it nears its target.</summary>
    public const double PanEase = 0.028;

    /// <summary>The pan stops on its target once it is this close.</summary>
    public const double PanSnap = 0.05;

    /// <summary>The strip's width for <paramref name="history"/> albums in history.</summary>
    public static double StripWidth(int history, bool welcome)
    {
        var width = history switch
        {
            <= 0 => StripWidthEmpty,
            1 => StripWidthOne,
            _ => StripWidthTwo + (TilePitch * (Math.Ceiling((history - 1) / 2.0) - 1)),
        };
        return welcome ? width + WelcomeWidth : width;
    }

    /// <summary>
    /// Where the strip's left edge rests for a pointer at <paramref name="pointerFraction"/> of the
    /// window's width: the strip slides so that the pointer's side of it is on screen. A strip
    /// that fits the window sits in the middle.
    /// </summary>
    public static double RestLeftFor(double windowWidth, double stripWidth, double pointerFraction)
    {
        var f = stripWidth > windowWidth ? Math.Clamp(pointerFraction, 0, 1) : 0.5;

        // Halves round up, negative values too.
        return Math.Floor(RestOffset - ((stripWidth - windowWidth) * f) + 0.5);
    }

    // ---------------------------------------------------------------- Tile hover

    /// <summary>The white frame over the outer edge of a hovered tile's cell.</summary>
    public const double HoverFrame = 4;

    public static readonly Color HoverFrameColor = BassoonColors.White;

    /// <summary>The glow around a hovered tile's cell. It goes as soon as the tile is pressed.</summary>
    public static readonly Color HoverGlowColor = BassoonColors.Rgb(0xECFFFE);

    /// <summary>The glow's peak opacity.</summary>
    public const double HoverGlowOpacity = 0.75;

    /// <summary>How far the glow reaches out from the cell's edge, and ramps up inside it.</summary>
    public const double HoverGlowReach = 5;

    /// <summary>A small tile's cell: the art sits this far inside it on every side.</summary>
    public const double SmallCellInset = 0.5;

    // ---------------------------------------------------------------- Tile captions

    /// <summary>A small tile's caption: pen and wrap width from the cell's left edge, baselines from its top.</summary>
    public const double SmallCaptionPen = 5;

    public const double SmallCaptionWrap = 82;

    public static readonly double[] SmallCaptionBaselines = [54, 74];

    /// <summary>The large tile's caption: pen and wrap width from the tile's left edge, baselines from its top.</summary>
    public const double LargeCaptionPen = 4;

    public const double LargeCaptionWrap = 148;

    public static readonly double[] LargeCaptionBaselines = [112, 138];

    public static readonly Color CaptionColor = BassoonColors.White;

    // ---------------------------------------------------------------- Tiles without art

    /// <summary>A small tile without art: a box this far inside its cell. The large one is the tile itself.</summary>
    public const double NoArtInset = 1;

    public static readonly Color NoArtFill = Color.FromArgb(0x0B, 0xFF, 0xFF, 0xFF);

    /// <summary>The crisp 1-DIP outline just inside a tile without art.</summary>
    public static readonly Color NoArtOutline = Color.FromArgb(0x24, 0xFF, 0xFF, 0xFF);

    // ---------------------------------------------------------------- Headings

    public static readonly Line WelcomeHeading = new("welcome", 375, 185);

    public static readonly Line PinsHeading = new("pins", 242, 185);

    public static readonly Line NewHeading = new("new", 697, 185);

    public static readonly Line HistoryHeading = new("history", 1145, 185);

    /// <summary>The welcome heading's gradient, from the top of its line box down.</summary>
    public static readonly Color WelcomeTop = BassoonColors.Rgb(0xF08515);

    public static readonly Color WelcomeBottom = BassoonColors.Rgb(0xF000B1);

    /// <summary>Where, as a fraction of the line box height, the welcome gradient reaches its bottom colour.</summary>
    public const double WelcomeEnd = 0.984;

    /// <summary>
    /// The grey gradient of the other headings. It is four fifths opaque, so a fifth of whatever
    /// is behind a heading shows through its letters.
    /// </summary>
    public static readonly Color HeadingTop = Color.FromArgb(0xCC, 0xB2, 0xB4, 0xB4);

    public static readonly Color HeadingBottom = Color.FromArgb(0xCC, 0x8E, 0x8C, 0x8E);

    // ---------------------------------------------------------------- Copy

    public static readonly Line[] WelcomeCopy =
    [
        new("Click any item in Quickplay to dive right in. Or", 380, 206),
        new("start building your collection by adding songs", 380, 223),
        new("to your Music folder. Bassoon picks them up.", 380, 240),
    ];

    public static readonly Color WelcomeCopyColor = BassoonColors.White;

    /// <summary>The pins copy is right-aligned: each line ends here.</summary>
    public const double PinsCopyRight = 323;

    public static readonly (string Text, double Baseline)[] PinsCopy =
    [
        ("To add something to", 219),
        ("Quickplay, right-click it and", 240),
        ("select Pin to Quickplay.", 261),
    ];

    public static readonly Color PinsCopyColor = BassoonColors.Rgb(0x818588);

    // ---------------------------------------------------------------- Go to your collection

    public static readonly Line[] GoToCaption =
    [
        new("GO TO YOUR", 387, 325),
        new("COLLECTION", 387, 340),
    ];

    public static readonly Color GoToCaptionColor = BassoonColors.White;

    /// <summary>The ring around the icon, open at the top left where the plus sits.</summary>
    public static readonly (double CentreX, double CentreY, double Inner, double Outer, double StartDegrees, double EndDegrees) GoToRing =
        (422.71, 280.64, 24.01, 27.51, -96, 180);

    public static readonly Color GoToRingColor = BassoonColors.Rgb(0xCDC9C6);

    /// <summary>The plus, as its horizontal and vertical bars (left, top, right, bottom).</summary>
    public static readonly (double X0, double Y0, double X1, double Y1)[] GoToPlus =
    [
        (396.15, 261.85, 413.15, 265.35),
        (402.9, 255.1, 406.4, 272.1),
    ];

    public static readonly Color GoToPlusColor = BassoonColors.Rgb(0xD8D7D8);

    /// <summary>The three bars inside the ring (left, top, right, bottom).</summary>
    public static readonly (double X0, double Y0, double X1, double Y1)[] GoToBars =
    [
        (411.0, 272.1, 434.2, 275.6),
        (413.6, 278.9, 436.2, 282.4),
        (409.0, 285.6, 432.1, 289.1),
    ];

    public static readonly Color GoToBarsColor = BassoonColors.Rgb(0xF10DA2);

    /// <summary>The box the icon's path is drawn in, from the page's top-left corner.</summary>
    public const double GoToPathWidth = 460;

    public const double GoToPathHeight = 320;

    /// <summary>The button's hit box: the icon and its caption.</summary>
    public static readonly Box GoToHitBox = new(387, 253, 66, 91);

    public const string GoToName = "Go to your collection";

    // ---------------------------------------------------------------- Edge fade

    /// <summary>
    /// The page fades out over this many DIPs at the left and right window edges, from fully
    /// visible to clear at the edge.
    /// </summary>
    public const double EdgeFadeWidth = 10;
}
