using Windows.UI;

namespace Bassoon;

/// <summary>
/// The soft glows the dark pages and Now Playing draw around their glyphs. A glyph's glow is
/// cast by its ink at the strength the glyph is drawn with: a caption or a back ring at rest is
/// white at 70 %, so its glow is 70 % as strong. Hover draws the shape opaque and lays its
/// glow down twice. A held button keeps the opaque shape and swaps the black glow for a white
/// one, at once.
/// </summary>
internal static class BassoonGlows
{
    // ── Top chrome ───────────────────────────────────────────────────────────────────────────

    /// <summary>The caption buttons' black glow, on every dark page and Now Playing.</summary>
    public static readonly GlowSpec Caption = new(BassoonColors.Black, 1.23, 0.79);

    /// <summary>A hovered caption button: its glow, drawn twice.</summary>
    public static readonly GlowSpec CaptionHover = Caption with { Passes = 2 };

    /// <summary>
    /// A held caption button: the black glow gives way to a white one from the same opaque
    /// glyph, drawn twice. Measured on Now Playing's maximise.
    /// </summary>
    public static readonly GlowSpec CaptionPressed = new(BassoonColors.White, 1.2, 0.58, 2);

    /// <summary>The strength a resting caption glyph casts with: its button is white at 70 %.</summary>
    public const double CaptionStrength = 0.7;

    /// <summary>The strength a hovered caption glyph casts with: it is opaque.</summary>
    public const double CaptionHoverStrength = 1;

    /// <summary>The back button's black glow on a dark page.</summary>
    public static readonly GlowSpec Back = new(BassoonColors.Black, 1.22, 0.80);

    /// <summary>The hovered back button on a dark page: its glow, drawn twice.</summary>
    public static readonly GlowSpec BackHover = Back with { Passes = 2 };

    /// <summary>Now Playing's back button: a wider, fainter glow than the dark pages' back.</summary>
    public static readonly GlowSpec NowPlayingBack = new(BassoonColors.Black, 1.33, 0.635);

    /// <summary>Now Playing's hovered back button: its glow, drawn twice.</summary>
    public static readonly GlowSpec NowPlayingBackHover = NowPlayingBack with { Passes = 2 };

    /// <summary>
    /// A held back button, on Now Playing and the dark pages: a white glow from the opaque ring
    /// and arrow, drawn twice, in place of the black one. Measured on Now Playing's back.
    /// </summary>
    public static readonly GlowSpec BackPressed = new(BassoonColors.White, 1.2, 0.58, 2);

    /// <summary>
    /// The strength a resting back ring casts with, fitted on its own rather than taken from the
    /// ring's colour: at rest the ring is part white while the arrow is opaque. A hovered ring is
    /// opaque and casts at full strength.
    /// </summary>
    public const double BackRingStrength = 0.7;

    // ── Now Playing bar ──────────────────────────────────────────────────────────────────────

    /// <summary>Full screen and close, hovered: a strong black glow.</summary>
    public static readonly GlowSpec BarHover = new(BassoonColors.Black, 1.33, 1.0);

    /// <summary>
    /// Close, held: a faint white glow from two rounded bars along the diagonals of the X, cast
    /// as one shape so their overlap is no brighter.
    /// </summary>
    public static readonly GlowSpec ClosePressed = new(BassoonColors.White, 0.36, 0.305);

    /// <summary>Length of each bar of the held close button's glow.</summary>
    public const double ClosePressLength = 16.22;

    /// <summary>Thickness of each bar of the held close button's glow.</summary>
    public const double ClosePressThickness = 4.77;

    /// <summary>Corner radius of each bar of the held close button's glow.</summary>
    public const double ClosePressRadius = 1.24;

    // ── Album heart ──────────────────────────────────────────────────────────────────────────

    /// <summary>The hovered album heart: a white glow from the ring, inside and outside it.</summary>
    public static readonly GlowSpec HeartHover = new(BassoonColors.White, 0.705, 0.715);

    /// <summary>The held album heart: a wider white glow, drawn twice.</summary>
    public static readonly GlowSpec HeartPressed = new(BassoonColors.White, 1.574, 0.676, 2);
}
