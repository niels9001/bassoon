using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using static Microsoft.UI.Reactor.Factories;
using Color = Windows.UI.Color;

namespace Bassoon;

/// <summary>One flattened picture in a <see cref="PageFadeOut"/>, fading on its own curve.</summary>
/// <param name="Picture">The picture, the size of the window.</param>
/// <param name="Opacity">Its opacity, seconds after the click.</param>
/// <param name="EndSeconds">Seconds after the click when it's gone.</param>
internal sealed record FadeLayer(ImageSource Picture, Func<double, double> Opacity, double EndSeconds);

/// <summary>Props for <see cref="PageFadeOut"/>.</summary>
internal sealed record PageFadeOutProps
{
    /// <summary>The page as it looked at the click, fading as one. Null leaves only <see cref="Layers"/>.</summary>
    public ImageSource? Picture { get; init; }

    /// <summary>
    /// The page's own colour, under everything else. Null draws the pictures alone. It fades
    /// with <see cref="Picture"/>; with <see cref="Layers"/> it stays opaque until they're gone.
    /// </summary>
    public Color? Page { get; init; }

    /// <summary>The click, a <see cref="MotionClock"/> reading.</summary>
    public required long Start { get; init; }

    /// <summary>Seconds after <see cref="Start"/> when <see cref="Picture"/> starts to fade.</summary>
    public double FadeFrom { get; init; }

    /// <summary>Seconds after <see cref="Start"/> when <see cref="Picture"/> is gone.</summary>
    public double FadeTo { get; init; }

    /// <summary>Pictures that fade on their own curves, bottom first, over the page colour and under <see cref="Picture"/>.</summary>
    public IReadOnlyList<FadeLayer> Layers { get; init; } = [];

    /// <summary>Runs once everything has faded out.</summary>
    public Action? OnDone { get; init; }
}

/// <summary>
/// The page being left, fading out over the page that replaces it. The new page swaps in under
/// it at the click, so this is a picture of the old page taken just before the swap. Now
/// Playing's entry and the switch between Quickplay and Collection both use it.
/// </summary>
internal sealed class PageFadeOut : Component<PageFadeOutProps>
{
    public override Element Render()
    {
        var p = Props;
        var (_, bump) = UseReducer(0);
        var endSeconds = p.Picture is null ? 0 : p.FadeTo;
        foreach (var layer in p.Layers)
        {
            endSeconds = Math.Max(endSeconds, layer.EndSeconds);
        }

        var end = p.Start + MotionClock.Ticks(endSeconds);
        UseEffect(FrameClock.Until(end, () => bump(static n => n + 1)), end);
        var since = FrameClock.Since(p.Start);
        var fade = p.Picture is null ? 1 : FrameClock.Progress(since, p.FadeFrom, p.FadeTo - p.FadeFrom);
        var done = fade >= 1 && p.Layers.All(layer => since >= layer.EndSeconds);
        UseEffect(() =>
        {
            if (done)
            {
                p.OnDone?.Invoke();
            }

            return () => { };
        }, done);

        var picture = UseMemo(
            () => p.Picture is null ? null : new ImageBrush { ImageSource = p.Picture, Stretch = Stretch.Fill },
            p.Picture);
        var layers = UseMemo(
            () => p.Layers.Select(layer => new ImageBrush { ImageSource = layer.Picture, Stretch = Stretch.Fill }).ToArray(),
            p.Layers);
        var page = p.Page is { } colour ? Rectangle().Paint(BassoonBrushes.Solid(colour)).WithKey("page") : null;
        if (layers.Length == 0)
        {
            return Grid([GridSize.Star()], [GridSize.Star()],
                [
                    page,
                    picture is null ? null : Rectangle().Paint(picture).WithKey("picture"),
                ])
                .Opacity(1 - fade)
                .IsHitTestVisible(false)
                .AccessibilityHidden();
        }

        var children = new Element?[layers.Length + 2];
        children[0] = page;
        for (var i = 0; i < layers.Length; i++)
        {
            children[i + 1] = Rectangle().Paint(layers[i]).Opacity(p.Layers[i].Opacity(since)).WithKey($"layer{i}");
        }

        children[^1] = picture is null ? null : Rectangle().Paint(picture).Opacity(1 - fade).WithKey("picture");
        return Grid([GridSize.Star()], [GridSize.Star()], children)
            .Opacity(1)
            .IsHitTestVisible(false)
            .AccessibilityHidden();
    }

    /// <summary>
    /// A picture of <paramref name="host"/> at device resolution, or null if it can't be taken.
    /// With <paramref name="edgeFade"/>, Quickplay's edge fade is baked into the picture, for a
    /// picture of Quickplay's content that fades over a page the window's edge overlays don't
    /// cover. <paramref name="host"/> must fill the window.
    /// </summary>
    public static async Task<ImageSource?> CaptureAsync(FrameworkElement? host, bool edgeFade = false)
    {
        if (!edgeFade)
        {
            return await RenderAsync(host);
        }

        if (await CapturePixelsAsync(host) is not { } shot)
        {
            return null;
        }

        FadeEdges(shot.Pixels, shot.Width, shot.Height, shot.Scale);
        return Bitmaps.FromBgra(shot.Pixels, shot.Width, shot.Height);
    }

    /// <summary>
    /// The premultiplied BGRA pixels of <paramref name="host"/> at device resolution, with the
    /// device pixels per DIP, or null if they can't be taken.
    /// </summary>
    public static async Task<(byte[] Pixels, int Width, int Height, double Scale)?> CapturePixelsAsync(FrameworkElement? host)
    {
        if (await RenderAsync(host) is not { } bitmap)
        {
            return null;
        }

        try
        {
            var pixels = (await bitmap.GetPixelsAsync()).ToArray();
            return (pixels, bitmap.PixelWidth, bitmap.PixelHeight, bitmap.PixelWidth / host!.ActualWidth);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or COMException)
        {
            return null;
        }
    }

    private static async Task<RenderTargetBitmap?> RenderAsync(FrameworkElement? host)
    {
        if (host?.XamlRoot is null || host.ActualWidth <= 0 || host.ActualHeight <= 0)
        {
            return null;
        }

        try
        {
            var bitmap = new RenderTargetBitmap();
            await bitmap.RenderAsync(host);
            return bitmap.PixelWidth <= 0 || bitmap.PixelHeight <= 0 ? null : bitmap;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or COMException)
        {
            return null;
        }
    }

    /// <summary>
    /// Scales every pixel of a premultiplied BGRA picture of the window by the share of the
    /// content that Quickplay's edge overlays leave there (<see cref="QuickplayPage.EdgeFade"/>):
    /// none at the window's side edges, rising in a straight line to all of it
    /// <see cref="BassoonQuickplay.EdgeFadeWidth"/> DIPs in, on the rows between the drag band and
    /// the bar. Layout rounding puts the overlays on whole device pixels, so the ramp and the
    /// rows are rounded the same way. The picture then fades towards whatever is under it, where
    /// the overlays fade towards one colour.
    /// </summary>
    internal static void FadeEdges(byte[] pixels, int width, int height, double scale)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        var ramp = Math.Floor((BassoonQuickplay.EdgeFadeWidth * scale) + 0.5);
        var columns = (int)Math.Min(ramp, width / 2);
        var top = Math.Max(0, (int)Math.Floor((BassoonMetrics.DragBandHeight * scale) + 0.5));
        var bottom = Math.Min(height, (int)Math.Floor(height - (BassoonMetrics.BarHeight * scale) + 0.5));
        for (var c = 0; c < columns; c++)
        {
            var share = (c + 0.5) / ramp;
            for (var y = top; y < bottom; y++)
            {
                Scale(pixels, ((y * width) + c) * 4, share);
                Scale(pixels, ((y * width) + (width - 1 - c)) * 4, share);
            }
        }

        static void Scale(byte[] pixels, int at, double share)
        {
            for (var i = 0; i < 4; i++)
            {
                pixels[at + i] = (byte)Math.Round(pixels[at + i] * share);
            }
        }
    }
}
