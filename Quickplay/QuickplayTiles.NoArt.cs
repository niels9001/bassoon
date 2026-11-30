using Microsoft.UI.Xaml.Media;
using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

internal sealed partial class QuickplayTiles
{
    /// <summary>
    /// A tile whose album has no cover: a faint box with a crisp 1-DIP outline just inside it,
    /// and the album's title. The large tile's box is the tile; a small tile's sits 1 DIP inside
    /// its cell. High contrast draws only the outline, in the text colour.
    /// </summary>
    private Element NoArt(PixelSnap px, BassoonPalette palette, int index, BassoonQuickplay.Box cell, bool caption)
    {
        var box = index == 0 ? cell : Inset(cell, BassoonQuickplay.NoArtInset);
        var text = palette.IsHighContrast ? palette.Text : BassoonQuickplay.CaptionColor;
        return Canvas(
                NoArtBox(px, palette, box).WithKey("box"),
                caption
                    ? Caption(px, text, TitleOf(index), index == 0, cell, Inset(box, 1)).WithKey("caption")
                    : null)
            .IsHitTestVisible(false)
            .AccessibilityHidden();
    }

    private static Element NoArtBox(PixelSnap px, BassoonPalette palette, BassoonQuickplay.Box box)
    {
        var hc = palette.IsHighContrast;
        var outline = BassoonQuickplay.NoArtOutline;
        var ink = hc
            ? palette.Text
            : BassoonColors.WithAlpha(outline, (byte)Math.Min(255, Math.Round(outline.A * px.StrokeInk(1))));
        var sw = px.StrokeWidth(1);
        var xL = px.StrokeStart(box.Left + 0.5, 1);
        var xR = px.StrokeStart(box.Right - 0.5, 1);
        var yT = px.StrokeStart(box.Top + 0.5, 1);
        var yB = px.StrokeStart(box.Bottom - 0.5, 1);
        var innerTop = yT + sw;
        var innerHeight = yB - innerTop;
        var line = BassoonBrushes.Solid(ink);
        return Canvas(
                Block(line, xL, yT, xR + sw - xL, sw).WithKey("top"),
                Block(line, xL, yB, xR + sw - xL, sw).WithKey("bottom"),
                Block(line, xL, innerTop, sw, innerHeight).WithKey("left"),
                Block(line, xR, innerTop, sw, innerHeight).WithKey("right"),
                hc ? null : Block(BassoonBrushes.Solid(BassoonQuickplay.NoArtFill), xL + sw, innerTop, xR - xL - sw, innerHeight).WithKey("fill"))
            .IsHitTestVisible(false);
    }

    private static Element Block(Brush brush, double left, double top, double width, double height)
        => Rectangle()
            .Paint(brush)
            .Width(Math.Max(0, width))
            .Height(Math.Max(0, height))
            .Canvas(left, top)
            .IsHitTestVisible(false);
}
