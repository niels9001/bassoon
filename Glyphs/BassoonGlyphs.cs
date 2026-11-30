using Microsoft.UI.Xaml.Media;
using Windows.UI;
using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

/// <summary>Every glyph the sample draws. All of them are original vector geometry.</summary>
internal enum BassoonGlyph
{
    BackRing,
    BackArrow,

    /// <summary>Now Playing's Back ring, large and cut by the window's top edge.</summary>
    NowPlayingBackRing,
    NowPlayingBackArrow,

    /// <summary>Now Playing's bar: the queue toggle, full screen and close.</summary>
    QueueToggle,
    FullScreen,
    NowPlayingClose,
    CaptionMini,

    /// <summary>The mini player's front window on dark pages, a DIP taller.</summary>
    CaptionMiniTall,
    CaptionMiniBack,
    CaptionMinimize,
    CaptionMaximize,
    CaptionRestore,
    CaptionClose,
    Search,
    SearchFrame,
    ResizeGrip,
    Device,
    DiscOuter,
    DiscMiddle,
    DiscInner,
    PlaylistOutline,
    PlaylistFold,
    PlaylistLines,
    SkipRing,
    PlayRing,
    Previous,
    Next,
    Play,
    Pause,
    Repeat,
    Shuffle,
    HeaderHeart,
    RowHeart,
    BarHeart,
    AlbumHeart,
    AlbumHeartRing,
    AlbumHeartDisc,
    QueueHeart,
    QueueHeartRing,
    QueueHeartDisc,
    QueueBox,
    QueuePill,
    HeaderDevice,
    ScrollUp,
    ScrollDown,

    /// <summary>The SONGS table's sort arrow, pointing up: crisp rows 1, 3, 5 and 7 DIP wide.</summary>
    SortUp,
    TilePlay,
    Speaker,
    SpeakerWaves,

    /// <summary>Now Playing's volume slider: a speaker with two thin waves.</summary>
    VolumeSpeaker,
}

/// <summary>
/// The layers a glyph is drawn in, bottom to top. Straight strokes cover whole device pixels,
/// so each stroke weight gets its own layer and its own ink strength for the scale.
/// </summary>
internal enum GlyphLayer
{
    /// <summary>Page colour, hiding whatever a front window covers.</summary>
    Fill,

    /// <summary>Solid shapes and curves in the glyph's own colour.</summary>
    Shape,

    /// <summary>1 DIP straight strokes.</summary>
    Hair,

    /// <summary>2 DIP straight strokes, drawn last so they win where they meet a hairline.</summary>
    Bold,

    /// <summary>
    /// The pixels just inside a cut corner of a hairline frame, at part of the hairline's
    /// strength, so the cut reads as a small rounding.
    /// </summary>
    Corner,
}

/// <summary>
/// Path markup and sizes for <see cref="BassoonGlyph"/>. Each glyph is drawn in its own box, sized
/// to the pixels it covers at 100 %, so placing the box at the measured position reproduces it.
/// Markup is cached per DPI and offset, so a glyph's string only changes (and is only re-parsed
/// by the platform) when either does.
/// </summary>
internal static class BassoonGlyphs
{
    private static readonly GlyphLayer[] s_shape = [GlyphLayer.Shape];
    private static readonly GlyphLayer[] s_window = [GlyphLayer.Fill, GlyphLayer.Hair];
    private static readonly GlyphLayer[] s_titled = [GlyphLayer.Hair, GlyphLayer.Bold];
    private static readonly GlyphLayer[] s_bold = [GlyphLayer.Bold];
    private static readonly GlyphLayer[] s_cutFrame = [GlyphLayer.Fill, GlyphLayer.Hair, GlyphLayer.Corner];
    private static readonly string[] s_layerKeys = ["fill", "shape", "hair", "bold", "corner"];

    [ThreadStatic]
    private static Dictionary<(BassoonGlyph, GlyphLayer, double, double, double), string>? s_markup;

    [ThreadStatic]
    private static Dictionary<(BassoonGlyph, double, double, double), IReadOnlyList<GlowShape>>? s_glowFigures;

    /// <summary>The glyph's layout box, in DIPs.</summary>
    public static (double Width, double Height) Size(BassoonGlyph glyph) => glyph switch
    {
        BassoonGlyph.BackRing or BassoonGlyph.BackArrow => (BassoonMetrics.BackSize, BassoonMetrics.BackSize),
        BassoonGlyph.NowPlayingBackRing or BassoonGlyph.NowPlayingBackArrow => (BassoonNowPlaying.BackWidth, BassoonNowPlaying.BackHeight),
        BassoonGlyph.QueueToggle => (BassoonNowPlaying.QueueToggleWidth, BassoonNowPlaying.QueueToggleHeight),
        BassoonGlyph.FullScreen => (BassoonNowPlaying.FullScreenWidth, BassoonNowPlaying.FullScreenHeight),
        BassoonGlyph.NowPlayingClose => (BassoonNowPlaying.CloseBox, BassoonNowPlaying.CloseBox),
        BassoonGlyph.CaptionMini or BassoonGlyph.CaptionMiniBack => (9, 9),
        BassoonGlyph.CaptionMiniTall => (9, 10),
        BassoonGlyph.CaptionMinimize => (7, 2),
        BassoonGlyph.CaptionMaximize => (9, 8),
        BassoonGlyph.CaptionRestore => (9, 9),
        BassoonGlyph.CaptionClose => (9, 7),
        BassoonGlyph.Search => (BassoonMetrics.SearchGlyphSize, BassoonMetrics.SearchGlyphSize),
        BassoonGlyph.SearchFrame => (BassoonMetrics.SearchWidth, BassoonMetrics.SearchHeight),
        BassoonGlyph.ResizeGrip => (BassoonMetrics.GripBox, BassoonMetrics.GripBox),
        BassoonGlyph.Device => (BassoonMetrics.DeviceWidth, BassoonMetrics.DeviceHeight),
        BassoonGlyph.DiscOuter or BassoonGlyph.DiscMiddle or BassoonGlyph.DiscInner => (BassoonMetrics.DiscBox, BassoonMetrics.DiscBox),
        BassoonGlyph.PlaylistOutline or BassoonGlyph.PlaylistFold or BassoonGlyph.PlaylistLines => (BassoonMetrics.PlaylistWidth, BassoonMetrics.PlaylistHeight),
        BassoonGlyph.SkipRing or BassoonGlyph.Previous or BassoonGlyph.Next => (BassoonMetrics.SkipSize, BassoonMetrics.SkipSize),
        BassoonGlyph.PlayRing or BassoonGlyph.Play or BassoonGlyph.Pause => (BassoonMetrics.PlaySize, BassoonMetrics.PlaySize),
        BassoonGlyph.Repeat => (12, 12),
        BassoonGlyph.Shuffle => (13, 13),
        BassoonGlyph.HeaderHeart => (
            Math.Ceiling(BassoonMetrics.HeaderHeartInsetX + BassoonMetrics.HeaderHeartWidth),
            Math.Ceiling(BassoonMetrics.HeaderHeartInsetY + BassoonMetrics.HeaderHeartHeight)),
        BassoonGlyph.RowHeart => (12, 10),
        BassoonGlyph.BarHeart => (11, 10),
        BassoonGlyph.AlbumHeart => (BassoonNowPlaying.HeartBoxWidth, BassoonNowPlaying.HeartBoxHeight),
        BassoonGlyph.AlbumHeartRing or BassoonGlyph.AlbumHeartDisc => (BassoonNowPlaying.HeartRingSize, BassoonNowPlaying.HeartRingSize),
        BassoonGlyph.QueueHeartRing or BassoonGlyph.QueueHeartDisc => (BassoonNowPlaying.QueueHeartRingSize, BassoonNowPlaying.QueueHeartRingSize),
        BassoonGlyph.QueuePill => (BassoonNowPlaying.QueuePillWidth, BassoonNowPlaying.QueuePillHeight),
        BassoonGlyph.QueueBox => (
            BassoonNowPlaying.QueueWidth,
            Math.Ceiling(BassoonNowPlaying.QueueHeight + BassoonNowPlaying.QueuePointerDepth)),
        BassoonGlyph.QueueHeart => (
            Math.Ceiling(BassoonNowPlaying.QueueHeartWidth + BassoonNowPlaying.QueueHeartStroke),
            Math.Ceiling(BassoonNowPlaying.QueueHeartHeight + BassoonNowPlaying.QueueHeartStroke)),
        BassoonGlyph.HeaderDevice => (BassoonMetrics.HeaderDeviceWidth, BassoonMetrics.HeaderDeviceHeight),
        BassoonGlyph.ScrollUp or BassoonGlyph.ScrollDown => (BassoonMetrics.ScrollArrowWidth, BassoonMetrics.ScrollArrowHeight),
        BassoonGlyph.SortUp => (BassoonMetrics.SongsSortArrowWidth, BassoonMetrics.SongsSortArrowHeight),
        BassoonGlyph.TilePlay => (BassoonMetrics.TilePlaySize, BassoonMetrics.TilePlaySize),
        BassoonGlyph.Speaker => (11, 12),
        BassoonGlyph.SpeakerWaves => (14, 12),
        BassoonGlyph.VolumeSpeaker => (16, 16),
        _ => (16, 16),
    };

    /// <summary>The layers <paramref name="glyph"/> is drawn in, bottom to top.</summary>
    public static GlyphLayer[] Layers(BassoonGlyph glyph) => glyph switch
    {
        BassoonGlyph.CaptionMini or BassoonGlyph.CaptionMiniTall => s_window,
        BassoonGlyph.SearchFrame => s_cutFrame,
        BassoonGlyph.CaptionMiniBack or BassoonGlyph.CaptionMaximize or BassoonGlyph.CaptionRestore => s_titled,
        BassoonGlyph.CaptionMinimize => s_bold,
        _ => s_shape,
    };

    /// <summary>
    /// Markup for one layer of <paramref name="glyph"/>, drawn <paramref name="ox"/>,
    /// <paramref name="oy"/> DIPs inside its element: the fraction of its measured position
    /// that layout could not place on a whole device pixel.
    /// </summary>
    public static string Markup(BassoonGlyph glyph, PixelSnap px, GlyphLayer layer = GlyphLayer.Shape, double ox = 0, double oy = 0)
    {
        var cache = s_markup ??= [];
        var key = (glyph, layer, px.Scale, ox, oy);
        if (!cache.TryGetValue(key, out var markup))
        {
            var b = new GlyphBuilder(px, ox, oy) { FlattenCurves = Flattens(glyph) };
            Build(glyph, layer, b);
            markup = b.ToString();
            cache[key] = markup;
        }

        return markup;
    }

    /// <summary>
    /// The glyph's ink as closed polygons in element coordinates, one entry per layer, drawn
    /// <paramref name="ox"/>, <paramref name="oy"/> DIPs inside its element as
    /// <see cref="Markup"/> draws it, for a glow cast by the glyph's shape. Each entry carries
    /// the strength <see cref="Draw"/> inks that layer with, so a stroke widened to whole device
    /// pixels casts what its true width would. The layers filled with the page are left out:
    /// they hide what lies under the glyph but cast nothing.
    /// </summary>
    public static IReadOnlyList<GlowShape> GlowFigures(BassoonGlyph glyph, PixelSnap px, double ox = 0, double oy = 0)
    {
        var cache = s_glowFigures ??= [];
        var key = (glyph, px.Scale, ox, oy);
        if (!cache.TryGetValue(key, out var shapes))
        {
            var all = new List<GlowShape>();
            foreach (var layer in Layers(glyph))
            {
                var ink = layer switch
                {
                    GlyphLayer.Hair => px.StrokeInk(1),
                    GlyphLayer.Bold => px.StrokeInk(2),
                    GlyphLayer.Shape => 1.0,
                    _ => 0.0,
                };
                if (ink <= 0)
                {
                    continue;
                }

                var current = layer;
                all.Add(new GlowShape(GlyphBuilder.Record(px, ox, oy, b => Build(glyph, current, b)), ink));
            }

            shapes = all;
            cache[key] = shapes;
        }

        return shapes;
    }

    /// <summary>
    /// A sized, coloured single-layer glyph element. Decorative: the owning control carries the
    /// name. A glyph drawn at an offset gets a box that still holds all of its ink.
    /// </summary>
    public static PathElement Icon(BassoonGlyph glyph, PixelSnap px, Color color, double ox = 0, double oy = 0)
        => Icon(glyph, px, BassoonBrushes.Solid(color), ox, oy);

    /// <summary><see cref="Icon(BassoonGlyph, PixelSnap, Color, double, double)"/>, filled with <paramref name="brush"/>.</summary>
    public static PathElement Icon(BassoonGlyph glyph, PixelSnap px, Brush brush, double ox = 0, double oy = 0)
    {
        var (width, height) = ox == 0 && oy == 0 ? Size(glyph) : InkBox(glyph, px, ox, oy);
        return (Path2D() with { PathDataString = Markup(glyph, px, GlyphLayer.Shape, ox, oy), FillRule = FillRule.Nonzero })
            .Fill(brush)
            .Width(width)
            .Height(height)
            .IsHitTestVisible(false)
            .AccessibilityHidden();
    }

    /// <summary>
    /// <see cref="Icon"/> on a canvas at its exact page position, which may be fractional:
    /// layout puts the element on a whole device pixel and the glyph is drawn the remaining
    /// fraction inside it.
    /// </summary>
    public static Element At(BassoonGlyph glyph, PixelSnap px, double left, double top, Color color)
        => At(glyph, px, left, top, BassoonBrushes.Solid(color));

    /// <summary><see cref="At(BassoonGlyph, PixelSnap, double, double, Color)"/>, filled with <paramref name="brush"/>.</summary>
    public static Element At(BassoonGlyph glyph, PixelSnap px, double left, double top, Brush brush)
    {
        var (x, ox) = px.Split(left);
        var (y, oy) = px.Split(top);
        return Icon(glyph, px, brush, ox, oy).Canvas(x, y);
    }

    /// <summary>
    /// Small glyphs with curves are flattened finely, so their edges keep the coverage of the
    /// true curve. So are the transport rings: the renderer's own flattening lets the top of a
    /// ring sag by an eighth of a pixel.
    /// </summary>
    private static bool Flattens(BassoonGlyph glyph) => glyph is BassoonGlyph.BackRing or BassoonGlyph.NowPlayingBackRing
        or BassoonGlyph.HeaderDevice or BassoonGlyph.HeaderHeart or BassoonGlyph.QueueHeart
        or BassoonGlyph.AlbumHeartRing or BassoonGlyph.AlbumHeartDisc or BassoonGlyph.QueueHeartRing or BassoonGlyph.QueueHeartDisc
        or BassoonGlyph.Device or BassoonGlyph.DiscOuter or BassoonGlyph.DiscMiddle or BassoonGlyph.DiscInner
        or BassoonGlyph.PlaylistOutline or BassoonGlyph.Repeat or BassoonGlyph.Shuffle
        or BassoonGlyph.SkipRing or BassoonGlyph.PlayRing or BassoonGlyph.VolumeSpeaker;

    /// <summary>
    /// Any glyph, with each layer inked for the scale over <paramref name="page"/>: a 1 DIP
    /// stroke covers two device pixels at 150 %, so it draws them at three quarters of its
    /// colour's strength. High contrast keeps every stroke at full strength.
    /// <paramref name="fillColor"/> replaces the page in the layers that clear the glyph's
    /// inside, so a glow drawn under the glyph shows through them as it does around the glyph.
    /// Glyphs measured against exact area coverage are drawn by <see cref="ExactInk"/> instead,
    /// except in high contrast.
    /// </summary>
    public static Element Draw(
        BassoonGlyph glyph,
        PixelSnap px,
        Color color,
        Color page,
        double ox = 0,
        double oy = 0,
        bool highContrast = false,
        Color? fillColor = null)
    {
        if (!highContrast && ExactInk.Draws(glyph))
        {
            return ExactInk.Draw(glyph, px, color, ox, oy);
        }

        var layers = Layers(glyph);
        if (layers == s_shape)
        {
            return Icon(glyph, px, color, ox, oy);
        }

        var (width, height) = InkBox(glyph, px, ox, oy);
        var paths = new Element?[layers.Length];

        // Over a picture there is no page to ink toward, so a stroke's ink scales its alpha.
        var overPicture = page.A == 0;
        for (var i = 0; i < layers.Length; i++)
        {
            var layer = layers[i];
            var fill = layer switch
            {
                GlyphLayer.Fill => fillColor ?? page,
                GlyphLayer.Hair => Stroke(color, page, highContrast ? 1 : px.StrokeInk(1), overPicture),
                GlyphLayer.Bold => Stroke(color, page, highContrast ? 1 : px.StrokeInk(2), overPicture),
                GlyphLayer.Corner => Stroke(color, page, highContrast ? 0 : BassoonMetrics.CutCornerInk * px.StrokeInk(1), overPicture),
                _ => color,
            };
            paths[i] = (Path2D() with { PathDataString = Markup(glyph, px, layer, ox, oy), FillRule = FillRule.Nonzero })
                .Fill(BassoonBrushes.Solid(fill))
                .Width(width)
                .Height(height)
                .IsHitTestVisible(false)
                .AccessibilityHidden()
                .WithKey(s_layerKeys[(int)layer]);
        }

        return Grid([GridSize.Auto], [GridSize.Auto], paths)
            .Width(width)
            .Height(height)
            .IsHitTestVisible(false)
            .AccessibilityHidden();
    }

    private static Color Stroke(Color color, Color page, double strength, bool overPicture)
        => overPicture
            ? BassoonColors.WithAlpha(color, (byte)Math.Clamp(Math.Round(color.A * strength, MidpointRounding.AwayFromZero), 0, 255))
            : BassoonColors.Ink(color, page, strength);

    /// <summary>
    /// A filled rectangle at its exact page position, which may be fractional. Layout puts the
    /// element on a whole device pixel and the path carries the rest, so the edges are left to
    /// anti-aliasing instead of being snapped. Decorative and not hit-testable.
    /// </summary>
    public static Element ExactRect(PixelSnap px, double left, double top, double width, double height, Color color)
    {
        var (x, ox) = px.Split(left);
        var (y, oy) = px.Split(top);
        var markup = new GlyphBuilder(px, ox, oy).ExactRect(0, 0, width, height).ToString();
        return (Path2D() with { PathDataString = markup, FillRule = FillRule.Nonzero })
            .Fill(BassoonBrushes.Solid(color))
            .Width(Math.Ceiling(((width + ox) * px.Scale) + 1) / px.Scale)
            .Height(Math.Ceiling(((height + oy) * px.Scale) + 1) / px.Scale)
            .IsHitTestVisible(false)
            .AccessibilityHidden()
            .Canvas(x, y);
    }

    /// <summary>
    /// Equaliser bars standing on a shared baseline: bar n is <paramref name="heights"/>[n] tall,
    /// with its left edge at <paramref name="left"/> plus n bar pitches. Placed exactly like
    /// <see cref="ExactRect"/>, so fractional positions stay anti-aliased.
    /// </summary>
    public static Element Bars(PixelSnap px, double left, double bottom, IReadOnlyList<double> heights, Color color)
    {
        var tallest = heights.Max();
        var width = ((heights.Count - 1) * BassoonMetrics.EqualizerBarPitch) + BassoonMetrics.EqualizerBarWidth;
        var (x, ox) = px.Split(left);
        var (y, oy) = px.Split(bottom - tallest);
        var builder = new GlyphBuilder(px, ox, oy);
        for (var n = 0; n < heights.Count; n++)
        {
            if (heights[n] > 0)
            {
                builder.ExactRect(n * BassoonMetrics.EqualizerBarPitch, tallest - heights[n], BassoonMetrics.EqualizerBarWidth, heights[n]);
            }
        }

        return (Path2D() with { PathDataString = builder.ToString(), FillRule = FillRule.Nonzero })
            .Fill(BassoonBrushes.Solid(color))
            .Width(Math.Ceiling(((width + ox) * px.Scale) + 1) / px.Scale)
            .Height(Math.Ceiling(((tallest + oy) * px.Scale) + 1) / px.Scale)
            .IsHitTestVisible(false)
            .AccessibilityHidden()
            .Canvas(x, y);
    }

    /// <summary>
    /// The glyph's box grown by its offset and rounded up to whole device pixels, with one pixel
    /// to spare: a stroke placed by its centre can end a fraction of a pixel past the design box,
    /// and a snapped edge can end up to half a pixel past it. A shape clips to its box, so a
    /// glyph placed on a canvas can take this box instead of its design size.
    /// </summary>
    public static (double Width, double Height) InkBox(BassoonGlyph glyph, PixelSnap px, double ox, double oy)
    {
        var (width, height) = Size(glyph);
        return (Math.Ceiling(((width + ox) * px.Scale) + 1) / px.Scale, Math.Ceiling(((height + oy) * px.Scale) + 1) / px.Scale);
    }

    private static void Build(BassoonGlyph glyph, GlyphLayer layer, GlyphBuilder b)
    {
        switch (glyph)
        {
            case BassoonGlyph.BackRing:
            {
                var c = BassoonMetrics.BackSize / 2;
                b.Ring(c, c, BassoonMetrics.BackRingOuter, BassoonMetrics.BackRingOuter - BassoonMetrics.BackRingInner);
                break;
            }

            // Not snapped: the 1.5 DIP shaft shares two pixel rows, which is what makes it read
            // lighter than the arms.
            case BassoonGlyph.BackArrow:
                b.Polygon(BassoonMetrics.BackArrowOutline);
                break;

            case BassoonGlyph.NowPlayingBackRing:
                b.Ring(BassoonNowPlaying.BackRingCentreX, BassoonNowPlaying.BackRingCentreY,
                    BassoonNowPlaying.BackRingOuter, BassoonNowPlaying.BackRingStroke);
                break;

            case BassoonGlyph.NowPlayingBackArrow:
                b.Polygon(BassoonNowPlaying.BackArrowOutline);
                break;

            // The bullets start on a fraction and the lines end on one; both are left to
            // anti-aliasing, as measured. The rows are whole.
            case BassoonGlyph.QueueToggle:
                for (var row = 0; row < BassoonNowPlaying.QueueToggleLineEnds.Length; row++)
                {
                    var y = row * BassoonNowPlaying.QueueToggleRowPitch;
                    var lineLeft = BassoonNowPlaying.QueueToggleBullet + BassoonNowPlaying.QueueToggleLineGap;
                    b.ExactRect(0, y, BassoonNowPlaying.QueueToggleBullet, BassoonNowPlaying.QueueToggleRowHeight);
                    b.ExactRect(lineLeft, y, BassoonNowPlaying.QueueToggleLineEnds[row] - lineLeft, BassoonNowPlaying.QueueToggleRowHeight);
                }

                break;

            case BassoonGlyph.FullScreen:
            {
                const double w = BassoonNowPlaying.FullScreenWidth;
                const double h = BassoonNowPlaying.FullScreenHeight;
                const double arm = BassoonNowPlaying.FullScreenArm;
                const double inset = BassoonNowPlaying.FullScreenInset;
                b.Rect(0, 0, arm, 1).Rect(0, 1, 1, arm - 1);
                b.Rect(w - arm, 0, arm, 1).Rect(w - 1, 1, 1, arm - 1);
                b.Rect(0, h - 1, arm, 1).Rect(0, h - arm, 1, arm - 1);
                b.Rect(w - arm, h - 1, arm, 1).Rect(w - 1, h - arm, 1, arm - 1);
                b.Rect(inset, inset, w - (2 * inset), 1).Rect(inset, h - inset - 1, w - (2 * inset), 1);
                b.Rect(inset, inset + 1, 1, h - (2 * inset) - 2).Rect(w - inset - 1, inset + 1, 1, h - (2 * inset) - 2);
                break;
            }

            case BassoonGlyph.NowPlayingClose:
            {
                const double c = BassoonNowPlaying.CloseBox / 2;
                const double r = BassoonNowPlaying.CloseReach;
                FlatBar(b, c - r, c - r, c + r, c + r, BassoonNowPlaying.CloseStroke);
                FlatBar(b, c + r, c - r, c - r, c + r, BassoonNowPlaying.CloseStroke);
                break;
            }

            case BassoonGlyph.CaptionMini:
                MiniFront(b, layer, 8.5);
                break;

            case BassoonGlyph.CaptionMiniTall:
                MiniFront(b, layer, 9.5);
                break;

            case BassoonGlyph.CaptionMiniBack:
                MiniBack(b, layer);
                break;

            case BassoonGlyph.CaptionMinimize:
                b.HStroke(0, 7, 1, 2);
                break;

            case BassoonGlyph.CaptionMaximize:
                Window(b, layer, 0.5, 1, 8.5, 7.5);
                break;

            case BassoonGlyph.CaptionRestore:
                Restore(b, layer);
                break;

            case BassoonGlyph.CaptionClose:
                CloseCross(b);
                break;

            case BassoonGlyph.Search:
                // A lens up and to the right, its handle running down to the left.
                b.Ring(10.87, 7.13, 5.75, 2);
                b.Bar(6.98, 11.02, 2.67, 15.33, 3);
                break;

            case BassoonGlyph.SearchFrame:
                CutFrame(b, layer, BassoonMetrics.SearchWidth, BassoonMetrics.SearchHeight);
                break;

            case BassoonGlyph.ResizeGrip:
                // Six plus signs in a 3-2-1 triangle against the bottom-right corner. The two
                // bars of each plus overlap in its centre square, which nonzero fills once.
                foreach (var (fromRight, fromBottom) in BassoonMetrics.GripPluses)
                {
                    var x = BassoonMetrics.GripBox - fromRight;
                    var y = BassoonMetrics.GripBox - fromBottom;
                    b.Rect(x - 1, y, 3, 1);
                    b.Rect(x, y - 1, 1, 3);
                }

                break;

            case BassoonGlyph.Device:
            {
                // A rounded frame with a dock line near its foot: three runs, the middle one a
                // row lower. The runs reach in from the frame's inner edges.
                const double left = BassoonMetrics.DeviceLeft;
                const double top = BassoonMetrics.DeviceTopFromBottom;
                const double y = top - BassoonMetrics.DeviceDockTopFromBottom + 0.5;
                const double middleY = top - BassoonMetrics.DeviceDockMiddleTopFromBottom + 0.5;
                b.RoundFrame(0, 0, BassoonMetrics.DeviceWidth, BassoonMetrics.DeviceHeight, BassoonMetrics.DeviceCornerRadius, 1);
                b.HStroke(BassoonMetrics.DeviceDockLeft - left, BassoonMetrics.DeviceDockMiddleLeft - left, y, 1);
                b.HStroke(BassoonMetrics.DeviceDockMiddleLeft - left, BassoonMetrics.DeviceDockMiddleRight - left, middleY, 1);
                b.HStroke(BassoonMetrics.DeviceDockMiddleRight - left, BassoonMetrics.DeviceDockRight - left, y, 1);
                break;
            }

            case BassoonGlyph.DiscOuter:
            case BassoonGlyph.DiscMiddle:
            case BassoonGlyph.DiscInner:
            {
                // Three rings on one centre, each its own glyph so each takes its own grey. The
                // radii run to the middle of a 1 DIP stroke.
                const double c = BassoonMetrics.DiscBox / 2;
                var r = glyph switch
                {
                    BassoonGlyph.DiscOuter => BassoonMetrics.DiscOuterRadius,
                    BassoonGlyph.DiscMiddle => BassoonMetrics.DiscMiddleRadius,
                    _ => BassoonMetrics.DiscInnerRadius,
                };
                b.Ring(c, c, r + 0.5, 1);
                break;
            }

            case BassoonGlyph.PlaylistOutline:
                PlaylistOutline(b);
                break;

            case BassoonGlyph.PlaylistFold:
            {
                // The folded-over corner: a run down from the cut's top end and a run in to its
                // bottom end. Both ends overlap the outline, which is its own layer.
                const double x = BassoonMetrics.PlaylistWidth - 0.5 - BassoonMetrics.PlaylistFold;
                const double y = 0.5 + BassoonMetrics.PlaylistFold;
                b.VStroke(x, 0, y + 0.5, 1);
                b.HStroke(x - 0.5, BassoonMetrics.PlaylistWidth, y, 1);
                break;
            }

            case BassoonGlyph.PlaylistLines:
            {
                // Three list lines, each with a bullet, measured from the page's corner.
                const double left = BassoonMetrics.PlaylistLeft;
                const double top = BassoonMetrics.PlaylistTopFromBottom;
                for (var i = 0; i < BassoonMetrics.PlaylistLineRights.Length; i++)
                {
                    var y = top - BassoonMetrics.PlaylistLineTopsFromBottom[i];
                    var right = BassoonMetrics.PlaylistLineRights[i];
                    b.Rect(BassoonMetrics.PlaylistBulletLeft - left, y, BassoonMetrics.PlaylistBulletWidth, BassoonMetrics.PlaylistLineHeight);
                    b.Rect(BassoonMetrics.PlaylistLineLeft - left, y, right - BassoonMetrics.PlaylistLineLeft, BassoonMetrics.PlaylistLineHeight);
                }

                break;
            }

            case BassoonGlyph.SkipRing:
            {
                var r = BassoonMetrics.SkipSize / 2;
                b.Ring(r, r, r, BassoonMetrics.SkipRingStroke);
                break;
            }

            case BassoonGlyph.PlayRing:
            {
                var r = BassoonMetrics.PlaySize / 2;
                b.Ring(r, r, r, BassoonMetrics.PlayRingStroke);
                break;
            }

            case BassoonGlyph.Previous:
            case BassoonGlyph.Next:
            {
                // Two solid triangles, tip to base. Previous is the mirror of next about the
                // ring's centre. Their edges are left to anti-aliasing, like the rings.
                var c = BassoonMetrics.SkipSize / 2;
                var top = c + BassoonMetrics.SkipGlyphCentreY - (BassoonMetrics.SkipTriangleHeight / 2);
                var bottom = top + BassoonMetrics.SkipTriangleHeight;
                var mid = (top + bottom) / 2;
                var sign = glyph == BassoonGlyph.Next ? 1 : -1;
                for (var n = 0; n < 2; n++)
                {
                    var (baseX, tipX) = n == 0
                        ? (BassoonMetrics.SkipBaseA, BassoonMetrics.SkipTipA)
                        : (BassoonMetrics.SkipBaseB, BassoonMetrics.SkipTipB);
                    b.Polygon((c + (sign * baseX), top), (c + (sign * tipX), mid), (c + (sign * baseX), bottom));
                }

                break;
            }

            case BassoonGlyph.Play:
            {
                var c = BassoonMetrics.PlaySize / 2;
                var half = BassoonMetrics.PlayTriangleHalfHeight;
                b.Polygon(
                    (c + BassoonMetrics.PlayTriangleLeft, c - half),
                    (c + BassoonMetrics.PlayTriangleRight, c),
                    (c + BassoonMetrics.PlayTriangleLeft, c + half));
                break;
            }

            case BassoonGlyph.Pause:
            {
                // Unsnapped: the bars' measured edges fall inside pixels, which is what keeps
                // them from reading heavier than the rings.
                var c = BassoonMetrics.PlaySize / 2;
                var top = c + BassoonMetrics.PauseBarTop;
                var bottom = top + BassoonMetrics.PauseBarHeight;
                for (var n = 0; n < 2; n++)
                {
                    var left = c + BassoonMetrics.PauseBarLeft + (n * BassoonMetrics.PauseBarPitch);
                    var right = left + BassoonMetrics.PauseBarWidth;
                    b.Polygon((left, top), (right, top), (right, bottom), (left, bottom));
                }

                break;
            }

            case BassoonGlyph.Repeat:
            {
                // An open ring with an arrowhead at the start of its arc, left to anti-aliasing.
                const double cx = BassoonMetrics.RepeatBoxFromRight - BassoonMetrics.RepeatCentreFromRight;
                const double cy = BassoonMetrics.RepeatBoxFromBottom - BassoonMetrics.RepeatCentreFromBottom;
                const double half = BassoonMetrics.RepeatStroke / 2;
                const double start = BassoonMetrics.RepeatArcStart;
                var head = BassoonMetrics.RepeatHead;
                b.ArcBand(cx, cy, BassoonMetrics.RepeatRadius - half, BassoonMetrics.RepeatRadius + half, start, start + BassoonMetrics.RepeatArcSweep);
                b.Polygon((cx + head[0].X, cy + head[0].Y), (cx + head[1].X, cy + head[1].Y), (cx + head[2].X, cy + head[2].Y));
                break;
            }

            case BassoonGlyph.Shuffle:
            {
                // Two arrows that cross and both point up, mirror images about the box's middle,
                // with round caps and joins, left to anti-aliasing.
                const double axis = BassoonMetrics.ShuffleBoxFromRight - BassoonMetrics.ShuffleAxisFromRight;
                const double foot = BassoonMetrics.ShuffleBoxFromBottom;
                var shaft = BassoonMetrics.ShuffleShaft;
                var head = BassoonMetrics.ShuffleHead;
                foreach (var side in (ReadOnlySpan<double>)[1, -1])
                {
                    b.RoundPolyline(
                        BassoonMetrics.ShuffleStroke,
                        (axis + (side * shaft[0].X), foot + shaft[0].Y),
                        (axis + (side * shaft[1].X), foot + shaft[1].Y),
                        (axis + (side * shaft[2].X), foot + shaft[2].Y));
                    b.Polygon(
                        (axis + (side * head[0].X), foot + head[0].Y),
                        (axis + (side * head[1].X), foot + head[1].Y),
                        (axis + (side * head[2].X), foot + head[2].Y));
                }

                break;
            }

            case BassoonGlyph.HeaderHeart:
                // The header's heart is filled, with fuller, narrower lobes, a shallower dip and
                // lower sides than the row and bar hearts. It sits a fraction of a DIP inside its
                // element, and its curves are flattened finely so the small lobes keep the edge
                // coverage of the true curve.
                Heart(
                    b,
                    BassoonMetrics.HeaderHeartInsetX,
                    BassoonMetrics.HeaderHeartInsetY,
                    BassoonMetrics.HeaderHeartWidth,
                    BassoonMetrics.HeaderHeartHeight,
                    side: 0.75,
                    shoulder: 0.3,
                    notch: 0.46,
                    dip: 0.13,
                    lobe: 0.2);
                break;

            case BassoonGlyph.RowHeart:
                // A 1 DIP outline, inset by half its width to stay inside the box.
                b.ClosedStroke(1, h => Heart(h, 0.5, 0.5, 11, 9));
                break;

            case BassoonGlyph.BarHeart:
                // An outline like the row heart's, inset by half its width.
                b.ClosedStroke(1, h => Heart(h, 0.5, 0.5, BassoonMetrics.BarHeartWidth, BassoonMetrics.BarHeartHeight));
                break;

            case BassoonGlyph.AlbumHeart:
                // Now Playing's heart is an outline cut from two straight-edged figures: the inner
                // one winds the other way, so it is a hole.
                b.Polygon(Offset(BassoonNowPlaying.HeartOutline, BassoonNowPlaying.HeartReachLeft, BassoonNowPlaying.HeartReachUp));
                b.Polygon(hole: true, Offset(BassoonNowPlaying.HeartHole, BassoonNowPlaying.HeartReachLeft, BassoonNowPlaying.HeartReachUp));
                break;

            case BassoonGlyph.QueueHeart:
            {
                const double half = BassoonNowPlaying.QueueHeartStroke / 2;
                b.ClosedStroke(
                    BassoonNowPlaying.QueueHeartStroke,
                    h => Heart(h, half, half, BassoonNowPlaying.QueueHeartWidth, BassoonNowPlaying.QueueHeartHeight));
                break;
            }

            case BassoonGlyph.AlbumHeartRing:
                RoundButton(b, BassoonNowPlaying.HeartRingSize, BassoonNowPlaying.HeartRingStroke, ring: true);
                break;

            case BassoonGlyph.AlbumHeartDisc:
                RoundButton(b, BassoonNowPlaying.HeartRingSize, BassoonNowPlaying.HeartRingStroke, ring: false);
                break;

            case BassoonGlyph.QueueHeartRing:
                RoundButton(b, BassoonNowPlaying.QueueHeartRingSize, BassoonNowPlaying.QueueHeartRingStroke, ring: true);
                break;

            case BassoonGlyph.QueueHeartDisc:
                RoundButton(b, BassoonNowPlaying.QueueHeartRingSize, BassoonNowPlaying.QueueHeartRingStroke, ring: false);
                break;

            case BassoonGlyph.QueuePill:
                b.ExactRoundRect(0, 0, BassoonNowPlaying.QueuePillWidth, BassoonNowPlaying.QueuePillHeight, BassoonNowPlaying.QueuePillRadius);
                break;

            case BassoonGlyph.QueueBox:
            {
                // The box and the pointer under it are one figure, so their shared edge has no seam.
                const double w = BassoonNowPlaying.QueueWidth;
                const double h = BassoonNowPlaying.QueueHeight;
                const double c = BassoonNowPlaying.QueuePointerCentre;
                const double half = BassoonNowPlaying.QueuePointerHalfWidth;
                b.Polygon(
                    (0, 0), (w, 0), (w, h), (c + half, h), (c, h + BassoonNowPlaying.QueuePointerDepth), (c - half, h), (0, h));
                break;
            }

            case BassoonGlyph.HeaderDevice:
                HeaderDevice(b);
                break;

            // Three crisp 1-DIP rows, 1, 3 and 5 wide.
            case BassoonGlyph.ScrollUp:
                b.Rect(2, 0, 1, 1).Rect(1, 1, 3, 1).Rect(0, 2, 5, 1);
                break;

            case BassoonGlyph.ScrollDown:
                b.Rect(0, 0, 5, 1).Rect(1, 1, 3, 1).Rect(2, 2, 1, 1);
                break;

            case BassoonGlyph.SortUp:
                b.Rect(3, 0, 1, 1).Rect(2, 1, 3, 1).Rect(1, 2, 5, 1).Rect(0, 3, 7, 1);
                break;

            case BassoonGlyph.TilePlay:
            {
                var cx = BassoonMetrics.TilePlayCentreX;
                var cy = BassoonMetrics.TilePlayCentreY;
                var half = BassoonMetrics.TilePlayTriangleHeight / 2;
                var left = cx - BassoonMetrics.TilePlayTriangleLeft;
                b.Ring(cx, cy, BassoonMetrics.TilePlayRadius, 1);
                b.Polygon((left, cy - half), (cx + BassoonMetrics.TilePlayTriangleRight, cy), (left, cy + half));
                break;
            }

            case BassoonGlyph.Speaker:
            case BassoonGlyph.SpeakerWaves:
                b.Rect(0, 4, 3, 4);
                b.Polygon((2.5, 4), (7, 0.5), (7, 11.5), (2.5, 8));
                b.ArcBand(7, 6, 2.25, 3.5, -50, 50);
                if (glyph == BassoonGlyph.SpeakerWaves)
                {
                    b.ArcBand(7, 6, 4.75, 6, -50, 50);
                }

                break;

            case BassoonGlyph.VolumeSpeaker:
                // The cone, then two 1-DIP waves about its mouth with flat ends.
                b.Polygon((0, 5), (3.5, 5), (6.83, 1.67), (6.83, 14.33), (3.5, 11), (0, 11));
                b.ArcBand(6.83, 8, 4.0, 5.0, -52, 52);
                b.ArcBand(6.83, 8, 7.05, 8.05, -52, 52);
                break;
        }
    }

    /// <summary>
    /// The close cross: two arms, each 2 DIPs wide on every row and stepping one DIP per row.
    /// At 100 % that is whole pixels. At other scales the arms are 45° bands through the same
    /// row centres, left unsnapped and anti-aliased, as the original draws them.
    /// </summary>
    private static void CloseCross(GlyphBuilder b)
    {
        if (b.Px.Scale == 1.0)
        {
            for (var row = 0; row < 7; row++)
            {
                b.Rect(row + 0.5, row, 2, 1);
                b.Rect(6.5 - row, row, 2, 1);
            }

            return;
        }

        b.Polygon((0, 0), (2, 0), (9, 7), (7, 7));
        b.Polygon((7, 0), (9, 0), (2, 7), (0, 7));
    }

    /// <summary>
    /// A window outline: a 2 DIP title bar over 1 DIP sides and bottom. Each argument is the
    /// centre line of that stroke, so the outline lands where the strokes would at 100 %.
    /// </summary>
    private static void Window(GlyphBuilder b, GlyphLayer layer, double leftCentre, double titleCentre, double rightCentre, double bottomCentre)
    {
        var left = b.StartX(leftCentre, 1);
        var right = b.EndX(rightCentre, 1);
        if (layer == GlyphLayer.Bold)
        {
            b.HStroke(left, right, titleCentre, 2);
            return;
        }

        var top = b.EndY(titleCentre, 2);
        var bottom = b.StartY(bottomCentre, 1);
        b.VStroke(leftCentre, top, bottom, 1);
        b.VStroke(rightCentre, top, bottom, 1);
        b.HStroke(left, right, bottomCentre, 1);
    }

    /// <summary>
    /// Restore: a 7 x 7 front window with 2 DIP sides and a 1 DIP square in the middle of its
    /// opening, over a 7 x 7 back window outlined at 1 DIP, two DIPs up and to the right. Only
    /// the back window's top, its right side, the bottom's last two DIPs and a DIP of its left
    /// side show past the front one. Each piece ends where its neighbour starts, so they meet
    /// without a gap or an overlap at every scale.
    /// </summary>
    private static void Restore(GlyphBuilder b, GlyphLayer layer)
    {
        var frontLeft = b.StartX(1, 2);
        var frontRight = b.EndX(6, 2);
        var frontTop = b.StartY(3, 2);
        if (layer == GlyphLayer.Bold)
        {
            var openingTop = b.EndY(3, 2);
            var openingBottom = b.StartY(8, 2);
            b.HStroke(frontLeft, frontRight, 3, 2);
            b.HStroke(frontLeft, frontRight, 8, 2);
            b.VStroke(1, openingTop, openingBottom, 2);
            b.VStroke(6, openingTop, openingBottom, 2);
            return;
        }

        var backTop = b.EndY(0.5, 1);
        b.HStroke(b.StartX(2.5, 1), b.EndX(8.5, 1), 0.5, 1);
        b.VStroke(2.5, backTop, frontTop, 1);
        b.VStroke(8.5, backTop, b.EndY(6.5, 1), 1);
        b.HStroke(frontRight, b.StartX(8.5, 1), 6.5, 1);
        b.HStroke(b.StartX(3.5, 1), b.EndX(3.5, 1), 5.5, 1);
    }

    /// <summary>
    /// The mini player's back window: 8 x 7 with a 2 DIP title bar and 1 DIP sides and bottom.
    /// Only what lies outside the front window is drawn.
    /// </summary>
    private static void MiniBack(GlyphBuilder b, GlyphLayer layer)
    {
        if (layer == GlyphLayer.Bold)
        {
            b.HStroke(0, 8, 1, 2);
            return;
        }

        var top = b.EndY(1, 2);
        b.VStroke(0.5, top, b.EndY(6.5, 1), 1);
        b.VStroke(7.5, top, b.StartY(3.5, 1), 1);
        b.HStroke(0, b.StartX(4.5, 1), 6.5, 1);
    }

    /// <summary>
    /// The mini player's front window: a 5 DIP wide outline with no title bar, filled with the
    /// page. Its bottom stroke is centred on <paramref name="bottomCentre"/>: 6 DIP tall on
    /// white pages, 7 on dark ones.
    /// </summary>
    private static void MiniFront(GlyphBuilder b, GlyphLayer layer, double bottomCentre)
    {
        var left = b.StartX(4.5, 1);
        var right = b.EndX(8.5, 1);
        var top = b.StartY(3.5, 1);
        var bottom = b.EndY(bottomCentre, 1);
        if (layer == GlyphLayer.Fill)
        {
            b.Box(left, top, right, bottom);
            return;
        }

        b.VStroke(4.5, top, bottom, 1);
        b.VStroke(8.5, top, bottom, 1);
        b.HStroke(left, right, 3.5, 1);
        b.HStroke(left, right, bottomCentre, 1);
    }

    /// <summary>
    /// A 1 DIP frame filling a <paramref name="w"/> x <paramref name="h"/> box, filled with the
    /// page, whose four corners are cut by one stroke. Only the two pixels diagonally inside the
    /// right-hand cuts are shaded, as the <see cref="GlyphLayer.Corner"/> layer; the left ones
    /// stay the fill colour.
    /// </summary>
    private static void CutFrame(GlyphBuilder b, GlyphLayer layer, double w, double h)
    {
        var innerLeft = b.EndX(0.5, 1);
        var innerRight = b.StartX(w - 0.5, 1);
        var innerTop = b.EndY(0.5, 1);
        var innerBottom = b.StartY(h - 0.5, 1);
        switch (layer)
        {
            case GlyphLayer.Fill:
                b.Box(b.StartX(0.5, 1), b.StartY(0.5, 1), b.EndX(w - 0.5, 1), b.EndY(h - 0.5, 1));
                break;

            case GlyphLayer.Hair:
                b.HStroke(innerLeft, innerRight, 0.5, 1);
                b.HStroke(innerLeft, innerRight, h - 0.5, 1);
                b.VStroke(0.5, innerTop, innerBottom, 1);
                b.VStroke(w - 0.5, innerTop, innerBottom, 1);
                break;

            case GlyphLayer.Corner:
                var s = b.Px.StrokeWidth(1);
                b.ExactRect(innerRight - s, innerTop, s, s);
                b.ExactRect(innerRight - s, innerBottom - s, s, s);
                break;
        }
    }

    /// <summary>
    /// A bar of the given thickness along a segment, ending flat at both end points, unlike
    /// <see cref="GlyphBuilder.Bar"/>'s square ends. Bars cross without a gap: every bar winds
    /// the same way, so the Nonzero rule merges them.
    /// </summary>
    private static void FlatBar(GlyphBuilder b, double x1, double y1, double x2, double y2, double thickness)
    {
        var dx = x2 - x1;
        var dy = y2 - y1;
        var length = Math.Sqrt((dx * dx) + (dy * dy));
        if (length == 0)
        {
            return;
        }

        var nx = -dy / length * thickness / 2;
        var ny = dx / length * thickness / 2;
        b.Polygon((x1 + nx, y1 + ny), (x2 + nx, y2 + ny), (x2 - nx, y2 - ny), (x1 - nx, y1 - ny));
    }

    /// <summary>
    /// A round button <paramref name="size"/> across, drawn like a shape element: the stroke
    /// sits inside the bounds and the fill reaches the stroke's centre line, so the inner half of
    /// the stroke is drawn over the fill.
    /// </summary>
    private static void RoundButton(GlyphBuilder b, double size, double stroke, bool ring)
    {
        var r = size / 2;
        if (ring)
        {
            b.Ring(r, r, r, stroke);
        }
        else
        {
            b.Circle(r, r, r - (stroke / 2));
        }
    }

    /// <summary><paramref name="points"/> moved by (<paramref name="dx"/>, <paramref name="dy"/>).</summary>
    private static (double X, double Y)[] Offset((double X, double Y)[] points, double dx, double dy)
    {
        var moved = new (double X, double Y)[points.Length];
        for (var i = 0; i < points.Length; i++)
        {
            moved[i] = (points[i].X + dx, points[i].Y + dy);
        }

        return moved;
    }

    /// <summary>
    /// A heart filling the box, drawn clockwise from its bottom point. <paramref name="side"/> is
    /// how far down the sides' control points sit, <paramref name="shoulder"/> the height of the
    /// widest point, <paramref name="notch"/> the lobes' inner control points either side of
    /// the dip, <paramref name="dip"/> how deep the dip between the lobes reaches and
    /// <paramref name="lobe"/> where each lobe's top sits across, all as fractions of the box.
    /// </summary>
    private static void Heart(
        GlyphBuilder b,
        double x,
        double y,
        double w,
        double h,
        double side = 0.62,
        double shoulder = 0.3,
        double notch = 0.39,
        double dip = 0.17,
        double lobe = 0.27)
    {
        double X(double u) => x + (u * w);
        double Y(double v) => y + (v * h);

        b.Move(X(0.5), Y(1));
        b.Cubic(X(0.5), Y(1), X(0), Y(side), X(0), Y(shoulder));
        b.Cubic(X(0), Y(0.12), X(0.12), Y(0), X(lobe), Y(0));
        b.Cubic(X(notch), Y(0), X(0.47), Y(0.08), X(0.5), Y(dip));
        b.Cubic(X(0.53), Y(0.08), X(1 - notch), Y(0), X(1 - lobe), Y(0));
        b.Cubic(X(0.88), Y(0), X(1), Y(0.12), X(1), Y(shoulder));
        b.Cubic(X(1), Y(side), X(0.5), Y(1), X(0.5), Y(1));
        b.Close();
    }

    /// <summary>
    /// The playlist page's 1 DIP outline: a rectangle with rounded corners whose top-right corner
    /// is cut off at 45°. It is one figure with mitred joins at the cut, the inner edge cut out
    /// as a hole. The straight runs cover whole device pixels; the corners and the cut are left
    /// to anti-aliasing.
    /// </summary>
    private static void PlaylistOutline(GlyphBuilder b)
    {
        const double radius = BassoonMetrics.PlaylistCornerRadius;
        const double right = BassoonMetrics.PlaylistWidth - 0.5;
        const double bottom = BassoonMetrics.PlaylistHeight - 0.5;

        // Each side's outer and inner edges, on device pixels.
        var left0 = b.StartX(0.5, 1);
        var left1 = b.EndX(0.5, 1);
        var top0 = b.StartY(0.5, 1);
        var top1 = b.EndY(0.5, 1);
        var right0 = b.StartX(right, 1);
        var right1 = b.EndX(right, 1);
        var bottom0 = b.StartY(bottom, 1);
        var bottom1 = b.EndY(bottom, 1);

        // The corners' centres, from the strokes' centre lines.
        var half = (top1 - top0) / 2;
        var cornerLeft = ((left0 + left1) / 2) + radius;
        var cornerTop = ((top0 + top1) / 2) + radius;
        var cornerRight = ((right0 + right1) / 2) - radius;
        var cornerBottom = ((bottom0 + bottom1) / 2) - radius;
        var outer = radius + half;
        var inner = radius - half;

        // The cut's centre line is y = x + cut; its edges sit half a stroke either side of it.
        var cut = ((top0 + top1) / 2) - (((right0 + right1) / 2) - BassoonMetrics.PlaylistFold);
        var reach = half * Math.Sqrt(2);

        b.Move(left0, cornerTop);
        b.Arc(outer, cornerLeft, top0, largeArc: false, sweep: 1);
        b.Line(top0 - cut + reach, top0);
        b.Line(right1, right1 + cut - reach);
        b.Line(right1, cornerBottom);
        b.Arc(outer, cornerRight, bottom1, largeArc: false, sweep: 1);
        b.Line(cornerLeft, bottom1);
        b.Arc(outer, left0, cornerBottom, largeArc: false, sweep: 1);
        b.Close();

        b.Move(cornerLeft, top1);
        b.Arc(inner, left1, cornerTop, largeArc: false, sweep: 0);
        b.Line(left1, cornerBottom);
        b.Arc(inner, cornerLeft, bottom0, largeArc: false, sweep: 0);
        b.Line(cornerRight, bottom0);
        b.Arc(inner, right0, cornerBottom, largeArc: false, sweep: 0);
        b.Line(right0, right0 + cut + reach);
        b.Line(top1 - cut - reach, top1);
        b.Close();
    }

    /// <summary>
    /// The songs header's device icon: a 1 DIP outline whose bottom is a filled pad, with a round
    /// hole near the pad's top. The hole reaches above the pad into the open interior, so the
    /// interior and the hole are cut as one figure; a separate hole there would wind the open
    /// interior negative and fill it again. Its edges are whole DIPs, so it is crisp at 100 %;
    /// only the outer corners are rounded, by a fraction of a pixel.
    /// </summary>
    private static void HeaderDevice(GlyphBuilder b)
    {
        const double w = BassoonMetrics.HeaderDeviceWidth;
        const double h = BassoonMetrics.HeaderDeviceHeight;
        const double r = BassoonMetrics.HeaderDeviceHoleRadius;
        const double cy = BassoonMetrics.HeaderDeviceHoleCentreY;
        const double padTop = h - BassoonMetrics.HeaderDevicePad;
        var cx = w / 2;

        b.ExactRoundRect(0, 0, w, h, BassoonMetrics.HeaderDeviceCornerRadius);

        // Counter-clockwise: down the left side, along the pad's top, round the bottom of the
        // hole and back up the right side.
        b.Move(1, 1);
        b.Line(1, padTop);
        var reach = cy - padTop;
        if (Math.Abs(reach) < r)
        {
            var half = Math.Sqrt((r * r) - (reach * reach));
            b.Line(cx - half, padTop);
            b.Arc(r, cx + half, padTop, largeArc: reach > 0, sweep: 0);
        }

        b.Line(w - 1, padTop);
        b.Line(w - 1, 1);
        b.Close();
    }
}
