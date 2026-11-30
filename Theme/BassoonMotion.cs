using Microsoft.UI.Reactor.Animation;

namespace Bassoon;

/// <summary>
/// Motion tokens. Durations are milliseconds.
/// </summary>
/// <remarks>
/// The page-switch values come from 60-fps captures of the original. Nothing rotates or
/// scales on a switch. Each item slides in from the left with an exponential settle and fades
/// in, and every item has its own start time. <see cref="SwitchMotion"/> evaluates a
/// <see cref="Settle"/> or a <see cref="Fade"/> against the <see cref="MotionClock"/>, so a
/// switch renders the same live and in a stepped sequence capture.
/// </remarks>
internal static class BassoonMotion
{
    public static readonly Easing Linear = Easing.Linear;
    public static readonly Easing EaseOut = Easing.CubicBezier(0.25f, 0.1f, 0.25f, 1f);
    public static readonly Easing EaseInOut = Easing.CubicBezier(0.42f, 0f, 0.58f, 1f);

    /// <summary>The fade-in curve of a second-level pivot item (MUSIC, VIDEOS, …).</summary>
    public static readonly Bezier SecondLevelFadeCurve = new(0.231, 0.710, 0.368, 0.971);

    /// <summary>The fade-in curve of a view pivot item (ARTISTS, GENRES, …).</summary>
    public static readonly Bezier ViewFadeCurve = new(0.238, 0.689, 0.326, 0.986);

    /// <summary>
    /// An exponential approach to the resting value. The value holds at <see cref="From"/>
    /// until <see cref="StartMs"/>, then settles with time constant <see cref="TauMs"/>.
    /// Translations rest at 0 and opacities rest at 1.
    /// </summary>
    public readonly record struct Settle(double StartMs, float From, double TauMs)
    {
        public double DurationMs => 5 * TauMs;
        public double EndMs => StartMs + DurationMs;
    }

    /// <summary>
    /// A fade that holds until <see cref="StartMs"/>, then runs for <see cref="DurationMs"/>
    /// along <see cref="Curve"/>, or linearly without one.
    /// </summary>
    public readonly record struct Fade(double StartMs, double DurationMs, Bezier? Curve = null)
    {
        public double EndMs => StartMs + DurationMs;
    }

    // Page switch. Times are measured from the frame where the chrome changes mood; the
    // chrome and the top pivots switch colour in that one frame, with no motion.

    /// <summary>The background crossfades to the new page's mood.</summary>
    public static readonly Fade MoodWash = new(18, 200);

    /// <summary>The page being left fades out.</summary>
    public static readonly Fade OldContent = new(19, 103);

    // Back to Quickplay from Collection. The Collection page stays frozen under a fast dark wash
    // while the Quickplay glow and strip come in over it. Everything starts 30.6 ms after the
    // chrome turns dark, except the tile fades.

    /// <summary>The dark wash over the frozen Collection page, a fast ease-out.</summary>
    public static readonly Fade ReverseWash = new(30.6, 151, new Bezier(0.29, 1, 0.572, 1));

    /// <summary>The Quickplay glow fades in on its own curve.</summary>
    public static readonly Fade ReverseGlow = new(30.6, 217, new Bezier(0.018, 0.096, 0.238, 1));

    /// <summary>
    /// How the Quickplay strip enters. The whole strip slides in from <see cref="Distance"/> DIPs
    /// right of its rest along <see cref="Slide"/>. On top of that the grey headings (pins, new,
    /// history) rise from <see cref="RiseDistance"/> DIPs below theirs along <see cref="Rise"/>
    /// and fade in along <see cref="Headings"/>, and each tile of the new column fades in linearly
    /// over <see cref="TileFadeMs"/> from <see cref="TileStart"/>, in column order. The history
    /// column's tiles fade the same way when <see cref="HistoryFades"/> is set. Pinned tiles,
    /// the slots, the welcome block and all other copy only slide.
    /// </summary>
    public sealed record QuickplayEntrance(
        double Distance,
        Fade Slide,
        double RiseDistance,
        Fade Rise,
        Fade Headings,
        double LargeTileMs,
        double SmallTileMs,
        double SmallStepMs,
        double TileFadeMs,
        bool HistoryFades)
    {
        /// <summary>When tile <paramref name="index"/> of a column starts to fade in: the large tile first, then the small ones in column order.</summary>
        public double TileStart(int index) => index == 0 ? LargeTileMs : SmallTileMs + (SmallStepMs * (index - 1));

        /// <summary>The tile's fade.</summary>
        public Fade Tile(int index) => new(TileStart(index), TileFadeMs);

        /// <summary>When the last part has settled.</summary>
        public double EndMs => Math.Max(
            Math.Max(Slide.EndMs, TileStart(BassoonQuickplay.NewTiles.Length - 1) + TileFadeMs),
            Math.Max(Rise.EndMs, Headings.EndMs));
    }

    /// <summary>Quickplay entering from Collection.</summary>
    public static readonly QuickplayEntrance PivotIn = new(
        Distance: 397,
        Slide: new Fade(30.6, 228, new Bezier(0.486, 1, 0.616, 0.995)),
        RiseDistance: 38.9,
        Rise: new Fade(30.6, 1011, new Bezier(0.185, 0.926, 0.437, 0.977)),
        Headings: new Fade(30.6, 882, new Bezier(0.302, 1, 0.507, 0.936)),
        LargeTileMs: 10,
        SmallTileMs: 70,
        SmallStepMs: 30,
        TileFadeMs: 150,
        HistoryFades: true);

    /// <summary>The whole body of the new page slides in from the left…</summary>
    public static readonly Settle PaneSlide = new(18, -20f, 220);

    /// <summary>…and fades in, much faster than it slides.</summary>
    public static readonly Settle PaneFade = new(18, 0f, 60);

    /// <summary>Second-level item <paramref name="index"/> (MUSIC = 0) slides in.</summary>
    public static Settle SecondLevelSlide(int index) => new(18 + 122 * index, -11.6f, 182);

    /// <summary>Second-level item <paramref name="index"/> fades in from its slide start.</summary>
    public static Fade SecondLevelFade(int index) => new(18 + 122 * index, 1300, SecondLevelFadeCurve);

    /// <summary>The whole view pivot row slides in.</summary>
    public static readonly Settle ViewRowSlide = new(18, -34.4f, 195);

    /// <summary>View item <paramref name="index"/> (ARTISTS = 0) slides on top of the row.</summary>
    public static Settle ViewItemSlide(int index) => new(86 + 120 * index, -8f, 195);

    /// <summary>View item <paramref name="index"/> fades in.</summary>
    public static Fade ViewItemFade(int index) => new(100 + 100 * index, 1500, ViewFadeCurve);

    /// <summary>
    /// Album tile <paramref name="index"/>, in reading order, slides on top of its pane. The
    /// slide starts with the tile's fade, with no hold. Every tile follows the same curve, which
    /// passes −15 DIP at 268 + 19·index ms, so the first tiles appear further out and already
    /// moving.
    /// </summary>
    public static Settle TileSlide(int index) =>
        new(190 + 45 * index, (float)(-15 * Math.Exp((78 - 26 * index) / 220.0)), 220);

    /// <summary>Album tile <paramref name="index"/> fades in. It is invisible until its start.</summary>
    public static Settle TileFade(int index) => new(190 + 45 * index, 0f, 60);

    /// <summary>
    /// Tiles from this index on appear with their pane. The first nine fill the visible
    /// grid at the reference size; a few more cover larger windows.
    /// </summary>
    public const int TileEntranceLimit = 24;

    // Hover and press feedback
    public const int HoverMs = 120;
    public const int PressMs = 60;

    /// <summary>A pressed album tile's darken fades out over this time.</summary>
    public const int PressDarkenFadeMs = 120;

    /// <summary>The filtered panes refill this long after a selection (estimate).</summary>
    public const int PaneRefillMs = 200;

    // Tooltips: a 400 ms delay, then a short fade in. The real tip reads at 92-95 % contrast
    // by 600 ms and has settled by 1.8 s; the fade-out is not measured yet.
    public const int TooltipDelayMs = 400;
    public const int TooltipFadeInMs = 200;
    public const int TooltipFadeOutMs = 150;

    /// <summary>
    /// A press on the back button or a caption button fades its tooltip out linearly over this
    /// time, from mouse-down, and the tip stays away while the button is held.
    /// </summary>
    public const int TooltipPressFadeMs = 200;

    // Now Playing
    public const int IdleSeconds = 60;
    public const int MosaicFlipIntervalMs = 2200;
    public const int MosaicFlipMs = 650;
    public const int SlideshowHoldMs = 9000;
    public const int SlideshowFadeMs = 1800;
    public const float SlideshowZoom = 1.12f;

    // Toasts and small reveals
    public const int ToastMs = 250;
    public const int ToastHoldMs = 3000;

    // Playback. The bar title cycles through the song, the artist and the album, one stage
    // each. A change fades in fast at first, then linearly to its end, while the old text
    // fades out.
    public static readonly TimeSpan BarTitleStage = TimeSpan.FromSeconds(4);

    /// <summary>
    /// The title cycle starts at the track change, about this long before the song's own clock,
    /// so a reading pinned at a song position sits this far into the cycle.
    /// </summary>
    public static readonly TimeSpan BarTitleLead = TimeSpan.FromSeconds(0.65);
    private const double BarTitleFadeKnee = 0.25;
    private const double BarTitleFadeKneeOpacity = 0.656;
    private const double BarTitleFadeEnd = 0.51;

    /// <summary>The opacity of a new bar title <paramref name="seconds"/> into its fade.</summary>
    public static double BarTitleFade(double seconds) =>
        seconds <= 0 ? 0
        : seconds < BarTitleFadeKnee ? BarTitleFadeKneeOpacity * (seconds / BarTitleFadeKnee) * (seconds / BarTitleFadeKnee)
        : seconds < BarTitleFadeEnd ? BarTitleFadeKneeOpacity + ((1 - BarTitleFadeKneeOpacity) * (seconds - BarTitleFadeKnee) / (BarTitleFadeEnd - BarTitleFadeKnee))
        : 1;

    /// <summary>
    /// The corner equaliser holds each pose this long. Its clock counts play time, opening
    /// included, so it freezes on pause and carries on from the same pose.
    /// </summary>
    public static readonly TimeSpan EqualizerPose = TimeSpan.FromMilliseconds(125);

    /// <summary>
    /// A song still opening this long after the click that started it shows "Opening..." in
    /// place of its elapsed time. A song that opens sooner never shows it.
    /// </summary>
    public static readonly TimeSpan OpeningAfter = TimeSpan.FromMilliseconds(800);

    /// <summary>The bar redraws its moving parts this often while a song plays.</summary>
    public static readonly TimeSpan BarFrame = TimeSpan.FromMilliseconds(16);

    /// <summary>
    /// When the music pauses or stops, the bottom glow sinks in a straight line from where it
    /// was to silence over this long.
    /// </summary>
    public static readonly TimeSpan GlowDecay = TimeSpan.FromMilliseconds(200);

    /// <summary>How long a playback hint stays in the bar.</summary>
    public static readonly TimeSpan PlaybackHintDuration = TimeSpan.FromSeconds(8);

    /// <summary>Previous restarts the song once it has played this long; before that it goes back a song.</summary>
    public static readonly TimeSpan PreviousRestartsAfter = TimeSpan.FromSeconds(3);

    // Reduced motion: short fades only
    public const int ReducedMs = 150;

    public static Curve Hover => Curve.Ease(HoverMs, EaseOut);
    public static Curve Reduced => Curve.Ease(ReducedMs, EaseOut);

    public static TimeSpan Ms(int milliseconds) => TimeSpan.FromMilliseconds(milliseconds);
}
