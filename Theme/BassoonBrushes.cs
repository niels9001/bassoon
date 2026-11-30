using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;

namespace Bassoon;

/// <summary>
/// Brush cache. Each brush is created once per UI thread and then shared, so re-renders never
/// allocate brushes. Reactor never mutates a brush it is handed, which makes sharing safe.
/// </summary>
internal static class BassoonBrushes
{
    [ThreadStatic] private static Dictionary<Color, SolidColorBrush>? t_solid;
    [ThreadStatic] private static Dictionary<(Color Top, Color Bottom), LinearGradientBrush>? t_vertical;
    [ThreadStatic] private static Dictionary<(Color Top, Color Bottom, double End), LinearGradientBrush>? t_verticalHeld;
    [ThreadStatic] private static Dictionary<(Color Color, double Start, double End), LinearGradientBrush>? t_fade;
    [ThreadStatic] private static Dictionary<(Color Color, bool Left), LinearGradientBrush>? t_edgeFade;
    [ThreadStatic] private static RadialGradientBrush? t_tileGlow;
    [ThreadStatic] private static Dictionary<(double X, double Y), RadialGradientBrush>? t_tileGlowAt;
    [ThreadStatic] private static LinearGradientBrush? t_pressWash;
    [ThreadStatic] private static LinearGradientBrush? t_accentBar;
    [ThreadStatic] private static Dictionary<(Color Line, double Strength), LinearGradientBrush>? t_accentUnderLine;
    [ThreadStatic] private static LinearGradientBrush? t_scrim;
    [ThreadStatic] private static LinearGradientBrush? t_queuePill;
    [ThreadStatic] private static Dictionary<(double Border, double Height), LinearGradientBrush>? t_chooseColumns;

    /// <summary>Now Playing's scrim: black, deepening down its height through the measured stops.</summary>
    public static LinearGradientBrush Scrim
    {
        get
        {
            if (t_scrim is null)
            {
                t_scrim = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(0, 1),
                    MappingMode = BrushMappingMode.RelativeToBoundingBox,
                };
                foreach (var (offset, alpha) in BassoonNowPlaying.ScrimStops)
                {
                    t_scrim.GradientStops.Add(new GradientStop
                    {
                        Color = BassoonColors.WithOpacity(BassoonColors.Black, alpha),
                        Offset = offset,
                    });
                }
            }

            return t_scrim;
        }
    }

    /// <summary>The queue's "save as playlist" pill: light at the top, holding, then greying down.</summary>
    public static LinearGradientBrush QueuePill
    {
        get
        {
            if (t_queuePill is null)
            {
                t_queuePill = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(0, 1),
                    MappingMode = BrushMappingMode.RelativeToBoundingBox,
                };
                t_queuePill.GradientStops.Add(new GradientStop { Color = BassoonNowPlaying.QueuePillLight, Offset = 0 });
                t_queuePill.GradientStops.Add(new GradientStop
                {
                    Color = BassoonNowPlaying.QueuePillLight,
                    Offset = BassoonNowPlaying.QueuePillLightUntil,
                });
                t_queuePill.GradientStops.Add(new GradientStop { Color = BassoonNowPlaying.QueuePillDark, Offset = 1 });
            }

            return t_queuePill;
        }
    }

    /// <summary>
    /// The CHOOSE COLUMNS button's fill: light grey, greying down the whole box. It paints only
    /// the area inside the box's <paramref name="border"/>, so the gradient reaches past that
    /// area's bounds by the border at the top and bottom, which keeps every row of the box at
    /// its own colour.
    /// </summary>
    public static LinearGradientBrush ChooseColumns(double border, double height)
    {
        var cache = t_chooseColumns ??= [];
        if (!cache.TryGetValue((border, height), out var brush))
        {
            var inside = height - (2 * border);
            brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, -border / inside),
                EndPoint = new Point(0, (height - border) / inside),
                MappingMode = BrushMappingMode.RelativeToBoundingBox,
            };
            foreach (var (offset, color) in BassoonColors.ChooseColumnsStops)
            {
                brush.GradientStops.Add(new GradientStop { Color = color, Offset = offset });
            }

            cache[(border, height)] = brush;
        }

        return brush;
    }

    public static SolidColorBrush Solid(Color color)
    {
        var cache = t_solid ??= [];
        if (!cache.TryGetValue(color, out var brush))
        {
            brush = new SolidColorBrush(color);
            cache[color] = brush;
        }

        return brush;
    }

    /// <summary>A top-to-bottom two-stop gradient.</summary>
    public static LinearGradientBrush Vertical(Color top, Color bottom)
    {
        var cache = t_vertical ??= [];
        if (!cache.TryGetValue((top, bottom), out var brush))
        {
            brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1),
                MappingMode = BrushMappingMode.RelativeToBoundingBox,
            };
            brush.GradientStops.Add(new GradientStop { Color = top, Offset = 0 });
            brush.GradientStops.Add(new GradientStop { Color = bottom, Offset = 1 });
            cache[(top, bottom)] = brush;
        }

        return brush;
    }

    /// <summary>
    /// A top-to-bottom gradient that reaches <paramref name="bottom"/> at
    /// <paramref name="endOffset"/> of the height and holds it from there down.
    /// </summary>
    public static LinearGradientBrush Vertical(Color top, Color bottom, double endOffset)
    {
        var cache = t_verticalHeld ??= [];
        if (!cache.TryGetValue((top, bottom, endOffset), out var brush))
        {
            brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1),
                MappingMode = BrushMappingMode.RelativeToBoundingBox,
            };
            brush.GradientStops.Add(new GradientStop { Color = top, Offset = 0 });
            brush.GradientStops.Add(new GradientStop { Color = bottom, Offset = endOffset });
            brush.GradientStops.Add(new GradientStop { Color = bottom, Offset = 1 });
            cache[(top, bottom, endOffset)] = brush;
        }

        return brush;
    }

    /// <summary>
    /// <paramref name="color"/> fading from opaque at a box's window-side edge to clear at its
    /// other edge: the left edge when <paramref name="left"/> is set, else the right. Laid over a
    /// page's margin in the colour under the page's content, it fades the content out towards
    /// the window edge exactly as a mask would.
    /// </summary>
    public static LinearGradientBrush EdgeFade(Color color, bool left)
    {
        var cache = t_edgeFade ??= [];
        if (!cache.TryGetValue((color, left), out var brush))
        {
            // A switch washes the colour under the page through a run of values.
            if (cache.Count >= 64)
            {
                cache.Clear();
            }

            brush = new LinearGradientBrush
            {
                StartPoint = left ? new Point(0, 0) : new Point(1, 0),
                EndPoint = left ? new Point(1, 0) : new Point(0, 0),
                MappingMode = BrushMappingMode.RelativeToBoundingBox,
            };
            brush.GradientStops.Add(new GradientStop { Color = color, Offset = 0 });
            brush.GradientStops.Add(new GradientStop { Color = BassoonColors.WithAlpha(color, 0), Offset = 1 });
            cache[(color, left)] = brush;
        }

        return brush;
    }

    /// <summary>The magenta-to-orange gradient of the accent bar at the left edge.</summary>
    public static LinearGradientBrush AccentBar => t_accentBar ??= EvenStops(BassoonColors.AccentStops);

    /// <summary>
    /// The accent bar's gradient with <paramref name="line"/> inked over it at
    /// <paramref name="strength"/>: the stretch of the window's left edge line that crosses the
    /// bar. The mix happens per stop, in solid colours, because the gradient is linear between
    /// its stops; a translucent line over the bar would lose up to a level to 8-bit blending.
    /// </summary>
    public static LinearGradientBrush AccentUnderLine(Color line, double strength)
    {
        var cache = t_accentUnderLine ??= [];
        if (!cache.TryGetValue((line, strength), out var brush))
        {
            var stops = BassoonColors.AccentStops;
            var mixed = new Color[stops.Length];
            for (var i = 0; i < stops.Length; i++)
            {
                mixed[i] = BassoonColors.Ink(line, stops[i], strength);
            }

            brush = EvenStops(mixed);
            cache[(line, strength)] = brush;
        }

        return brush;
    }

    /// <summary>A top-to-bottom gradient through <paramref name="colors"/>, evenly spaced.</summary>
    private static LinearGradientBrush EvenStops(Color[] colors)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1),
            MappingMode = BrushMappingMode.RelativeToBoundingBox,
        };
        for (var i = 0; i < colors.Length; i++)
        {
            brush.GradientStops.Add(new GradientStop { Color = colors[i], Offset = i / (double)(colors.Length - 1) });
        }

        return brush;
    }

    /// <summary>A glow that fades in from transparent at the top to <paramref name="color"/>.</summary>
    public static LinearGradientBrush RisingGlow(Color color)
        => Vertical(BassoonColors.WithAlpha(color, 0), color);

    /// <summary>
    /// A text brush that is <paramref name="color"/> up to x = <paramref name="solidUntil"/> and
    /// fades to transparent at x = <paramref name="clearAt"/>, for text <paramref name="width"/>
    /// DIPs wide. Captions use it instead of an ellipsis. The stops are relative to the text's
    /// bounds because WinUI reads absolute stops on text in device pixels, which squeezes the
    /// fade by the display scale.
    /// </summary>
    public static LinearGradientBrush HorizontalFade(Color color, double solidUntil, double clearAt, double width)
    {
        var start = solidUntil / width;
        var end = clearAt / width;
        var cache = t_fade ??= [];
        if (!cache.TryGetValue((color, start, end), out var brush))
        {
            brush = new LinearGradientBrush
            {
                StartPoint = new Point(start, 0),
                EndPoint = new Point(end, 0),
                MappingMode = BrushMappingMode.RelativeToBoundingBox,
            };
            brush.GradientStops.Add(new GradientStop { Color = color, Offset = 0 });
            brush.GradientStops.Add(new GradientStop { Color = BassoonColors.WithAlpha(color, 0), Offset = 1 });
            cache[(color, start, end)] = brush;
        }

        return brush;
    }

    /// <summary>The white radial glow near the top-left corner of a hovered album tile.</summary>
    public static RadialGradientBrush TileGlow
    {
        get
        {
            return t_tileGlow ??= MakeTileGlow(0, 0);
        }
    }

    /// <summary>
    /// <see cref="TileGlow"/> for a tile whose top-left corner sits <paramref name="ox"/> DIPs right
    /// of and <paramref name="oy"/> DIPs below the origin of the element the brush fills.
    /// </summary>
    public static RadialGradientBrush TileGlowAt(double ox, double oy)
    {
        var key = (Math.Round(ox, 6), Math.Round(oy, 6));
        if (key == (0, 0))
        {
            return TileGlow;
        }

        var cache = t_tileGlowAt ??= [];
        if (!cache.TryGetValue(key, out var brush))
        {
            // A tile moving through a pan asks for a new offset each frame, so keep the cache small.
            if (cache.Count >= 64)
            {
                cache.Clear();
            }

            brush = MakeTileGlow(key.Item1, key.Item2);
            cache[key] = brush;
        }

        return brush;
    }

    private static RadialGradientBrush MakeTileGlow(double ox, double oy)
    {
        var centre = new Point(BassoonMetrics.TileGlowCentreX + ox, BassoonMetrics.TileGlowCentreY + oy);
        var brush = new RadialGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute,
            Center = centre,
            GradientOrigin = centre,
            RadiusX = BassoonMetrics.TileGlowRadius,
            RadiusY = BassoonMetrics.TileGlowRadius,
        };
        brush.GradientStops.Add(new GradientStop { Color = BassoonColors.TileGlow, Offset = 0 });
        brush.GradientStops.Add(new GradientStop { Color = BassoonColors.WithAlpha(BassoonColors.White, 0), Offset = 1 });
        return brush;
    }

    /// <summary>
    /// The white diagonal sheen over a pressed album tile. Its strength depends only on the
    /// position along the top-left to bottom-right diagonal.
    /// </summary>
    public static LinearGradientBrush PressWash
    {
        get
        {
            if (t_pressWash is { } existing)
            {
                return existing;
            }

            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1),
                MappingMode = BrushMappingMode.RelativeToBoundingBox,
            };
            foreach (var (offset, opacity) in BassoonColors.PressWashStops)
            {
                brush.GradientStops.Add(new GradientStop
                {
                    Color = BassoonColors.WithOpacity(BassoonColors.White, opacity),
                    Offset = offset,
                });
            }

            return t_pressWash = brush;
        }
    }

    public static T Fg<T>(this T element, Color color) where T : Element
        => element.Foreground(Solid(color));

    public static T Bg<T>(this T element, Color color) where T : Element
        => element.Background(Solid(color));
}
