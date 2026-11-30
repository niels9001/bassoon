using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Bassoon;

/// <summary>Turns pixel buffers built off the UI thread into brushes. Call on the UI thread.</summary>
internal static class Bitmaps
{
    /// <summary>A bitmap from a premultiplied BGRA buffer of exactly width × height pixels.</summary>
    public static WriteableBitmap FromBgra(byte[] pixels, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        if (pixels.Length != width * height * 4)
        {
            throw new ArgumentException("The buffer doesn't match the size.", nameof(pixels));
        }

        var bitmap = new WriteableBitmap(width, height);
        pixels.CopyTo(bitmap.PixelBuffer);
        bitmap.Invalidate();
        return bitmap;
    }

    /// <summary>Copies a new frame of the same size into <paramref name="bitmap"/>, in place.</summary>
    public static void Update(WriteableBitmap bitmap, byte[] pixels)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        ArgumentNullException.ThrowIfNull(pixels);
        if (pixels.Length != bitmap.PixelWidth * bitmap.PixelHeight * 4)
        {
            throw new ArgumentException("The buffer doesn't match the bitmap.", nameof(pixels));
        }

        pixels.CopyTo(bitmap.PixelBuffer);
        bitmap.Invalidate();
    }

    /// <summary>
    /// A brush that draws the buffer pixel for pixel when it fills an element of
    /// width ÷ scale × height ÷ scale DIPs placed on the device-pixel grid.
    /// </summary>
    public static ImageBrush Brush(byte[] pixels, int width, int height)
        => new() { ImageSource = FromBgra(pixels, width, height), Stretch = Stretch.Fill };
}

/// <summary>
/// A brush and where it goes: a DIP rectangle that lands exactly on device pixels.
/// </summary>
internal sealed record PlacedBrush(Brush Brush, double Left, double Top, double Width, double Height);
