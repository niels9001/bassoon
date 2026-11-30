using System.Globalization;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

internal sealed partial class QuickplayTiles
{
    /// <summary>Glow bitmaps by size, scale and where the cell falls within device pixels.</summary>
    [ThreadStatic]
    private static Dictionary<string, Brush>? t_glows;

    /// <summary>
    /// Adds tile <paramref name="index"/> to <paramref name="into"/>, each of its parts at the
    /// tile's opacity while the column fades in. The parts never overlap one another's ink, bar
    /// the lit tile's, so this draws as the tile faded as one.
    /// </summary>
    private void Tile(
        List<Element?> into, PixelSnap px, BassoonPalette palette, int index, TilePlan plan, Brush? brush, bool lit, bool pressed)
    {
        var first = into.Count;
        TileParts(into, px, palette, index, plan, brush, lit, pressed);
        var opacity = Props.TileOpacity?.Invoke(index) ?? 1;
        if (opacity < 1)
        {
            for (var k = first; k < into.Count; k++)
            {
                into[k] = into[k]?.Opacity(opacity);
            }
        }
    }

    /// <summary>
    /// Adds tile <paramref name="index"/>'s parts to <paramref name="into"/>: its cover, or the
    /// no-art box when <paramref name="brush"/> is null. A lit tile adds, bottom to top, the outer
    /// glow (gone while pressed), the cover with its scrim and spot, the white frame and the title.
    /// High contrast keeps only the frame and the title, in the text colour.
    /// </summary>
    private void TileParts(
        List<Element?> into, PixelSnap px, BassoonPalette palette, int index, TilePlan plan, Brush? brush, bool lit, bool pressed)
    {
        var cell = Cell(index);
        if (!lit)
        {
            into.Add(brush is null
                ? NoArt(px, palette, index, cell, caption: true).WithKey($"none{index}")
                : Art(plan, brush).WithKey($"tile{index}"));
            return;
        }

        var hc = palette.IsHighContrast;
        if (!pressed && palette.ShowGlow && !hc)
        {
            into.Add(Glow(px, cell).WithKey($"glow{index}"));
        }

        if (brush is null)
        {
            // The hover caption takes over from the box's own, clipped inside the frame instead.
            into.Add(NoArt(px, palette, index, cell, caption: false).WithKey($"none{index}"));
        }
        else
        {
            into.Add(Art(plan, brush).WithKey($"tile{index}"));
            if (!hc)
            {
                // The spot sits at a fixed place on the cover, which can start part way into the
                // bitmap's first device pixel.
                var box = Props.Boxes[index];
                var spot = BassoonBrushes.TileGlowAt(box.Left + Props.OffsetX - plan.Left, box.Top - plan.Top);
                into.Add(Art(plan, BassoonBrushes.Solid(BassoonColors.TileOverlay)).WithKey($"scrim{index}"));
                into.Add(Art(plan, spot).WithKey($"spot{index}"));
            }
        }

        var frame = Snapped(px, cell);
        var ink = hc ? palette.Text : BassoonQuickplay.HoverFrameColor;
        var text = hc ? palette.Text : BassoonQuickplay.CaptionColor;
        into.Add(Frame(px, ink, frame).WithKey($"frame{index}"));
        into.Add(Caption(px, text, TitleOf(index), index == 0, cell, Inset(frame, BassoonQuickplay.HoverFrame))
            .WithKey($"caption{index}"));
    }

    private static Element Art(TilePlan plan, Brush brush)
        => Rectangle().Paint(brush).Width(plan.Width).Height(plan.Height).Canvas(plan.Left, plan.Top);

    /// <summary><paramref name="box"/> with its edges moved to the nearest device pixels.</summary>
    private static BassoonQuickplay.Box Snapped(PixelSnap px, BassoonQuickplay.Box box)
    {
        var left = px.Snap(box.Left);
        var top = px.Snap(box.Top);
        return new(left, top, px.Snap(box.Right) - left, px.Snap(box.Bottom) - top);
    }

    /// <summary>A solid ring of <see cref="BassoonQuickplay.HoverFrame"/> DIPs just inside <paramref name="box"/>.</summary>
    private static Element Frame(PixelSnap px, Color color, BassoonQuickplay.Box box)
    {
        const double f = BassoonQuickplay.HoverFrame;
        var (x, ox) = px.Split(box.Left);
        var (y, oy) = px.Split(box.Top);
        var markup = new GlyphBuilder(px, ox, oy)
            .ExactRect(0, 0, box.Width, box.Height)
            .ExactRect(f, f, box.Width - (2 * f), box.Height - (2 * f), hole: true)
            .ToString();
        return (Path2D() with { PathDataString = markup, FillRule = FillRule.Nonzero })
            .Fill(BassoonBrushes.Solid(color))
            .Width(Math.Ceiling(((box.Width + ox) * px.Scale) + 1) / px.Scale)
            .Height(Math.Ceiling(((box.Height + oy) * px.Scale) + 1) / px.Scale)
            .IsHitTestVisible(false)
            .AccessibilityHidden()
            .Canvas(x, y);
    }

    /// <summary>
    /// The outer glow: the cell's box blurred by a triangle of half-width
    /// <see cref="BassoonQuickplay.HoverGlowReach"/>, in <see cref="BassoonQuickplay.HoverGlowColor"/>.
    /// It is empty inside the frame, so it never lights a cover or a no-art box from below.
    /// </summary>
    private static Element Glow(PixelSnap px, BassoonQuickplay.Box cell)
    {
        const double reach = BassoonQuickplay.HoverGlowReach;
        var s = px.Scale;
        var c0 = (int)Math.Floor(Device(cell.Left - reach, s));
        var r0 = (int)Math.Floor(Device(cell.Top - reach, s));
        var w = (int)Math.Ceiling(Device(cell.Right + reach, s)) - c0;
        var h = (int)Math.Ceiling(Device(cell.Bottom + reach, s)) - r0;
        var key = string.Create(
            CultureInfo.InvariantCulture,
            $"{w}x{h}@{s:R}:{Math.Round(Device(cell.Left, s) - c0, 6):R},{Math.Round(Device(cell.Top, s) - r0, 6):R},{cell.Width:R},{cell.Height:R}");
        var cache = t_glows ??= [];
        if (!cache.TryGetValue(key, out var brush))
        {
            if (cache.Count >= 64)
            {
                cache.Clear();
            }

            brush = Bitmaps.Brush(GlowPixels(cell, s, c0, r0, w, h), w, h);
            cache[key] = brush;
        }

        return Rectangle().Paint(brush).Width(w / s).Height(h / s).Canvas(c0 / s, r0 / s);
    }

    private static byte[] GlowPixels(BassoonQuickplay.Box cell, double s, int c0, int r0, int w, int h)
    {
        var color = BassoonQuickplay.HoverGlowColor;
        var tx = new double[w];
        var ty = new double[h];
        var insideX = new bool[w];
        var insideY = new bool[h];
        for (var c = 0; c < w; c++)
        {
            var x = (c0 + c + 0.5) / s;
            var d = Math.Max(cell.Left - x, x - cell.Right);
            tx[c] = Ramp(d);
            insideX[c] = d <= -BassoonQuickplay.HoverFrame;
        }

        for (var r = 0; r < h; r++)
        {
            var y = (r0 + r + 0.5) / s;
            var d = Math.Max(cell.Top - y, y - cell.Bottom);
            ty[r] = Ramp(d);
            insideY[r] = d <= -BassoonQuickplay.HoverFrame;
        }

        var pixels = new byte[w * h * 4];
        for (var r = 0; r < h; r++)
        {
            for (var c = 0; c < w; c++)
            {
                if (insideX[c] && insideY[r])
                {
                    continue;
                }

                var a = BassoonQuickplay.HoverGlowOpacity * tx[c] * ty[r];
                var o = ((r * w) + c) * 4;
                pixels[o] = ToByte(color.B * a);
                pixels[o + 1] = ToByte(color.G * a);
                pixels[o + 2] = ToByte(color.R * a);
                pixels[o + 3] = ToByte(255 * a);
            }
        }

        return pixels;
    }

    /// <summary>A box's edge blurred by a triangle: <paramref name="d"/> DIPs from the edge, positive outside.</summary>
    private static double Ramp(double d)
    {
        const double reach = BassoonQuickplay.HoverGlowReach;
        const double area = 2 * reach * reach;
        return d switch
        {
            >= reach => 0,
            >= 0 => (reach - d) * (reach - d) / area,
            >= -reach => 1 - ((reach + d) * (reach + d) / area),
            _ => 1,
        };
    }

    /// <summary>The keyboard focus ring, <see cref="BassoonMetrics.TileFocusOutset"/> outside the cell.</summary>
    private static Element FocusRing(PixelSnap px, BassoonPalette palette, BassoonQuickplay.Box cell)
    {
        var outset = BassoonMetrics.TileFocusOutset;
        var x0 = px.Snap(cell.Left - outset);
        var x1 = px.Snap(cell.Right + outset);
        var y0 = px.Snap(cell.Top - outset);
        var y1 = px.Snap(cell.Bottom + outset);
        var thickness = px.Stroke(palette.IsHighContrast ? BassoonMetrics.FocusRingHighContrast : BassoonMetrics.FocusRing);
        return Border(null)
            .BorderThickness(thickness)
            .BorderBrush(BassoonBrushes.Solid(palette.FocusRing))
            .Width(x1 - x0)
            .Height(y1 - y0)
            .Canvas(x0, y0)
            .IsHitTestVisible(false)
            .AccessibilityHidden();
    }
}
