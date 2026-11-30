namespace Bassoon;

/// <summary>
/// Soft shadows computed on the CPU as premultiplied black BGRA buffers. Every size and
/// position here is in device pixels.
/// </summary>
internal static class Shadows
{
    /// <summary>A shadow buffer and the device pixel its top-left corner goes on.</summary>
    internal sealed record ShadowBuffer(int Left, int Top, int Width, int Height, byte[] Pixels);

    /// <summary>
    /// The shadow of an opaque box blurred by a Gaussian of <paramref name="sigma"/>: an exact
    /// closed form, so it costs one pass over the output and nothing per blur step.
    /// </summary>
    public static ShadowBuffer BoxShadow(double x0, double y0, double x1, double y1, double sigma, double opacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sigma);
        var reach = 4 * sigma;
        var left = (int)Math.Floor(x0 - reach);
        var top = (int)Math.Floor(y0 - reach);
        var width = (int)Math.Ceiling(x1 + reach) - left;
        var height = (int)Math.Ceiling(y1 + reach) - top;

        var fx = Profile(left, width, x0, x1, sigma);
        var fy = Profile(top, height, y0, y1, sigma);
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            var row = y * width * 4;
            var ay = 255 * opacity * fy[y];
            for (var x = 0; x < width; x++)
            {
                pixels[row + x * 4 + 3] = ToByte(ay * fx[x]);
            }
        }

        return new ShadowBuffer(left, top, width, height, pixels);
    }

    /// <summary>
    /// Blurs the alpha channel of a premultiplied BGRA buffer into a black shadow, padded by
    /// three standard deviations on every side so nothing is cut off.
    /// </summary>
    public static ShadowBuffer GaussianAlpha(byte[] bgra, int width, int height, double sigma, double opacity)
    {
        ArgumentNullException.ThrowIfNull(bgra);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sigma);
        var pad = (int)Math.Ceiling(3 * sigma);
        var kernel = Kernel(sigma, pad);
        var outWidth = width + 2 * pad;
        var outHeight = height + 2 * pad;

        // Horizontal pass into a padded-width float buffer, one source row at a time.
        var horizontal = new float[outWidth * height];
        Parallel.For(0, height, y =>
        {
            var src = y * width * 4 + 3;
            var dst = y * outWidth;
            for (var x = 0; x < width; x++)
            {
                var a = bgra[src + x * 4];
                if (a == 0)
                {
                    continue;
                }

                // Scatter: output column x + pad + k − pad = x + k.
                for (var k = 0; k < kernel.Length; k++)
                {
                    horizontal[dst + x + k] += a * kernel[k];
                }
            }
        });

        // Vertical pass into the padded output.
        var pixels = new byte[outWidth * outHeight * 4];
        var scale = (float)opacity;
        Parallel.For(0, outHeight, y =>
        {
            var row = y * outWidth * 4;
            for (var x = 0; x < outWidth; x++)
            {
                var sum = 0f;
                for (var k = 0; k < kernel.Length; k++)
                {
                    var sy = y - k;
                    if ((uint)sy < (uint)height)
                    {
                        sum += horizontal[sy * outWidth + x] * kernel[k];
                    }
                }

                pixels[row + x * 4 + 3] = ToByte(sum * scale);
            }
        });

        return new ShadowBuffer(-pad, -pad, outWidth, outHeight, pixels);
    }

    /// <summary>Box coverage per pixel centre along one axis, blurred by the Gaussian.</summary>
    private static double[] Profile(int start, int count, double from, double to, double sigma)
    {
        var profile = new double[count];
        for (var i = 0; i < count; i++)
        {
            var centre = start + i + 0.5;
            profile[i] = Phi((to - centre) / sigma) - Phi((from - centre) / sigma);
        }

        return profile;
    }

    private static float[] Kernel(double sigma, int radius)
    {
        var kernel = new float[2 * radius + 1];
        var sum = 0.0;
        for (var i = -radius; i <= radius; i++)
        {
            sum += Math.Exp(-(i * i) / (2 * sigma * sigma));
        }

        for (var i = -radius; i <= radius; i++)
        {
            kernel[i + radius] = (float)(Math.Exp(-(i * i) / (2 * sigma * sigma)) / sum);
        }

        return kernel;
    }

    /// <summary>The standard normal cumulative distribution.</summary>
    internal static double Phi(double z) => 0.5 * (1 + Erf(z / Math.Sqrt(2)));

    // Abramowitz and Stegun 7.1.26: absolute error below 1.5e-7, far under one 8-bit step.
    private static double Erf(double x)
    {
        var sign = Math.Sign(x);
        x = Math.Abs(x);
        var t = 1 / (1 + 0.3275911 * x);
        var y = 1 - ((((1.061405429 * t - 1.453152027) * t + 1.421413741) * t - 0.284496736) * t + 0.254829592) * t * Math.Exp(-x * x);
        return sign * y;
    }

    private static byte ToByte(double value) => (byte)Math.Clamp(Math.Round(value), 0, 255);
}
