using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.UI.Xaml;
using Windows.Foundation;
using Windows.System;
using Windows.UI;
using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

internal enum ListLineKind
{
    Row,
    GroupHeader,
}

/// <summary>One line of a Collection list.</summary>
internal sealed record ListLine
{
    /// <summary>Unique within the list.</summary>
    public required string Id { get; init; }

    public required string Text { get; init; }

    public ListLineKind Kind { get; init; }

    /// <summary>The track number drawn before the title in the album layout.</summary>
    public int? Number { get; init; }

    /// <summary>The line's baseline, relative to the first line's baseline.</summary>
    public double Baseline { get; init; }

    /// <summary>A table row's further cells, one for each of the list's <see cref="ListPaneProps.Columns"/>.</summary>
    public IReadOnlyList<string>? Cells { get; init; }
}

/// <summary>A table column after the first: its text's pen, and the x its text has faded out by.</summary>
internal sealed record ListColumn(double Pen, double Right);

internal sealed record ListPaneProps
{
    public required IReadOnlyList<ListLine> Lines { get; init; }

    /// <summary>The list's accessible name.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>The pen of each row's text; the title's pen in the album layout.</summary>
    public double Pen { get; init; }

    /// <summary>The album layout's track-number pen.</summary>
    public double NumberPen { get; init; }

    /// <summary>The album layout's group-header pen.</summary>
    public double HeaderPen { get; init; }

    public double BandLeft { get; init; }

    public double BandRight { get; init; }

    /// <summary>Text has faded out by this x.</summary>
    public double TextRight { get; init; }

    /// <summary>When set, the row under the cursor shows an outline heart centred on this x.</summary>
    public double? HeartCentreX { get; init; }

    /// <summary>A table's columns after the first, which draw each row's <see cref="ListLine.Cells"/>.</summary>
    public IReadOnlyList<ListColumn>? Columns { get; init; }

    /// <summary>The pane edge the scrollbar hangs off.</summary>
    public double ScrollbarPaneRight { get; init; }

    /// <summary>The page height in DIPs.</summary>
    public double Height { get; init; }

    /// <summary>The first line's band top, when the list's window isn't the panes' usual one.</summary>
    public double? WindowTop { get; init; }

    /// <summary>The window's bottom, up from the page's bottom, when it isn't the panes' usual one.</summary>
    public double? WindowBottomFromBottom { get; init; }

    /// <summary>When set, the list is cut off this far up from the page's bottom, even part way through a pixel.</summary>
    public double? ClipBottomFromBottom { get; init; }

    /// <summary>How far below the baseline the playing row's bars stand.</summary>
    public double BarsDrop { get; init; }

    /// <summary>The scrollbar thumb's length inputs; see <see cref="PaneScrollbarProps.LengthVisible"/>.</summary>
    public double LengthVisible { get; init; }

    /// <summary>See <see cref="LengthVisible"/>.</summary>
    public double LengthContent { get; init; }

    /// <summary>See <see cref="PaneScrollbarProps.TrackBottomFromBottom"/>.</summary>
    public double? ScrollTrackBottomFromBottom { get; init; }

    /// <summary>See <see cref="PaneScrollbarProps.DownFromBottom"/>.</summary>
    public double? ScrollDownFromBottom { get; init; }

    /// <summary>The first drawn line.</summary>
    public int Offset { get; init; }

    public IReadOnlySet<string> Selected { get; init; } = ListPane.NoSelection;

    public string? PlayingId { get; init; }

    public Action<int> OnScroll { get; init; } = _ => { };

    public Action<ListLine> OnSelect { get; init; } = _ => { };

    /// <summary>Enter or a double click on a row.</summary>
    public Action<ListLine>? OnActivate { get; init; }

    /// <summary>A right-click, the menu key or Shift+F10 on a row, which it selects first.</summary>
    public Action<ListLine, ContextAnchor>? OnContext { get; init; }
}

/// <summary>
/// A Collection list: rows of text on a white page, with a grey band under the hovered row and a
/// darker one under the selection. It scrolls by whole lines and draws only the lines that fit,
/// so a long library builds a screenful of rows at a time. One transparent surface takes the
/// pointer, wheel, keyboard and focus for the whole list.
/// </summary>
internal sealed class ListPane : Component<ListPaneProps>
{
    public static readonly IReadOnlySet<string> NoSelection = new HashSet<string>();

    private const double Epsilon = 0.01;
    private const int WheelNotch = 120;
    private const int DoubleClickMs = 500;

    /// <summary>Wider than any window, so a row clip only ever cuts at the bottom.</summary>
    private const double ClipWidth = 100_000;

    private sealed class Live
    {
        public string? Hover;
        public double? PointerY;
        public int Wheel;
        public long LastPressMs = long.MinValue / 2;
        public int LastPressIndex = -1;
    }

    public override Element Render()
    {
        var p = Props;
        var palette = UseContext(BassoonContexts.Palette);
        var px = UseContext(BassoonContexts.Pixels);
        var (hover, setHover) = UseState<string?>(null);
        var (focusRing, setFocusRing) = UseState(false);
        var live = UseMemo(() => new Live());

        var lines = p.Lines;
        var count = lines.Count;
        var top = p.WindowTop ?? BassoonMetrics.ListClipTop;
        var bottom = p.Height - (p.WindowBottomFromBottom ?? BassoonMetrics.ListClipBottomFromBottom);
        var room = bottom - top;
        if (count == 0 || room <= 0)
        {
            return Canvas();
        }

        var max = FirstOffsetShowing(lines, count - 1, room);
        var offset = Math.Clamp(p.Offset, 0, max);
        var shift = RelTop(lines[offset]);
        var end = offset;
        while (end < count && RelBottom(lines[end]) - shift <= room + Epsilon)
        {
            end++;
        }

        var current = CurrentIndex(lines, p.Selected);
        var children = new List<Element?>(((end - offset) * 3) + 4);
        for (var i = offset; i < end; i++)
        {
            AddLine(children, p, palette, px, lines[i], top - shift, hover == lines[i].Id);
        }

        if (p.ClipBottomFromBottom is { } clipFromBottom)
        {
            var rows = ClipRows(children, px, palette, p.Height - clipFromBottom, p.BandLeft, p.BandRight);
            children.Clear();
            children.Add(rows);
        }

        if (focusRing)
        {
            var ringLine = lines[current >= offset && current < end ? current : offset];
            var ringTop = top + RelTop(ringLine) - shift;
            var x0 = px.Snap(p.BandLeft);
            var x1 = px.Snap(p.BandRight);
            var y0 = px.Snap(ringTop);
            var y1 = px.Snap(ringTop + BandHeight(ringLine));
            var thickness = px.Stroke(palette.IsHighContrast ? BassoonMetrics.FocusRingHighContrast : BassoonMetrics.FocusRing);
            children.Add(Border(null)
                .BorderThickness(thickness)
                .BorderBrush(BassoonBrushes.Solid(palette.FocusRing))
                .Width(x1 - x0)
                .Height(y1 - y0)
                .Canvas(x0, y0)
                .IsHitTestVisible(false)
                .AccessibilityHidden()
                .WithKey("ring"));
        }

        int? HitAt(double y, int atOffset)
        {
            var atShift = RelTop(lines[atOffset]);
            for (var i = atOffset; i < count; i++)
            {
                var bandTop = top + RelTop(lines[i]) - atShift;
                var bandBottom = top + RelBottom(lines[i]) - atShift;
                if (bandBottom > bottom + Epsilon || y < bandTop)
                {
                    return null;
                }

                // Each band also owns the one-DIP gap under it, so the hover never flickers off
                // between rows.
                if (y < bandBottom + BassoonMetrics.RowPitch - BassoonMetrics.RowBandHeight)
                {
                    return i;
                }
            }

            return null;
        }

        void Hover(string? id)
        {
            if (live.Hover != id)
            {
                live.Hover = id;
                setHover(id);
            }
        }

        void ScrollTo(int next)
        {
            next = Math.Clamp(next, 0, max);
            if (next != offset)
            {
                p.OnScroll(next);
            }
        }

        void Select(int index)
        {
            if (index != current)
            {
                p.OnSelect(lines[index]);
            }

            if (index < offset)
            {
                ScrollTo(index);
            }
            else if (index >= end)
            {
                ScrollTo(FirstOffsetShowing(lines, index, room));
            }
        }

        int? Page(int step)
        {
            var from = current < 0 ? offset : current;
            var to = Math.Clamp(from + (step * Math.Max(1, end - offset - 1)), 0, count - 1);
            return NextRow(lines, to - step, step) ?? NextRow(lines, to + step, -step);
        }

        var hitLeft = px.Snap(p.BandLeft);
        var hit = Border(null)
            .Set(b =>
            {
                b.FocusVisualPrimaryThickness = default;
                b.FocusVisualSecondaryThickness = default;
            })
            .Bg(BassoonColors.Transparent)
            .Width(px.Snap(p.BandRight) - hitLeft)
            .Height(room)
            .Canvas(hitLeft, top)
            .IsTabStop(true)
            .AutomationName(p.Name)
            .ItemStatus(current >= 0 ? lines[current].Text : string.Empty)
            .OnPointerPressed((sender, e) =>
            {
                var element = (UIElement)sender;
                var point = e.GetCurrentPoint(element);
                var y = top + point.Position.Y;
                e.Handled = true;
                element.Focus(FocusState.Pointer);
                setFocusRing(false);

                // Other buttons only focus the list; a right-click selects its row as the menu opens.
                if (!point.Properties.IsLeftButtonPressed || HitAt(y, offset) is not { } index)
                {
                    return;
                }

                var now = Environment.TickCount64;
                var isDouble = index == live.LastPressIndex && now - live.LastPressMs <= DoubleClickMs;
                live.LastPressIndex = isDouble ? -1 : index;
                live.LastPressMs = now;
                p.OnSelect(lines[index]);
                if (isDouble && lines[index].Kind == ListLineKind.Row)
                {
                    p.OnActivate?.Invoke(lines[index]);
                }
            })
            .OnPointerMoved((sender, e) =>
            {
                var y = top + e.GetCurrentPoint((UIElement)sender).Position.Y;
                live.PointerY = y;
                Hover(HitAt(y, offset) is { } index ? lines[index].Id : null);
            })
            .OnPointerExited((_, _) =>
            {
                live.PointerY = null;
                Hover(null);
            })
            .OnRightTapped((sender, e) =>
            {
                var element = (UIElement)sender;
                var at = e.GetPosition(element);
                if (p.OnContext is not { } context
                    || HitAt(top + at.Y, offset) is not { } index
                    || lines[index].Kind != ListLineKind.Row)
                {
                    return;
                }

                e.Handled = true;
                Select(index);
                context(lines[index], new ContextAnchor(new Point(hitLeft + at.X, top + at.Y), false, element));
            })
            .OnPointerWheelChanged((sender, e) =>
            {
                e.Handled = true;
                live.Wheel += e.GetCurrentPoint((UIElement)sender).Properties.MouseWheelDelta;
                var notches = live.Wheel / WheelNotch;
                live.Wheel -= notches * WheelNotch;
                var next = Math.Clamp(offset - (int)(notches * BassoonMetrics.WheelRowsPerNotch), 0, max);
                if (next == offset)
                {
                    return;
                }

                p.OnScroll(next);
                if (live.PointerY is { } y)
                {
                    Hover(HitAt(y, next) is { } index ? lines[index].Id : null);
                }
            })
            .OnGotFocus((sender, _) => setFocusRing(KeyboardFocus.ShouldShow((UIElement)sender)))
            .OnLostFocus((_, _) => setFocusRing(false))
            .OnKeyDown((sender, e) =>
            {
                if (ContextMenus.IsMenuKey(e.Key))
                {
                    if (current >= 0 && lines[current].Kind == ListLineKind.Row && p.OnContext is { } context)
                    {
                        // Under the selected row, or at the list's edge when it is scrolled away.
                        e.Handled = true;
                        var below = Math.Clamp(top + RelBottom(lines[current]) - shift, top, bottom);
                        context(lines[current], new ContextAnchor(new Point(p.Pen, below), true, (UIElement)sender));
                    }

                    return;
                }

                if (e.Key == VirtualKey.Enter)
                {
                    if (current >= 0 && p.OnActivate is { } activate)
                    {
                        e.Handled = true;
                        activate(lines[current]);
                    }

                    return;
                }

                int? target;
                switch (e.Key)
                {
                    case VirtualKey.Down:
                        target = NextRow(lines, current, 1);
                        break;
                    case VirtualKey.Up:
                        target = current < 0 ? NextRow(lines, -1, 1) : NextRow(lines, current, -1);
                        break;
                    case VirtualKey.Home:
                        target = NextRow(lines, -1, 1);
                        break;
                    case VirtualKey.End:
                        target = NextRow(lines, count, -1);
                        break;
                    case VirtualKey.PageDown:
                        target = Page(1);
                        break;
                    case VirtualKey.PageUp:
                        target = Page(-1);
                        break;
                    default:
                        return;
                }

                e.Handled = true;
                setFocusRing(true);
                if (target is { } index)
                {
                    Select(index);
                }
            })
            .WithKey("hit");
        children.Add(hit);

        children.Add(Component<PaneScrollbar, PaneScrollbarProps>(new PaneScrollbarProps
        {
            PaneRight = p.ScrollbarPaneRight,
            Height = p.Height,
            Offset = offset,
            Visible = count - max,
            Total = count,
            LengthVisible = p.LengthVisible,
            LengthContent = p.LengthContent,
            TrackBottomFromBottom = p.ScrollTrackBottomFromBottom,
            DownFromBottom = p.ScrollDownFromBottom,
            OnScroll = ScrollTo,
        }).WithKey("scroll"));

        return Canvas([.. children]);
    }

    /// <summary>
    /// The rows cut off at <paramref name="y"/>, which may fall part way through a device pixel.
    /// A clip only ends cleanly on a pixel edge, so the rows clip at the edge below the cut and
    /// the part-covered pixel row is washed back toward the page by the share of it below the
    /// cut. The focus ring, the hit surface and the scrollbar stay outside the cut.
    /// </summary>
    private static Element ClipRows(List<Element?> rows, PixelSnap px, BassoonPalette palette, double y, double left, double right)
    {
        var device = y * px.Scale;
        var edge = Math.Ceiling(device - Epsilon);
        var wash = edge - device;
        if (wash > Epsilon)
        {
            var x0 = px.Snap(left);
            rows.Add(Rectangle()
                .Paint(BassoonBrushes.Solid(BassoonColors.WithOpacity(palette.Page, wash)))
                .Width(px.Snap(right) - x0)
                .Height(px.Hairline)
                .Canvas(x0, (edge - 1) / px.Scale)
                .IsHitTestVisible(false)
                .WithKey("cut"));
        }

        return Canvas([.. rows])
            .ClipTo(new Rect(0, 0, ClipWidth, edge / px.Scale))
            .WithKey("rows");
    }

    /// <summary>True when the lines don't all fit, so the list shows a scrollbar.</summary>
    public static bool Overflows(IReadOnlyList<ListLine> lines, double height)
        => Overflows(lines, BassoonMetrics.ListClipTop, height - BassoonMetrics.ListClipBottomFromBottom);

    /// <summary>True when the lines don't all fit a window from <paramref name="top"/> to <paramref name="bottom"/>.</summary>
    public static bool Overflows(IReadOnlyList<ListLine> lines, double top, double bottom)
        => lines.Count > 0 && FirstOffsetShowing(lines, lines.Count - 1, bottom - top) > 0;

    private static void AddLine(List<Element?> children, ListPaneProps p, BassoonPalette palette, PixelSnap px, ListLine line, double origin, bool hovered)
    {
        var baseline = origin + line.Baseline;
        var bandTop = origin + RelTop(line);
        var selected = p.Selected.Contains(line.Id);
        Color? band = selected ? palette.RowSelected : hovered ? palette.RowHover : null;
        if (band is { } fill)
        {
            children.Add(Band(px, p.BandLeft, bandTop, p.BandRight, bandTop + BandHeight(line), fill).WithKey("b:" + line.Id));
        }

        if (line.Kind == ListLineKind.GroupHeader)
        {
            children.Add(Line(px, line.Text, BassoonType.GroupHeader, palette.GroupHeader, p.HeaderPen, baseline, p.TextRight)
                .WithKey("t:" + line.Id));
            return;
        }

        if (line.Number is { } number)
        {
            var numberColor = selected ? palette.RowSelectedText : palette.TrackNumber;
            children.Add(Line(px, number.ToString("00", CultureInfo.InvariantCulture), BassoonType.TrackNumber, numberColor, p.NumberPen, baseline, null)
                .WithKey("n:" + line.Id));
        }

        // The playing song stays pink even when selected.
        var playing = line.Id == p.PlayingId;
        var color = playing ? palette.PlayingRow
            : selected ? palette.RowSelectedText
            : line.Number is null ? palette.Row
            : palette.GroupedRow;
        children.Add(Line(px, line.Text, BassoonType.Row, color, p.Pen, baseline, p.TextRight).WithKey("t:" + line.Id));
        if (line.Cells is { } cells && p.Columns is { } columns)
        {
            for (var i = 0; i < Math.Min(cells.Count, columns.Count); i++)
            {
                children.Add(Line(px, cells[i], BassoonType.Row, color, columns[i].Pen, baseline, columns[i].Right)
                    .WithKey("c" + i.ToString(CultureInfo.InvariantCulture) + ":" + line.Id));
            }
        }

        if (playing)
        {
            // Left of the first column: the title, or the track number in a grouped list. The
            // bars stand on the device row the title's baseline draws on, or the list's drop
            // below it. Like every equaliser they're the accent part way over what's under
            // them, so a band under the row tints them.
            var left = (line.Number is null ? p.Pen : p.NumberPen) - BassoonMetrics.PlayingRowBarsLeft;
            var bars = palette.IsHighContrast
                ? palette.PlayingGlyph
                : BassoonColors.Ink(palette.PlayingRow, band ?? palette.Page, BassoonColors.EqualizerStrength);
            children.Add(BassoonGlyphs.Bars(px, left, px.Snap(baseline + p.BarsDrop), BassoonMetrics.PlayingRowBars, bars).WithKey("p:" + line.Id));
        }

        if (hovered && p.HeartCentreX is { } heartX)
        {
            var (width, height) = BassoonGlyphs.Size(BassoonGlyph.RowHeart);
            var (x, ox) = px.Split(heartX - (width / 2));
            var (y, oy) = px.Split(baseline - BassoonMetrics.RowHeartAboveBaseline - (height / 2));
            children.Add(BassoonGlyphs.Draw(BassoonGlyph.RowHeart, px, palette.RowHeart, band ?? palette.Page, ox, oy, palette.IsHighContrast)
                .Canvas(x, y)
                .WithKey("heart"));
        }
    }

    private static Element Line(PixelSnap px, string text, TypeRole role, Color color, double pen, double baseline, double? right)
    {
        double? fade = right is { } r ? Math.Max(0, r - pen) : null;
        return BassoonType.Text(text, role, color, fade).Canvas(pen, px.TopForBaseline(role, baseline));
    }

    private static Element Band(PixelSnap px, double left, double top, double right, double bottom, Color fill)
    {
        var x0 = px.Snap(left);
        var x1 = px.Snap(right);
        var y0 = px.Snap(top);
        var y1 = px.Snap(bottom);
        return Rectangle().Paint(BassoonBrushes.Solid(fill)).Width(x1 - x0).Height(y1 - y0).Canvas(x0, y0)
            .IsHitTestVisible(false);
    }

    private static double Above(ListLine line) => line.Kind == ListLineKind.GroupHeader
        ? BassoonMetrics.SongsGroupBandAbove
        : BassoonMetrics.RowBandAboveBaseline;

    private static double BandHeight(ListLine line) => line.Kind == ListLineKind.GroupHeader
        ? BassoonMetrics.SongsGroupBandAbove + BassoonMetrics.SongsGroupBandBelow
        : BassoonMetrics.RowBandHeight;

    private static double RelTop(ListLine line) => line.Baseline - Above(line);

    private static double RelBottom(ListLine line) => RelTop(line) + BandHeight(line);

    /// <summary>The smallest offset whose window still shows line <paramref name="index"/> whole.</summary>
    private static int FirstOffsetShowing(IReadOnlyList<ListLine> lines, int index, double room)
    {
        var bottom = RelBottom(lines[index]);
        var k = index;
        while (k > 0 && bottom - RelTop(lines[k - 1]) <= room + Epsilon)
        {
            k--;
        }

        return k;
    }

    /// <summary>The first selected row, or -1.</summary>
    private static int CurrentIndex(IReadOnlyList<ListLine> lines, IReadOnlySet<string> selected)
    {
        if (selected.Count == 0)
        {
            return -1;
        }

        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].Kind == ListLineKind.Row && selected.Contains(lines[i].Id))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The next row after <paramref name="from"/> in direction <paramref name="step"/>, skipping group headers.</summary>
    private static int? NextRow(IReadOnlyList<ListLine> lines, int from, int step)
    {
        for (var i = from + step; i >= 0 && i < lines.Count; i += step)
        {
            if (lines[i].Kind == ListLineKind.Row)
            {
                return i;
            }
        }

        return null;
    }
}
