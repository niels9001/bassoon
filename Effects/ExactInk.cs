using Windows.UI;
using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

/// <summary>
/// Glyph ink rendered on the CPU at its exact area coverage and drawn as a bitmap on the device
/// grid. The platform's path renderer shades diagonal and curved edges on a coarse grid of about
/// sixteen coverage levels, which misses the covered area by up to 0.12 of a pixel's ink. Glyphs
/// measured against exact coverage are drawn this way instead.
/// </summary>
internal static class ExactInk
{
    /// <summary>Scanlines per pixel row; a straight edge's error falls with the square of this.</summary>
    private const int SubRows = 32;
    private const int CacheLimit = 64;

    [ThreadStatic]
    private static Dictionary<(BassoonGlyph Glyph, double Scale, double X, double Y, Color Color), PlacedBrush?>? s_cache;

    /// <summary>Whether <paramref name="glyph"/> is drawn from exact coverage when high contrast is off.</summary>
    public static bool Draws(BassoonGlyph glyph) => glyph is BassoonGlyph.NowPlayingBackRing or BassoonGlyph.NowPlayingBackArrow;

    /// <summary>
    /// <paramref name="glyph"/>'s ink in <paramref name="color"/>, drawn <paramref name="ox"/>,
    /// <paramref name="oy"/> DIPs inside an element that layout puts on a whole device pixel. The
    /// element takes the box <see cref="BassoonGlyphs.Icon(BassoonGlyph, PixelSnap, Color, double, double)"/>
    /// would, and as with a path, the ink is cut at that box.
    /// </summary>
    public static Element Draw(BassoonGlyph glyph, PixelSnap px, Color color, double ox, double oy)
    {
        var (width, height) = ox == 0 && oy == 0 ? BassoonGlyphs.Size(glyph) : BassoonGlyphs.InkBox(glyph, px, ox, oy);
        var ink = For(glyph, px, color, ox, oy, width, height);
        Element? bitmap = ink is null
            ? null
            : Border(null)
                .Background(ink.Brush)
                .Width(ink.Width)
                .Height(ink.Height)
                .Canvas(ink.Left, ink.Top);
        return Canvas(bitmap)
            .Width(width)
            .Height(height)
            .IsHitTestVisible(false)
            .AccessibilityHidden();
    }

    private static PlacedBrush? For(BassoonGlyph glyph, PixelSnap px, Color color, double ox, double oy, double width, double height)
    {
        if (color.A == 0)
        {
            return null;
        }

        var cache = s_cache ??= [];
        var key = (glyph, px.Scale, ox, oy, color);
        if (cache.TryGetValue(key, out var ink))
        {
            return ink;
        }

        if (cache.Count >= CacheLimit)
        {
            cache.Clear();
        }

        ink = Render(BassoonGlyphs.GlowFigures(glyph, px, ox, oy), px.Scale, color, width, height);
        cache[key] = ink;
        return ink;
    }

    private static PlacedBrush? Render(IReadOnlyList<GlowShape> shapes, double scale, Color color, double width, double height)
    {
        var (minX, minY, maxX, maxY) = (double.MaxValue, double.MaxValue, double.MinValue, double.MinValue);
        foreach (var shape in shapes)
        {
            foreach (var figure in shape.Figures)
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

        var x0 = Math.Max(0, (int)Math.Floor(minX));
        var y0 = Math.Max(0, (int)Math.Floor(minY));
        var x1 = Math.Min((int)Math.Ceiling(width * scale), (int)Math.Ceiling(maxX));
        var y1 = Math.Min((int)Math.Ceiling(height * scale), (int)Math.Ceiling(maxY));
        if (x1 <= x0 || y1 <= y0)
        {
            return null;
        }

        var w = x1 - x0;
        var h = y1 - y0;

        // What each pixel lets through of the layers, multiplied up layer by layer.
        var clear = new double[w * h];
        Array.Fill(clear, 1.0);
        var coverage = new double[w * h];
        foreach (var shape in shapes)
        {
            if (shape.Ink <= 0)
            {
                continue;
            }

            Array.Clear(coverage);
            Coverage.Rasterize(shape.Figures, scale, x0, y0, w, h, coverage, SubRows);
            for (var i = 0; i < clear.Length; i++)
            {
                clear[i] *= 1 - (shape.Ink * Math.Min(1, coverage[i]));
            }
        }

        var pixels = new byte[w * h * 4];
        for (var i = 0; i < clear.Length; i++)
        {
            var alpha = Math.Clamp(1 - clear[i], 0, 1) * (color.A / 255.0);
            var o = i * 4;
            pixels[o] = Channel(color.B, alpha);
            pixels[o + 1] = Channel(color.G, alpha);
            pixels[o + 2] = Channel(color.R, alpha);
            pixels[o + 3] = Channel(255, alpha);
        }

        return new PlacedBrush(Bitmaps.Brush(pixels, w, h), x0 / scale, y0 / scale, w / scale, h / scale);
    }

    private static byte Channel(byte value, double alpha) => (byte)Math.Round(value * alpha, MidpointRounding.AwayFromZero);
}
