using Windows.UI;

namespace Bassoon;

/// <summary>
/// The window's edges at one scale. The right and bottom lines are one device pixel thick at
/// every scale, not one DIP. The right line stops one pixel above the bottom edge and the bottom
/// line one pixel left of the right edge, and <see cref="Corner"/> fills the pixel between them.
/// </summary>
/// <param name="TopLeft">
/// When set, a line one DIP thick along the whole top edge and the whole left edge, drawn over
/// the accent bar. The right line then starts below it and the bottom line right of it.
/// </param>
internal sealed record EdgeStyle(Color Right, Color Bottom, Color Corner, Color? TopLeft = null);

/// <summary>
/// Edge styles measured at 100 % (<see cref="Low"/>) and 150 % (<see cref="High"/>). Until the
/// other scales are measured, 125 % uses the 100 % colours and 200 % the 150 % ones.
/// </summary>
internal sealed record EdgeSet(EdgeStyle Low, EdgeStyle High)
{
    public EdgeStyle For(double scale) => scale < 1.375 ? Low : High;

    public static EdgeSet Single(EdgeStyle style) => new(style, style);
}

/// <summary>The window edges per mood.</summary>
internal static class BassoonEdges
{
    /// <summary>
    /// White pages: one pink line on the right and one on the bottom. At 100 % and 125 % both
    /// lines and the corner are the accent at half strength over white; at 150 % the two lines
    /// take different shades.
    /// </summary>
    public static readonly EdgeSet White = new(
        Low: new(Right: BassoonColors.Rgb(0xF886D0), Bottom: BassoonColors.Rgb(0xF886D0), Corner: BassoonColors.Rgb(0xF886D0)),
        High: new(Right: BassoonColors.Rgb(0xFAADDF), Bottom: BassoonColors.Rgb(0xFCC2E7), Corner: BassoonColors.Rgb(0xF999D8)));

    private static readonly Color DarkLine = BassoonColors.Rgb(0x9A9A9A);
    private static readonly Color DarkCorner = BassoonColors.Rgb(0x848384);

    /// <summary>
    /// Dark pages, drawn only while the window is active. At 100 % and 125 % one light grey
    /// line runs round all four sides, corners included, one DIP thick on the top and the left.
    /// At 150 % the right and the bottom take darker greys. There are no inner lines.
    /// </summary>
    public static readonly EdgeSet Dark = new(
        Low: new(Right: DarkLine, Bottom: DarkLine, Corner: DarkLine, TopLeft: DarkLine),
        High: new(Right: BassoonColors.Rgb(0x6E6C6D), Bottom: BassoonColors.Rgb(0x555154), Corner: DarkCorner, TopLeft: DarkLine));

    /// <summary>High contrast: one line in the window text colour on the right and the bottom.</summary>
    public static EdgeSet HighContrast(Color windowText) => EdgeSet.Single(new(windowText, windowText, windowText));
}
