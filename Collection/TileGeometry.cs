namespace Bassoon;

/// <summary>
/// One album grid's tiles: the art's size and the column and row pitch. Captions, the pointer
/// area, the scroll content and the play button follow from the size by the same rules at every
/// size.
/// </summary>
internal sealed record TileGeometry(double Size, double PitchX, double PitchY)
{
    /// <summary>The ARTISTS view's albums pane.</summary>
    public static readonly TileGeometry Small = new(BassoonMetrics.TileSize, BassoonMetrics.TilePitchX, BassoonMetrics.TilePitchY);

    /// <summary>The ALBUMS view, where the grid has the whole pane.</summary>
    public static readonly TileGeometry Large = new(BassoonMetrics.LargeTileSize, BassoonMetrics.LargeTilePitchX, BassoonMetrics.LargeTilePitchY);

    /// <summary>A tile takes pointer input over its art and both caption lines.</summary>
    public double HitHeight => Size + BassoonMetrics.TileHitBelowArt;

    /// <summary>The caption title's baseline, down from the art's top edge.</summary>
    public double TitleBaseline => Size + BassoonMetrics.TileTitleBelowArt;

    /// <summary>
    /// The play button's box, from the art's corner. Measured on the small tiles only; a larger
    /// tile is assumed to keep it centred across the art and the same distance above its bottom.
    /// </summary>
    public double PlayLeft => BassoonMetrics.TilePlayLeft + ((Size - BassoonMetrics.TileSize) / 2);

    /// <inheritdoc cref="PlayLeft"/>
    public double PlayTop => BassoonMetrics.TilePlayTop + Size - BassoonMetrics.TileSize;

    /// <summary>The scroll content's height (C) for <paramref name="rows"/> tile rows.</summary>
    public double ContentHeight(int rows) => ((rows - 1) * PitchY) + Size + BassoonMetrics.AlbumsContentBelowArt;
}
