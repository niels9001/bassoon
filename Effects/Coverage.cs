namespace Bassoon;

/// <summary>
/// Area coverage of closed polygons on the device grid, for the bitmaps the sample renders on
/// the CPU: glyph glows and exact glyph ink.
/// </summary>
internal static class Coverage
{
    /// <summary>
    /// Adds each pixel's coverage by <paramref name="figures"/> under the nonzero rule:
    /// <paramref name="subRows"/> scanlines per pixel row, each crossed exactly from edge to
    /// edge. The figures are in DIPs; <paramref name="x0"/>, <paramref name="y0"/> is the
    /// buffer's top-left corner in device pixels.
    /// </summary>
    public static void Rasterize(
        IReadOnlyList<List<(double X, double Y)>> figures,
        double scale,
        int x0,
        int y0,
        int width,
        int height,
        double[] coverage,
        int subRows)
    {
        var crossings = new List<(double X, int Winding)>(32);
        for (var row = 0; row < height; row++)
        {
            for (var sub = 0; sub < subRows; sub++)
            {
                var y = y0 + row + ((sub + 0.5) / subRows);
                crossings.Clear();
                foreach (var figure in figures)
                {
                    var count = figure.Count;
                    for (var i = 0; i < count; i++)
                    {
                        var (ax, ay) = figure[i];
                        var (bx, by) = figure[(i + 1) % count];
                        ax *= scale;
                        ay *= scale;
                        bx *= scale;
                        by *= scale;
                        if ((ay <= y) == (by <= y))
                        {
                            continue;
                        }

                        var x = ax + ((y - ay) * (bx - ax) / (by - ay));
                        crossings.Add((x, by > ay ? 1 : -1));
                    }
                }

                if (crossings.Count < 2)
                {
                    continue;
                }

                crossings.Sort(static (a, b) => a.X.CompareTo(b.X));
                var winding = 0;
                var start = 0.0;
                foreach (var (x, step) in crossings)
                {
                    var before = winding;
                    winding += step;
                    if (before == 0 && winding != 0)
                    {
                        start = x;
                    }
                    else if (before != 0 && winding == 0)
                    {
                        AddSpan(coverage, row * width, start - x0, x - x0, width, subRows);
                    }
                }
            }
        }
    }

    /// <summary>Adds a scanline's span from <paramref name="from"/> to <paramref name="to"/> (in pixels) to its row.</summary>
    private static void AddSpan(double[] coverage, int rowStart, double from, double to, int width, int subRows)
    {
        from = Math.Max(0, from);
        to = Math.Min(width, to);
        if (to <= from)
        {
            return;
        }

        var first = (int)Math.Floor(from);
        var last = Math.Min(width - 1, (int)Math.Ceiling(to) - 1);
        for (var c = first; c <= last; c++)
        {
            var overlap = Math.Min(to, c + 1) - Math.Max(from, c);
            if (overlap > 0)
            {
                coverage[rowStart + c] += overlap / subRows;
            }
        }
    }
}
