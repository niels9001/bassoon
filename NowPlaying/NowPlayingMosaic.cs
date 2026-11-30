using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

/// <summary>Props for <see cref="NowPlayingMosaic"/>.</summary>
internal sealed record NowPlayingMosaicProps
{
    public required MosaicLayout Layout { get; init; }

    /// <summary>Albums a tile swap can bring in.</summary>
    public IReadOnlyList<Album> Albums { get; init; } = [];

    /// <summary>Client size in DIPs.</summary>
    public double Width { get; init; }

    public double Height { get; init; }

    /// <summary>Device pixels per DIP.</summary>
    public double Scale { get; init; } = 1;

    /// <summary>Draw the still reference frame in colour, with seeded entry times and no swaps.</summary>
    public bool Fixture { get; init; }

    /// <summary>When the page was opened, as a <see cref="MotionClock.Now"/> reading; null shows the end state.</summary>
    public long? EntryStart { get; init; }

    /// <summary>Whether the page shows, so the mosaic keeps moving.</summary>
    public bool Active { get; init; } = true;

    /// <summary>Reduced motion: draw the settled mosaic once, and never swap a cover or move the wash.</summary>
    public bool Still { get; init; }
}

/// <summary>
/// The Now Playing background: the cover mosaic over the drifting wash. A
/// <see cref="MosaicAnimator"/> draws both into bitmaps it owns, so a frame only uploads
/// pixels. Until the covers land, the plate and the wash show.
/// </summary>
internal sealed class NowPlayingMosaic : Component<NowPlayingMosaicProps>
{
    public override Element Render()
    {
        var p = Props;
        var (_, setVersion) = UseState(0);
        var holder = UseRef<MosaicAnimator?>(null);
        var animator = holder.Current ??= new MosaicAnimator();
        animator.Changed = setVersion;
        animator.Albums = p.Albums;

        UseEffect(() => animator.Dispose);

        UseEffect(() =>
        {
            animator.Prepare(p.Layout, p.Fixture, p.Width, p.Height, p.Scale);
            return () => { };
        }, p.Layout, p.Fixture, p.Width, p.Height, p.Scale);

        UseEffect(() =>
        {
            animator.StartEntry(p.EntryStart);
            return () => { };
        }, p.EntryStart ?? -1);

        UseEffect(() =>
        {
            animator.SetActive(p.Active, p.Still);
            return () => { };
        }, p.Active, p.Still);

        // The wash texture's last texel row and column reach up to 2.5 DIP past the client edge.
        return Canvas(Layer(animator.Wash, "wash"), Layer(animator.Mosaic, "mosaic"))
            .ClipTo(new Windows.Foundation.Rect(0, 0, p.Width, p.Height))
            .IsHitTestVisible(false)
            .AccessibilityHidden();
    }

    private static Element? Layer(PlacedBrush? brush, string key) => brush is null
        ? null
        : Rectangle()
            .Paint(brush.Brush)
            .Width(brush.Width)
            .Height(brush.Height)
            .Canvas(brush.Left, brush.Top)
            .WithKey(key);
}
