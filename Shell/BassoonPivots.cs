using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

/// <summary>
/// The pivot rows: the top pivots, the media row of Collection, and the Music view pivots.
/// Every item's pen comes from a fixed table, so selecting one never moves another. Hover and
/// selection change colours, and on the media row the weight; nothing moves or resizes.
/// </summary>
internal static class BassoonPivots
{
    /// <summary>How far the hit box reaches past the text on every side.</summary>
    internal const double Pad = BassoonMetrics.ChromePad;

    private const string Selected = "Selected";

    private static readonly (string Label, BassoonPage Page)[] s_top =
    [
        ("quickplay", BassoonPage.Quickplay),
        ("collection", BassoonPage.Collection),
    ];

    private static readonly string[] s_media = ["music", "videos", "pictures", "podcasts"];

    private static readonly (string Label, MusicView View, bool Live)[] s_views =
    [
        ("artists", MusicView.Artists, true),
        ("genres", MusicView.Genres, false),
        ("albums", MusicView.Albums, true),
        ("songs", MusicView.Songs, true),
        ("playlists", MusicView.Playlists, false),
    ];

    private static readonly int s_liveViews = s_views.Count(v => v.Live);

    /// <summary>How many second-level items there are; MUSIC is item 0.</summary>
    public static int SecondLevelCount => s_media.Length;

    /// <summary>How many view pivots there are; ARTISTS is item 0.</summary>
    public static int ViewPivotCount => s_views.Length;

    /// <summary>The page pivots, from the left edge. They reach into the drag band, so they punch through it.</summary>
    public static Element TopPivots(BassoonPage page, Action<BassoonPage> onPage, BassoonPalette palette, PixelSnap px)
    {
        var role = BassoonType.Pivot;
        var top = px.TopForBaseline(role, BassoonMetrics.TopPivotBaseline) - Pad;
        var items = new Element[s_top.Length];
        for (var i = 0; i < s_top.Length; i++)
        {
            var (label, target) = s_top[i];
            var selected = target == page;
            items[i] = Item(new ChromeButtonProps
                {
                    Name = Capitalized(label),
                    Label = label,
                    Role = role,
                    Rest = selected ? palette.PivotActive : palette.PivotInactive,
                    Hover = selected ? palette.PivotActive : palette.PivotInactiveHover,
                    OnClick = () => onPage(target),
                    ItemStatus = selected ? Selected : string.Empty,
                    PositionInSet = (i + 1, s_top.Length),
                    Region = NonClientRegionKind.Passthrough,
                },
                BassoonMetrics.TopPivotPens[i],
                top,
                label);
        }

        return Row(items, HorizontalAlignment.Left);
    }

    /// <summary>
    /// MUSIC, VIDEOS, PICTURES and PODCASTS, from the left edge. Only Music is built, so the
    /// others are drawn and hoverable but stay out of the tab order and the automation tree.
    /// </summary>
    public static Element SecondLevel(BassoonPalette palette, PixelSnap px, Func<int, (double Dx, double Opacity)>? motion = null)
    {
        // Both weights share a size, so they share a top.
        var top = px.TopForBaseline(BassoonType.SecondLevel, BassoonMetrics.SecondLevelBaseline) - Pad;
        var items = new Element[s_media.Length];
        for (var i = 0; i < s_media.Length; i++)
        {
            var label = s_media[i];
            var props = i == 0
                ? new ChromeButtonProps
                {
                    Name = Capitalized(label),
                    Label = label,
                    Role = BassoonType.SecondLevel,
                    Rest = palette.SecondLevelSelected,
                    ItemStatus = Selected,
                }
                : new ChromeButtonProps
                {
                    Name = Capitalized(label),
                    Label = label,
                    Role = BassoonType.SecondLevelUnselected,
                    Rest = palette.SecondLevelUnselected,
                    Hover = palette.SecondLevelHover,
                    Inert = true,
                    IsTabStop = false,
                };
            items[i] = Moved(Item(props, BassoonMetrics.SecondLevelPens[i], top, label), motion, i);
        }

        return Row(items, HorizontalAlignment.Left);
    }

    /// <summary>
    /// ARTISTS, GENRES, ALBUMS, SONGS and PLAYLISTS, from the right edge. A view switches on
    /// release; the selected one ignores hover, and none has a pressed look.
    /// </summary>
    public static Element ViewPivots(
        MusicView view,
        Action<MusicView> onView,
        BassoonPalette palette,
        PixelSnap px,
        Func<int, (double Dx, double Opacity)>? motion = null)
    {
        var role = BassoonType.ViewPivot;
        var top = px.TopForBaseline(role, BassoonMetrics.ViewPivotBaseline) - Pad;
        var position = 0;
        var items = new Element[s_views.Length];
        for (var i = 0; i < s_views.Length; i++)
        {
            var (label, target, live) = s_views[i];
            var selected = target == view;
            var props = new ChromeButtonProps
            {
                Name = Capitalized(label),
                Label = label,
                Role = role,
                Rest = selected ? palette.ViewPivotSelected : palette.ViewPivotUnselected,
                Hover = selected ? palette.ViewPivotSelected : palette.ViewPivotHover,
            };

            props = live
                ? props with
                {
                    OnClick = selected ? null : () => onView(target),
                    ItemStatus = selected ? Selected : string.Empty,
                    PositionInSet = (++position, s_liveViews),
                }
                : props with { Inert = true, IsTabStop = false };

            items[i] = Moved(Item(props, -BassoonMetrics.ViewPivotPensFromRight[i], top, label), motion, i);
        }

        return Row(items, HorizontalAlignment.Right);
    }

    /// <summary>A text button whose ink starts at <paramref name="pen"/>; its hit box reaches <see cref="Pad"/> past the text.</summary>
    internal static Element Item(ChromeButtonProps props, double pen, double top, string key)
        => Component<ChromeButton, ChromeButtonProps>(props with
            {
                ContentMargin = new Thickness(Pad),
                ContentAlignment = HorizontalAlignment.Left,
            })
            .Canvas(pen - Pad, top)
            .WithKey(key);

    /// <summary>
    /// Applies item <paramref name="index"/>'s entrance offset and opacity. The offset is a
    /// render translation, so it stays fractional and leaves the item's layout alone.
    /// </summary>
    private static Element Moved(Element item, Func<int, (double Dx, double Opacity)>? motion, int index)
    {
        if (motion is null)
        {
            return item;
        }

        var (dx, opacity) = motion(index);
        return item.Opacity(opacity).Translation((float)dx, 0, 0);
    }

    /// <summary>A zero-size canvas pinned to one top corner; items sit at their pens from that corner.</summary>
    internal static Element Row(Element[] items, HorizontalAlignment corner)
        => Canvas(items)
            .Width(0)
            .Height(0)
            .HAlign(corner)
            .VAlign(VerticalAlignment.Top);

    private static string Capitalized(string label) => string.Concat(label[..1].ToUpperInvariant(), label[1..]);
}
