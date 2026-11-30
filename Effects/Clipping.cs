using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace Bassoon;

/// <summary>
/// Clips a panel to a rectangle in its own coordinates, or removes the clip for <c>null</c>.
/// Reactor's element pool hands a returned panel to its next user with <c>Clip</c> still set, so
/// the clip is also cleared when the element unmounts.
/// </summary>
internal static class Clipping
{
    public static CanvasElement ClipTo(this CanvasElement canvas, Rect? rect)
        => canvas.Set(c => c.Clip = Geometry(rect)).OnUnmountAdd(Release);

    public static GridElement ClipTo(this GridElement grid, Rect? rect)
        => grid.Set(g => g.Clip = Geometry(rect)).OnUnmountAdd(Release);

    public static BorderElement ClipTo(this BorderElement border, Rect? rect)
        => border.Set(b => b.Clip = Geometry(rect)).OnUnmountAdd(Release);

    private static RectangleGeometry? Geometry(Rect? rect)
        => rect is { } r ? new RectangleGeometry { Rect = r } : null;

    private static void Release(FrameworkElement element) => element.ClearValue(UIElement.ClipProperty);
}
