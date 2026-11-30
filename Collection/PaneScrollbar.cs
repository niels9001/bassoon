using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

/// <summary>A pane's scrollbar. Offsets are in whole rows (list rows or tile rows).</summary>
internal sealed record PaneScrollbarProps
{
    /// <summary>The pane's right edge in page DIPs; the scrollbar column sits just inside it.</summary>
    public double PaneRight { get; init; }

    /// <summary>The page height in DIPs. The track's bottom follows the window.</summary>
    public double Height { get; init; }

    public int Offset { get; init; }

    /// <summary>Rows that fit in the pane: a track click pages by this many.</summary>
    public int Visible { get; init; }

    public int Total { get; init; }

    /// <summary>
    /// The visible part of the content for the thumb's length, in any unit shared with
    /// <see cref="LengthContent"/>. When either is 0 the length follows <see cref="Visible"/>
    /// over <see cref="Total"/> rows instead.
    /// </summary>
    public double LengthVisible { get; init; }

    /// <summary>The whole content for the thumb's length; see <see cref="LengthVisible"/>.</summary>
    public double LengthContent { get; init; }

    /// <summary>The track's end, up from the window's bottom, when it isn't the panes' usual one.</summary>
    public double? TrackBottomFromBottom { get; init; }

    /// <summary>The down arrow's top, up from the window's bottom, when it isn't the panes' usual one.</summary>
    public double? DownFromBottom { get; init; }

    public Action<int> OnScroll { get; init; } = _ => { };
}

/// <summary>
/// The Collection scrollbar: a square grey thumb whose length follows the content, with a small
/// arrow above and below. It shows only when the pane overflows. The arrows step one row, the
/// track pages, and the thumb drags.
/// </summary>
internal sealed class PaneScrollbar : Component<PaneScrollbarProps>
{
    private sealed class Drag
    {
        public bool Active;
        public double StartY;
        public int StartOffset;
    }

    public override Element Render()
    {
        var p = Props;
        var palette = UseContext(BassoonContexts.Palette);
        var px = UseContext(BassoonContexts.Pixels);
        var drag = UseMemo(() => new Drag());
        var max = MaxOffset(p.Visible, p.Total);
        if (max == 0)
        {
            return Canvas();
        }

        var offset = Math.Clamp(p.Offset, 0, max);
        var trackTop = px.Snap(BassoonMetrics.ScrollThumbTop);
        var trackBottom = px.Snap(p.Height - (p.TrackBottomFromBottom ?? BassoonMetrics.ScrollTrackBottomFromBottom));
        var track = Math.Max(0, trackBottom - trackTop);

        // Every edge sits on a whole device pixel. The length is snapped once, so it holds while
        // the thumb moves, and the last offset puts the thumb's end on the track's end.
        var length = Math.Min(track, px.Snap(ThumbLength(track, p)));
        var travel = track - length;
        var thumbTop = px.Snap(trackTop + (travel * offset / max));
        var left = BassoonMetrics.ScrollbarLeft(p.PaneRight);
        var x0 = px.Snap(left);
        var x1 = px.Snap(left + BassoonMetrics.ScrollThumbWidth);
        var thumb = Rectangle()
            .Paint(BassoonBrushes.Solid(palette.ScrollThumb))
            .Width(x1 - x0)
            .Height(length)
            .Canvas(x0, thumbTop)
            .IsHitTestVisible(false);

        var arrowLeft = px.Snap(x0 + BassoonMetrics.ScrollArrowInset);
        var downTop = px.Snap(p.Height - (p.DownFromBottom ?? BassoonMetrics.ScrollDownFromBottom));
        var up = Arrow(BassoonGlyph.ScrollUp, px, palette, arrowLeft, px.Snap(BassoonMetrics.ScrollUpTop));
        var down = Arrow(BassoonGlyph.ScrollDown, px, palette, arrowLeft, downTop);

        var hitTop = px.Snap(BassoonMetrics.ScrollUpTop);
        var hitBottom = downTop + BassoonMetrics.ScrollArrowHeight;

        void Scroll(int next)
        {
            next = Math.Clamp(next, 0, max);
            if (next != offset)
            {
                p.OnScroll(next);
            }
        }

        var hit = Border(null)
            .Bg(BassoonColors.Transparent)
            .Width(x1 - x0)
            .Height(hitBottom - hitTop)
            .Canvas(x0, hitTop)
            .AccessibilityHidden()
            .OnPointerPressed((sender, e) =>
            {
                var element = (UIElement)sender;
                var y = hitTop + e.GetCurrentPoint(element).Position.Y;
                e.Handled = true;
                if (y < trackTop)
                {
                    Scroll(offset - 1);
                }
                else if (y > trackBottom)
                {
                    Scroll(offset + 1);
                }
                else if (y < thumbTop)
                {
                    Scroll(offset - p.Visible);
                }
                else if (y > thumbTop + length)
                {
                    Scroll(offset + p.Visible);
                }
                else if (element.CapturePointer(e.Pointer))
                {
                    drag.Active = true;
                    drag.StartY = y;
                    drag.StartOffset = offset;
                }
            })
            .OnPointerMoved((sender, e) =>
            {
                if (!drag.Active || travel <= 0)
                {
                    return;
                }

                var y = hitTop + e.GetCurrentPoint((UIElement)sender).Position.Y;
                Scroll(drag.StartOffset + (int)Math.Round((y - drag.StartY) / travel * max));
            })
            .OnPointerReleased((sender, e) =>
            {
                drag.Active = false;
                ((UIElement)sender).ReleasePointerCapture(e.Pointer);
            })
            .OnPointerCaptureLost((_, _) => drag.Active = false);

        return Canvas(thumb, up, down, hit);
    }

    /// <summary>The largest scroll offset, or 0 when everything fits.</summary>
    public static int MaxOffset(int visible, int total) => Math.Max(0, total - visible);

    /// <summary>
    /// The thumb's length on a <paramref name="track"/> DIPs long: a fixed minimum, plus the
    /// rest of the track shared out by the visible part of the content.
    /// </summary>
    public static double ThumbLength(double track, PaneScrollbarProps p)
    {
        var (visible, content) = p.LengthVisible > 0 && p.LengthContent > 0
            ? (p.LengthVisible, p.LengthContent)
            : (p.Visible, (double)p.Total);
        var share = content > 0 ? Math.Clamp(visible / content, 0, 1) : 1;
        var minimum = BassoonMetrics.ScrollThumbMinimum;
        return Math.Min(track, minimum + (Math.Max(0, track - minimum) * share));
    }

    private static Element Arrow(BassoonGlyph glyph, PixelSnap px, BassoonPalette palette, double left, double top)
    {
        var (x, ox) = px.Split(left);
        var (y, oy) = px.Split(top);

        // The rows snap to device pixels, which at 150 % ends the widest one half a pixel past
        // the 5 x 3 design box, so the arrow takes the box that holds all of its ink.
        var (width, height) = BassoonGlyphs.InkBox(glyph, px, ox, oy);
        return BassoonGlyphs.Draw(glyph, px, palette.ScrollArrow, palette.Page, ox, oy, palette.IsHighContrast)
            .Width(width)
            .Height(height)
            .Canvas(x, y);
    }
}
