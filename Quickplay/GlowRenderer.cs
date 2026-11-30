using Windows.UI;

namespace Bassoon;

/// <summary>
/// The glow's pixels: a premultiplied BGRA block of <see cref="Width"/> × <see cref="Height"/>
/// device pixels whose top-left corner is at device pixel (<see cref="Left"/>, <see cref="Top"/>).
/// </summary>
internal sealed record GlowPixels(int Left, int Top, int Width, int Height, byte[] Pixels);

/// <summary>
/// Renders the soft glow behind the Quickplay page into one bitmap at device resolution, off the
/// UI thread. Each blob is a turned Gaussian ellipse; the blobs stack like translucent layers
/// that all mix the page colour towards the same grey. Near the bottom edge the whole glow fades
/// out, so its tail shows faintly under the bottom bar.
/// </summary>
internal static class GlowRenderer
{
    /// <summary>
    /// The glow for a window <paramref name="width"/> × <paramref name="height"/> DIPs over a
    /// page of colour <paramref name="page"/>. Returns null when nothing of it lands in the window.
    /// </summary>
    public static Task<GlowPixels?> RenderAsync(double width, double height, double scale, Color page, CancellationToken cancel)
        => Task.Run(() => Render(width, height, scale, page, cancel), cancel);

    private static GlowPixels? Render(double width, double height, double scale, Color page, CancellationToken cancel)
    {
        var blobs = BassoonQuickplay.GlowBlobs;
        double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
        foreach (var blob in blobs)
        {
            var reach = BassoonQuickplay.GlowReach * Math.Max(blob.SigmaX, blob.SigmaY);
            x0 = Math.Min(x0, blob.CentreX - reach);
            y0 = Math.Min(y0, blob.CentreY - reach);
            x1 = Math.Max(x1, blob.CentreX + reach);
            y1 = Math.Max(y1, blob.CentreY + reach);
        }

        // Whole device pixels inside the window. The last column stops at the window's right
        // edge; the last row covers the window's bottom edge even when the client height is a
        // fraction of a pixel.
        var left = Math.Max(0, (int)Math.Floor(x0 * scale));
        var top = Math.Max(0, (int)Math.Floor(y0 * scale));
        var right = Math.Min((int)Math.Ceiling(x1 * scale), (int)Math.Floor((width * scale) + 1e-6));
        var last = Math.Min((int)Math.Ceiling(y1 * scale), (int)Math.Ceiling((height * scale) - 1e-6));
        var w = right - left;
        var h = last - top;
        if (w <= 0 || h <= 0)
        {
            return null;
        }

        var count = blobs.Length;
        var cx = new double[count];
        var cy = new double[count];
        var cos = new double[count];
        var sin = new double[count];
        var inverseX = new double[count];
        var inverseY = new double[count];
        var strength = new double[count];
        for (var i = 0; i < count; i++)
        {
            var blob = blobs[i];
            var angle = blob.AngleDegrees * Math.PI / 180;
            cx[i] = blob.CentreX;
            cy[i] = blob.CentreY;
            cos[i] = Math.Cos(angle);
            sin[i] = Math.Sin(angle);
            inverseX[i] = 1 / blob.SigmaX;
            inverseY[i] = 1 / blob.SigmaY;
            strength[i] = blob.Strength;
        }

        var grey = BassoonQuickplay.GlowGrey;
        var fadeEnd = height + BassoonQuickplay.GlowFadeBelowBottom;
        var pixels = new byte[w * h * 4];
        Parallel.For(0, h, new ParallelOptions { CancellationToken = cancel }, row =>
        {
            // Each device pixel is sampled at its centre.
            var y = (top + row + 0.5) / scale;
            var fade = Math.Clamp((fadeEnd - y) / BassoonQuickplay.GlowFadeLength, 0, 1);
            var offset = row * w * 4;
            for (var column = 0; column < w; column++)
            {
                var x = (left + column + 0.5) / scale;
                var keep = 1.0;
                for (var i = 0; i < count; i++)
                {
                    // Turned clockwise with y pointing down.
                    var dx = x - cx[i];
                    var dy = y - cy[i];
                    var u = ((dx * cos[i]) + (dy * sin[i])) * inverseX[i];
                    var v = ((dy * cos[i]) - (dx * sin[i])) * inverseY[i];
                    keep *= 1 - (strength[i] * Math.Exp(-0.5 * ((u * u) + (v * v))));
                }

                var alpha = (1 - keep) * fade;
                var a8 = (int)Math.Round(255 * alpha, MidpointRounding.AwayFromZero);
                var o = offset + (column * 4);
                pixels[o] = Channel(alpha, a8, page.B, grey);
                pixels[o + 1] = Channel(alpha, a8, page.G, grey);
                pixels[o + 2] = Channel(alpha, a8, page.R, grey);
                pixels[o + 3] = (byte)a8;
            }
        });

        return new GlowPixels(left, top, w, h, pixels);
    }

    /// <summary>
    /// The premultiplied channel that, drawn over <paramref name="page"/>, gives the page colour
    /// moved <paramref name="alpha"/> of the way towards <paramref name="grey"/>.
    /// </summary>
    private static byte Channel(double alpha, int a8, byte page, double grey)
    {
        var value = Math.Round((alpha * (grey - page)) + (page * a8 / 255.0), MidpointRounding.AwayFromZero);
        return (byte)Math.Clamp(value, 0, a8);
    }
}
