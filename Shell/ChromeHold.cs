using Microsoft.UI.Xaml;
using Windows.Foundation;

namespace Bassoon;

/// <summary>
/// The controls that keep Now Playing's controls up while the pointer rests on them: when the
/// hide timer runs out over one, nothing fades and the timer starts again. The transport, the
/// bar's toggles, title, progress bar and VOLUME, Back, HELP and the caption buttons register;
/// the queue, the art, the album heart and the empty parts of the page and the bar don't.
/// </summary>
internal sealed class ChromeHold
{
    public static readonly Context<ChromeHold?> Context = new(null, "BassoonChromeHold");

    private readonly HashSet<FrameworkElement> _elements = [];

    public void Add(FrameworkElement element) => _elements.Add(element);

    public void Remove(FrameworkElement element) => _elements.Remove(element);

    /// <summary>Whether <paramref name="point"/>, in <paramref name="root"/>'s DIPs, falls on a shown control that holds.</summary>
    public bool Contains(UIElement root, Point point)
    {
        foreach (var element in _elements)
        {
            if (!NonClientRegions.IsShown(element))
            {
                continue;
            }

            Rect bounds;
            try
            {
                bounds = element.TransformToVisual(root).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
            }
            catch (ArgumentException)
            {
                continue;
            }

            if (bounds.Contains(point))
            {
                return true;
            }
        }

        return false;
    }
}

internal static class ChromeHoldExtensions
{
    /// <summary>Makes <paramref name="element"/> a hold spot for as long as it's mounted.</summary>
    public static T HoldsChrome<T>(this T element, ChromeHold? hold) where T : Element
        => hold is null ? element : element.OnMountAdd(hold.Add).OnUnmountAdd(hold.Remove);
}
