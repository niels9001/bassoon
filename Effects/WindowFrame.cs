using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;

namespace Bassoon;

/// <summary>Window frame settings that <c>WindowSpec</c> doesn't cover yet.</summary>
internal static class WindowFrame
{
    private const int DwmwaBorderColor = 34;
    private const uint DwmwaColorDefault = 0xFFFFFFFF;
    private const uint DwmwaColorNone = 0xFFFFFFFE;
    private const int MaxFitAttempts = 3;

    /// <summary>
    /// Shows or hides the 1-px border Windows 11 draws round every window. The drop shadow
    /// stays either way, so a borderless window still separates from what is behind it.
    /// </summary>
    public static void SetSystemBorderVisible(AppWindow appWindow, bool visible)
    {
        var hwnd = Win32Interop.GetWindowFromWindowId(appWindow.Id);
        if (hwnd == 0)
        {
            return;
        }

        var value = unchecked((int)(visible ? DwmwaColorDefault : DwmwaColorNone));

        // Fails harmlessly before Windows 11, where there is no such border.
        _ = DwmSetWindowAttribute(hwnd, DwmwaBorderColor, ref value, sizeof(int));
    }

    /// <summary>
    /// Resizes the window until <paramref name="content"/>, which fills the client area, is
    /// <paramref name="width"/> × <paramref name="height"/> DIPs, then centres it. Returns the
    /// cleanup that stops listening.
    /// </summary>
    /// <remarks>
    /// The window size can't be computed up front. It includes invisible resize borders, and
    /// <c>AppWindow.ResizeClient</c> still reserves a caption band when the content runs into
    /// the title bar, so its client ends up a caption taller than asked. Measuring what the
    /// content actually got and correcting by the difference lands on the exact device pixel.
    /// It stops listening once the size matches, after a few tries, or when the window is
    /// maximized, so later user resizes are left alone.
    /// </remarks>
    public static Action FitClientSize(ReactorWindow window, FrameworkElement content, double width, double height)
    {
        var attempts = 0;
        SizeChangedEventHandler? handler = null;

        void Stop()
        {
            if (handler is not null)
            {
                content.SizeChanged -= handler;
                handler = null;
            }
        }

        void Fit()
        {
            if (content.ActualWidth <= 0 || content.ActualHeight <= 0 || content.XamlRoot is not { } root)
            {
                return;
            }

            var appWindow = window.AppWindow;
            if (appWindow.Presenter is OverlappedPresenter { State: not OverlappedPresenterState.Restored })
            {
                Stop();
                return;
            }

            var scale = root.RasterizationScale;
            var dw = Device(width, scale) - Device(content.ActualWidth, scale);
            var dh = Device(height, scale) - Device(content.ActualHeight, scale);
            if ((dw == 0 && dh == 0) || ++attempts > MaxFitAttempts)
            {
                Stop();
                return;
            }

            var outer = appWindow.Size;
            var size = new SizeInt32(outer.Width + dw, outer.Height + dh);

            // SetSize marks the window as sized by the app, so the size from the spec isn't
            // applied again when the first DPI report arrives. Resize then lands the exact pixel.
            window.SetSize(size.Width / scale, size.Height / scale);
            appWindow.Resize(size);
            window.CenterOnScreen();
        }

        handler = (_, _) => Fit();
        content.SizeChanged += handler;
        Fit();
        return Stop;
    }

    private static int Device(double dips, double scale) => (int)Math.Round(dips * scale, MidpointRounding.AwayFromZero);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);
}
