using System;
using System.Collections.Generic;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using static Microsoft.UI.Reactor.Factories;
using VirtualKey = Windows.System.VirtualKey;

namespace Bassoon;

/// <summary>One item of a <see cref="BassoonMenuRequest"/>.</summary>
internal sealed record BassoonMenuItem(string Label, Action? Invoke = null)
{
    public bool Enabled { get; init; } = true;

    /// <summary>Draws a rule between this item and the one above it.</summary>
    public bool SeparatorBefore { get; init; }

    /// <summary>Marks the item as the current choice, with a dot.</summary>
    public bool Checked { get; init; }
}

/// <summary>A menu to open with its top-left corner at <paramref name="At"/>, in window DIPs.</summary>
internal sealed record BassoonMenuRequest(Point At, IReadOnlyList<BassoonMenuItem> Items)
{
    /// <summary>The menu's accessible name.</summary>
    public string Name { get; init; } = "Menu";

    /// <summary>
    /// Opened from the keyboard: the first item starts highlighted, and the focus goes back with
    /// its outline showing when the menu closes.
    /// </summary>
    public bool FromKeyboard { get; init; }

    /// <summary>Where the focus goes when the menu closes.</summary>
    public UIElement? ReturnFocus { get; init; }
}

/// <summary>
/// The one open menu in the window. Any control opens one through the service; the shell's
/// <see cref="BassoonMenuLayer"/> draws it over every page.
/// </summary>
/// <remarks>
/// The menu is drawn in the window rather than in a popup, so a window capture shows it. Call
/// the service from the UI thread.
/// </remarks>
internal sealed class BassoonMenuService
{
    public static readonly Context<BassoonMenuService?> Context = new(null, "BassoonMenus");

    public BassoonMenuRequest? Current { get; private set; }

    public event Action<BassoonMenuRequest?>? Changed;

    public void Open(BassoonMenuRequest request)
    {
        Current = request;
        Changed?.Invoke(request);
    }

    /// <summary>
    /// Closes the open menu, if any, and gives the focus back to where it came from unless
    /// <paramref name="restoreFocus"/> is false.
    /// </summary>
    public void Close(bool restoreFocus = true)
    {
        if (Current is not { } closing)
        {
            return;
        }

        Current = null;
        Changed?.Invoke(null);
        if (restoreFocus)
        {
            closing.ReturnFocus?.Focus(closing.FromKeyboard ? FocusState.Keyboard : FocusState.Programmatic);
        }
    }
}

/// <summary>
/// Draws the open menu over the window and runs its input: the pointer highlights and invokes
/// items, the arrow keys, Home, End and an item's first letter move the highlight, Enter or
/// Space invokes it, and Escape, Tab or a press outside the box closes the menu.
/// </summary>
internal sealed class BassoonMenuLayer : Component
{
    public override Element Render()
    {
        var service = UseContext(BassoonMenuService.Context);
        var palette = UseContext(BassoonContexts.Palette);
        var px = UseContext(BassoonContexts.Pixels);
        var client = UseContext(BassoonContexts.Client);
        var (windowWidth, windowHeight) = UseExternalStore(client.Subscribe, () => client.Size);
        var version = UseRef(0);
        var (open, setOpen) = UseState<(BassoonMenuRequest? Request, int Version)>((service?.Current, 0));
        var (hot, setHot) = UseState(service?.Current is { FromKeyboard: true } first ? Step(first.Items, -1, 1) : -1);
        var armed = UseRef(-1);

        UseEffect(() =>
        {
            if (service is null)
            {
                return () => { };
            }

            void OnChanged(BassoonMenuRequest? request)
            {
                armed.Current = -1;
                setHot(request is { FromKeyboard: true } ? Step(request.Items, -1, 1) : -1);
                setOpen((request, ++version.Current));
            }

            service.Changed += OnChanged;
            return () => service.Changed -= OnChanged;
        }, service ?? (object)palette);

        if (open.Request is not { } request || service is null || request.Items.Count == 0)
        {
            return Canvas().IsHitTestVisible(false);
        }

        var items = request.Items;
        var pitch = BassoonMetrics.MenuItemPitch;
        var tops = new double[items.Count];
        var y = BassoonMetrics.MenuPadY;
        var textWidth = 0.0;
        for (var i = 0; i < items.Count; i++)
        {
            if (items[i].SeparatorBefore && i > 0)
            {
                y += (2 * BassoonMetrics.MenuSeparatorGap) + 1;
            }

            tops[i] = y;
            y += pitch;
            textWidth = Math.Max(textWidth, TextMeasure.Width(items[i].Label, BassoonType.Menu));
        }

        var width = Math.Max(BassoonMetrics.MenuMinWidth, Math.Ceiling(textWidth) + BassoonMetrics.MenuTextPen + BassoonMetrics.MenuRightPad);
        var height = y + BassoonMetrics.MenuPadY;
        var (left, top) = Place(request.At, width, height, windowWidth, windowHeight);
        left = px.Snap(left);
        top = px.Snap(top);
        var stroke = px.Stroke(1);

        var visuals = new List<Element>((items.Count * 3) + 3);
        if (!palette.IsHighContrast && !FidelityOptions.Current.NoShadows)
        {
            var shadow = MenuShadow.For(width, height, px.Scale);
            visuals.Add(Border(null)
                .Background(shadow.Brush)
                .Width(shadow.Width)
                .Height(shadow.Height)
                .Canvas(left + shadow.Left, top + shadow.Top)
                .WithKey("shadow"));
        }

        visuals.Add(Border(null)
            .Background(BassoonBrushes.Solid(palette.MenuBackground))
            .BorderBrush(BassoonBrushes.Solid(palette.MenuBorder))
            .BorderThickness(stroke)
            .Width(width)
            .Height(height)
            .Canvas(left, top)
            .WithKey("box"));

        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var rowTop = px.Snap(top + tops[i]);
            if (item.SeparatorBefore && i > 0)
            {
                visuals.Add(Rectangle()
                    .Paint(BassoonBrushes.Solid(palette.MenuRule))
                    .Width(width - (2 * stroke))
                    .Height(stroke)
                    .Canvas(left + stroke, px.Snap(top + tops[i] - BassoonMetrics.MenuSeparatorGap - 1))
                    .WithKey($"rule{i}"));
            }

            var isHot = i == hot && item.Enabled;
            if (isHot)
            {
                visuals.Add(Rectangle()
                    .Paint(BassoonBrushes.Solid(palette.MenuHover))
                    .Width(width - (2 * stroke))
                    .Height(px.Snap(top + tops[i] + pitch) - rowTop)
                    .Canvas(left + stroke, rowTop)
                    .WithKey("hot"));
            }

            var ink = !item.Enabled ? palette.MenuTextDisabled : isHot ? palette.MenuHoverText : palette.MenuText;
            if (item.Checked)
            {
                var size = BassoonMetrics.MenuCheckSize;
                visuals.Add(Ellipse()
                    .Paint(BassoonBrushes.Solid(ink))
                    .Width(size)
                    .Height(size)
                    .Canvas(left + BassoonMetrics.MenuCheckLeft, px.Snap(top + tops[i] + ((pitch - size) / 2)))
                    .WithKey($"check{i}"));
            }

            visuals.Add(BassoonType.Text(item.Label, BassoonType.Menu, ink)
                .Canvas(left + BassoonMetrics.MenuTextPen, px.TopForBaseline(BassoonType.Menu, top + tops[i] + BassoonMetrics.MenuBaseline))
                .WithKey($"text{i}"));
        }

        int RowAt(double dy)
        {
            for (var i = 0; i < items.Count; i++)
            {
                if (dy >= tops[i] && dy < tops[i] + pitch)
                {
                    return items[i].Enabled ? i : -1;
                }
            }

            return -1;
        }

        void Invoke(int index)
        {
            if (index < 0 || index >= items.Count || !items[index].Enabled)
            {
                return;
            }

            service.Close();
            items[index].Invoke?.Invoke();
        }

        var hotItem = hot >= 0 && hot < items.Count ? items[hot] : null;
        var surface = Border(null)
            .Set(b =>
            {
                b.FocusVisualPrimaryThickness = default;
                b.FocusVisualSecondaryThickness = default;
            })
            .Bg(BassoonColors.Transparent)
            .Width(width)
            .Height(height)
            .Canvas(left, top)
            .IsTabStop(true)
            .AutomationName(hotItem?.Label ?? request.Name)
            .HelpText(request.Name)
            .ItemStatus(hotItem is { Checked: true } ? "Current" : string.Empty)
            .OnMount(element =>
            {
                var state = request.FromKeyboard ? FocusState.Keyboard : FocusState.Programmatic;
                element.DispatcherQueue.TryEnqueue(() => element.Focus(state));
            })
            .OnPointerMoved((sender, e) => setHot(RowAt(e.GetCurrentPoint((UIElement)sender).Position.Y)))
            .OnPointerExited((_, _) => setHot(-1))
            .OnPointerPressed((sender, e) =>
            {
                e.Handled = true;
                armed.Current = RowAt(e.GetCurrentPoint((UIElement)sender).Position.Y);
            })
            .OnPointerReleased((sender, e) =>
            {
                e.Handled = true;
                var row = RowAt(e.GetCurrentPoint((UIElement)sender).Position.Y);
                var pressed = armed.Current;
                armed.Current = -1;
                if (row >= 0 && row == pressed)
                {
                    Invoke(row);
                }
            })
            .OnPointerWheelChanged((_, e) => e.Handled = true)
            .OnLostFocus((_, _) => service.Close(restoreFocus: false))
            .OnKeyDown((_, e) =>
            {
                switch (e.Key)
                {
                    case VirtualKey.Down:
                        setHot(Step(items, hot, 1));
                        break;
                    case VirtualKey.Up:
                        setHot(Step(items, hot < 0 ? items.Count : hot, -1));
                        break;
                    case VirtualKey.Home:
                        setHot(Step(items, -1, 1));
                        break;
                    case VirtualKey.End:
                        setHot(Step(items, items.Count, -1));
                        break;
                    case VirtualKey.Enter or VirtualKey.Space:
                        Invoke(hot);
                        break;
                    case VirtualKey.Escape or VirtualKey.Tab:
                        service.Close();
                        break;
                    case >= VirtualKey.A and <= VirtualKey.Z:
                        setHot(Match(items, hot, (char)('a' + (e.Key - VirtualKey.A))));
                        break;
                    default:
                        return;
                }

                e.Handled = true;
            })
            .WithKey($"surface{open.Version}");
        if (hotItem is not null)
        {
            surface = surface.PositionInSet(hot + 1, items.Count);
        }

        // A press anywhere outside the box closes the menu and goes no further.
        var dismiss = Border(null)
            .Bg(BassoonColors.Transparent)
            .Width(windowWidth)
            .Height(windowHeight)
            .OnPointerPressed((_, e) =>
            {
                e.Handled = true;
                service.Close();
            })
            .OnPointerWheelChanged((_, e) => e.Handled = true)
            .AccessibilityHidden()
            .WithKey("dismiss");

        return Canvas(
            dismiss,
            Canvas([.. visuals]).IsHitTestVisible(false).AccessibilityHidden().WithKey("visuals"),
            surface);
    }

    /// <summary>
    /// The menu's top-left corner: at the point, or above it when there's no room below, and
    /// kept inside the window.
    /// </summary>
    internal static (double Left, double Top) Place(Point at, double width, double height, double windowWidth, double windowHeight)
    {
        var margin = BassoonMetrics.MenuEdgeMargin;
        var top = at.Y + height > windowHeight - margin ? at.Y - height : at.Y;
        top = Math.Min(top, windowHeight - margin - height);
        var left = Math.Min(at.X, windowWidth - margin - width);
        return (Math.Max(margin, left), Math.Max(margin, top));
    }

    /// <summary>
    /// The next enabled item after <paramref name="from"/> in the direction of
    /// <paramref name="step"/>, wrapping round, or -1 when no item is enabled.
    /// </summary>
    internal static int Step(IReadOnlyList<BassoonMenuItem> items, int from, int step)
    {
        var n = items.Count;
        for (var k = 1; k <= n; k++)
        {
            var i = (((from + (step * k)) % n) + n) % n;
            if (items[i].Enabled)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The next enabled item after <paramref name="from"/> that starts with <paramref name="letter"/>, or <paramref name="from"/>.</summary>
    private static int Match(IReadOnlyList<BassoonMenuItem> items, int from, char letter)
    {
        var n = items.Count;
        for (var k = 1; k <= n; k++)
        {
            var i = (((from + k) % n) + n) % n;
            if (items[i].Enabled && items[i].Label.Length > 0 && char.ToLowerInvariant(items[i].Label[0]) == letter)
            {
                return i;
            }
        }

        return from;
    }
}

/// <summary>The menu box's soft shadow, cached by size.</summary>
internal static class MenuShadow
{
    [ThreadStatic] private static Dictionary<(int Width, int Height, double Scale), PlacedBrush>? t_cache;

    /// <summary>The shadow of a box <paramref name="width"/> by <paramref name="height"/> DIPs, placed relative to the box's top-left corner.</summary>
    public static PlacedBrush For(double width, double height, double scale)
    {
        var cache = t_cache ??= [];
        var w = (int)Math.Round(width * scale);
        var h = (int)Math.Round(height * scale);
        if (!cache.TryGetValue((w, h, scale), out var shadow))
        {
            var offset = BassoonMetrics.MenuShadowOffset * scale;
            var buffer = Shadows.BoxShadow(0, offset, w, h + offset, BassoonMetrics.MenuShadowSigma * scale, BassoonColors.MenuShadowOpacity);
            shadow = new PlacedBrush(
                Bitmaps.Brush(buffer.Pixels, buffer.Width, buffer.Height),
                buffer.Left / scale,
                buffer.Top / scale,
                buffer.Width / scale,
                buffer.Height / scale);
            cache[(w, h, scale)] = shadow;
        }

        return shadow;
    }
}
