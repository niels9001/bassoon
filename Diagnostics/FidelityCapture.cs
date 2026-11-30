#if DEBUG
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Bassoon;

/// <summary>
/// Writes a PNG of the window's own render at device pixels, for comparing against reference
/// captures. Debug builds only: Ctrl+Shift+F11, or <c>--capture</c> at start-up.
/// </summary>
/// <remarks>
/// The image is the XAML tree rendered off-screen, so it works without the window being on
/// top and includes nothing that covers it. Composition visuals attached outside the XAML
/// tree are not part of it.
/// </remarks>
internal static class FidelityCapture
{
    private static readonly TimeSpan RenderTimeout = TimeSpan.FromSeconds(10);

    public static string DefaultPath() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        "Bassoon fidelity",
        $"bassoon-{DateTime.Now:yyyyMMdd-HHmmss-fff}.png");

    public static async Task<string> CaptureAsync(UIElement root, string path)
    {
        var bitmap = new RenderTargetBitmap();
        var render = bitmap.RenderAsync(root).AsTask();
        if (await Task.WhenAny(render, Task.Delay(RenderTimeout)) != render)
        {
            throw new TimeoutException($"The window did not render within {RenderTimeout.TotalSeconds:0} s.");
        }

        await render;

        // A render copy spans everything the tree draws, so an element laid out past the
        // window's edge grows the image and shifts or pads it. Such a file would diff as a
        // layout change, so it is never written.
        var scale = root.XamlRoot?.RasterizationScale ?? 1;
        var expectedWidth = (int)Math.Round(root.ActualSize.X * scale);
        var expectedHeight = (int)Math.Round(root.ActualSize.Y * scale);
        if (bitmap.PixelWidth != expectedWidth || bitmap.PixelHeight != expectedHeight)
        {
            ReportOverflow(root, scale);

            // The oversized render goes to a separate name so the stray drawing can be found
            // by eye; the requested file is still never written.
            var stray = Path.ChangeExtension(path, null) + "-overflow.png";
            var strayPixels = (await bitmap.GetPixelsAsync()).ToArray();
            await WritePngAsync(strayPixels, bitmap.PixelWidth, bitmap.PixelHeight, 96 * scale, stray, BitmapAlphaMode.Premultiplied);
            throw new InvalidOperationException(FormattableString.Invariant(
                $"the render is {bitmap.PixelWidth}x{bitmap.PixelHeight} px but the window is {expectedWidth}x{expectedHeight} px; nothing written (the render is in {stray})"));
        }

        var pixels = (await bitmap.GetPixelsAsync()).ToArray();
        await WritePngAsync(pixels, bitmap.PixelWidth, bitmap.PixelHeight, 96 * scale, path, BitmapAlphaMode.Ignore);
        return path;
    }

    /// <summary>
    /// Lists, on standard error, the first visible elements whose layout box reaches past the
    /// window by at least half a device pixel. Reads the tree only.
    /// </summary>
    private static void ReportOverflow(UIElement root, double scale)
    {
        const int MaxReported = 8;
        var slack = 0.5 / scale;
        var width = root.ActualSize.X;
        var height = root.ActualSize.Y;
        var pending = new Stack<DependencyObject>();
        pending.Push(root);
        var reported = 0;
        while (pending.Count > 0 && reported < MaxReported)
        {
            var node = pending.Pop();
            if (node is UIElement { Visibility: Visibility.Collapsed })
            {
                continue;
            }

            if (node is FrameworkElement element && !ReferenceEquals(element, root))
            {
                var bounds = element.TransformToVisual(root)
                    .TransformBounds(new Windows.Foundation.Rect(0, 0, element.ActualWidth, element.ActualHeight));
                if (bounds.Left < -slack || bounds.Top < -slack || bounds.Right > width + slack || bounds.Bottom > height + slack)
                {
                    reported++;
                    Console.Error.WriteLine(FormattableString.Invariant(
                        $"capture overflow: {element.GetType().Name} at {bounds.Left:0.##},{bounds.Top:0.##} size {bounds.Width:0.##}x{bounds.Height:0.##} DIP (Width {element.Width:0.##}, Height {element.Height:0.##}, desired {element.DesiredSize.Width:0.##}x{element.DesiredSize.Height:0.##}) in {Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(element)?.GetType().Name ?? "nothing"}"));
                }
            }

            for (var i = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(node) - 1; i >= 0; i--)
            {
                pending.Push(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(node, i));
            }
        }
    }

    /// <summary>Encodes premultiplied BGRA pixels as a PNG at <paramref name="path"/>.</summary>
    public static async Task WritePngAsync(byte[] pixels, int width, int height, double dpi, string path, BitmapAlphaMode alpha)
    {
        using var stream = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        encoder.SetPixelData(
            BitmapPixelFormat.Bgra8,
            alpha,
            (uint)width,
            (uint)height,
            dpi,
            dpi,
            pixels);
        await encoder.FlushAsync();

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        stream.Seek(0);
        await using var file = File.Create(path);
        await stream.AsStreamForRead().CopyToAsync(file);
    }

    /// <summary>
    /// With <c>--capture</c> and <c>--dump-copies</c>, writes one element's own render next to the
    /// capture as <c>name-suffix.png</c>, with transparency, and reports where the element sits in
    /// device pixels. Used to check that an element copied for an effect lines up with the window.
    /// </summary>
    public static async Task DumpAsync(FrameworkElement element, string suffix, (byte[] Pixels, int Width, int Height)? pixels = null)
    {
        if (!FidelityOptions.Current.DumpCopies
            || FidelityOptions.Current.CapturePath is not { } capture
            || element.XamlRoot is not { } xamlRoot)
        {
            return;
        }

        var scale = xamlRoot.RasterizationScale;
        if (pixels is null)
        {
            var bitmap = new RenderTargetBitmap();
            await bitmap.RenderAsync(element);
            pixels = ((await bitmap.GetPixelsAsync()).ToArray(), bitmap.PixelWidth, bitmap.PixelHeight);
        }

        var (data, width, height) = pixels.Value;
        var path = Path.Combine(
            Path.GetDirectoryName(capture)!,
            $"{Path.GetFileNameWithoutExtension(capture)}-{suffix}.png");
        await WritePngAsync(data, width, height, 96 * scale, path, BitmapAlphaMode.Premultiplied);
        var at = element.TransformToVisual(null).TransformPoint(default);
        Console.Error.WriteLine(FormattableString.Invariant(
            $"dump: {Path.GetFileName(path)} at {at.X * scale:0.###},{at.Y * scale:0.###} px, {width}x{height} px"));
        if (element is Microsoft.UI.Xaml.Controls.Panel panel)
        {
            foreach (var child in panel.Children.OfType<Microsoft.UI.Xaml.Controls.RichTextBlock>())
            {
                var abs = child.TransformToVisual(null).TransformPoint(default);
                var local = child.TransformToVisual(element).TransformPoint(default);
                Console.Error.WriteLine(FormattableString.Invariant(
                    $"dumpline: abs {abs.Y * scale:0.####} local {local.Y * scale:0.####} canvasTop {Microsoft.UI.Xaml.Controls.Canvas.GetTop(child) * scale:0.####} baselineOffset {child.BaselineOffset * scale:0.####} px h {child.ActualHeight * scale:0.####}"));
            }
        }
    }

    /// <summary>
    /// With <c>--dump-baselines</c>, reports every text block in the window on standard error:
    /// its text, its left edge and its laid baseline, both in device pixels.
    /// </summary>
    public static void DumpBaselines(FrameworkElement root)
    {
        if (!FidelityOptions.Current.DumpBaselines || root.XamlRoot is not { } xamlRoot)
        {
            return;
        }

        var scale = xamlRoot.RasterizationScale;
        var pending = new Stack<DependencyObject>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var node = pending.Pop();
            if (node is Microsoft.UI.Xaml.Controls.RichTextBlock block && block.ActualWidth > 0)
            {
                var text = string.Concat(block.Blocks
                    .OfType<Microsoft.UI.Xaml.Documents.Paragraph>()
                    .SelectMany(paragraph => paragraph.Inlines.OfType<Microsoft.UI.Xaml.Documents.Run>())
                    .Select(run => run.Text));
                var at = block.TransformToVisual(root).TransformPoint(default);
                Console.Error.WriteLine(FormattableString.Invariant(
                    $"baseline: \"{text}\" left {at.X * scale:0.###} width {block.ActualWidth * scale:0.###} top {at.Y * scale:0.###} offset {block.BaselineOffset * scale:0.###} laid {(at.Y + block.BaselineOffset) * scale:0.###} px"));
            }

            for (var i = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(node) - 1; i >= 0; i--)
            {
                pending.Push(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(node, i));
            }
        }
    }

    /// <summary>Captures and reports the result on standard error, never throwing.</summary>
    public static async Task<bool> TryCaptureAsync(UIElement? root, string path)
    {
        if (root is null)
        {
            Console.Error.WriteLine("capture: the window has no content yet");
            return false;
        }

        try
        {
            var written = await CaptureAsync(root, path);
            var size = root.XamlRoot is { } xamlRoot
                ? $"{Math.Round(root.ActualSize.X * xamlRoot.RasterizationScale)}x{Math.Round(root.ActualSize.Y * xamlRoot.RasterizationScale)} px at {xamlRoot.RasterizationScale:0.##}x"
                : "unknown size";
            Console.Error.WriteLine($"capture: {written} ({size})");
            return true;
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException or InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            Console.Error.WriteLine($"capture failed: {ex.Message}");
            return false;
        }
    }
}
#endif
