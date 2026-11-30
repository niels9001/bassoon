using System.Runtime.InteropServices;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.FileProperties;
using Windows.Storage.Streams;

namespace Bassoon;

/// <summary>
/// Album covers for the Music folder library, saved as small square JPEGs. A page of tiles
/// then decodes fast, and the next start needs no shell thumbnails at all.
/// </summary>
internal static class ArtCache
{
    /// <summary>The cover's side in pixels: the largest size any page draws a cover at.</summary>
    public const uint Side = 300;

    public static string Folder { get; } = Path.Combine(LibraryIndex.Folder, "Art");

    public static string PathOf(string fileName) => Path.Combine(Folder, fileName);

    /// <summary>
    /// Caches an album's cover as <paramref name="fileName"/>: the folder image when there is
    /// one, else the art embedded in <paramref name="trackPath"/>. Returns false when the album
    /// has no art that can be read.
    /// </summary>
    /// <remarks>
    /// The name changes whenever the album does, so a cover is never rewritten under a page
    /// that is showing it, and an image cache keyed by path never shows an old one.
    /// </remarks>
    public static async Task<bool> CreateAsync(string fileName, string? folderImage, string trackPath, CancellationToken cancel)
    {
        // A finished cover under this name is the same art: a cancelled scan may have made it.
        var target = PathOf(fileName);
        if (File.Exists(target))
        {
            return true;
        }

        if (folderImage is not null && await TryFromFileAsync(folderImage, target, cancel).ConfigureAwait(false))
        {
            return true;
        }

        return await TryFromTagsAsync(trackPath, target, cancel).ConfigureAwait(false);
    }

    /// <summary>Deletes cached covers that no album uses any more.</summary>
    public static void Prune(IReadOnlySet<string> keep)
    {
        List<string> files;
        try
        {
            if (!Directory.Exists(Folder))
            {
                return;
            }

            files = [.. Directory.EnumerateFiles(Folder)];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (var file in files)
        {
            if (keep.Contains(Path.GetFileName(file)))
            {
                continue;
            }

            try
            {
                File.Delete(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A cover that is open right now goes on the next scan.
            }
        }
    }

    private static async Task<bool> TryFromFileAsync(string source, string target, CancellationToken cancel)
    {
        try
        {
            using var stream = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, useAsync: false);
            using var input = stream.AsRandomAccessStream();
            return await EncodeAsync(input, target, cancel).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or COMException)
        {
            return false;
        }
    }

    private static async Task<bool> TryFromTagsAsync(string trackPath, string target, CancellationToken cancel)
    {
        try
        {
            var file = await StorageFile.GetFileFromPathAsync(trackPath).AsTask(cancel).ConfigureAwait(false);
            using var thumbnail = await file.GetThumbnailAsync(ThumbnailMode.MusicView, Side, ThumbnailOptions.ResizeThumbnail)
                .AsTask(cancel).ConfigureAwait(false);

            // Without art the shell hands back the file type's icon instead.
            return thumbnail is { Type: ThumbnailType.Image }
                && await EncodeAsync(thumbnail, target, cancel).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or COMException)
        {
            return false;
        }
    }

    /// <summary>Crops the image to its centred square, scales it down to <see cref="Side"/> at most, and saves a JPEG.</summary>
    private static async Task<bool> EncodeAsync(IRandomAccessStream source, string target, CancellationToken cancel)
    {
        var decoder = await BitmapDecoder.CreateAsync(source).AsTask(cancel).ConfigureAwait(false);
        var (width, height) = (decoder.PixelWidth, decoder.PixelHeight);
        if (width == 0 || height == 0)
        {
            return false;
        }

        var shortEdge = Math.Min(width, height);
        var side = Math.Min(Side, shortEdge);
        var scale = (double)side / shortEdge;
        var scaledWidth = Math.Max(side, (uint)Math.Round(width * scale));
        var scaledHeight = Math.Max(side, (uint)Math.Round(height * scale));
        var transform = new BitmapTransform
        {
            ScaledWidth = scaledWidth,
            ScaledHeight = scaledHeight,
            InterpolationMode = BitmapInterpolationMode.Fant,
            Bounds = new BitmapBounds
            {
                X = (scaledWidth - side) / 2,
                Y = (scaledHeight - side) / 2,
                Width = side,
                Height = side,
            },
        };

        using var bitmap = await decoder.GetSoftwareBitmapAsync(
            BitmapPixelFormat.Bgra8,
            BitmapAlphaMode.Ignore,
            transform,
            ExifOrientationMode.IgnoreExifOrientation,
            ColorManagementMode.ColorManageToSRgb).AsTask(cancel).ConfigureAwait(false);

        var temp = target + ".tmp";
        Directory.CreateDirectory(Folder);
        using (var output = new FileStream(temp, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        using (var stream = output.AsRandomAccessStream())
        {
            var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, stream).AsTask(cancel).ConfigureAwait(false);
            encoder.SetSoftwareBitmap(bitmap);
            await encoder.FlushAsync().AsTask(cancel).ConfigureAwait(false);
        }

        File.Move(temp, target, overwrite: true);
        return true;
    }
}
