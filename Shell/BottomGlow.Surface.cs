using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.UI;

namespace Bassoon;

internal sealed partial class BottomGlow
{
    /// <summary>
    /// The glow's bitmap: a band at the bottom of the window around the glow's axis, at device
    /// resolution. Each bar is a box from below the window up to its height, blurred, so its
    /// share of a pixel is a horizontal Gaussian span times a vertical one. The horizontal spans
    /// never change and are worked out once; a frame only redoes seven vertical spans per row.
    /// </summary>
    private sealed class GlowSurface
    {
        private readonly WriteableBitmap _bitmap;
        private readonly byte[] _pixels;
        private readonly int _columns;
        private readonly int _rows;
        private readonly Color _colour;

        // Per column, each bar's horizontal share, its mirror image included.
        private readonly double[] _across;

        // Per row, the DIP height above the window's bottom edge.
        private readonly double[] _rise;

        private GlowSurface(int left, int top, int columns, int rows, double scale, double width, double height, Color colour)
        {
            _columns = columns;
            _rows = rows;
            _colour = colour;
            _pixels = new byte[columns * rows * 4];
            _bitmap = new WriteableBitmap(columns, rows);
            _pixels.CopyTo(_bitmap.PixelBuffer);
            _bitmap.Invalidate();
            Brush = new ImageBrush { ImageSource = _bitmap, Stretch = Stretch.Fill };
            Left = left / scale;
            Top = top / scale;
            Width = columns / scale;
            Height = rows / scale;

            const int bars = BassoonMetrics.GlowBars;
            var axis = Axis(width);
            var bar = width / BassoonMetrics.GlowWidthInBars;
            var blur = width * BassoonMetrics.GlowBlurXShare;
            _across = new double[columns * bars];
            for (var col = 0; col < columns; col++)
            {
                var x = (left + col + 0.5) / scale;
                for (var j = 0; j < bars; j++)
                {
                    var near = j * bar;
                    var far = near + bar;
                    _across[(col * bars) + j] =
                        Across(axis + near, axis + far, x, blur) + Across(axis - far, axis - near, x, blur);
                }
            }

            _rise = new double[rows];
            for (var row = 0; row < rows; row++)
            {
                _rise[row] = height - ((top + row + 0.5) / scale);
            }
        }

        public Brush Brush { get; }

        public double Left { get; }

        public double Top { get; }

        public double Width { get; }

        public double Height { get; }

        /// <summary>
        /// The bitmap for a client of <paramref name="width"/> × <paramref name="height"/> DIPs,
        /// or null when no part of the glow lands inside it.
        /// </summary>
        public static GlowSurface? Create(double width, double height, double scale, Color colour)
        {
            if (width <= 0 || height <= 0 || scale <= 0 || colour.A == 0)
            {
                return null;
            }

            var axis = Axis(width);
            var reach = (BassoonMetrics.GlowBars * width / BassoonMetrics.GlowWidthInBars) + (4 * width * BassoonMetrics.GlowBlurXShare);
            var left = Math.Max(0, (int)Math.Floor((axis - reach) * scale));
            var top = Math.Max(0, (int)Math.Floor((height - BassoonMetrics.GlowRegionHeight) * scale));
            var right = Math.Min((int)Math.Ceiling((axis + reach) * scale), (int)Math.Floor((width * scale) + 1e-6));
            var bottom = (int)Math.Ceiling((height * scale) - 1e-6);
            return right > left && bottom > top
                ? new GlowSurface(left, top, right - left, bottom - top, scale, width, height, colour)
                : null;
        }

        /// <summary>Redraws the bitmap for bar heights in DIP above the window's bottom edge.</summary>
        public void Draw(double[] heights)
        {
            const int bars = BassoonMetrics.GlowBars;
            Span<double> up = stackalloc double[bars];
            var stride = _columns * 4;
            var strength = BassoonMetrics.GlowOpacity * _colour.A / 255.0;
            for (var row = 0; row < _rows; row++)
            {
                var line = _pixels.AsSpan(row * stride, stride);
                var any = false;
                for (var j = 0; j < bars; j++)
                {
                    var share = Shadows.Phi((heights[j] - _rise[row]) / BassoonMetrics.GlowBlurY);
                    up[j] = share > 1e-6 ? share : 0;
                    any |= share > 1e-6;
                }

                if (!any)
                {
                    line.Clear();
                    continue;
                }

                for (var col = 0; col < _columns; col++)
                {
                    var across = _across.AsSpan(col * bars, bars);
                    var sum = 0.0;
                    for (var j = 0; j < bars; j++)
                    {
                        sum += across[j] * up[j];
                    }

                    // Premultiplied BGRA.
                    var alpha = Math.Min(1, strength * sum);
                    var a = Round(255 * alpha);
                    var pixel = line.Slice(col * 4, 4);
                    pixel[0] = (byte)Math.Min(Round(alpha * _colour.B), a);
                    pixel[1] = (byte)Math.Min(Round(alpha * _colour.G), a);
                    pixel[2] = (byte)Math.Min(Round(alpha * _colour.R), a);
                    pixel[3] = (byte)a;
                }
            }

            _pixels.CopyTo(_bitmap.PixelBuffer);
            _bitmap.Invalidate();
        }

        private static double Axis(double width) => (width / 2) + BassoonMetrics.GlowAxisOffset;

        private static double Across(double from, double to, double x, double blur) =>
            Shadows.Phi((to - x) / blur) - Shadows.Phi((from - x) / blur);

        private static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
    }
}
