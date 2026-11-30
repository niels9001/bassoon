using Microsoft.UI.Xaml;

namespace Bassoon;

/// <summary>
/// Quickplay's headings while they're on screen (pins, welcome, new and history), so a picture
/// of the page can be taken with them and without them. Leaving Quickplay for Now Playing fades
/// the headings on their own curve, apart from the rest of the page. UI thread only.
/// </summary>
internal static class QuickplayHeadings
{
    private static readonly List<FrameworkElement> Shown = [];

    /// <summary>Registers a heading as it mounts.</summary>
    public static void Mounted(FrameworkElement heading)
    {
        if (!Shown.Contains(heading))
        {
            Shown.Add(heading);
        }
    }

    /// <summary>Forgets a heading as it unmounts.</summary>
    public static void Unmounted(FrameworkElement heading) => Shown.Remove(heading);

    /// <summary>Hides every heading until the result is disposed, which puts each one back as it was.</summary>
    public static IDisposable Hide()
    {
        var hidden = Shown.Select(heading => (heading, heading.Opacity)).ToArray();
        foreach (var (heading, _) in hidden)
        {
            heading.Opacity = 0;
        }

        return new Restore(hidden);
    }

    private sealed class Restore((FrameworkElement Heading, double Opacity)[] hidden) : IDisposable
    {
        public void Dispose()
        {
            foreach (var (heading, opacity) in hidden)
            {
                heading.Opacity = opacity;
            }
        }
    }
}
