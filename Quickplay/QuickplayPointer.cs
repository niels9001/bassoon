using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;

namespace Bassoon;

/// <summary>
/// Steers a <see cref="QuickplayPan"/> with the pointer. A move inside the pan zone sends the
/// strip to where it rests for the pointer's place across the window. A press in the zone holds
/// the pointer, so a drag keeps steering past the zone's edges, and the first move after the
/// release still counts wherever it is.
/// </summary>
/// <remarks>
/// Listens with handledEventsToo, so a move over a tile or the GO TO button still pans; a press
/// that something on the page has already handled doesn't hold. The handlers are created once,
/// so re-renders never re-subscribe.
/// </remarks>
internal sealed class QuickplayPointer
{
    private readonly PointerEventHandler _moved;
    private readonly PointerEventHandler _pressed;
    private readonly PointerEventHandler _released;
    private bool _held;
    private bool _armed;

    public QuickplayPointer(QuickplayPan pan)
    {
        Pan = pan;
        _moved = (sender, e) =>
        {
            if (sender is UIElement el)
            {
                Move(e.GetCurrentPoint(el).Position);
            }
        };
        _pressed = (sender, e) =>
        {
            if (sender is not UIElement el || e.Handled)
            {
                return;
            }

            var point = e.GetCurrentPoint(el);
            if (point.Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonPressed && InZone(point.Position))
            {
                _held = el.CapturePointer(e.Pointer);
            }
        };
        _released = (sender, e) =>
        {
            if (!_held)
            {
                return;
            }

            _held = false;
            _armed = true;
            (sender as UIElement)?.ReleasePointerCapture(e.Pointer);
        };
    }

    public QuickplayPan Pan { get; }

    /// <summary>The page's width, in DIPs.</summary>
    public double Width { get; set; }

    /// <summary>The page's height, in DIPs.</summary>
    public double Height { get; set; }

    /// <summary>The strip's width, in DIPs.</summary>
    public double StripWidth { get; set; }

    /// <summary>When set, the strip moves straight to its new rest instead of gliding there.</summary>
    public bool ReducedMotion { get; set; }

    /// <summary>Takes the pointer's x when the page loads, if it is known.</summary>
    public void Load(double? x)
    {
        if (x is { } value && Width > 0)
        {
            Pan.Fraction = value / Width;
        }
    }

    /// <summary>Puts the strip straight where it rests for the last pointer position.</summary>
    public void Jump()
    {
        if (Width > 0)
        {
            Pan.Jump(Rest());
        }
    }

    /// <summary>Sends the strip to where it rests for the last pointer position.</summary>
    public void Glide(bool animate)
    {
        if (Width > 0)
        {
            Pan.GlideTo(Rest(), animate);
        }
    }

    public void Attach(UIElement el)
    {
        el.AddHandler(UIElement.PointerMovedEvent, _moved, true);
        el.AddHandler(UIElement.PointerPressedEvent, _pressed, true);
        el.AddHandler(UIElement.PointerReleasedEvent, _released, true);
        el.AddHandler(UIElement.PointerCaptureLostEvent, _released, true);
    }

    public void Detach(UIElement el)
    {
        el.RemoveHandler(UIElement.PointerMovedEvent, _moved);
        el.RemoveHandler(UIElement.PointerPressedEvent, _pressed);
        el.RemoveHandler(UIElement.PointerReleasedEvent, _released);
        el.RemoveHandler(UIElement.PointerCaptureLostEvent, _released);
        _held = false;
        _armed = false;
    }

    private void Move(Point point)
    {
        if (Width <= 0 || !(_held || _armed || InZone(point)))
        {
            return;
        }

        _armed = false;
        Pan.Fraction = point.X / Width;
        Glide(!ReducedMotion);
    }

    private double Rest() => BassoonQuickplay.RestLeftFor(Width, StripWidth, Pan.Fraction);

    private bool InZone(Point point) =>
        point.X >= BassoonQuickplay.PanZoneSide
        && point.X < Width - BassoonQuickplay.PanZoneSide
        && point.Y >= BassoonQuickplay.PanZoneTop
        && point.Y < Height - BassoonQuickplay.PanZoneFromBottom;
}
