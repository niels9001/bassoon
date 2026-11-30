using Microsoft.UI.Xaml.Media;
using Windows.UI;
using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

/// <summary>Props for <see cref="AlbumBlock"/>.</summary>
internal sealed record AlbumBlockProps
{
    public Album? Album { get; init; }

    /// <summary>Client height in DIPs; the block is anchored to the bottom-left corner.</summary>
    public double Height { get; init; }

    public bool NoShadow { get; init; }

    public Color FrameColor { get; init; } = BassoonNowPlaying.Frame;

    /// <summary>
    /// Draws the block as one picture, so an opacity on a parent fades it as a whole. WinUI
    /// applies a parent's opacity to each child, which lets the shadow show through the frame
    /// and the frame through the art while the block fades.
    /// </summary>
    public bool Flatten { get; init; }

    /// <summary>
    /// An opacity each layer takes on its own: the shadow, the frame, the black backing and the
    /// art. Partway, the frame shows through the art and the shadow through the frame.
    /// </summary>
    public double LayerOpacity { get; init; } = 1;
}

/// <summary>
/// The framed album art of Now Playing: a soft shadow, a square frame and the art inset in
/// it. Every edge snaps to the device grid so the frame stays crisp at any scale. The art is
/// decoded off the UI thread at its device size; the shadow is a precomputed bitmap.
/// </summary>
internal sealed class AlbumBlock : Component<AlbumBlockProps>
{
    /// <summary>Stands in for a missing shadow or cover in a memo's dependencies.</summary>
    private static readonly object s_none = new();

    public override Element Render()
    {
        var p = Props;
        var px = UseContext(BassoonContexts.Pixels);
        var scale = px.Scale;

        var frameLeft = px.Snap(BassoonNowPlaying.FrameLeft);
        var frameTop = p.Height - px.SnapFromEnd(BassoonNowPlaying.FrameFromBottom);
        var frameSize = px.Snap(BassoonNowPlaying.FrameSize);
        var artLeft = px.Snap(BassoonNowPlaying.ArtLeft);
        var artTop = p.Height - px.SnapFromEnd(BassoonNowPlaying.ArtFromBottom);
        var artSize = px.Snap(BassoonNowPlaying.ArtSize);
        var decodeSize = (int)Math.Round(artSize * scale);
        var coverPath = p.Album?.CoverPath;

        // A new cover replaces the old one when it is decoded, so a track change never flashes.
        var (art, setArt) = UseState<Art?>(null);

        UseEffect(() =>
        {
            if (coverPath is null)
            {
                setArt(null);
                return () => { };
            }

            var gate = FidelityGate.Begin();
            var cancel = new CancellationTokenSource();
            _ = LoadArtAsync(coverPath, decodeSize, setArt, gate, cancel.Token);
            return () =>
            {
                cancel.Cancel();
                cancel.Dispose();
            };
        }, coverPath ?? string.Empty, decodeSize);

        var shadow = UseMemo<Shadows.ShadowBuffer?>(
            () => p.NoShadow ? null : FrameShadow(frameLeft, frameTop, frameSize, scale),
            frameLeft,
            frameTop,
            frameSize,
            scale,
            p.NoShadow);
        var shadowBrush = UseMemo<PlacedBrush?>(() => shadow is null ? null : Placed(shadow, scale), shadow ?? s_none, scale);

        // Only while it is asked for: the block is drawn from the live layers at rest.
        var flat = UseMemo<PlacedBrush?>(
            () => p.Flatten
                ? Flattened(
                    shadow,
                    PixelBox.Of(frameLeft, frameTop, frameSize, scale),
                    p.FrameColor,
                    art?.Pixels,
                    PixelBox.Of(artLeft, artTop, artSize, scale),
                    scale)
                : null,
            p.Flatten,
            shadow ?? s_none,
            art ?? s_none,
            frameLeft,
            frameTop,
            frameSize,
            artLeft,
            artTop,
            artSize,
            p.FrameColor,
            scale);

        // The live layers stay up under the flat picture, at no opacity, so their bitmaps are
        // ready the moment they take over.
        var live = flat is null ? p.LayerOpacity : 0.0;

        Element? shadowLayer = shadowBrush is null
            ? null
            : Rectangle()
                .Paint(shadowBrush.Brush)
                .Width(shadowBrush.Width)
                .Height(shadowBrush.Height)
                .Canvas(shadowBrush.Left, shadowBrush.Top)
                .Opacity(live)
                .WithKey("shadow");

        var frame = Rectangle()
            .Paint(BassoonBrushes.Solid(p.FrameColor))
            .Width(frameSize)
            .Height(frameSize)
            .Canvas(frameLeft, frameTop)
            .Opacity(live)
            .WithKey("frame");

        var backing = Rectangle()
            .Paint(BassoonBrushes.Solid(BassoonNowPlaying.ArtBacking))
            .Width(artSize)
            .Height(artSize)
            .Canvas(artLeft, artTop)
            .Opacity(live)
            .WithKey("backing");

        Element? cover = art is null
            ? null
            : Rectangle()
                .Paint(art.Brush)
                .Width(artSize)
                .Height(artSize)
                .Canvas(artLeft, artTop)
                .Opacity(live)
                .WithKey("art");

        Element? flatLayer = flat is null
            ? null
            : Rectangle()
                .Paint(flat.Brush)
                .Width(flat.Width)
                .Height(flat.Height)
                .Canvas(flat.Left, flat.Top)
                .WithKey("flat");

        return Canvas(shadowLayer, frame, backing, cover, flatLayer)
            .IsHitTestVisible(false)
            .AccessibilityHidden();
    }

    /// <summary>The frame's shadow: a blurred, slightly offset copy of its box.</summary>
    private static Shadows.ShadowBuffer FrameShadow(double left, double top, double size, double scale)
    {
        var dx = BassoonNowPlaying.AlbumShadowOffsetX * scale;
        var dy = BassoonNowPlaying.AlbumShadowOffsetY * scale;
        return Shadows.BoxShadow(
            left * scale + dx,
            top * scale + dy,
            (left + size) * scale + dx,
            (top + size) * scale + dy,
            BassoonNowPlaying.AlbumShadowSigma * scale,
            BassoonNowPlaying.AlbumShadowOpacity);
    }

    private static PlacedBrush Placed(Shadows.ShadowBuffer buffer, double scale) => new(
        Bitmaps.Brush(buffer.Pixels, buffer.Width, buffer.Height),
        buffer.Left / scale,
        buffer.Top / scale,
        buffer.Width / scale,
        buffer.Height / scale);

    /// <summary>
    /// The shadow, the frame over it and the art over the frame, composited into one
    /// premultiplied picture at device resolution. Every layer sits on whole device pixels, so
    /// at full opacity the picture draws exactly what the live layers draw.
    /// </summary>
    private static PlacedBrush Flattened(
        Shadows.ShadowBuffer? shadow,
        PixelBox frame,
        Color frameColor,
        byte[]? art,
        PixelBox artBox,
        double scale)
    {
        var left = Math.Min(frame.Left, shadow?.Left ?? frame.Left);
        var top = Math.Min(frame.Top, shadow?.Top ?? frame.Top);
        var right = Math.Max(frame.Left + frame.Size, shadow is null ? 0 : shadow.Left + shadow.Width);
        var bottom = Math.Max(frame.Top + frame.Size, shadow is null ? 0 : shadow.Top + shadow.Height);
        var width = right - left;
        var height = bottom - top;
        var pixels = new byte[width * height * 4];

        if (shadow is not null)
        {
            Over(pixels, width, shadow.Left - left, shadow.Top - top, shadow.Pixels, shadow.Width, shadow.Height);
        }

        Fill(pixels, width, frame.Left - left, frame.Top - top, frame.Size, frameColor);
        if (art is not null && art.Length == artBox.Size * artBox.Size * 4)
        {
            Over(pixels, width, artBox.Left - left, artBox.Top - top, art, artBox.Size, artBox.Size);
        }
        else
        {
            Fill(pixels, width, artBox.Left - left, artBox.Top - top, artBox.Size, BassoonNowPlaying.ArtBacking);
        }

        return new PlacedBrush(Bitmaps.Brush(pixels, width, height), left / scale, top / scale, width / scale, height / scale);
    }

    /// <summary>Draws a premultiplied BGRA picture over <paramref name="target"/> at (x, y).</summary>
    private static void Over(byte[] target, int targetWidth, int x, int y, byte[] picture, int width, int height)
    {
        for (var row = 0; row < height; row++)
        {
            var from = row * width * 4;
            var to = ((y + row) * targetWidth + x) * 4;
            for (var col = 0; col < width; col++, from += 4, to += 4)
            {
                var alpha = picture[from + 3];
                if (alpha == 0)
                {
                    continue;
                }

                var keep = 255 - alpha;
                for (var c = 0; c < 4; c++)
                {
                    target[to + c] = (byte)(picture[from + c] + ((target[to + c] * keep) + 127) / 255);
                }
            }
        }
    }

    /// <summary>Draws a square of one colour over <paramref name="target"/> at (x, y).</summary>
    private static void Fill(byte[] target, int targetWidth, int x, int y, int size, Color color)
    {
        var a = color.A;
        var keep = 255 - a;
        Span<byte> ink = [Premultiply(color.B, a), Premultiply(color.G, a), Premultiply(color.R, a), a];
        for (var row = 0; row < size; row++)
        {
            var to = ((y + row) * targetWidth + x) * 4;
            for (var col = 0; col < size; col++, to += 4)
            {
                for (var c = 0; c < 4; c++)
                {
                    target[to + c] = (byte)(ink[c] + ((target[to + c] * keep) + 127) / 255);
                }
            }
        }
    }

    private static byte Premultiply(byte channel, byte alpha) => (byte)((channel * alpha + 127) / 255);

    private static async Task LoadArtAsync(
        string path,
        int size,
        Action<Art?> publish,
        IDisposable gate,
        CancellationToken cancel)
    {
        try
        {
            var pixels = await ImagePipeline.DecodeSquareAsync(path, size);

            // Back on the UI thread, where the bitmap has to be created.
            if (!cancel.IsCancellationRequested)
            {
                publish(pixels is null ? null : new Art(pixels, Bitmaps.Brush(pixels, size, size)));
            }
        }
        finally
        {
            gate.Dispose();
        }
    }

    /// <summary>A decoded cover: its pixels, for the flat picture, and the brush that draws them.</summary>
    private sealed record Art(byte[] Pixels, Brush Brush);

    /// <summary>A square on the device-pixel grid.</summary>
    private readonly record struct PixelBox(int Left, int Top, int Size)
    {
        /// <summary>A snapped DIP square in device pixels.</summary>
        public static PixelBox Of(double left, double top, double size, double scale) => new(
            (int)Math.Round(left * scale),
            (int)Math.Round(top * scale),
            (int)Math.Round(size * scale));
    }
}
