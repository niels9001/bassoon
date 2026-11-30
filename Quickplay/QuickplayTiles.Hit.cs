using Microsoft.UI.Xaml;
using Windows.Foundation;
using Windows.System;
using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

internal sealed partial class QuickplayTiles
{
    /// <summary>
    /// What the hit layer's handlers share between renders: the tile under the pointer, the tile
    /// a press started on, and the latest render's state setters.
    /// </summary>
    private sealed class Live
    {
        public int? Hover { get; set; }

        public int PressIndex { get; set; } = -1;

        public Action<int?> SetHover { get; set; } = _ => { };

        public Action<int?> SetPressed { get; set; } = _ => { };

        public Action<int> SetFocus { get; set; } = _ => { };

        public Action<bool> SetFocusRing { get; set; } = _ => { };
    }

    /// <summary>
    /// Which tile draws lit, and whether it draws pressed. A press keeps its tile lit only while
    /// the pointer is on that tile. Otherwise the hovered tile is lit, or the focused tile while
    /// the keyboard focus ring shows.
    /// </summary>
    private (int? Lit, bool Pressed) Lit(int? hover, int? pressed, int? focusTile)
    {
        var count = Math.Min(Props.Boxes.Count, Props.Albums.Count);
        if (Props.ForcedHover is { } forced && forced >= 0 && forced < count)
        {
            return (forced, Props.ForcedPress);
        }

        if (pressed is { } down)
        {
            return hover == down ? (down, true) : (null, false);
        }

        return (hover ?? focusTile, false);
    }

    /// <summary>
    /// Tile <paramref name="index"/>'s cell, which its frame, glow and caption are measured from:
    /// the large tile itself, or a small tile grown by half a DIP each way to whole DIPs.
    /// </summary>
    private BassoonQuickplay.Box Cell(int index)
    {
        var box = Props.Boxes[index];
        var left = box.Left + Props.OffsetX;
        if (index == 0)
        {
            return new(left, box.Top, box.Width, box.Height);
        }

        const double inset = BassoonQuickplay.SmallCellInset;
        return new(left - inset, box.Top - inset, box.Width + (2 * inset), box.Height + (2 * inset));
    }

    /// <summary>
    /// One transparent, focusable element over the column that finds the tile under the pointer.
    /// A click plays on mouse up, over the tile it started on. Pointer moves aren't handled, so
    /// the page still sees them and can pan.
    /// </summary>
    private Element HitLayer(PixelSnap px, int count, int focused, Live live)
    {
        var onPlay = Props.OnPlay;
        var onContext = Props.OnContext;
        var rightToLeft = Props.RightToLeft;
        var cells = new BassoonQuickplay.Box[count];
        double left = double.MaxValue, top = double.MaxValue, right = double.MinValue, bottom = double.MinValue;
        for (var i = 0; i < count; i++)
        {
            var cell = cells[i] = Cell(i);
            left = Math.Min(left, cell.Left);
            top = Math.Min(top, cell.Top);
            right = Math.Max(right, cell.Right);
            bottom = Math.Max(bottom, cell.Bottom);
        }

        var s = px.Scale;
        var hitLeft = Math.Floor(Device(left, s)) / s;
        var hitTop = Math.Floor(Device(top, s)) / s;
        var hitRight = Math.Ceiling(Device(right, s)) / s;
        var hitBottom = Math.Ceiling(Device(bottom, s)) / s;

        int? HitAt(Point at)
        {
            var x = hitLeft + at.X;
            var y = hitTop + at.Y;
            for (var i = 0; i < cells.Length; i++)
            {
                var c = cells[i];
                if (x >= c.Left && x < c.Right && y >= c.Top && y < c.Bottom)
                {
                    return i;
                }
            }

            return null;
        }

        void HoverTile(int? index)
        {
            if (live.Hover != index)
            {
                live.Hover = index;
                live.SetHover(index);
            }
        }

        void EndPress()
        {
            if (live.PressIndex >= 0)
            {
                live.PressIndex = -1;
                live.SetPressed(null);
            }
        }

        void Play(int index)
        {
            if (index >= 0 && index < count)
            {
                onPlay?.Invoke(index);
            }
        }

        return Border(null)
            .Set(b =>
            {
                b.FocusVisualPrimaryThickness = default;
                b.FocusVisualSecondaryThickness = default;
            })
            .Bg(BassoonColors.Transparent)
            .Width(hitRight - hitLeft)
            .Height(hitBottom - hitTop)
            .Canvas(hitLeft, hitTop)
            .IsTabStop(true)
            .AutomationName(Props.Name)
            .ItemStatus(TitleOf(focused))
            .OnPointerPressed((sender, e) =>
            {
                var element = (UIElement)sender;
                var point = e.GetCurrentPoint(element);
                if (!point.Properties.IsLeftButtonPressed)
                {
                    return;
                }

                e.Handled = true;
                element.Focus(FocusState.Pointer);
                live.SetFocusRing(false);
                if (HitAt(point.Position) is { } index)
                {
                    live.SetFocus(index);
                    live.PressIndex = index;
                    element.CapturePointer(e.Pointer);
                    live.SetPressed(index);
                    HoverTile(index);
                }
            })
            .OnPointerReleased((sender, e) =>
            {
                var index = live.PressIndex;
                if (index < 0)
                {
                    return;
                }

                var element = (UIElement)sender;
                var at = e.GetCurrentPoint(element).Position;
                element.ReleasePointerCapture(e.Pointer);
                EndPress();
                if (HitAt(at) == index)
                {
                    e.Handled = true;
                    Play(index);
                }
            })
            .OnPointerCaptureLost((_, _) => EndPress())
            .OnPointerMoved((sender, e) => HoverTile(HitAt(e.GetCurrentPoint((UIElement)sender).Position)))
            .OnPointerExited((_, _) => HoverTile(null))
            .OnRightTapped((sender, e) =>
            {
                var element = (UIElement)sender;
                if (onContext is not { } context || HitAt(e.GetPosition(element)) is not { } index)
                {
                    return;
                }

                // The strip may be gliding, so the menu opens where the pointer is in the window.
                e.Handled = true;
                live.SetFocus(index);
                context(index, new ContextAnchor(e.GetPosition(null), false, element));
            })
            .OnGotFocus((sender, _) => live.SetFocusRing(KeyboardFocus.ShouldShow((UIElement)sender)))
            .OnLostFocus((_, _) => live.SetFocusRing(false))
            .OnKeyDown((sender, e) =>
            {
                if (ContextMenus.IsMenuKey(e.Key))
                {
                    if (onContext is { } context)
                    {
                        // Under the focused tile, wherever the strip has panned it to.
                        e.Handled = true;
                        var element = (UIElement)sender;
                        var cell = cells[focused];
                        var at = element.TransformToVisual(null).TransformPoint(new Point(cell.Left - hitLeft, cell.Bottom - hitTop));
                        live.SetFocusRing(true);
                        context(focused, new ContextAnchor(at, true, element));
                    }

                    return;
                }

                if (e.Key is VirtualKey.Enter or VirtualKey.Space)
                {
                    e.Handled = true;
                    Play(focused);
                    return;
                }

                // Left and Right follow the tiles on screen, so in a column that runs leftwards
                // Left moves on to the next tile.
                var onward = rightToLeft ? VirtualKey.Left : VirtualKey.Right;
                int? next = e.Key switch
                {
                    VirtualKey.Down => focused + 1,
                    VirtualKey.Up => focused - 1,
                    VirtualKey.Left or VirtualKey.Right => e.Key == onward ? focused + 1 : focused - 1,
                    VirtualKey.Home => 0,
                    VirtualKey.End => count - 1,
                    _ => null,
                };
                if (next is { } target)
                {
                    e.Handled = true;
                    live.SetFocusRing(true);
                    live.SetFocus(Math.Clamp(target, 0, count - 1));
                }
            });
    }
}
