using Windows.UI;
using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

/// <summary>Props for <see cref="QuickplayGlow"/>.</summary>
internal sealed record QuickplayGlowProps
{
    /// <summary>Client width in DIPs.</summary>
    public double Width { get; init; }

    /// <summary>Client height in DIPs. The glow fades out towards this bottom edge.</summary>
    public double Height { get; init; }

    /// <summary>Device pixels per DIP.</summary>
    public double Scale { get; init; } = 1;

    /// <summary>The page colour the glow is drawn over.</summary>
    public Color Page { get; init; }
}

/// <summary>
/// The soft glow behind the Quickplay page. It is fixed to the window and rendered off the UI
/// thread into one translucent bitmap at device resolution, so the UI thread only uploads
/// pixels. Until it lands, the plain page colour shows.
/// </summary>
internal sealed class QuickplayGlow : Component<QuickplayGlowProps>
{
    /// <summary>Lets a resize settle before the glow is rendered again.</summary>
    private static readonly TimeSpan s_debounce = TimeSpan.FromMilliseconds(50);

    public override Element Render()
    {
        var p = Props;
        var (frame, setFrame) = UseState<PlacedBrush?>(null);

        UseEffect(() =>
        {
            if (p.Width <= 0 || p.Height <= 0)
            {
                setFrame(null);
                return () => { };
            }

            var gate = FidelityGate.Begin();
            var cancel = new CancellationTokenSource();
            _ = RenderGlowAsync(p, setFrame, gate, cancel.Token);
            return () =>
            {
                cancel.Cancel();
                cancel.Dispose();
            };
        }, p.Width, p.Height, p.Scale, p.Page);

        Element? image = frame is null
            ? null
            : Rectangle()
                .Paint(frame.Brush)
                .Width(frame.Width)
                .Height(frame.Height)
                .Canvas(frame.Left, frame.Top)
                .WithKey("glow");

        // As the bottom glow: the clip keeps the float-rounded bitmap box inside the window.
        return Canvas(image)
            .ClipTo(new Windows.Foundation.Rect(0, 0, Math.Max(0, p.Width), Math.Max(0, p.Height)))
            .IsHitTestVisible(false)
            .AccessibilityHidden();
    }

    private static async Task RenderGlowAsync(
        QuickplayGlowProps props,
        Action<PlacedBrush?> publish,
        IDisposable gate,
        CancellationToken cancel)
    {
        try
        {
            await Task.Delay(s_debounce, cancel);
            var pixels = await GlowRenderer.RenderAsync(props.Width, props.Height, props.Scale, props.Page, cancel);

            // Back on the UI thread, where the bitmap has to be created.
            if (cancel.IsCancellationRequested)
            {
                return;
            }

            publish(pixels is null
                ? null
                : new PlacedBrush(
                    Bitmaps.Brush(pixels.Pixels, pixels.Width, pixels.Height),
                    pixels.Left / props.Scale,
                    pixels.Top / props.Scale,
                    pixels.Width / props.Scale,
                    pixels.Height / props.Scale));
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            gate.Dispose();
        }
    }
}
