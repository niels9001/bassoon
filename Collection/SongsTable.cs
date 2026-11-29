using Microsoft.UI.Xaml.Media;
using Windows.UI;
using static Microsoft.UI.Reactor.Factories;

namespace Zune;

/// <summary>
/// The SONGS view: every song in one table of four columns (song, song artist, album and
/// genre), then the empty rating and device columns, with the CHOOSE COLUMNS button under the
/// list. The table has fixed column positions; only the parts anchored to the window's right
/// edge or bottom follow its size. The rows are a <see cref="ListPane"/>; this draws the rest.
/// </summary>
internal static class SongsTable
{
    private static readonly string[] s_labels = ["Song", "Song artist", "Album", "Genre"];

    private static readonly string[] s_separatorKeys =
        [.. Enumerable.Range(0, ZuneMetrics.SongsTableSeparators.Length).Select(i => "sep" + i.ToString(System.Globalization.CultureInfo.InvariantCulture))];

    /// <summary>
    /// The columns after the song title: each starts at its header's pen, and its text has
    /// faded out by the next separator.
    /// </summary>
    public static readonly IReadOnlyList<ListColumn> Columns =
    [
        .. Enumerable.Range(1, s_labels.Length - 1)
            .Select(i => new ListColumn(ZuneMetrics.SongsTablePens[i], ZuneMetrics.SongsTableSeparators[i])),
    ];

    /// <summary>The song column's text has faded out by the first separator.</summary>
    public static double TitleRight => ZuneMetrics.SongsTableSeparators[0];

    /// <summary>One row per song, in the order given, with the song's artist, album and genre.</summary>
    public static IReadOnlyList<ListLine> Lines(IEnumerable<Track> tracks)
        => tracks
            .Select((track, i) => new ListLine
            {
                Id = track.Id,
                Text = track.Title,
                Cells = [track.Artist.Name, track.Album.Title, track.Artist.Genre],
                Baseline = i * ZuneMetrics.RowPitch,
            })
            .ToArray();

    /// <summary>
    /// Everything but the rows: the column names, the sort arrow after SONG, the rating and
    /// device glyphs, the separators, the edge line while the list has a scrollbar, and the
    /// CHOOSE COLUMNS button. None of it takes the pointer.
    /// </summary>
    public static Element Chrome(PixelSnap px, ZunePalette palette, double width, double height, bool scrolls)
    {
        var children = new List<Element?>(s_labels.Length + ZuneMetrics.SongsTableSeparators.Length + 5);
        var labelTop = px.TopForBaseline(ZuneType.ColumnHeader, ZuneMetrics.HeaderBaseline);
        for (var i = 0; i < s_labels.Length; i++)
        {
            children.Add(ZuneType.Text(s_labels[i], ZuneType.ColumnHeader, palette.ColumnHeader)
                .Canvas(ZuneMetrics.SongsTablePens[i], labelTop)
                .WithKey(s_labels[i]));
        }

        children.Add(SortArrow(px, palette).WithKey("sort"));
        children.Add(Glyph(px, palette, ZuneGlyph.HeaderHeart, ZuneMetrics.SongsTableHeartLeft, ZuneMetrics.SongsTableHeartTop)
            .WithKey("heart"));
        children.Add(Glyph(px, palette, ZuneGlyph.HeaderDevice, ZuneMetrics.SongsTableDeviceLeft, ZuneMetrics.HeaderDeviceTop)
            .WithKey("device"));

        var separatorBottom = height - ZuneMetrics.SongsTableSeparatorBottomFromBottom;
        for (var i = 0; i < ZuneMetrics.SongsTableSeparators.Length; i++)
        {
            var centre = ZuneMetrics.SongsTableSeparators[i] + 0.5;
            children.Add(CollectionPage.Rule(px, palette, palette.TableSeparator, centre, ZuneMetrics.DividerTop, separatorBottom)
                .WithKey(s_separatorKeys[i]));
        }

        if (scrolls)
        {
            var centre = width - ZuneMetrics.SongsEdgeLineFromRight + 0.5;
            var bottom = height - ZuneMetrics.SongsTableEdgeBottomFromBottom;
            children.Add(CollectionPage.Rule(px, palette, palette.PaneEdge, centre, ZuneMetrics.DividerTop, bottom).WithKey("edge"));
        }

        children.Add(ChooseColumns(px, palette, width, height).WithKey("choose"));
        return Canvas([.. children])
            .IsHitTestVisible(false)
            .AccessibilityHidden();
    }

    // Solid and crisp: its rows snap to device pixels, so at 150 % the widest can end half a
    // pixel past the design box, and the arrow takes the box that holds all of its ink.
    private static Element SortArrow(PixelSnap px, ZunePalette palette)
    {
        var (x, ox) = px.Split(ZuneMetrics.SongsSortArrowLeft);
        var (y, oy) = px.Split(ZuneMetrics.SongsSortArrowTop);
        var (width, height) = ZuneGlyphs.InkBox(ZuneGlyph.SortUp, px, ox, oy);
        return ZuneGlyphs.Draw(ZuneGlyph.SortUp, px, palette.SortArrow, palette.Page, ox, oy, palette.IsHighContrast)
            .Width(width)
            .Height(height)
            .Canvas(x, y);
    }

    private static Element Glyph(PixelSnap px, ZunePalette palette, ZuneGlyph glyph, double left, double top)
    {
        var (x, ox) = px.Split(left);
        var (y, oy) = px.Split(top);
        return ZuneGlyphs.Draw(glyph, px, palette.HeaderGlyph, palette.Page, ox, oy, palette.IsHighContrast).Canvas(x, y);
    }

    /// <summary>
    /// The CHOOSE COLUMNS button: a rounded box with a 1-DIP border over a grey gradient, both
    /// at their exact positions and left to anti-aliasing, with its label inset from the left.
    /// The border is the whole box in the border colour, and the gradient fills only the area
    /// inside it, on top. Each edge is then anti-aliased against one colour only, so the dark
    /// bottom of the gradient never bleeds into the box's outer corners.
    /// The columns it would choose are fixed in this sample, so it is drawn but inert.
    /// </summary>
    private static Element ChooseColumns(PixelSnap px, ZunePalette palette, double width, double height)
    {
        var left = width - ZuneMetrics.ChooseColumnsFromRight;
        var top = height - ZuneMetrics.ChooseColumnsFromBottom;
        var w = ZuneMetrics.ChooseColumnsWidth;
        var h = ZuneMetrics.ChooseColumnsHeight;
        var t = ZuneMetrics.ChooseColumnsBorder;
        var (x, ox) = px.Split(left);
        var (y, oy) = px.Split(top);
        var boxWidth = Math.Ceiling(((w + ox) * px.Scale) + 1) / px.Scale;
        var boxHeight = Math.Ceiling(((h + oy) * px.Scale) + 1) / px.Scale;
        var border = new GlyphBuilder(px, ox, oy) { FlattenCurves = true }
            .ExactRoundRect(0, 0, w, h, ZuneMetrics.ChooseColumnsOuterRadius)
            .ToString();
        var fill = new GlyphBuilder(px, ox, oy) { FlattenCurves = true }
            .ExactRoundRect(t, t, w - (2 * t), h - (2 * t), ZuneMetrics.ChooseColumnsInnerRadius)
            .ToString();
        Brush fillBrush = palette.IsHighContrast ? ZuneBrushes.Solid(palette.Page) : ZuneBrushes.ChooseColumns(t, h);

        return Canvas(
                Shape(border, ZuneBrushes.Solid(palette.ButtonBorder), boxWidth, boxHeight).Canvas(x, y).WithKey("border"),
                Shape(fill, fillBrush, boxWidth, boxHeight).Canvas(x, y).WithKey("fill"),
                ZuneType.Text("Choose columns", ZuneType.SmallLink, palette.ButtonText)
                    .Canvas(
                        left + ZuneMetrics.ChooseColumnsLabelInset,
                        px.TopForBaseline(ZuneType.SmallLink, height - ZuneMetrics.ChooseColumnsBaselineFromBottom))
                    .WithKey("label"));

        static Element Shape(string markup, Brush brush, double boxWidth, double boxHeight)
            => (Path2D() with { PathDataString = markup, FillRule = FillRule.Nonzero })
                .Fill(brush)
                .Width(boxWidth)
                .Height(boxHeight);
    }
}
