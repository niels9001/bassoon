using Microsoft.UI.Xaml.Media;
using Windows.UI;
using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

/// <summary>What the bar's album thumbnail shows and where its frame goes.</summary>
internal sealed record BarThumbnailProps
{
    /// <summary>The cover shown inside the frame, or null for an empty frame.</summary>
    public string? CoverPath { get; init; }

    /// <summary>The frame's left edge, in DIPs.</summary>
    public double Left { get; init; }

    /// <summary>The frame's top edge, in DIPs.</summary>
    public double Top { get; init; }

    /// <summary>Runs when the thumbnail is clicked.</summary>
    public Action? OnClick { get; init; }
}

/// <summary>
/// The playing song's cover in the transport bar: an opaque frame with a grey rim, the art
/// inset inside it, and a soft blue-black shadow around the frame.
/// </summary>
internal sealed class BarThumbnail : Component<BarThumbnailProps>
{
    public override Element Render()
    {
        var p = Props;
        var px = UseContext(BassoonContexts.Pixels);
        var palette = UseContext(BassoonContexts.Palette);
        var path = p.CoverPath;
        var decode = (int)Math.Round(BassoonMetrics.ThumbSize * px.Scale);
        var (art, setArt) = UseState<Brush?>(null);
        UseEffect(() =>
        {
            if (path is null)
            {
                setArt(null);
                return () => { };
            }

            var gate = FidelityGate.Begin();
            var cancel = new CancellationTokenSource();
            _ = LoadArtAsync(path, decode, setArt, gate, cancel.Token);
            return () => { cancel.Cancel(); cancel.Dispose(); };
        }, path ?? string.Empty, decode);

        var left = p.Left;
        var top = p.Top;
        var tint = palette.ThumbShadow;
        var shadow = UseMemo(() => ThumbShadow.For(px, left, top, tint), left, top, px.Scale, tint);
        var size = BassoonMetrics.ThumbFrameSize;
        var inset = BassoonMetrics.ThumbLeft - BassoonMetrics.ThumbFrameLeft;
        var end = size - 1;

        return Canvas(
            Rectangle().Paint(shadow.Brush).Width(shadow.Width).Height(shadow.Height)
                .Canvas(shadow.Left, shadow.Top).IsHitTestVisible(false).WithKey("shadow"),
            Patch(palette.ThumbFrameFill, left, top, size, size).WithKey("fill"),
            Patch(palette.ThumbFrameTop, left + 1, top, size - 2, 1).WithKey("top"),
            Patch(palette.ThumbFrameTopEnd, left, top, 1, 1).WithKey("top-start"),
            Patch(palette.ThumbFrameTopEnd, left + end, top, 1, 1).WithKey("top-end"),
            Patch(palette.ThumbFrameBottom, left + 1, top + end, size - 2, 1).WithKey("bottom"),
            Patch(palette.ThumbFrameBottomEnd, left, top + end, 1, 1).WithKey("bottom-start"),
            Patch(palette.ThumbFrameBottomEnd, left + end, top + end, 1, 1).WithKey("bottom-end"),
            Patch(palette.ThumbFrameLeft, left, top + 1, 1, size - 2).WithKey("left"),
            Patch(palette.ThumbFrameRight, left + end, top + 1, 1, size - 2).WithKey("right"),
            art is null
                ? null
                : Rectangle().Paint(art).Width(BassoonMetrics.ThumbSize).Height(BassoonMetrics.ThumbSize)
                    .Canvas(left + inset, top + inset).IsHitTestVisible(false).WithKey("art"),
            Rectangle().Paint(BassoonBrushes.Solid(Microsoft.UI.Colors.Transparent)).Width(size).Height(size)
                .Canvas(left, top).OnTapped((_, _) => p.OnClick?.Invoke())
                .AutomationName("Now playing").WithKey("hit"));
    }

    private static Element Patch(Color color, double left, double top, double width, double height)
        => Rectangle().Paint(BassoonBrushes.Solid(color)).Width(width).Height(height)
            .Canvas(left, top).IsHitTestVisible(false);

    private static async Task LoadArtAsync(string path, int size, Action<Brush?> publish, IDisposable gate, CancellationToken cancel)
    {
        try
        {
            var pixels = await ImagePipeline.DecodeSquareAsync(path, size);
            if (!cancel.IsCancellationRequested)
            {
                publish(pixels is null ? null : Bitmaps.Brush(pixels, size, size));
            }
        }
        finally
        {
            gate.Dispose();
        }
    }
}

/// <summary>The shadow under the bar thumbnail's frame, as a bitmap placed around it.</summary>
internal static class ThumbShadow
{
    public static PlacedBrush For(PixelSnap px, double left, double top, Color tint)
    {
        var s = px.Scale;
        if (s == 1)
        {
            return Exact(px.Snap(left), px.Snap(top), tint);
        }

        var size = BassoonMetrics.ThumbFrameSize;
        var grow = BassoonMetrics.ThumbShadowGrow * s;
        var buffer = Shadows.BoxShadow(
            (px.Snap(left) * s) - grow,
            (px.Snap(top) * s) - grow,
            (px.Snap(left + size) * s) + grow,
            (px.Snap(top + size) * s) + grow,
            BassoonMetrics.ThumbShadowBlur * s,
            BassoonMetrics.ThumbShadowOpacity);
        var pixels = buffer.Pixels;
        for (var i = 0; i < pixels.Length; i += 4)
        {
            var a = pixels[i + 3] / 255.0;
            pixels[i] = Channel(a, tint.B);
            pixels[i + 1] = Channel(a, tint.G);
            pixels[i + 2] = Channel(a, tint.R);
        }

        return new PlacedBrush(
            Bitmaps.Brush(pixels, buffer.Width, buffer.Height),
            buffer.Left / s, buffer.Top / s, buffer.Width / s, buffer.Height / s);
    }

    // At 100% the shadow is separable: a falloff outside the frame times a taper along it.
    private static PlacedBrush Exact(double left, double top, Color tint)
    {
        IReadOnlyList<double> falloff = BassoonMetrics.ThumbShadowFalloff;
        var reach = falloff.Count;
        var frame = (int)BassoonMetrics.ThumbFrameSize;
        var n = frame + (2 * reach);
        IReadOnlyList<double> edgeColumn = [BassoonMetrics.ThumbShadowEdgeColumn];
        var cols = new double[n];
        var rows = new double[n];
        for (var v = 0; v < n; v++)
        {
            cols[v] = Along(v - reach, frame, falloff, edgeColumn);
            rows[v] = Along(v - reach, frame, falloff, BassoonMetrics.ThumbShadowEdgeRows);
        }

        var pixels = new byte[n * n * 4];
        for (var y = 0; y < n; y++)
        {
            for (var x = 0; x < n; x++)
            {
                var a = BassoonMetrics.ThumbShadowStrength * cols[x] * rows[y];
                var o = ((y * n) + x) * 4;
                pixels[o] = Channel(a, tint.B);
                pixels[o + 1] = Channel(a, tint.G);
                pixels[o + 2] = Channel(a, tint.R);
                pixels[o + 3] = Channel(a, 255);
            }
        }

        return new PlacedBrush(Bitmaps.Brush(pixels, n, n), left - reach, top - reach, n, n);
    }

    private static double Along(int i, int frame, IReadOnlyList<double> falloff, IReadOnlyList<double> edge)
    {
        var outside = i < 0 ? -i : i >= frame ? i - frame + 1 : 0;
        if (outside > 0)
        {
            return outside <= falloff.Count ? falloff[outside - 1] : 0;
        }

        var d = Math.Min(i, frame - 1 - i);
        return d < edge.Count ? edge[d] : 1;
    }

    private static byte Channel(double alpha, byte value) => (byte)Math.Round(alpha * value);
}
