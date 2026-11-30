using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

internal sealed partial class QuickplayPage
{
    /// <summary>
    /// Empty slots, each a faint outline drawn just inside its box on whole device pixels with a
    /// fainter fill inside it, moved right by <paramref name="dx"/>.
    /// </summary>
    private static Element Slots(PixelSnap px, BassoonPalette palette, BassoonQuickplay.Box[] slots, double dx)
    {
        var hc = palette.IsHighContrast;
        var sw = px.StrokeWidth(1);
        var outline = hc
            ? palette.Text
            : BassoonColors.WithAlpha(
                BassoonQuickplay.SlotOutline,
                (byte)Math.Min(255, Math.Round(BassoonQuickplay.SlotOutline.A * px.StrokeInk(BassoonQuickplay.SlotStroke))));
        var outlineBrush = BassoonBrushes.Solid(outline);
        var fillBrush = BassoonBrushes.Solid(BassoonQuickplay.SlotFill);
        var parts = new List<Element?>();

        for (var i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];
            const double half = BassoonQuickplay.SlotStroke / 2;
            var xL = px.StrokeStart(slot.Left + dx + half, BassoonQuickplay.SlotStroke);
            var xR = px.StrokeStart(slot.Right + dx - half, BassoonQuickplay.SlotStroke);
            var yT = px.StrokeStart(slot.Top + half, BassoonQuickplay.SlotStroke);
            var yB = px.StrokeStart(slot.Bottom - half, BassoonQuickplay.SlotStroke);
            var innerTop = yT + sw;
            var innerHeight = yB - innerTop;

            parts.Add(Block(outlineBrush, xL, yT, xR + sw - xL, sw).WithKey($"top{i}"));
            parts.Add(Block(outlineBrush, xL, yB, xR + sw - xL, sw).WithKey($"bottom{i}"));
            parts.Add(Block(outlineBrush, xL, innerTop, sw, innerHeight).WithKey($"left{i}"));
            parts.Add(Block(outlineBrush, xR, innerTop, sw, innerHeight).WithKey($"right{i}"));
            if (!hc)
            {
                parts.Add(Block(fillBrush, xL + sw, innerTop, xR - xL - sw, innerHeight).WithKey($"fill{i}"));
            }
        }

        return Canvas([.. parts]).IsHitTestVisible(false).AccessibilityHidden();
    }

    /// <summary>
    /// The GO TO YOUR COLLECTION icon: a ring open at the top left, a plus inside it and three
    /// bars, each an unsnapped vector layer in page coordinates, moved right by
    /// <paramref name="dx"/>. The layers sit on a whole device pixel and their paths carry the rest.
    /// </summary>
    private static Element GoToIcon(PixelSnap px, BassoonPalette palette, double dx)
    {
        var hc = palette.IsHighContrast;
        var left = px.Snap(dx);
        var ox = dx - left;
        var ring = BassoonQuickplay.GoToRing;
        var ringPath = new GlyphBuilder(px, ox)
            .ArcBand(ring.CentreX, ring.CentreY, ring.Inner, ring.Outer, ring.StartDegrees, ring.EndDegrees);
        var plus = new GlyphBuilder(px, ox);
        foreach (var (x0, y0, x1, y1) in BassoonQuickplay.GoToPlus)
        {
            plus.Polygon((x0, y0), (x1, y0), (x1, y1), (x0, y1));
        }

        var bars = new GlyphBuilder(px, ox);
        foreach (var (x0, y0, x1, y1) in BassoonQuickplay.GoToBars)
        {
            bars.Polygon((x0, y0), (x1, y0), (x1, y1), (x0, y1));
        }

        return Canvas(
                IconLayer(ringPath, hc ? palette.Text : BassoonQuickplay.GoToRingColor).Canvas(left, 0).WithKey("ring"),
                IconLayer(plus, hc ? palette.Text : BassoonQuickplay.GoToPlusColor).Canvas(left, 0).WithKey("plus"),
                IconLayer(bars, hc ? palette.Text : BassoonQuickplay.GoToBarsColor).Canvas(left, 0).WithKey("bars"))
            .IsHitTestVisible(false)
            .AccessibilityHidden();
    }

    /// <summary>The invisible button over the GO TO YOUR COLLECTION icon and caption, moved right by <paramref name="dx"/>.</summary>
    private static Element GoToButton(double dx, Action onClick)
    {
        var hit = BassoonQuickplay.GoToHitBox;
        return Canvas(Component<ChromeButton, ChromeButtonProps>(new ChromeButtonProps
        {
            Name = BassoonQuickplay.GoToName,
            Label = "",
            Rest = BassoonColors.Transparent,
            Width = hit.Width,
            Height = hit.Height,
            OnClick = onClick,
        }).Canvas(hit.Left + dx, hit.Top).WithKey("goto"));
    }

    private static Element IconLayer(GlyphBuilder path, Color color) =>
        (Path2D() with { PathDataString = path.ToString(), FillRule = FillRule.Nonzero })
            .Fill(BassoonBrushes.Solid(color))
            .Width(BassoonQuickplay.GoToPathWidth)
            .Height(BassoonQuickplay.GoToPathHeight)
            .IsHitTestVisible(false)
            .AccessibilityHidden();

    /// <summary>
    /// A page-coloured ramp that fades the page content out over the outer few DIPs at one window
    /// edge, between the drag band and the transport bar. The shell draws it above the page, in
    /// the colour of whatever page is under it at that moment.
    /// </summary>
    internal static Element EdgeFade(Brush brush, HorizontalAlignment edge) =>
        Rectangle()
            .Paint(brush)
            .Width(BassoonQuickplay.EdgeFadeWidth)
            .HAlign(edge)
            .VAlign(VerticalAlignment.Stretch)
            .Margin(0, BassoonMetrics.DragBandHeight, 0, BassoonMetrics.BarHeight)
            .IsHitTestVisible(false)
            .AccessibilityHidden();

    private static Element Block(Brush brush, double l, double t, double w, double h) =>
        Rectangle().Paint(brush).Width(Math.Max(0, w)).Height(Math.Max(0, h)).Canvas(l, t).IsHitTestVisible(false);
}
