using Microsoft.UI.Input;
using Microsoft.UI.Reactor.Elements;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Input;
using Windows.UI;
using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

/// <summary>
/// A chrome-free button: no background, border or template visuals, just a glyph or an
/// uppercase label whose colour moves between rest, hover and pressed.
/// </summary>
internal sealed record ChromeButtonProps
{
    /// <summary>The accessible name.</summary>
    public required string Name { get; init; }

    public BassoonGlyph? Glyph { get; init; }

    /// <summary>A second glyph drawn under <see cref="Glyph"/> in the same box, with its own colours.</summary>
    public BassoonGlyph? UnderGlyph { get; init; }

    public Color? UnderRest { get; init; }

    public Color? UnderHover { get; init; }

    public Color? UnderPressed { get; init; }

    public Color? UnderDisabled { get; init; }

    /// <summary>
    /// What the glyph is drawn over; null for the palette's page. Transparent when the glyph
    /// floats over a picture, so its strokes stay translucent instead of inking toward a page.
    /// </summary>
    public Color? Page { get; init; }

    public string? Label { get; init; }

    /// <summary>Shown by the window's tooltip service after the pointer rests on the button.</summary>
    public string? Tooltip { get; init; }

    /// <summary>
    /// A press fades the tooltip out linearly from mouse-down, as on the back and caption
    /// buttons, instead of closing it at the usual pace.
    /// </summary>
    public bool TipFadesOnPress { get; init; }

    public TypeRole Role { get; init; } = BassoonType.SmallLink;

    public required Color Rest { get; init; }

    public Color? Hover { get; init; }

    /// <summary>The colour shows as soon as the button goes down; the click fires when it comes up.</summary>
    public Color? Pressed { get; init; }

    public Color? Disabled { get; init; }

    /// <summary>A disabled button takes no input, so it never hovers or shows its tooltip.</summary>
    public bool IsEnabled { get; init; } = true;

    public Action? OnClick { get; init; }

    /// <summary>The hit box. NaN sizes to the content.</summary>
    public double Width { get; init; } = double.NaN;

    public double Height { get; init; } = double.NaN;

    /// <summary>Where the hit box sits in its parent.</summary>
    public Thickness Margin { get; init; }

    public HorizontalAlignment HAlign { get; init; } = HorizontalAlignment.Left;

    public VerticalAlignment VAlign { get; init; } = VerticalAlignment.Top;

    /// <summary>Where the glyph or label sits inside the hit box.</summary>
    public Thickness ContentMargin { get; init; }

    /// <summary>
    /// How far past <see cref="ContentMargin"/> the glyph is drawn: the fraction of its
    /// measured position that layout cannot place on a whole device pixel.
    /// </summary>
    public double GlyphOffsetX { get; init; }

    public double GlyphOffsetY { get; init; }

    public HorizontalAlignment ContentAlignment { get; init; } = HorizontalAlignment.Center;

    public VerticalAlignment ContentVerticalAlignment { get; init; } = VerticalAlignment.Center;

    public bool IsTabStop { get; init; } = true;

    /// <summary>Drawn and hoverable, but does nothing yet, so it stays out of the automation tree.</summary>
    public bool Inert { get; init; }

    /// <summary>Hover and press state driven from outside, for buttons that live in a non-client region.</summary>
    public bool ExternalHover { get; init; }

    public bool ExternalPressed { get; init; }

    /// <summary>The non-client region this button occupies, if any.</summary>
    public NonClientRegionKind? Region { get; init; }

    public string? HelpText { get; init; }

    /// <summary>Announced after the name, for example "Selected". Empty clears it.</summary>
    public string? ItemStatus { get; init; }

    /// <summary>The 1-based position in a group of related items, and the group's size.</summary>
    public (int Position, int Size)? PositionInSet { get; init; }

    /// <summary>
    /// Lets the glyph and its glow run past the left, right and bottom of the button's
    /// <see cref="Width"/> × <see cref="Height"/> box, for a glyph as large as its hit box. Only
    /// the box's top edge cuts them, so a box on the window's top edge is cut where the window
    /// cuts it, and a capture of the window keeps the window's size. The drawing sits at the
    /// box's top-left corner, moved by <see cref="ContentMargin"/>.
    /// </summary>
    public bool DrawsPastBox { get; init; }

    /// <summary>Keeps Now Playing's controls up while the pointer rests on this button.</summary>
    public bool HoldsChrome { get; init; }

    /// <summary>
    /// A soft glow drawn under the glyph at rest. Nothing is drawn while the button is disabled,
    /// in high contrast, or where the palette shows no glows.
    /// </summary>
    public GlyphGlowDef? Glow { get; init; }

    /// <summary>The glow while the pointer is over the button; <see cref="Glow"/> when unset.</summary>
    public GlyphGlowDef? GlowHover { get; init; }

    /// <summary>
    /// The glow while the button is held; <see cref="GlowHover"/> when unset.
    /// <see cref="GlyphGlowDef.None"/> drops the glow.
    /// </summary>
    public GlyphGlowDef? GlowPressed { get; init; }

    /// <summary>The glyph drawn while the pointer is over the button or holds it; <see cref="Glyph"/> when unset.</summary>
    public BassoonGlyph? GlyphHover { get; init; }
}

internal sealed class ChromeButton : Component<ChromeButtonProps>
{
    private static readonly string[] s_clearKeys =
    [
        "ButtonBackground", "ButtonBackgroundPointerOver", "ButtonBackgroundPressed", "ButtonBackgroundDisabled",
        "ButtonBorderBrush", "ButtonBorderBrushPointerOver", "ButtonBorderBrushPressed", "ButtonBorderBrushDisabled",
    ];

    /// <summary>Pins a layer to its cell's top-left corner, so a shorter glyph isn't centred in a taller one's cell.</summary>
    private static Element TopLeft(Element layer) =>
        layer.HAlign(HorizontalAlignment.Left).VAlign(VerticalAlignment.Top);

    public override Element Render()
    {
        var p = Props;
        var (hover, setHover) = UseState(false);
        var (pressed, setPressed) = UseState(false);
        var (focusRing, setFocusRing) = UseState(false);
        var px = UseContext(BassoonContexts.Pixels);
        var palette = UseContext(BassoonContexts.Palette);
        var regions = UseContext(NonClientRegions.Context);
        var tips = UseContext(BassoonTooltipService.Context);
        var tracker = UseRef<PointerTracker?>(null);
        tracker.Current ??= new PointerTracker();
        tracker.Current.SetHover = setHover;
        tracker.Current.SetPressed = setPressed;
        tracker.Current.SetFocusRing = setFocusRing;
        tracker.Current.Tips = tips;
        tracker.Current.TipText = p.Tooltip;
        tracker.Current.TipFadesOnPress = p.TipFadesOnPress;

        var host = UseRef<FrameworkElement?>(null);
        UseEffect(() =>
        {
            var fe = host.Current;
            if (regions is null || fe is null || p.Region is not { } kind)
            {
                return () => { };
            }

            regions.Register(fe, kind);
            return () => regions.Unregister(fe);
        }, regions, p.Region);

        var hold = UseContext(ChromeHold.Context);
        UseEffect(() =>
        {
            var fe = host.Current;
            if (hold is null || fe is null || !p.HoldsChrome)
            {
                return () => { };
            }

            hold.Add(fe);
            return () => hold.Remove(fe);
        }, hold, p.HoldsChrome);

        // A button that goes disabled under the pointer gets no exit event, so drop its state here.
        var t = tracker.Current;
        UseEffect(() =>
        {
            if (!p.IsEnabled)
            {
                t.Reset();
            }
        }, p.IsEnabled);

        // Held with the pointer off the control, a button shows its hover look; releasing there
        // cancels the click.
        var enabled = p.IsEnabled;
        var isHover = enabled && (hover || pressed || p.ExternalHover);
        var isPressed = enabled && ((pressed && hover) || p.ExternalPressed);
        var color = !enabled ? p.Disabled ?? p.Rest
            : isPressed ? p.Pressed ?? p.Hover ?? p.Rest
            : isHover ? p.Hover ?? p.Rest
            : p.Rest;

        var hc = palette.IsHighContrast;
        var page = p.Page ?? palette.Page;

        // A glow lies under the whole glyph and shows only around its ink. Its layer stays in
        // place while the state drops the glow, so hovering never remounts the glyph.
        var glows = !hc && palette.ShowGlow && (p.Glow ?? p.GlowHover ?? p.GlowPressed) is not null;
        var glowDef = !glows || !enabled ? null
            : isPressed ? p.GlowPressed ?? p.GlowHover ?? p.Glow
            : isHover ? p.GlowHover ?? p.Glow
            : p.Glow;
        var glow = GlyphGlow.For(glowDef, px);
        Color? fill = glow is null ? null : BassoonColors.Transparent;

        Element content = p.Glyph is { } glyph
            ? BassoonGlyphs.Draw(isHover && p.GlyphHover is { } hoverGlyph ? hoverGlyph : glyph, px, color, page, p.GlyphOffsetX, p.GlyphOffsetY, hc, fill)
            : BassoonType.Text(p.Label ?? string.Empty, p.Role, color);
        if (p.UnderGlyph is not null || glows)
        {
            Element? underLayer = null;
            if (p.UnderGlyph is { } under)
            {
                var underRest = p.UnderRest ?? color;
                var underColor = !enabled ? p.UnderDisabled ?? underRest
                    : isPressed ? p.UnderPressed ?? p.UnderHover ?? underRest
                    : isHover ? p.UnderHover ?? underRest
                    : underRest;
                underLayer = TopLeft(BassoonGlyphs.Draw(under, px, underColor, page, p.GlyphOffsetX, p.GlyphOffsetY, hc, fill)).WithKey("under");
            }

            // The glyphs and the glow share one origin, which layout puts on a whole device
            // pixel, so the glow's bitmap lands on the device grid.
            Element? glowLayer = glow is null
                ? null
                : TopLeft(Canvas(
                        Border(null)
                            .Background(glow.Brush)
                            .Width(glow.Width)
                            .Height(glow.Height)
                            .Canvas(glow.Left, glow.Top)))
                    .IsHitTestVisible(false)
                    .AccessibilityHidden()
                    .WithKey("glow");
            content = Grid(
                [GridSize.Auto],
                [GridSize.Auto],
                glowLayer,
                underLayer,
                TopLeft(content).WithKey("over"));
        }

        content = content
            .HAlign(p.ContentAlignment)
            .VAlign(p.ContentVerticalAlignment)
            .Margin(p.ContentMargin)
            .IsHitTestVisible(false);

        // A canvas arranges its child at the child's own size, so layout never clips a drawing
        // that is larger than the box.
        if (p.DrawsPastBox)
        {
            content = Canvas(content).IsHitTestVisible(false);
        }

        // Always wrapped, so showing the outline never remounts the glyph or label.
        Element? ring = focusRing
            ? Border(null)
                .BorderThickness(px.Stroke(palette.IsHighContrast ? BassoonMetrics.FocusRingHighContrast : BassoonMetrics.FocusRing))
                .BorderBrush(BassoonBrushes.Solid(palette.FocusRing))
                .IsHitTestVisible(false)
                .WithKey("focus")
            : null;
        var frame = Grid([GridSize.Star()], [GridSize.Star()], content.WithKey("content"), ring);
        if (p.DrawsPastBox && !double.IsNaN(p.Width) && !double.IsNaN(p.Height))
        {
            var reach = BassoonMetrics.PastBoxReach;
            var cut = new Windows.Foundation.Rect(-reach, 0, p.Width + (2 * reach), p.Height + reach);
            frame = frame.ClipTo(cut);
        }

        content = frame;

        var button = Button(content, p.OnClick)
            .IsEnabled(enabled)
            .BorderThickness(0)
            .Padding(0)
            .CornerRadius(0)
            .HorizontalContentAlignment(HorizontalAlignment.Stretch)
            .VerticalContentAlignment(VerticalAlignment.Stretch)
            .Resources(ClearChrome)
            .AutomationName(p.Name)
            .IsTabStop(p.IsTabStop)
            .Set(b => b.UseSystemFocusVisuals = false)
            .HAlign(p.HAlign)
            .VAlign(p.VAlign)
            .Margin(p.Margin)
            .OnMount(fe =>
            {
                host.Current = fe;
                t.Attach(fe);
            })
            .OnUnmount(fe =>
            {
                t.Detach(fe);
                if (ReferenceEquals(host.Current, fe))
                {
                    host.Current = null;
                }
            });

        if (p.HelpText is { } help)
        {
            button = button.HelpText(help);
        }

        if (p.ItemStatus is { } status)
        {
            button = button.ItemStatus(status);
        }

        if (p.PositionInSet is { } set)
        {
            button = button.PositionInSet(set.Position, set.Size);
        }

        if (p.Inert)
        {
            button = button.AccessibilityView(AccessibilityView.Raw);
        }

        if (!double.IsNaN(p.Width))
        {
            button = button.Width(p.Width);
        }

        if (!double.IsNaN(p.Height))
        {
            button = button.Height(p.Height);
        }

        return button;
    }

    /// <summary>Clears the button's background and border brushes in every state.</summary>
    internal static void ClearChrome(ResourceBuilder r)
    {
        var clear = BassoonBrushes.Solid(BassoonColors.Transparent);
        foreach (var key in s_clearKeys)
        {
            r.Set(key, clear);
        }
    }

    /// <summary>
    /// Listens with handledEventsToo, because Button marks press and release as handled. The
    /// handlers are created once and read the latest state setters, so re-renders never
    /// re-subscribe. Pooled buttons keep their handlers, so unmount always detaches. A press
    /// lasts until the release, wherever the pointer goes: Button captures the pointer, so the
    /// moves keep coming while it's held and say whether it's still over the control.
    /// </summary>
    private sealed class PointerTracker
    {
        private readonly PointerEventHandler _entered;
        private readonly PointerEventHandler _moved;
        private readonly PointerEventHandler _exited;
        private readonly PointerEventHandler _pressed;
        private readonly PointerEventHandler _released;
        private readonly PointerEventHandler _canceled;
        private readonly RoutedEventHandler _gotFocus;
        private readonly RoutedEventHandler _lostFocus;
        private bool _down;

        public PointerTracker()
        {
            _entered = (_, e) =>
            {
                SetHover?.Invoke(true);
                if (!_down && Tips is { } tips && TipText is { } text && e.Pointer.PointerDeviceType == PointerDeviceType.Mouse)
                {
                    tips.Enter(this, text, e.GetCurrentPoint(null).Position);
                }
            };
            _moved = (sender, e) =>
            {
                if (_down && sender is FrameworkElement fe)
                {
                    var at = e.GetCurrentPoint(fe).Position;
                    SetHover?.Invoke(at.X >= 0 && at.Y >= 0 && at.X < fe.ActualWidth && at.Y < fe.ActualHeight);
                }

                Tips?.Move(this, e.GetCurrentPoint(null).Position);
            };
            _exited = (_, _) =>
            {
                SetHover?.Invoke(false);
                Tips?.Leave(this);
            };
            _pressed = (sender, e) =>
            {
                if (TipFadesOnPress)
                {
                    Tips?.Press(this);
                }
                else
                {
                    Tips?.Leave(this);
                }

                SetFocusRing?.Invoke(false);
                if ((sender is UIElement el && e.GetCurrentPoint(el).Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonPressed)
                    || e.Pointer.PointerDeviceType != PointerDeviceType.Mouse)
                {
                    _down = true;
                    SetPressed?.Invoke(true);
                }
            };
            _released = (_, _) =>
            {
                _down = false;
                SetPressed?.Invoke(false);
            };
            _canceled = (_, _) =>
            {
                _down = false;
                SetHover?.Invoke(false);
                SetPressed?.Invoke(false);
                Tips?.Leave(this);
            };
            _gotFocus = (sender, _) => SetFocusRing?.Invoke(sender is Microsoft.UI.Xaml.Controls.Control c && KeyboardFocus.ShouldShow(c));
            _lostFocus = (_, _) => SetFocusRing?.Invoke(false);
        }

        public Action<bool>? SetHover { get; set; }

        public Action<bool>? SetPressed { get; set; }

        public Action<bool>? SetFocusRing { get; set; }

        public BassoonTooltipService? Tips { get; set; }

        public string? TipText { get; set; }

        public bool TipFadesOnPress { get; set; }

        public void Reset()
        {
            _down = false;
            SetHover?.Invoke(false);
            SetPressed?.Invoke(false);
            Tips?.Leave(this);
        }

        public void Attach(UIElement el)
        {
            el.AddHandler(UIElement.PointerEnteredEvent, _entered, true);
            el.AddHandler(UIElement.PointerMovedEvent, _moved, true);
            el.AddHandler(UIElement.PointerExitedEvent, _exited, true);
            el.AddHandler(UIElement.PointerPressedEvent, _pressed, true);
            el.AddHandler(UIElement.PointerReleasedEvent, _released, true);
            el.AddHandler(UIElement.PointerCaptureLostEvent, _released, true);
            el.AddHandler(UIElement.PointerCanceledEvent, _canceled, true);
            el.GotFocus += _gotFocus;
            el.LostFocus += _lostFocus;
        }

        public void Detach(UIElement el)
        {
            Tips?.Leave(this);
            el.RemoveHandler(UIElement.PointerEnteredEvent, _entered);
            el.RemoveHandler(UIElement.PointerMovedEvent, _moved);
            el.RemoveHandler(UIElement.PointerExitedEvent, _exited);
            el.RemoveHandler(UIElement.PointerPressedEvent, _pressed);
            el.RemoveHandler(UIElement.PointerReleasedEvent, _released);
            el.RemoveHandler(UIElement.PointerCaptureLostEvent, _released);
            el.RemoveHandler(UIElement.PointerCanceledEvent, _canceled);
            el.GotFocus -= _gotFocus;
            el.LostFocus -= _lostFocus;
        }
    }
}
