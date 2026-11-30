using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Windowing;

namespace Bassoon;

/// <summary>
/// Where the mouse cursor is right now, relative to a window's client area, even when the cursor
/// is outside the window or no pointer event has reached the page yet.
/// </summary>
/// <remarks>Reactor has no way to read this; see docs/missing-features.md.</remarks>
internal static class CursorPosition
{
    /// <summary>
    /// The cursor's position in DIPs from the top-left corner of <paramref name="window"/>'s client
    /// area, for content drawn at <paramref name="scale"/> device pixels per DIP; null when it
    /// can't be read.
    /// </summary>
    public static (double X, double Y)? InClient(AppWindow window, double scale)
    {
        var hwnd = Win32Interop.GetWindowFromWindowId(window.Id);
        if (hwnd == 0 || scale <= 0 || GetCursorPos(out var point) == 0 || ScreenToClient(hwnd, ref point) == 0)
        {
            return null;
        }

        return (point.X / scale, point.Y / scale);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    private static extern int GetCursorPos(out NativePoint point);

    [DllImport("user32.dll")]
    private static extern int ScreenToClient(nint hwnd, ref NativePoint point);
}
