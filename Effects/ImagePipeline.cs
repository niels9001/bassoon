using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;

namespace Bassoon;

/// <summary>
/// Decodes images off the UI thread at the exact device-pixel size they are drawn at, so the
/// renderer never scales them again. Results are cached by path and size.
/// </summary>
internal static class ImagePipeline
{
    /// <summary>Above this many cached bytes the cache starts over.</summary>
    private const long BudgetBytes = 96L * 1024 * 1024;

    private static readonly ConcurrentDictionary<(string Path, int Size), Lazy<Task<byte[]?>>> s_cache = new();
    private static long s_bytes;

    /// <summary>
    /// Decodes <paramref name="path"/> to a <paramref name="size"/> × <paramref name="size"/>
    /// premultiplied BGRA buffer: the short side is scaled to fit and the long side is cropped
    /// around the centre. Returns null when the file is missing or can't be decoded.
    /// </summary>
    public static Task<byte[]?> DecodeSquareAsync(string path, int size)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        var key = (path, size);
        return s_cache.GetOrAdd(key, static k => new Lazy<Task<byte[]?>>(() => DecodeAndAccountAsync(k))).Value;
    }

    private static async Task<byte[]?> DecodeAndAccountAsync((string Path, int Size) key)
    {
        byte[]? pixels;
        try
        {
            pixels = await DecodeCoreAsync(key.Path, key.Size).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or COMException)
        {
            pixels = null;
        }

        if (pixels is null)
        {
            // Not cached, so a file that appears later still loads.
            s_cache.TryRemove(key, out _);
            return null;
        }

        if (Interlocked.Add(ref s_bytes, pixels.Length) > BudgetBytes)
        {
            s_cache.Clear();
            Interlocked.Exchange(ref s_bytes, 0);
        }

        return pixels;
    }

    private static async Task<byte[]?> DecodeCoreAsync(string path, int size)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        using var stream = await FileRandomAccessStream.OpenAsync(path, FileAccessMode.Read);
        var decoder = await BitmapDecoder.CreateAsync(stream);
        var width = decoder.PixelWidth;
        var height = decoder.PixelHeight;
        if (width == 0 || height == 0)
        {
            return null;
        }

        var scale = (double)size / Math.Min(width, height);
        var scaledWidth = (uint)Math.Max(size, Math.Round(width * scale));
        var scaledHeight = (uint)Math.Max(size, Math.Round(height * scale));
        var transform = new BitmapTransform
        {
            ScaledWidth = scaledWidth,
            ScaledHeight = scaledHeight,
            Bounds = new BitmapBounds
            {
                X = (scaledWidth - (uint)size) / 2,
                Y = (scaledHeight - (uint)size) / 2,
                Width = (uint)size,
                Height = (uint)size,
            },
            InterpolationMode = scale < 1 ? BitmapInterpolationMode.Fant : BitmapInterpolationMode.Cubic,
        };

        var data = await decoder.GetPixelDataAsync(
            BitmapPixelFormat.Bgra8,
            BitmapAlphaMode.Premultiplied,
            transform,
            ExifOrientationMode.IgnoreExifOrientation,
            ColorManagementMode.DoNotColorManage);
        var pixels = data.DetachPixelData();
        return pixels.Length == size * size * 4 ? pixels : null;
    }
}
