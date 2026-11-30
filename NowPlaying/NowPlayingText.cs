using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.UI;
using static Microsoft.UI.Reactor.Factories;
using Colors = Microsoft.UI.Colors;

namespace Bassoon;

/// <summary>Props for <see cref="NowPlayingText"/>.</summary>
internal sealed record NowPlayingTextProps
{
    public Track? Track { get; init; }

    /// <summary>Client size in DIPs; the lines are anchored to the bottom-left corner.</summary>
    public double Width { get; init; }

    public double Height { get; init; }

    public bool NoShadow { get; init; }

    public Color Foreground { get; init; } = BassoonNowPlaying.Text;
}

/// <summary>
/// The artist, album and track lines of Now Playing, over a soft black shadow. The lines
/// share one transparent box; once it has rendered, the box is captured, its coverage is
/// blurred off the UI thread, and the result is drawn underneath as a bitmap.
/// </summary>
internal sealed class NowPlayingText : Component<NowPlayingTextProps>
{
    private const int MaxCaptureAttempts = 40;

    private static readonly TimeSpan s_retry = TimeSpan.FromMilliseconds(50);

    public override Element Render()
    {
        var p = Props;
        var px = UseContext(BassoonContexts.Pixels);
        var scale = px.Scale;
        var (host, setHost) = UseState<FrameworkElement?>(null);
        var (shadow, setShadow) = UseState<PlacedBrush?>(null);

        var artist = p.Track?.Artist.Name ?? string.Empty;
        var album = p.Track?.Album.Title ?? string.Empty;
        var title = p.Track?.Title ?? string.Empty;

        var artistTop = BassoonType.NowPlayingArtist.TopForBaseline(p.Height - BassoonNowPlaying.ArtistBaselineFromBottom);
        var albumTop = BassoonType.NowPlayingAlbum.TopForBaseline(p.Height - BassoonNowPlaying.AlbumBaselineFromBottom);
        var trackTop = BassoonType.NowPlayingTrack.TopForBaseline(p.Height - BassoonNowPlaying.TrackBaselineFromBottom);
        var right = p.Width - BassoonNowPlaying.TextRightMargin;

        // The box sits on the device grid, so its capture lines up with the lines on screen.
        var left = px.Snap(Math.Min(BassoonNowPlaying.ArtistPen, Math.Min(BassoonNowPlaying.AlbumPen, BassoonNowPlaying.TrackPen)));
        var top = Math.Floor(artistTop * scale) / scale;
        var boxWidth = Math.Max(0, Math.Ceiling(right * scale) / scale - left);
        var boxHeight = Math.Max(0, Math.Ceiling((trackTop + BassoonType.NowPlayingTrack.LineHeight) * scale) / scale - top);

        // The host starts out null, which is a valid dependency: dependencies compare with
        // object.Equals, although the parameter is annotated non-null.
        UseEffect(() =>
        {
            if (p.NoShadow || host is null || boxWidth <= 0 || boxHeight <= 0)
            {
                setShadow(null);
                return () => { };
            }

            var gate = FidelityGate.Begin();
            var cancel = new CancellationTokenSource();
            _ = ShadeAsync(host, scale, left, top, setShadow, gate, cancel.Token);
            return () =>
            {
                cancel.Cancel();
                cancel.Dispose();
            };
        }, host!, artist, album, title, artistTop, albumTop, trackTop, left, top, boxWidth, boxHeight, scale, p.NoShadow, p.Foreground);

        // Long names fade out before the right margin rather than ending in an ellipsis.
        Element Line(string text, TypeRole role, double pen, double lineTop, string key)
            => BassoonType.Text(text, role, p.Foreground, fadeWidth: Math.Max(0, right - pen))
                .Canvas(pen - left, lineTop - top)
                .WithKey(key);

        // A render copy covers only what the element draws. Without a background the copy
        // would start at the first line's unsnapped top and snap its glyphs on a different
        // pixel grid than the window does; the transparent fill pins it to the box's corner.
        // The box is a Border rather than a sized Canvas: WinUI doesn't re-measure a Canvas
        // inside a Canvas when its Width or Height changes, so a resize would keep a stale box.
        var lines = Border(
                Canvas(
                    Line(artist, BassoonType.NowPlayingArtist, BassoonNowPlaying.ArtistPen, artistTop, "artist"),
                    Line(album, BassoonType.NowPlayingAlbum, BassoonNowPlaying.AlbumPen, albumTop, "album"),
                    Line(title, BassoonType.NowPlayingTrack, BassoonNowPlaying.TrackPen, trackTop, "track")))
            .Bg(Colors.Transparent)
            .Width(boxWidth)
            .Height(boxHeight)
            .Canvas(left, top)
            .IsHitTestVisible(false)
            .OnMount(element => setHost(element))
            .WithKey("lines");

        Element? shade = shadow is null
            ? null
            : Rectangle()
                .Paint(shadow.Brush)
                .Width(shadow.Width)
                .Height(shadow.Height)
                .Canvas(shadow.Left, shadow.Top)
                .IsHitTestVisible(false)
                .AccessibilityHidden()
                .WithKey("shadow");

        return Canvas(shade, lines);
    }

    private static async Task ShadeAsync(
        FrameworkElement host,
        double scale,
        double left,
        double top,
        Action<PlacedBrush?> publish,
        IDisposable gate,
        CancellationToken cancel)
    {
        try
        {
            for (var attempt = 0; attempt < MaxCaptureAttempts; attempt++)
            {
                // The update that changed the lines may not have reached the box yet.
                await Task.Delay(s_retry, cancel);
                var source = await CaptureAsync(host);
                if (cancel.IsCancellationRequested)
                {
                    return;
                }

                if (source is not { } captured)
                {
                    continue;
                }

#if DEBUG
                await FidelityCapture.DumpAsync(host, "textcopy", captured);
#endif
                var ink = TrimToInk(captured);
                if (ink is not { } box)
                {
                    publish(null);
                    return;
                }

                var sigma = BassoonNowPlaying.TextShadowSigma * scale;
                var buffer = await Task.Run(
                    () => Shadows.GaussianAlpha(box.Pixels, box.Width, box.Height, sigma, BassoonNowPlaying.TextShadowOpacity),
                    cancel);

                // Back on the UI thread, where the bitmap has to be created.
                if (cancel.IsCancellationRequested)
                {
                    return;
                }

                publish(new PlacedBrush(
                    Bitmaps.Brush(buffer.Pixels, buffer.Width, buffer.Height),
                    left + ((box.X + buffer.Left) / scale),
                    top + ((box.Y + buffer.Top) / scale),
                    buffer.Width / scale,
                    buffer.Height / scale));
                return;
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            gate.Dispose();
        }
    }

    /// <summary>
    /// The part of the copy that holds ink, so the blur doesn't walk the empty rest of the
    /// box; null when nothing is drawn. The offsets are device pixels from the box's corner.
    /// </summary>
    private static (byte[] Pixels, int X, int Y, int Width, int Height)? TrimToInk((byte[] Pixels, int Width, int Height) source)
    {
        var (data, width, height) = source;
        int x0 = width, y0 = height, x1 = -1, y1 = -1;
        for (var y = 0; y < height; y++)
        {
            var row = y * width * 4;
            for (var x = 0; x < width; x++)
            {
                if (data[row + (x * 4) + 3] != 0)
                {
                    x0 = Math.Min(x0, x);
                    x1 = Math.Max(x1, x);
                    y0 = Math.Min(y0, y);
                    y1 = y;
                }
            }
        }

        if (x1 < 0)
        {
            return null;
        }

        var w = x1 - x0 + 1;
        var h = y1 - y0 + 1;
        var pixels = new byte[w * h * 4];
        for (var y = 0; y < h; y++)
        {
            Buffer.BlockCopy(data, (((y0 + y) * width) + x0) * 4, pixels, y * w * 4, w * 4);
        }

        return (pixels, x0, y0, w, h);
    }

    /// <summary>The box's pixels at device resolution, or null while it has not rendered.</summary>
    private static async Task<(byte[] Pixels, int Width, int Height)?> CaptureAsync(FrameworkElement host)
    {
        if (host.XamlRoot is null || host.ActualWidth <= 0 || host.ActualHeight <= 0)
        {
            return null;
        }

        try
        {
            var bitmap = new RenderTargetBitmap();
            await bitmap.RenderAsync(host);
            if (bitmap.PixelWidth <= 0 || bitmap.PixelHeight <= 0)
            {
                return null;
            }

            var pixels = await bitmap.GetPixelsAsync();
            return (pixels.ToArray(), bitmap.PixelWidth, bitmap.PixelHeight);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or COMException)
        {
            return null;
        }
    }
}
