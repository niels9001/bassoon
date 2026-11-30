using System.Globalization;
using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;
using Windows.UI.Text;
using DocParagraph = Microsoft.UI.Xaml.Documents.Paragraph;
using DocRun = Microsoft.UI.Xaml.Documents.Run;
using Typography = Microsoft.UI.Xaml.Documents.Typography;

namespace Bassoon;

/// <summary>
/// One line of text laid out on whole-DIP glyph advances.
/// </summary>
/// <param name="Width">The pen position after the last glyph.</param>
/// <param name="Paragraphs">One paragraph of runs. Each run carries the character spacing that moves its glyphs onto whole-DIP pens.</param>
/// <param name="LastSpacing">The character spacing on the last glyph, in 1/1000 em.</param>
internal sealed record SpacedText(double Width, RichTextParagraph[] Paragraphs, int LastSpacing);

/// <summary>An OpenType feature that one glyph needs to match the original's font.</summary>
internal enum GlyphFeature : byte
{
    None,

    /// <summary>ASCII digits, in every weight: stylistic set 1.</summary>
    Digits,

    /// <summary>The ampersand in Regular and Bold: stylistic set 20.</summary>
    Ampersand,
}

/// <summary>
/// Lays out single-line text the way the original player draws it: no kerning, and every glyph
/// advance rounded to a whole DIP. Layout code also uses it to size fixed slots, tooltips and
/// fades before the text is on screen.
/// </summary>
/// <remarks>
/// <para>
/// WinUI places glyphs on their exact fractional advances. To land each glyph on a rounded pen,
/// the line is split into runs and each run gets the <c>CharacterSpacing</c> that adds the
/// difference. CharacterSpacing is a whole number of 1/1000 em, so a carry stops the rounding
/// error from building up: every pen lands within half a thousandth of an em of its target.
/// </para>
/// <para>
/// The original ships its own build of Segoe UI. Its digits are Segoe UI's stylistic set 1 in
/// every weight, and its Regular and Bold ampersands are set 20, so those glyphs get runs of
/// their own with the feature on (<see cref="ApplyFeatures"/>). Neither set may cover a whole
/// line, because each also changes other letters. Four glyphs still differ by a few design
/// units; the pen follows the original's advance for those, and the spacing corrects WinUI's.
/// </para>
/// <para>
/// Advances come from one off-tree TextBlock per UI thread, measured at the font's units per em
/// so they read out in design units. Results are cached per glyph and per line. Scripts that
/// shape across characters (Arabic, Indic and similar) stay in one run without spacing, because
/// splitting them would break their shaping.
/// </para>
/// <para>Upstream candidate: a text primitive with rounded advances and kerning off.</para>
/// </remarks>
internal static class TextMeasure
{
    const double UnitsPerEm = 2048;
    const double FallbackProbeSize = 1000;
    const int Repeat = 4;
    const int LineCacheLimit = 4096;

    static readonly SpacedText s_empty = new(0, [new RichTextParagraph([])], 0);

    [ThreadStatic] static TextBlock? t_probe;
    [ThreadStatic] static double t_probeSize;
    [ThreadStatic] static GlyphFeature t_probeFeature;
    [ThreadStatic] static Dictionary<ushort, double>? t_frames;
    [ThreadStatic] static Dictionary<(ushort Weight, string Glyph), double>? t_advances;
    [ThreadStatic] static Dictionary<(string Text, double Size, ushort Weight), SpacedText>? t_lines;

    /// <summary>The font size the probe measures at: the font's units per em, unless the platform rejects it.</summary>
    public static double ProbeSize
    {
        get
        {
            EnsureProbe();
            return t_probeSize;
        }
    }

    /// <summary>The pen position after the last glyph of <paramref name="text"/> in <paramref name="role"/>.</summary>
    public static double Width(string text, TypeRole role)
        => string.IsNullOrEmpty(text) ? 0 : Layout(role.Cased(text), role).Width;

    /// <summary>Lays out text that is already cased for <paramref name="role"/>.</summary>
    public static SpacedText Layout(string cased, TypeRole role)
    {
        if (string.IsNullOrEmpty(cased))
        {
            return s_empty;
        }

        var lines = t_lines ??= [];
        var key = (cased, role.Size, role.Weight.Weight);
        if (lines.TryGetValue(key, out var line))
        {
            return line;
        }

        if (lines.Count >= LineCacheLimit)
        {
            lines.Clear();
        }

        line = Build(Sanitize(cased), role);
        lines[key] = line;
        return line;
    }

    /// <summary>
    /// The advance WinUI gives one grapheme at 1 DIP, measured with kerning off and with the
    /// grapheme's <see cref="FeatureOf(string, FontWeight)">feature</see> on.
    /// </summary>
    public static double Advance(string grapheme, FontWeight weight)
    {
        var advances = t_advances ??= [];
        var key = (weight.Weight, grapheme);
        if (advances.TryGetValue(key, out var advance))
        {
            return advance;
        }

        EnsureProbe();
        var framed = new StringBuilder(2 + (grapheme.Length * Repeat)).Append('x');
        for (var i = 0; i < Repeat; i++)
        {
            framed.Append(grapheme);
        }

        // Neither stylistic set changes 'x', so the frame measured without one still applies.
        framed.Append('x');
        var units = (Measure(framed.ToString(), weight, FeatureOf(grapheme, weight)) - Frame(weight)) / Repeat;

        // At the units-per-em size an advance is a whole number of design units, so rounding
        // removes any whole-pixel ceiling the measure pass adds.
        if (t_probeSize == UnitsPerEm)
        {
            units = Math.Round(units);
        }

        advance = Math.Max(0, units) / t_probeSize;
        advances[key] = advance;
        return advance;
    }

    /// <summary>
    /// The advance the original gives one grapheme at 1 DIP. It equals <see cref="Advance"/>
    /// except for the few glyphs whose width differs in the original's font.
    /// </summary>
    public static double PenAdvance(string grapheme, FontWeight weight)
        => OriginalUnits(grapheme, weight) is { } units ? units / UnitsPerEm : Advance(grapheme, weight);

    /// <summary>The feature <paramref name="grapheme"/> needs in <paramref name="weight"/>.</summary>
    public static GlyphFeature FeatureOf(string grapheme, FontWeight weight)
        => grapheme.Length == 1 ? FeatureOf(grapheme[0], weight) : GlyphFeature.None;

    static GlyphFeature FeatureOf(char ch, FontWeight weight) => ch switch
    {
        >= '0' and <= '9' => GlyphFeature.Digits,
        '&' when weight.Weight is 400 or 700 => GlyphFeature.Ampersand,
        _ => GlyphFeature.None,
    };

    /// <summary>
    /// Turns each run's stylistic sets on or off to match its glyphs. Runs are built so that a
    /// run needing a feature holds nothing else. Both sets are written on every run, because an
    /// update can patch new text into a run that had a feature before.
    /// </summary>
    public static void ApplyFeatures(RichTextBlock block)
    {
        var weight = block.FontWeight;
        foreach (var item in block.Blocks)
        {
            if (item is not DocParagraph paragraph)
            {
                continue;
            }

            foreach (var inline in paragraph.Inlines)
            {
                if (inline is DocRun run)
                {
                    var feature = RunFeature(run.Text, weight);
                    Typography.SetStylisticSet1(run, feature == GlyphFeature.Digits);
                    Typography.SetStylisticSet20(run, feature == GlyphFeature.Ampersand);
                }
            }
        }
    }

    static GlyphFeature RunFeature(string text, FontWeight weight)
    {
        if (string.IsNullOrEmpty(text))
        {
            return GlyphFeature.None;
        }

        var feature = FeatureOf(text[0], weight);
        foreach (var ch in text)
        {
            if (FeatureOf(ch, weight) != feature)
            {
                return GlyphFeature.None;
            }
        }

        return feature;
    }

    // The original's advance, in design units, where it differs from Segoe UI's.
    static double? OriginalUnits(string grapheme, FontWeight weight) => (weight.Weight, grapheme) switch
    {
        (600, "I") => 602,
        (600, "Q") => 1542,
        (600, "&") => 1466,
        (300, "Q") => 1559,
        _ => null,
    };

    static SpacedText Build(string text, TypeRole role)
    {
        if (NeedsShaping(text))
        {
            EnsureProbe();
            var width = Measure(text, role.Weight, GlyphFeature.None) * role.Size / t_probeSize;
            return new SpacedText(width, [new RichTextParagraph([new RichTextRun(text) { CharacterSpacing = 0 }])], 0);
        }

        var size = role.Size;
        var inlines = new List<RichTextInline>(4);
        var segment = new StringBuilder(text.Length);
        double pen = 0, placed = 0;
        int? spacing = null;
        var feature = GlyphFeature.None;
        var index = 0;
        while (index < text.Length)
        {
            var length = StringInfo.GetNextTextElementLength(text, index);
            var grapheme = text.Substring(index, length);
            index += length;

            // pen: where the original draws the next glyph, on its own rounded advance. placed:
            // where WinUI will, on WinUI's advance plus the spacing so far. Each glyph's spacing
            // closes the gap, to the nearest 1/1000 em.
            var advance = Advance(grapheme, role.Weight) * size;
            var original = OriginalUnits(grapheme, role.Weight) is { } units ? units * size / UnitsPerEm : advance;
            pen += Math.Floor(original + 0.5);
            var c = (int)Math.Round(1000 * (pen - placed - advance) / size, MidpointRounding.AwayFromZero);
            placed += advance + (c * size / 1000);

            var glyphFeature = FeatureOf(grapheme, role.Weight);
            if (spacing is { } previous && (previous != c || feature != glyphFeature))
            {
                inlines.Add(new RichTextRun(segment.ToString()) { CharacterSpacing = previous });
                segment.Clear();
            }

            spacing = c;
            feature = glyphFeature;
            segment.Append(grapheme);
        }

        inlines.Add(new RichTextRun(segment.ToString()) { CharacterSpacing = spacing ?? 0 });
        return new SpacedText(pen, [new RichTextParagraph([.. inlines])], spacing ?? 0);
    }

    static double Frame(FontWeight weight)
    {
        var frames = t_frames ??= [];
        if (!frames.TryGetValue(weight.Weight, out var frame))
        {
            frame = Measure("xx", weight, GlyphFeature.None);
            frames[weight.Weight] = frame;
        }

        return frame;
    }

    static double Measure(string text, FontWeight weight, GlyphFeature feature)
    {
        var probe = t_probe!;
        probe.FontWeight = weight;
        if (feature != t_probeFeature)
        {
            Typography.SetStylisticSet1(probe, feature == GlyphFeature.Digits);
            Typography.SetStylisticSet20(probe, feature == GlyphFeature.Ampersand);
            t_probeFeature = feature;
            probe.InvalidateMeasure();
        }

        probe.Text = text;
        probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return probe.DesiredSize.Width;
    }

    static void EnsureProbe()
    {
        if (t_probe is not null)
        {
            return;
        }

        var probe = new TextBlock
        {
            FontFamily = BassoonType.FontFamily,
            CharacterSpacing = 0,
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.None,
            IsTextScaleFactorEnabled = false,
            UseLayoutRounding = false,
        };
        BassoonType.TurnOffKerning(probe);
        t_probe = probe;

        // Keep the units-per-em size only if text measures in proportion to it.
        t_probeFeature = GlyphFeature.None;
        probe.FontSize = 64;
        var reference = Measure("xxxxxxxx", BassoonType.Regular, GlyphFeature.None) / 64;
        t_probeSize = Accepts(UnitsPerEm, reference) ? UnitsPerEm : FallbackProbeSize;
        probe.FontSize = t_probeSize;
    }

    static bool Accepts(double size, double reference)
    {
        var probe = t_probe!;
        probe.FontSize = size;
        var scaled = Measure("xxxxxxxx", BassoonType.Regular, GlyphFeature.None) / size;
        return reference > 0 && Math.Abs(scaled - reference) <= reference * 0.01;
    }

    static string Sanitize(string text)
    {
        var index = 0;
        while (index < text.Length && !char.IsControl(text[index]))
        {
            index++;
        }

        if (index == text.Length)
        {
            return text;
        }

        var chars = text.ToCharArray();
        for (; index < chars.Length; index++)
        {
            if (char.IsControl(chars[index]))
            {
                chars[index] = ' ';
            }
        }

        return new string(chars);
    }

    static bool NeedsShaping(string text)
    {
        foreach (var ch in text)
        {
            if (ch is (>= '\u0590' and <= '\u08FF')
                or (>= '\u0900' and <= '\u0DFF')
                or (>= '\u0E00' and <= '\u0FFF')
                or (>= '\u1000' and <= '\u109F')
                or (>= '\u1780' and <= '\u18AF')
                or (>= '\uFB1D' and <= '\uFDFF')
                or (>= '\uFE70' and <= '\uFEFF'))
            {
                return true;
            }
        }

        return false;
    }
}
