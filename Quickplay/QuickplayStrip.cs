using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

/// <summary>Props for <see cref="QuickplayStrip"/>.</summary>
internal sealed record QuickplayStripProps
{
    /// <summary>The pan that moves the strip.</summary>
    public required QuickplayPan Pan { get; init; }

    /// <summary>The strip's left edge, in window DIPs, that <see cref="Content"/> is laid out for.</summary>
    public required double LayoutLeft { get; init; }

    /// <summary>Everything on the strip, laid out for <see cref="LayoutLeft"/>.</summary>
    public required IReadOnlyList<Element?> Content { get; init; }
}

/// <summary>
/// Quickplay's strip as one rigid layer, moved sideways by how far the strip is from where its
/// content was laid out. While the strip glides only this component renders, once a frame, and
/// all that changes is the layer's translation.
/// </summary>
internal sealed class QuickplayStrip : Component<QuickplayStripProps>
{
    public override Element Render()
    {
        var p = Props;
        var position = UseExternalStore(p.Pan.SubscribePosition, () => p.Pan.Position);
        return Grid([GridSize.Star()], [GridSize.Star()], [.. p.Content])
            .Translation((float)(position - p.LayoutLeft), 0, 0);
    }
}
