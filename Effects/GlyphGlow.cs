using System.Globalization;
using System.Text;
using Windows.UI;

namespace Bassoon;

/// <summary>One layer of a glyph as closed polygons, and the share of full ink it is drawn with.</summary>
internal sealed record GlowShape(IReadOnlyList<List<(double X, double Y)>> Figures, double Ink);

/// <summary>
/// A soft glow: the source's coverage blurred by a Gaussian of <paramref name="Sigma"/> DIPs with
/// no offset, scaled by <paramref name="Opacity"/> and laid down <paramref name="Passes"/> times.
/// </summary>
internal readonly record struct GlowSpec(Color Color, double Sigma, double Opacity, int Passes = 1);

/// <summary>
/// A glyph that casts part of a glow, drawn <paramref name="X"/>, <paramref name="Y"/> DIPs inside
/// its element as <see cref="BassoonGlyphs.Draw"/> draws it, at a strength from 0 to 1.
/// </summary>
internal readonly record struct GlowSource(BassoonGlyph Glyph, double X, double Y, double Strength);

/// <summary>Figures that cast a glow together, at one strength.</summary>
internal sealed record GlowPart(IReadOnlyList<List<(double X, double Y)>> Figures, double Strength);

/// <summary>
/// Everything a glow is rendered from. <paramref name="Key"/> identifies the parts and the spec,
/// so equal glows share one bitmap, and two definitions with one key are equal.
/// </summary>
internal sealed record GlyphGlowDef(string Key, IReadOnlyList<GlowPart> Parts, GlowSpec Spec)
{
    /// <summary>No glow, where a state drops the glow the others have.</summary>
    public static GlyphGlowDef None { get; } = new("none", [], default);

    public bool Equals(GlyphGlowDef? other) =>
        other is not null && string.Equals(Key, other.Key, StringComparison.Ordinal);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Key);
}

/// <summary>
/// Glows cast by glyphs, rendered on the CPU to a bitmap on the device grid and drawn under the
/// glyph. Only the part outside the ink shows, because the glyph covers the rest.
/// </summary>
/// <remarks>
/// For a black glow of opacity o drawn n times over a page P, each pixel becomes
/// P·(1 − o·b)ⁿ, where b is the blurred coverage. Laying one black layer of alpha
/// 1 − (1 − o·b)ⁿ over the page gives the same; a white glow does the same toward white.
/// </remarks>
internal static class GlyphGlow
{
    private const int SubRows = 8;
    private const int CacheLimit = 256;
    private const int CornerSegments = 8;

    [ThreadStatic]
    private static Dictionary<(string Key, double Scale), PlacedBrush?>? s_cache;

    /// <summary>The glow <paramref name="spec"/> cast by the ink of <paramref name="sources"/>.</summary>
    public static GlyphGlowDef Of(GlowSpec spec, PixelSnap px, params ReadOnlySpan<GlowSource> sources)
    {
        var parts = new List<GlowPart>();
        var key = new StringBuilder(96);
        AppendSpec(key, spec);

        // The figures are snapped to the device grid, so the key carries the scale.
        key.Append(CultureInfo.InvariantCulture, $"@x{px.Scale}");
        foreach (var source in sources)
        {
            foreach (var shape in BassoonGlyphs.GlowFigures(source.Glyph, px, source.X, source.Y))
            {
                parts.Add(new GlowPart(shape.Figures, source.Strength * shape.Ink));
            }

            key.Append(CultureInfo.InvariantCulture, $"|{source.Glyph}@{source.X},{source.Y}*{source.Strength}");
        }

        return new GlyphGlowDef(key.ToString(), parts, spec);
    }

    /// <summary>
    /// The glow Now Playing's close button casts while held: two rounded bars along the
    /// diagonals of its X, crossing at <paramref name="centreX"/>, <paramref name="centreY"/>,
    /// cast as one shape.
    /// </summary>
    public static GlyphGlowDef ClosePress(GlowSpec spec, double centreX, double centreY)
    {
        var bar = RoundedBar(
            BassoonGlows.ClosePressLength / 2,
            BassoonGlows.ClosePressThickness / 2,
            BassoonGlows.ClosePressRadius);
        List<List<(double X, double Y)>> figures =
        [
            Rotate(bar, Math.PI / 4, centreX, centreY),
            Rotate(bar, -Math.PI / 4, centreX, centreY),
        ];
        var key = new StringBuilder(64);
        AppendSpec(key, spec);
        key.Append(CultureInfo.InvariantCulture, $"|close@{centreX},{centreY}");
        return new GlyphGlowDef(key.ToString(), [new GlowPart(figures, 1)], spec);
    }

    /// <summary>
    /// The bitmap for <paramref name="def"/> at the scale of <paramref name="px"/>, placed relative
    /// to the origin of the element its figures are measured in, or null when it draws nothing.
    /// The element must sit on a whole device pixel, as layout puts it.
    /// </summary>
    public static PlacedBrush? For(GlyphGlowDef? def, PixelSnap px)
    {
        if (def is null || def.Parts.Count == 0 || def.Spec.Opacity <= 0 || def.Spec.Sigma <= 0
            || FidelityOptions.Current.NoGlyphGlows)
        {
            return null;
        }

        var cache = s_cache ??= [];
        var key = (def.Key, px.Scale);
        if (cache.TryGetValue(key, out var glow))
        {
            return glow;
        }

        if (cache.Count >= CacheLimit)
        {
            cache.Clear();
        }

        glow = Render(def, px.Scale);
        cache[key] = glow;
        return glow;
    }

    private static PlacedBrush? Render(GlyphGlowDef def, double scale)
    {
        var (minX, minY, maxX, maxY) = (double.MaxValue, double.MaxValue, double.MinValue, double.MinValue);
        foreach (var part in def.Parts)
        {
            foreach (var figure in part.Figures)
            {
                foreach (var (x, y) in figure)
                {
                    minX = Math.Min(minX, x * scale);
                    minY = Math.Min(minY, y * scale);
                    maxX = Math.Max(maxX, x * scale);
                    maxY = Math.Max(maxY, y * scale);
                }
            }
        }

        if (minX > maxX)
        {
            return null;
        }

        var spec = def.Spec;
        var sigma = spec.Sigma * scale;
        var radius = (int)((4 * sigma) + 0.5);
        var pad = radius + 1;
        var x0 = (int)Math.Floor(minX) - pad;
        var y0 = (int)Math.Floor(minY) - pad;
        var width = (int)Math.Ceiling(maxX) + pad - x0;
        var height = (int)Math.Ceiling(maxY) + pad - y0;

        // What each pixel lets through of the parts, multiplied up part by part.
        var clear = new double[width * height];
        Array.Fill(clear, 1.0);
        var coverage = new double[width * height];
        foreach (var part in def.Parts)
        {
            if (part.Strength <= 0)
            {
                continue;
            }

            Array.Clear(coverage);
            Coverage.Rasterize(part.Figures, scale, x0, y0, width, height, coverage, SubRows);
            for (var i = 0; i < clear.Length; i++)
            {
                clear[i] *= 1 - (part.Strength * Math.Min(1, coverage[i]));
            }
        }

        for (var i = 0; i < clear.Length; i++)
        {
            clear[i] = 1 - clear[i];
        }

        var blurred = Blur(clear, width, height, sigma, radius);
        var color = spec.Color;
        var passes = Math.Max(1, spec.Passes);
        var pixels = new byte[width * height * 4];
        for (var i = 0; i < blurred.Length; i++)
        {
            var b = Math.Clamp(blurred[i], 0, 1);
            var alpha = (1 - Math.Pow(1 - (spec.Opacity * b), passes)) * (color.A / 255.0);
            var o = i * 4;
            pixels[o] = Channel(color.B, alpha);
            pixels[o + 1] = Channel(color.G, alpha);
            pixels[o + 2] = Channel(color.R, alpha);
            pixels[o + 3] = Channel(255, alpha);
        }

        return new PlacedBrush(
            Bitmaps.Brush(pixels, width, height),
            x0 / scale,
            y0 / scale,
            width / scale,
            height / scale);
    }

    /// <summary>A separable Gaussian blur, sampled per device pixel and normalised.</summary>
    private static double[] Blur(double[] source, int width, int height, double sigma, int radius)
    {
        var kernel = new double[(2 * radius) + 1];
        var sum = 0.0;
        for (var k = -radius; k <= radius; k++)
        {
            var w = Math.Exp(-(k * k) / (2 * sigma * sigma));
            kernel[k + radius] = w;
            sum += w;
        }

        for (var k = 0; k < kernel.Length; k++)
        {
            kernel[k] /= sum;
        }

        var across = new double[source.Length];
        for (var y = 0; y < height; y++)
        {
            var row = y * width;
            for (var x = 0; x < width; x++)
            {
                var v = 0.0;
                for (var k = -radius; k <= radius; k++)
                {
                    var sx = x - k;
                    if (sx >= 0 && sx < width)
                    {
                        v += kernel[k + radius] * source[row + sx];
                    }
                }

                across[row + x] = v;
            }
        }

        var result = new double[source.Length];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var v = 0.0;
                for (var k = -radius; k <= radius; k++)
                {
                    var sy = y - k;
                    if (sy >= 0 && sy < height)
                    {
                        v += kernel[k + radius] * across[(sy * width) + x];
                    }
                }

                result[(y * width) + x] = v;
            }
        }

        return result;
    }

    /// <summary>
    /// A bar <paramref name="halfLength"/> either side of the origin along x and
    /// <paramref name="halfThickness"/> along y, with rounded corners, wound clockwise on screen.
    /// </summary>
    private static List<(double X, double Y)> RoundedBar(double halfLength, double halfThickness, double radius)
    {
        radius = Math.Min(radius, Math.Min(halfLength, halfThickness));
        var points = new List<(double X, double Y)>((4 * CornerSegments) + 4);
        Corner(halfLength - radius, -halfThickness + radius, -Math.PI / 2);
        Corner(halfLength - radius, halfThickness - radius, 0);
        Corner(-halfLength + radius, halfThickness - radius, Math.PI / 2);
        Corner(-halfLength + radius, -halfThickness + radius, Math.PI);
        return points;

        // A quarter turn about (cx, cy) from angle a; with y down, a growing angle turns clockwise.
        void Corner(double cx, double cy, double a)
        {
            for (var i = 0; i <= CornerSegments; i++)
            {
                var t = a + (Math.PI / 2 * i / CornerSegments);
                points.Add((cx + (radius * Math.Cos(t)), cy + (radius * Math.Sin(t))));
            }
        }
    }

    private static List<(double X, double Y)> Rotate(List<(double X, double Y)> points, double angle, double dx, double dy)
    {
        var (sin, cos) = Math.SinCos(angle);
        var result = new List<(double X, double Y)>(points.Count);
        foreach (var (x, y) in points)
        {
            result.Add((dx + (x * cos) - (y * sin), dy + (x * sin) + (y * cos)));
        }

        return result;
    }

    private static void AppendSpec(StringBuilder key, GlowSpec spec)
    {
        var c = spec.Color;
        key.Append(CultureInfo.InvariantCulture, $"{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}/{spec.Sigma}/{spec.Opacity}/{spec.Passes}");
    }

    private static byte Channel(byte value, double alpha) => (byte)Math.Round(value * alpha, MidpointRounding.AwayFromZero);
}
