#if DEBUG
using Microsoft.UI.Content;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
#endif
using Microsoft.UI.Reactor.Hosting;

namespace Bassoon;

/// <summary>
/// The <c>--scale</c> switch: renders the window at a fixed display scale whatever the
/// monitor's own, so a 150 % capture doesn't need a 150 % display. Only Debug builds read it.
/// </summary>
/// <remarks>
/// A window can't be told to rasterize at a scale other than its monitor's. A XAML island can,
/// so the content moves into a <c>DesktopWindowXamlSource</c> that fills the client area and
/// whose scale is overridden. Everything below the shell reads the scale from the content's
/// <c>XamlRoot</c>, never from the window, so it follows the island.
/// </remarks>
internal static class FidelityScale
{
#if DEBUG
    private static DesktopWindowXamlSource? s_source;
#endif

    /// <summary>Runs before the root mounts; does nothing without <c>--scale</c>.</summary>
    public static void Apply(ReactorHost host)
    {
#if DEBUG
        if (FidelityOptions.Current.Scale is not { } scale)
        {
            return;
        }

        var window = host.Window;
        var source = new DesktopWindowXamlSource();
        source.Initialize(window.AppWindow.Id);

        var bridge = source.SiteBridge;
        bridge.ResizePolicy = ContentSizePolicy.ResizeContentToParentWindow;
        bridge.OverrideScale = (float)scale;

        var target = new Border();
        source.Content = target;
        host.ContentTarget = target;
        bridge.Show();

        window.Closed += (_, _) =>
        {
            s_source?.Dispose();
            s_source = null;
        };
        s_source = source;
#endif
    }
}
