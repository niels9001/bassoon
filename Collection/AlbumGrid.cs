using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.UI.Xaml;
using Windows.Foundation;
using Windows.System;
using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

/// <summary>What an album tile's second caption line shows.</summary>
internal enum TileSecondLine
{
    Artist,

    /// <summary>The release year, when the grid shows one artist's albums.</summary>
    Year,

    /// <summary>"Artist, Year", in the ALBUMS view.</summary>
    ArtistAndYear,
}

internal sealed record AlbumGridProps
{
    public required IReadOnlyList<Album> Albums { get; init; }

    /// <summary>The grid's accessible name.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>The first column's art left edge.</summary>
    public double Left0 { get; init; }

    /// <summary>The pane edge the scrollbar hangs off; it also bounds the columns.</summary>
    public double PaneRight { get; init; }

    /// <summary>The page height in DIPs.</summary>
    public double Height { get; init; }

    /// <summary>The first drawn tile row.</summary>
    public int Offset { get; init; }

    public string? SelectedId { get; init; }

    /// <summary>What each tile's second caption line shows.</summary>
    public TileSecondLine SecondLine { get; init; }

    public TileGeometry Geometry { get; init; } = TileGeometry.Small;

    public bool NoShadow { get; init; }

    public Action<int> OnScroll { get; init; } = _ => { };

    public Action<Album> OnSelect { get; init; } = _ => { };

    /// <summary>Enter, a double click, or a click on a tile's play button.</summary>
    public Action<Album>? OnActivate { get; init; }

    /// <summary>A right-click, the menu key or Shift+F10 on a tile, which it selects first.</summary>
    public Action<Album, ContextAnchor>? OnContext { get; init; }
}

/// <summary>
/// The albums grid: rows of tiles that scroll by whole rows. Rows are drawn while their top is
/// above the pane's bottom edge, and a clip cuts the last one, as the original does. One
/// transparent surface takes the pointer, wheel, keyboard and focus for the whole grid.
/// </summary>
internal sealed class AlbumGrid : Component<AlbumGridProps>
{
    private const int WheelNotch = 120;
    private const int DoubleClickMs = 500;

    private sealed class Live
    {
        public string? Hover;
        public Point? Pointer;
        public int Wheel;
        public int PressIndex = -1;
        public bool PressOnPlay;
        public long LastPressMs = long.MinValue / 2;
        public int LastPressIndex = -1;
    }

    public override Element Render()
    {
        var p = Props;
        var palette = UseContext(BassoonContexts.Palette);
        var px = UseContext(BassoonContexts.Pixels);
        var entering = UseContext(BassoonContexts.PageSwitch)?.Into(BassoonPage.Collection);
        var (hover, setHover) = UseState<string?>(null);
        var (pressed, setPressed) = UseState<string?>(null);
        var (focusRing, setFocusRing) = UseState(false);
        var live = UseMemo(() => new Live());

        var albums = p.Albums;
        var count = albums.Count;
        var g = p.Geometry;
        var clipTop = BassoonMetrics.TileTop0 - BassoonMetrics.TileClipAbove;
        var clipBottom = p.Height - BassoonMetrics.AlbumsClipBottomFromBottom;
        if (count == 0 || clipBottom <= BassoonMetrics.TileTop0)
        {
            return Canvas();
        }

        var columns = Columns(p.Left0, p.PaneRight, g);
        var rows = (count + columns - 1) / columns;
        var fullRows = Math.Max(1, (int)Math.Floor((clipBottom - BassoonMetrics.TileTop0 - g.HitHeight) / g.PitchY) + 1);
        var max = Math.Max(0, rows - fullRows);
        var offset = Math.Clamp(p.Offset, 0, max);
        var current = -1;
        for (var i = 0; i < count; i++)
        {
            if (albums[i].Id == p.SelectedId)
            {
                current = i;
                break;
            }
        }

        double TileLeft(int index) => p.Left0 + (index % columns * g.PitchX);

        double TileTop(int index, int atOffset) => BassoonMetrics.TileTop0 + (((index / columns) - atOffset) * g.PitchY);

        var tiles = new List<Element?>(Math.Min(count, (fullRows + 1) * columns));
        for (var i = offset * columns; i < count; i++)
        {
            var top = TileTop(i, offset);
            if (top >= clipBottom)
            {
                break;
            }

            var album = albums[i];
            var state = album.Id != hover ? TileState.Normal
                : album.Id == pressed ? TileState.Pressed
                : TileState.Hover;
            tiles.Add(Component<AlbumTile, AlbumTileProps>(new AlbumTileProps
            {
                Album = album,
                Left = TileLeft(i),
                Top = top,
                Geometry = g,
                SecondLine = SecondLine(album, p.SecondLine),
                State = state,
                Selected = album.Id == p.SelectedId,
                NoShadow = p.NoShadow,
                MotionStart = entering,
                MotionIndex = i - (offset * columns),
            }).WithKey(album.Id));
        }

        var gridRight = p.Left0 + ((columns - 1) * g.PitchX) + g.Size;
        var clipLeft = p.Left0 - BassoonMetrics.TileClipAbove;
        var clipRight = gridRight + BassoonMetrics.TileClipAbove;
        var children = new List<Element?>(4)
        {
            Canvas([.. tiles])
                .ClipTo(new Rect(clipLeft, clipTop, clipRight - clipLeft, clipBottom - clipTop))
                .IsHitTestVisible(false)
                .WithKey("tiles"),
        };

        if (focusRing)
        {
            var ringIndex = current >= offset * columns && TileTop(Math.Max(current, 0), offset) < clipBottom ? current : offset * columns;
            var outset = BassoonMetrics.TileFocusOutset;
            var x0 = px.Snap(TileLeft(ringIndex) - outset);
            var x1 = px.Snap(TileLeft(ringIndex) + g.Size + outset);
            var y0 = px.Snap(TileTop(ringIndex, offset) - outset);
            var y1 = px.Snap(Math.Min(TileTop(ringIndex, offset) + g.HitHeight, clipBottom));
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

        int? HitAt(Point point, int atOffset)
        {
            if (point.Y >= clipBottom || point.Y < BassoonMetrics.TileTop0 || point.X < p.Left0)
            {
                return null;
            }

            var column = (int)Math.Floor((point.X - p.Left0) / g.PitchX);
            var row = (int)Math.Floor((point.Y - BassoonMetrics.TileTop0) / g.PitchY);
            if (column >= columns
                || point.X - p.Left0 - (column * g.PitchX) >= g.Size
                || point.Y - BassoonMetrics.TileTop0 - (row * g.PitchY) >= g.HitHeight)
            {
                return null;
            }

            var index = ((row + atOffset) * columns) + column;
            return index < count ? index : null;
        }

        bool OnPlay(Point point, int index)
        {
            var dx = point.X - (TileLeft(index) + g.PlayLeft + BassoonMetrics.TilePlayCentreX);
            var dy = point.Y - (TileTop(index, offset) + g.PlayTop + BassoonMetrics.TilePlayCentreY);
            return (dx * dx) + (dy * dy) <= BassoonMetrics.TilePlayRadius * BassoonMetrics.TilePlayRadius;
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
                p.OnSelect(albums[index]);
            }

            var row = index / columns;
            if (row < offset)
            {
                ScrollTo(row);
            }
            else if (row >= offset + fullRows)
            {
                ScrollTo(row - fullRows + 1);
            }
        }

        void EndPress()
        {
            live.PressIndex = -1;
            live.PressOnPlay = false;
            setPressed(null);
        }

        var hitLeft = px.Snap(p.Left0);
        var hitTop = px.Snap(BassoonMetrics.TileTop0);
        var hit = Border(null)
            .Set(b =>
            {
                b.FocusVisualPrimaryThickness = default;
                b.FocusVisualSecondaryThickness = default;
            })
            .Bg(BassoonColors.Transparent)
            .Width(px.Snap(gridRight) - hitLeft)
            .Height(Math.Max(0, px.Snap(clipBottom) - hitTop))
            .Canvas(hitLeft, hitTop)
            .IsTabStop(true)
            .AutomationName(p.Name)
            .ItemStatus(current >= 0 ? albums[current].Title : string.Empty)
            .OnPointerPressed((sender, e) =>
            {
                var element = (UIElement)sender;
                var pointer = e.GetCurrentPoint(element);
                var at = pointer.Position;
                var point = new Point(hitLeft + at.X, hitTop + at.Y);
                e.Handled = true;
                element.Focus(FocusState.Pointer);
                setFocusRing(false);

                // Other buttons only focus the grid; a right-click selects its tile as the menu opens.
                if (!pointer.Properties.IsLeftButtonPressed || HitAt(point, offset) is not { } index)
                {
                    return;
                }

                var now = Environment.TickCount64;
                var isDouble = index == live.LastPressIndex && now - live.LastPressMs <= DoubleClickMs;
                live.LastPressIndex = isDouble ? -1 : index;
                live.LastPressMs = now;
                if (isDouble && p.OnActivate is { } activate)
                {
                    activate(albums[index]);
                    return;
                }

                live.PressIndex = index;
                live.PressOnPlay = OnPlay(point, index);
                element.CapturePointer(e.Pointer);
                setPressed(albums[index].Id);
            })
            .OnPointerReleased((sender, e) =>
            {
                var element = (UIElement)sender;
                var at = e.GetCurrentPoint(element).Position;
                var point = new Point(hitLeft + at.X, hitTop + at.Y);
                var index = live.PressIndex;
                var onPlay = live.PressOnPlay;
                element.ReleasePointerCapture(e.Pointer);
                EndPress();
                if (index < 0 || HitAt(point, offset) != index)
                {
                    return;
                }

                e.Handled = true;
                Select(index);
                if (onPlay && OnPlay(point, index))
                {
                    p.OnActivate?.Invoke(albums[index]);
                }
            })
            .OnPointerCaptureLost((_, _) => EndPress())
            .OnPointerMoved((sender, e) =>
            {
                var at = e.GetCurrentPoint((UIElement)sender).Position;
                var point = new Point(hitLeft + at.X, hitTop + at.Y);
                live.Pointer = point;
                Hover(HitAt(point, offset) is { } index ? albums[index].Id : null);
            })
            .OnPointerExited((_, _) =>
            {
                live.Pointer = null;
                Hover(null);
            })
            .OnRightTapped((sender, e) =>
            {
                var element = (UIElement)sender;
                var at = e.GetPosition(element);
                var point = new Point(hitLeft + at.X, hitTop + at.Y);
                if (p.OnContext is not { } context || HitAt(point, offset) is not { } index)
                {
                    return;
                }

                e.Handled = true;
                Select(index);
                context(albums[index], new ContextAnchor(point, false, element));
            })
            .OnPointerWheelChanged((sender, e) =>
            {
                e.Handled = true;
                live.Wheel += e.GetCurrentPoint((UIElement)sender).Properties.MouseWheelDelta;
                var notches = live.Wheel / WheelNotch;
                live.Wheel -= notches * WheelNotch;
                var next = Math.Clamp(offset - (notches * BassoonMetrics.TileRowsPerNotch), 0, max);
                if (next == offset)
                {
                    return;
                }

                p.OnScroll(next);
                if (live.Pointer is { } point)
                {
                    Hover(HitAt(point, next) is { } index ? albums[index].Id : null);
                }
            })
            .OnGotFocus((sender, _) => setFocusRing(KeyboardFocus.ShouldShow((UIElement)sender)))
            .OnLostFocus((_, _) => setFocusRing(false))
            .OnKeyDown((sender, e) =>
            {
                if (ContextMenus.IsMenuKey(e.Key))
                {
                    if (current >= 0 && p.OnContext is { } context)
                    {
                        // Under the selected tile, or at the grid's edge when it is scrolled away.
                        e.Handled = true;
                        var below = Math.Clamp(TileTop(current, offset) + g.HitHeight, BassoonMetrics.TileTop0, clipBottom);
                        context(albums[current], new ContextAnchor(new Point(TileLeft(current), below), true, (UIElement)sender));
                    }

                    return;
                }

                if (e.Key == VirtualKey.Enter)
                {
                    if (current >= 0 && p.OnActivate is { } activate)
                    {
                        e.Handled = true;
                        activate(albums[current]);
                    }

                    return;
                }

                var from = current < 0 ? offset * columns : current;
                int target;
                switch (e.Key)
                {
                    case VirtualKey.Right:
                        target = current < 0 ? from : from + 1;
                        break;
                    case VirtualKey.Left:
                        target = current < 0 ? from : from - 1;
                        break;
                    case VirtualKey.Down:
                        target = current < 0 ? from : from + columns;
                        break;
                    case VirtualKey.Up:
                        target = current < 0 ? from : from - columns;
                        break;
                    case VirtualKey.Home:
                        target = 0;
                        break;
                    case VirtualKey.End:
                        target = count - 1;
                        break;
                    case VirtualKey.PageDown:
                        target = from + (fullRows * columns);
                        break;
                    case VirtualKey.PageUp:
                        target = from - (fullRows * columns);
                        break;
                    default:
                        return;
                }

                e.Handled = true;
                setFocusRing(true);
                Select(Math.Clamp(target, 0, count - 1));
            })
            .WithKey("hit");
        children.Add(hit);

        children.Add(Component<PaneScrollbar, PaneScrollbarProps>(new PaneScrollbarProps
        {
            PaneRight = p.PaneRight,
            Height = p.Height,
            Offset = offset,
            Visible = fullRows,
            Total = Math.Max(rows, fullRows),
            LengthVisible = BassoonMetrics.AlbumsVisibleHeight + (p.Height - BassoonMetrics.ReferenceHeight),
            LengthContent = g.ContentHeight(rows),
            OnScroll = ScrollTo,
        }).WithKey("scroll"));

        return Canvas([.. children]);
    }

    /// <summary>How many tile columns fit between <paramref name="left0"/> and the pane's scrollbar.</summary>
    public static int Columns(double left0, double paneRight, TileGeometry geometry)
    {
        var room = BassoonMetrics.ScrollbarLeft(paneRight) - left0 - geometry.Size;
        return Math.Max(1, (int)Math.Floor(room / geometry.PitchX) + 1);
    }

    private static string SecondLine(Album album, TileSecondLine line) => line switch
    {
        TileSecondLine.Year => album.Year?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
        TileSecondLine.ArtistAndYear => album.Year is { } year
            ? string.Create(CultureInfo.InvariantCulture, $"{album.Artist.Name}, {year}")
            : album.Artist.Name,
        _ => album.Artist.Name,
    };
}
