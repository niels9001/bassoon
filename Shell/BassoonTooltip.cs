using System.Collections.Generic;
using Microsoft.UI.Dispatching;
using Windows.Foundation;
using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

/// <summary>
/// What the tooltip layer draws: the text, the cursor it opened at, and whether it shows.
/// <paramref name="PressedAt"/> is the <see cref="MotionClock"/> reading at which a press on the
/// tip's control closed it, for the tips that fade out linearly from mouse-down.
/// </summary>
internal readonly record struct TooltipState(string? Text, Point At, bool Visible, long? PressedAt = null);

/// <summary>
/// Owns the one custom tooltip in the window. Controls report pointer enter, move and leave;
/// the service runs the hover delay and publishes what <see cref="BassoonTooltipLayer"/> draws.
/// </summary>
/// <remarks>
/// The look is not the WinUI <c>ToolTip</c>: a flat box with a warm border and a soft glow,
/// opened above and right of the cursor, or below it when there's no room above. Call it from
/// the UI thread.
/// </remarks>
internal sealed class BassoonTooltipService
{
    public static readonly Context<BassoonTooltipService?> Context = new(null, "BassoonTooltips");

    private static readonly object Pinned = new();

    private readonly DispatcherQueueTimer _timer;
    private object? _owner;
    private string? _text;
    private Point _at;

    public BassoonTooltipService(DispatcherQueue dispatcher)
    {
        _timer = dispatcher.CreateTimer();
        _timer.IsRepeating = false;
        _timer.Interval = BassoonMotion.Ms(BassoonMotion.TooltipDelayMs);
        _timer.Tick += OnTick;
    }

    public TooltipState Current { get; private set; }

    public event Action<TooltipState>? Changed;

    /// <summary>The pointer entered <paramref name="owner"/>; its tip opens after the hover delay.</summary>
    public void Enter(object owner, string text, Point at)
    {
        if (ReferenceEquals(owner, _owner) && text == _text)
        {
            Move(owner, at);
            return;
        }

        Hide();
        _owner = owner;
        _text = text;
        _at = at;
        _timer.Start();
    }

    /// <summary>The pointer moved over <paramref name="owner"/>. A pending tip opens where the pointer rests.</summary>
    public void Move(object owner, Point at)
    {
        if (ReferenceEquals(owner, _owner) && !Current.Visible)
        {
            _at = at;
        }
    }

    /// <summary>The pointer left <paramref name="owner"/>, or pressed it. Its tip closes and stays closed until the next enter.</summary>
    public void Leave(object owner)
    {
        if (ReferenceEquals(owner, _owner))
        {
            Hide();
        }
    }

    /// <summary>
    /// <paramref name="owner"/> was pressed, for the controls whose tip fades out linearly from
    /// mouse-down instead of closing at <see cref="Leave"/>'s quicker pace. A pending tip is
    /// dropped, and neither comes back until the next enter.
    /// </summary>
    public void Press(object owner)
    {
        if (!ReferenceEquals(owner, _owner))
        {
            return;
        }

        var visible = Current.Visible;
        _timer.Stop();
        _owner = null;
        _text = null;
        if (visible)
        {
            Publish(Current with { Visible = false, PressedAt = MotionClock.Now });
        }
    }

    /// <summary>
    /// Opens a tip at once, as if the pointer had rested at <paramref name="at"/>, and keeps it
    /// open until a control reports a pointer. Fidelity captures use it.
    /// </summary>
    public void Show(string text, Point at)
    {
        _timer.Stop();
        _owner = Pinned;
        _text = text;
        _at = at;
        Publish(new TooltipState(text, at, Visible: true));
    }

    private void Hide()
    {
        _timer.Stop();
        _owner = null;
        _text = null;
        if (Current.Visible)
        {
            Publish(Current with { Visible = false });
        }
    }

    private void OnTick(DispatcherQueueTimer sender, object args)
    {
        if (_owner is not null && _text is not null)
        {
            Publish(new TooltipState(_text, _at, Visible: true));
        }
    }

    private void Publish(TooltipState state)
    {
        Current = state;
        Changed?.Invoke(state);
    }
}

/// <summary>
/// Draws the window's tooltip above everything else. It never takes input and is hidden from
/// UI Automation, because each control already exposes the same text as its name.
/// </summary>
internal sealed class BassoonTooltipLayer : Component
{
    public override Element Render()
    {
        var service = UseContext(BassoonTooltipService.Context);
        var palette = UseContext(BassoonContexts.Palette);
        var reduced = UseContext(BassoonContexts.ReducedMotion);
        var px = UseContext(BassoonContexts.Pixels);
        var client = UseContext(BassoonContexts.Client);
        var (windowWidth, windowHeight) = UseExternalStore(client.Subscribe, () => client.Size);
        var (tip, setTip) = UseState(service?.Current ?? default);
        var (_, bump) = UseReducer(0);

        UseEffect(() =>
        {
            if (service is null)
            {
                return () => { };
            }

            void OnChanged(TooltipState state) => setTip(state);
            service.Changed += OnChanged;
            return () => service.Changed -= OnChanged;
        }, service ?? (object)palette);

        // A press fades the tip out linearly, read from the motion clock every frame: an
        // implicit transition can't run linear.
        var pressSeconds = (reduced ? BassoonMotion.ReducedMs : BassoonMotion.TooltipPressFadeMs) / 1000.0;
        long? pressEnd = tip.PressedAt is { } pressedAt ? pressedAt + MotionClock.Ticks(pressSeconds) : null;
        UseEffect(FrameClock.Until(pressEnd, () => bump(static n => n + 1)), pressEnd);
        var pressOpacity = tip.PressedAt is { } from ? 1 - FrameClock.Progress(FrameClock.Since(from), 0, pressSeconds) : 1;
        var on = tip.Visible || (tip.PressedAt is not null && pressOpacity > 0);

        var text = tip.Text ?? string.Empty;
        var width = TooltipBox.Width(text);
        var height = BassoonMetrics.TooltipHeight;
        var (left, top) = TooltipBox.Place(tip.At, width, height, windowWidth, windowHeight);
        left = px.Snap(left);
        top = px.Snap(top);

        var glow = palette.ShowGlow ? TooltipGlow.For(width, height, px) : null;
        var pad = glow is null ? 0 : -glow.Left;

        var frame = Border(null)
            .Background(BassoonBrushes.Solid(palette.TooltipFill))
            .BorderBrush(BassoonBrushes.Solid(palette.TooltipBorder))
            .BorderThickness(px.Stroke(BassoonMetrics.TooltipBorder))
            .Width(width)
            .Height(height)
            .Canvas(pad, pad)
            .WithKey("frame");

        var label = BassoonType.Text(text, BassoonType.Tooltip, palette.TooltipText)
            .Canvas(
                pad + BassoonMetrics.TooltipTextPen,
                pad + px.TopForBaseline(BassoonType.Tooltip, top + BassoonMetrics.TooltipBaseline) - top)
            .WithKey("label");

        Element[] layers = glow is null
            ? [frame, label]
            :
            [
                Border(null).Background(glow.Brush).Width(glow.Width).Height(glow.Height).WithKey("glow"),
                frame,
                label,
            ];

        var fadeIn = reduced ? BassoonMotion.ReducedMs : BassoonMotion.TooltipFadeInMs;
        var fadeOut = reduced ? BassoonMotion.ReducedMs : BassoonMotion.TooltipFadeOutMs;
        var opacity = on ? 1.0 : 0.0;

        // Two faders: the outer one is quick, so a tip closes quickly; the inner one is slow, so
        // a tip opens slowly. Each applies one fixed duration in both directions. While a press
        // fades the tip, both hold it on and the wrapper around them does the fade.
        var box = Canvas(layers)
            .Width(width + (2 * pad))
            .Height(height + (2 * pad))
            .Opacity(opacity)
            .OpacityTransition(BassoonMotion.Ms(fadeIn))
            .WithKey("box");

        var fader = Border(box)
            .Opacity(opacity)
            .OpacityTransition(BassoonMotion.Ms(fadeOut))
            .WithKey("fader");

        // A pooled border can arrive still carrying another element's opacity transition, which
        // would smooth the linear fade into a lagging curve, so clear it on every render.
        var press = Border(fader)
            .Opacity(pressOpacity)
            .Set(static b => b.OpacityTransition = null)
            .Canvas(left - pad, top - pad)
            .WithKey("press");

        // The window hides whatever reaches past its client area, and so does this layer: a tip
        // held at the right margin snaps a third of a DIP right at 150 %, and its glow's faint
        // tail would run one pixel past the window.
        var clip = windowWidth > 0 && windowHeight > 0 ? new Rect(0, 0, windowWidth, windowHeight) : (Rect?)null;
        return Canvas(press)
            .IsHitTestVisible(false)
            .ClipTo(clip)
            .AccessibilityHidden();
    }
}

/// <summary>A tooltip box's size, and where it opens for a cursor.</summary>
internal static class TooltipBox
{
    /// <summary>The box's width, in DIPs: the text's whole-DIP advance plus the padding.</summary>
    public static double Width(string text)
        => Math.Round(TextMeasure.Width(text, BassoonType.Tooltip), MidpointRounding.AwayFromZero) + BassoonMetrics.TooltipWidthPad;

    /// <summary>
    /// The box's top-left corner for a cursor at <paramref name="at"/>: right of the cursor and
    /// below it, or above it when the box would reach past
    /// <see cref="BassoonMetrics.TooltipEdgeMargin"/> from the window's bottom edge. It never
    /// reaches past that margin on the right either.
    /// </summary>
    public static (double Left, double Top) Place(Point at, double width, double height, double windowWidth, double windowHeight)
    {
        var margin = BassoonMetrics.TooltipEdgeMargin;
        var top = at.Y + BassoonMetrics.TooltipBelow;
        if (top + height > windowHeight - margin)
        {
            top = at.Y - BassoonMetrics.TooltipAbove;
        }

        top = Math.Max(margin, top);
        var left = Math.Max(margin, Math.Min(at.X + BassoonMetrics.TooltipOffsetX, windowWidth - margin - width));
        return (left, top);
    }
}

/// <summary>
/// The soft glow around a tooltip's box: the box's inside, without its border, blurred by a
/// small triangle. Only the part outside the box shows, because the box is opaque. Each glow is
/// rendered once per box size and scale, and shared.
/// </summary>
internal static class TooltipGlow
{
    [ThreadStatic]
    private static Dictionary<(int Width, int Height, double Scale), PlacedBrush>? _cache;

    /// <summary>
    /// The glow for a box of <paramref name="width"/> by <paramref name="height"/> DIPs whose
    /// top-left corner sits on a device pixel. It is placed relative to that corner.
    /// </summary>
    public static PlacedBrush For(double width, double height, PixelSnap px)
    {
        var scale = px.Scale;
        var columns = Pixels(width, scale);
        var rows = Pixels(height, scale);
        var cache = _cache ??= new();
        if (cache.TryGetValue((columns, rows, scale), out var glow))
        {
            return glow;
        }

        var border = px.StrokePixels(BassoonMetrics.TooltipBorder);
        var kernel = Kernel(scale);
        var pad = Math.Max(0, (kernel.Length / 2) - border);
        var across = Profile(columns, border, pad, kernel);
        var down = Profile(rows, border, pad, kernel);
        var color = BassoonColors.TooltipGlow;
        var pixels = new byte[across.Length * down.Length * 4];
        var o = 0;
        foreach (var y in down)
        {
            foreach (var x in across)
            {
                var a = BassoonColors.TooltipGlowOpacity * x * y;
                pixels[o++] = Channel(color.B, a);
                pixels[o++] = Channel(color.G, a);
                pixels[o++] = Channel(color.R, a);
                pixels[o++] = Channel(255, a);
            }
        }

        glow = new PlacedBrush(
            Bitmaps.Brush(pixels, across.Length, down.Length),
            -pad / scale,
            -pad / scale,
            across.Length / scale,
            down.Length / scale);
        cache[(columns, rows, scale)] = glow;
        return glow;
    }

    /// <summary>
    /// The blur's weights per device pixel, centre in the middle, summing to 1. At 100 % they
    /// are the measured taps; other scales sample the same triangle, stretched.
    /// </summary>
    private static double[] Kernel(double scale)
    {
        var taps = BassoonMetrics.TooltipGlowBlur;
        var centre = (taps.Length - 1) / 2.0;
        var radius = (int)Math.Ceiling(Math.Round((centre + 1) * scale, 9)) - 1;
        var weights = new double[(2 * radius) + 1];
        var sum = 0.0;
        for (var n = -radius; n <= radius; n++)
        {
            var u = centre + (n / scale);
            var i = (int)Math.Floor(u);
            var f = u - i;
            var w = (Tap(i) * (1 - f)) + (Tap(i + 1) * f);
            weights[n + radius] = w;
            sum += w;
        }

        for (var k = 0; k < weights.Length; k++)
        {
            weights[k] /= sum;
        }

        return weights;

        double Tap(int k) => k < 0 || k >= taps.Length ? 0 : taps[k];
    }

    /// <summary>
    /// The glow's strength in each device pixel across one side of a box <paramref name="box"/>
    /// pixels long, with <paramref name="pad"/> pixels of glow beyond each end.
    /// </summary>
    private static double[] Profile(int box, int border, int pad, double[] kernel)
    {
        var radius = kernel.Length / 2;
        var profile = new double[box + (2 * pad)];
        for (var c = 0; c < profile.Length; c++)
        {
            var i = c - pad;
            var q = 0.0;
            for (var n = -radius; n <= radius; n++)
            {
                var j = i - n;
                if (j >= border && j < box - border)
                {
                    q += kernel[n + radius];
                }
            }

            profile[c] = q;
        }

        return profile;
    }

    private static int Pixels(double dip, double scale) => (int)Math.Round(dip * scale, MidpointRounding.AwayFromZero);

    private static byte Channel(byte value, double alpha) => (byte)Math.Round(value * alpha, MidpointRounding.AwayFromZero);
}