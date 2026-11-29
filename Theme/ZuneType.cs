using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using Windows.UI.Text;
using static Microsoft.UI.Reactor.Factories;
using Typography = Microsoft.UI.Xaml.Documents.Typography;

namespace Zune;

/// <summary>
/// A text style: Segoe UI at one size and weight, optionally upper-cased.
/// </summary>
/// <remarks>
/// Layout code places text by its baseline. These helpers turn a baseline or cap top into the
/// text element's top from Segoe UI's line metrics, which matches how a TextBlock or
/// RichTextBlock stacks a single line.
/// </remarks>
internal readonly record struct TypeRole(double Size, FontWeight Weight, bool Upper = false)
{
    /// <summary>Distance from the text element's top to the top of a capital letter.</summary>
    public double CapTop => (ZuneType.Ascent - ZuneType.CapHeight) * Size;

    /// <summary>Distance from the text element's top to the baseline.</summary>
    public double Baseline => ZuneType.Ascent * Size;

    /// <summary>The height of one line.</summary>
    public double LineHeight => ZuneType.LineBox * Size;

    /// <summary>The text element's top that puts the cap top at <paramref name="capTop"/>.</summary>
    public double TopForCapTop(double capTop) => capTop - CapTop;

    /// <summary>The text element's top that puts the baseline at <paramref name="baseline"/>.</summary>
    public double TopForBaseline(double baseline) => baseline - Baseline;

    public TypeRole WithSize(double size) => this with { Size = size };

    public TypeRole WithWeight(FontWeight weight) => this with { Weight = weight };

    /// <summary><paramref name="text"/> in this role's case.</summary>
    public string Cased(string text) => Upper ? text.ToUpperInvariant() : text;
}

/// <summary>
/// The type ramp. Every label is Segoe UI from the OS. Glyph advances are rounded to whole
/// DIPs and kerning is off, which is how the original spaces its text; see
/// <see cref="TextMeasure"/>.
/// </summary>
internal static class ZuneType
{
    public const string Family = "Segoe UI";

    // Segoe UI's vertical metrics, as fractions of the font size (2048 units per em). A line is
    // the ascent plus the descent tall.
    public const double Ascent = 2210.0 / 2048;
    public const double Descent = 514.0 / 2048;
    public const double CapHeight = 0.7002;
    public const double XHeight = 0.5;
    public const double LineBox = Ascent + Descent;

    public static readonly FontWeight Light = FontWeights.Light;
    public static readonly FontWeight SemiLight = FontWeights.SemiLight;
    public static readonly FontWeight Regular = FontWeights.Normal;
    public static readonly FontWeight SemiBold = FontWeights.SemiBold;
    public static readonly FontWeight Bold = FontWeights.Bold;

    [ThreadStatic] private static FontFamily? t_family;

    public static FontFamily FontFamily => t_family ??= new FontFamily(Family);

    // Navigation
    public static readonly TypeRole Pivot = new(23, Light);
    public static readonly TypeRole SecondLevel = new(11, Bold, Upper: true);
    public static readonly TypeRole SecondLevelUnselected = new(11, Regular, Upper: true);
    public static readonly TypeRole ViewPivot = new(16, SemiBold, Upper: true);

    // Collection panes
    public static readonly TypeRole ColumnHeader = new(11, Bold, Upper: true);
    public static readonly TypeRole SortLink = new(11, Bold, Upper: true);
    public static readonly TypeRole Row = new(13, SemiBold);
    public static readonly TypeRole TrackNumber = new(19, Regular);
    public static readonly TypeRole AlbumTitle = new(11, SemiBold);
    public static readonly TypeRole AlbumSubLine = new(11, SemiBold);
    public static readonly TypeRole GroupHeader = new(19, SemiBold);
    public static readonly TypeRole EmptyHeadline = new(35, Regular);
    public static readonly TypeRole EmptyLink = new(16, Regular);

    // Chrome
    public static readonly TypeRole Search = new(11, Bold, Upper: true);
    public static readonly TypeRole SmallLink = new(9, Bold, Upper: true);
    public static readonly TypeRole Tooltip = new(12, Bold);
    public static readonly TypeRole SignIn = new(12.5, SemiBold, Upper: true);
    public static readonly TypeRole CreateAccount = new(9.5, SemiBold, Upper: true);
    public static readonly TypeRole Menu = new(14, Regular);

    // Bottom bar
    public static readonly TypeRole Toast = new(11, SemiBold);
    public static readonly TypeRole VolumeLabel = new(9, SemiBold, Upper: true);
    public static readonly TypeRole DeviceHint = new(11, SemiBold);
    public static readonly TypeRole BarTitle = new(12, SemiBold);
    public static readonly TypeRole BarElapsed = new(11, SemiBold);
    public static readonly TypeRole BarRemaining = new(11, SemiBold);

    // Quickplay
    public static readonly TypeRole QuickplayHeading = new(48, Light);
    public static readonly TypeRole WelcomeCopy = new(13, SemiBold);
    public static readonly TypeRole PinsCopy = new(16, Regular);
    public static readonly TypeRole GoToCaption = new(11, Bold, Upper: true);

    /// <summary>The album title over a hovered small Quickplay tile, or over one with no cover.</summary>
    public static readonly TypeRole TileCaptionSmall = new(19, Regular, Upper: true);

    /// <summary>The album title over the hovered large Quickplay tile, or over it with no cover.</summary>
    public static readonly TypeRole TileCaptionLarge = new(24, Regular, Upper: true);

    // Now Playing
    public static readonly TypeRole NowPlayingArtist = new(28, Bold, Upper: true);
    public static readonly TypeRole NowPlayingAlbum = new(24, Regular, Upper: true);
    public static readonly TypeRole NowPlayingTrack = new(24, SemiBold);
    public static readonly TypeRole QueueSongTitle = new(19, SemiBold);
    public static readonly TypeRole QueueArtist = new(11, Bold, Upper: true);
    public static readonly TypeRole QueuePill = new(9, Bold, Upper: true);

    /// <summary>
    /// A single line of <paramref name="content"/> in <paramref name="role"/>. When
    /// <paramref name="fadeWidth"/> is set and the text is wider, the text fades out over the last
    /// <see cref="ZuneMetrics.CaptionFadeWidth"/> DIPs before that width instead of showing an
    /// ellipsis.
    /// </summary>
    public static RichTextBlockElement Text(string content, TypeRole role, Color color, double? fadeWidth = null)
    {
        var spaced = TextMeasure.Layout(role.Cased(content ?? string.Empty), role);
        Brush brush = fadeWidth is { } limit && spaced.Width > limit
            ? ZuneBrushes.HorizontalFade(color, Math.Max(0, limit - ZuneMetrics.CaptionFadeWidth), limit, spaced.Width)
            : ZuneBrushes.Solid(color);
        return Text(spaced, role, brush);
    }

    /// <summary>A single line of <paramref name="content"/> in <paramref name="role"/>, painted with <paramref name="brush"/>.</summary>
    public static RichTextBlockElement Text(string content, TypeRole role, Brush brush)
        => Text(TextMeasure.Layout(role.Cased(content ?? string.Empty), role), role, brush);

    // Every label is a copy of this one element. A record copy keeps the setter array and the
    // modifiers by reference, so a label whose text, size and brush haven't changed still compares
    // equal and the reconciler skips it. A setter added per label would be a new array each time.
    private static readonly RichTextBlockElement s_template =
        (RichTextBlock(Array.Empty<RichTextParagraph>()) with
        {
            IsTextSelectionEnabled = false,
            TextWrapping = TextWrapping.NoWrap,
            IsTextScaleFactorEnabled = false,
        })
            .Set(static block => TextMeasure.ApplyFeatures(block))
            .OnMountAdd(static fe => TurnOffKerning(fe))
            .IsHitTestVisible(false);

    private static RichTextBlockElement Text(SpacedText spaced, TypeRole role, Brush brush)
        => s_template with
        {
            Paragraphs = spaced.Paragraphs,
            FontFamily = FontFamily,
            FontSize = role.Size,
            FontWeight = role.Weight,
            Foreground = brush,
        };

    /// <summary>Turns off kerning, ligatures and contextual forms, which the original never applies.</summary>
    public static void TurnOffKerning(DependencyObject element)
    {
        Typography.SetKerning(element, false);
        Typography.SetStandardLigatures(element, false);
        Typography.SetContextualAlternates(element, false);
    }
}
