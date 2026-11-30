using Microsoft.UI.Reactor;
using Microsoft.UI.Xaml.Media;

namespace Bassoon;

/// <summary>Fills a rectangle or ellipse so that a change of brush always reaches the native shape.</summary>
/// <remarks>
/// Reactor skips a leaf's update when the old and new elements compare equal, and for a
/// rectangle or ellipse that comparison checks only its setters. A render that changes nothing
/// but the fill is skipped, and the shape keeps its old brush: album art that arrives after the
/// first render stays the placeholder colour. <see cref="Paint(RectangleElement, Brush)"/> also
/// stamps the brush into the element's attached data, which the comparison does check. An
/// unchanged brush still compares equal, so the skip survives for it. Logged in
/// docs/missing-features.md.
/// </remarks>
internal static class ShapeFill
{
    /// <summary>Equal only for the same brush instance; <see cref="BassoonBrushes.Solid"/> caches one per colour.</summary>
    private sealed record FillStamp(Brush Brush);

    /// <summary>Sets <paramref name="brush"/> as the rectangle's fill and tracks it for updates.</summary>
    public static RectangleElement Paint(this RectangleElement rectangle, Brush brush)
    {
        var filled = rectangle.Fill(brush);
        return filled with { Attached = Stamp(filled.Attached, brush) };
    }

    /// <summary>Sets <paramref name="brush"/> as the ellipse's fill and tracks it for updates.</summary>
    public static EllipseElement Paint(this EllipseElement ellipse, Brush brush)
    {
        var filled = ellipse.Fill(brush);
        return filled with { Attached = Stamp(filled.Attached, brush) };
    }

    private static Dictionary<Type, object> Stamp(IReadOnlyDictionary<Type, object>? existing, Brush brush)
    {
        var attached = new Dictionary<Type, object>((existing?.Count ?? 0) + 1);
        if (existing is not null)
        {
            foreach (var (key, value) in existing)
                attached[key] = value;
        }

        attached[typeof(FillStamp)] = new FillStamp(brush);
        return attached;
    }
}
