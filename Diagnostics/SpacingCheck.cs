#if DEBUG
using System.Globalization;
using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using static Microsoft.UI.Reactor.Factories;
using Colors = Microsoft.UI.Colors;

namespace Bassoon;

/// <summary>
/// A Debug-only check of <see cref="TextMeasure"/>. It lays out reference strings whose spacing
/// and widths are known, compares them with what the engine computes, and reports where WinUI
/// actually drew each glyph. Start the app with <c>--check-spacing</c>; the report goes to
/// standard error as <c>spacing:</c> lines.
/// </summary>
internal sealed class SpacingCheck : Component
{
    private static readonly (string Text, TypeRole Role, int[] Spacing, double Width)[] s_cases =
    [
        ("quickplay", new(23, BassoonType.Light), [5, -13, 12, -9, -9, 5, 12, -15, -19], 89),
        ("collection", new(23, BassoonType.Light), [-9, 4, 12, 13, 17, -9, 7, 12, 5, -14], 92),
        ("MUSIC", new(11, BassoonType.Bold), [43, 4, -15, -44, 12], 35),
        ("MUSIC", new(11, BassoonType.Regular), [11, 40, 15, 6, 17], 34),
        ("VIDEOS", new(11, BassoonType.Regular), [15, 7, 26, 40, -27, 14], 38),
        ("PICTURES", new(11, BassoonType.Regular), [-15, 7, 17, 22, 40, 38, 40, 14], 49),
        ("PODCASTS", new(11, BassoonType.Regular), [-15, -26, 26, 17, -9, 15, 21, 14], 54),
        ("VIDEOS", new(11, BassoonType.Bold), [-31, -44, -10, 13, -31, -15], 38),
        ("PICTURES", new(11, BassoonType.Bold), [22, -44, 12, -40, 4, -17, 14, -15], 50),
        ("PODCASTS", new(11, BassoonType.Bold), [22, -31, -10, 12, 25, -16, -40, -15], 56),
        ("ARTISTS", new(16, BassoonType.SemiBold), [16, 3, 10, 21, 18, 11, 18], 62),
        ("GENRES", new(16, BassoonType.SemiBold), [-10, -17, -17, 2, -18, 18], 58),
        ("ALBUMS", new(16, BassoonType.SemiBold), [16, 11, 21, -15, 13, 18], 64),
        ("SONGS", new(16, BassoonType.SemiBold), [18, -6, -17, -10, 18], 53),
        ("PLAYLISTS", new(16, BassoonType.SemiBold), [-22, 11, 16, -14, 11, 21, 18, 11, 18], 77),
        ("SETTINGS", new(9, BassoonType.Bold), [-5, 23, -30, -30, 16, -12, -45, -5], 41),
        ("HELP", new(9, BassoonType.Bold), [12, 23, 44, 53], 23),
        ("SEARCH", new(11, BassoonType.Bold), [-15, 13, 24, -16, 12, -39], 42),
        ("22 PALMS", new(28, BassoonType.Bold), [-4, -4, 10, -7, 11, -11, 7, 11], 134),
        ("SUNSET GRID", new(24, BassoonType.Regular), [10, -20, 2, 10, -5, 17, 18, -19, -15, -16, 7], 145),
        ("Chrome Horizon", new(24, BassoonType.SemiBold), [4, 1, 5, -14, -10, 10, 17, 14, -13, 4, -11, -6, -14, 0], 179),

        // Digits and '&' take stylistic sets, and Semibold 'I' takes the original's advance.
        ("Ice on the Wire", new(12, BassoonType.SemiBold), [42, 30, -32, -25, -13, -1, -24, -28, 1, -31, -25, 34, -11, -37, -31], 81),
        ("BURGUNDY & GOLD", new(24, BassoonType.Regular), [10, -20, -15, -19, -21, 2, 7, -11, 18, 2, 18, -19, -4, -13, 8], 217),
        ("1:41", new(11, BassoonType.SemiBold), [-10, 32, -10, -10], 21),
        ("-2:41", new(11, BassoonType.SemiBold), [-38, -10, 32, -10, -10], 25),
        ("22 Palms", new(11, BassoonType.SemiBold), [-10, -9, -3, -39, 24, 11, 24, 23], 45),
    ];

    public override Element Render()
    {
        var (host, setHost) = UseState<FrameworkElement?>(null);

        UseEffect(() =>
        {
            if (host is not Canvas canvas)
            {
                return () => { };
            }

            var cancel = new CancellationTokenSource();
            _ = RunAsync(canvas, cancel.Token);
            return () =>
            {
                cancel.Cancel();
                cancel.Dispose();
            };
        }, host!);

        // With --capture the strings are drawn on white, each beside a plain TextBlock at the
        // same top, so the capture shows whether both put their ink on the same rows.
        var visible = FidelityOptions.Current.CapturePath is not null;
        var lines = new List<Element>(s_cases.Length * 2);
        var y = 4.0;
        for (var i = 0; i < s_cases.Length; i++)
        {
            var (text, role, _, _) = s_cases[i];

            // Each top falls at a different phase of the device grid.
            var top = y + (i * 0.29 % 1);
            var key = i.ToString(CultureInfo.InvariantCulture);
            lines.Add(BassoonType.Text(text, role, Colors.Black).Canvas(SpacedLeft, top).WithKey("r" + key));
            if (visible)
            {
                lines.Add((TextBlock(role.Cased(text)) with { FontFamily = BassoonType.FontFamily, FontSize = role.Size, Weight = role.Weight })
                    .Fg(Colors.Black)
                    .OnMountAdd(static fe => BassoonType.TurnOffKerning(fe))
                    .Canvas(PlainLeft, top)
                    .WithKey("t" + key));
            }

            y += Math.Ceiling(role.LineHeight) + 2;
        }

        var canvas = Canvas([.. lines])
            .IsHitTestVisible(false)
            .AccessibilityHidden()
            .OnMount(element => setHost(element));
        return visible
            ? Grid([GridSize.Star()], [GridSize.Star()], [Rectangle().Paint(BassoonBrushes.Solid(Colors.White)), canvas])
            : canvas.Opacity(0);
    }

    private const double SpacedLeft = 20;
    private const double PlainLeft = 420;

    private static async Task RunAsync(Canvas canvas, CancellationToken cancel)
    {
        // Holds a capture back until the copies below are written.
        using var gate = FidelityGate.Begin();
        try
        {
            RichTextBlock[] blocks = [];
            TextBlock[] plain = [];
            for (var attempt = 0; attempt < 100; attempt++)
            {
                await Task.Delay(50, cancel);
                blocks = [.. canvas.Children.OfType<RichTextBlock>()];
                plain = [.. canvas.Children.OfType<TextBlock>()];
                if (blocks.Length == s_cases.Length && blocks.All(block => block.ActualWidth > 0))
                {
                    break;
                }
            }

            Console.Error.Write(Report(blocks, plain));
            Console.Error.Flush();
            for (var i = 0; i < plain.Length && i < blocks.Length; i++)
            {
                var key = i.ToString("00", CultureInfo.InvariantCulture);
                await FidelityCapture.DumpAsync(blocks[i], "r" + key);
                await FidelityCapture.DumpAsync(plain[i], "t" + key);
            }

            if (FidelityOptions.Current is { ExitAfterCapture: true, CapturePath: null })
            {
                Application.Current.Exit();
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static string Report(RichTextBlock[] blocks, TextBlock[] plain)
    {
        var report = new StringBuilder();
        var invariant = CultureInfo.InvariantCulture;
        report.AppendLine(invariant, $"spacing: probe size {TextMeasure.ProbeSize}");
        var spacingMismatches = 0;
        var widthMismatches = 0;
        var worstPen = 0.0;
        for (var i = 0; i < s_cases.Length; i++)
        {
            var (text, role, expected, expectedWidth) = s_cases[i];
            var spaced = TextMeasure.Layout(text, role);
            var computed = Spacings(spaced);
            var targets = Pens(text, role);
            var spacingOk = computed.SequenceEqual(expected);
            var widthOk = spaced.Width == expectedWidth;
            spacingMismatches += spacingOk ? 0 : 1;
            widthMismatches += widthOk ? 0 : 1;

            report.AppendLine(invariant, $"spacing: {text} {role.Size} w{role.Weight.Weight} cs [{string.Join(' ', computed)}] {(spacingOk ? "ok" : $"EXPECTED [{string.Join(' ', expected)}]")} width {spaced.Width} {(widthOk ? "ok" : $"EXPECTED {expectedWidth}")} runs {spaced.Paragraphs[0].Inlines.Length}");

            if (i >= blocks.Length)
            {
                report.AppendLine("spacing:   not rendered");
                continue;
            }

            var block = blocks[i];
            var (drawn, end) = DrawnPens(block);
            var deltas = drawn.Zip(targets, (actual, target) => actual - target).ToArray();
            if (deltas.Length > 0)
            {
                worstPen = Math.Max(worstPen, deltas.Max(Math.Abs));
            }

            block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            report.AppendLine(invariant, $"spacing:   drawn [{string.Join(' ', drawn.Select(x => x.ToString("0.###", invariant)))}] target [{string.Join(' ', targets)}] max |d| {(deltas.Length > 0 ? deltas.Max(Math.Abs) : 0):0.####}");
            report.AppendLine(invariant, $"spacing:   end {end.Backward.X:0.###}+{end.Backward.Width:0.###} fwd {end.Forward.X:0.###} desired {block.DesiredSize.Width:0.###} actual {block.ActualWidth:0.###}x{block.ActualHeight:0.###} line {role.LineHeight:0.###} baseline {block.BaselineOffset:0.###} vs {role.Baseline:0.###} textblock {TextBlockBaseline(text, role):0.###}");
            if (i < plain.Length)
            {
                // Device pixels, for finding both blocks in a capture.
                var scale = block.XamlRoot?.RasterizationScale ?? 1;
                var at = block.TransformToVisual(null).TransformPoint(default);
                var plainAt = plain[i].TransformToVisual(null).TransformPoint(default);
                report.AppendLine(invariant, $"spacing:   place rtb {at.X * scale:0.###} {at.Y * scale:0.###} {block.ActualWidth * scale:0.##} {block.ActualHeight * scale:0.##} baseline {block.BaselineOffset:0.###} tb {plainAt.X * scale:0.###} {plainAt.Y * scale:0.###} {plain[i].ActualWidth * scale:0.##} {plain[i].ActualHeight * scale:0.##} baseline {plain[i].BaselineOffset:0.###}");
            }
        }

        report.AppendLine(invariant, $"spacing: done, {s_cases.Length} cases, {spacingMismatches} spacing and {widthMismatches} width mismatches, worst drawn pen off by {worstPen:0.####} DIP");
        return report.ToString();
    }

    /// <summary>The character spacing of every grapheme, in order.</summary>
    private static int[] Spacings(SpacedText spaced)
    {
        var result = new List<int>();
        foreach (var inline in spaced.Paragraphs[0].Inlines)
        {
            if (inline is RichTextRun run)
            {
                var graphemes = new StringInfo(run.Text).LengthInTextElements;
                for (var k = 0; k < graphemes; k++)
                {
                    result.Add(run.CharacterSpacing ?? 0);
                }
            }
        }

        return [.. result];
    }

    /// <summary>Where each glyph should start: the sum of the original's rounded advances before it.</summary>
    private static double[] Pens(string text, TypeRole role)
    {
        var pens = new List<double>();
        var pen = 0.0;
        var index = 0;
        while (index < text.Length)
        {
            var length = StringInfo.GetNextTextElementLength(text, index);
            pens.Add(pen);
            pen += Math.Floor((TextMeasure.PenAdvance(text.Substring(index, length), role.Weight) * role.Size) + 0.5);
            index += length;
        }

        return [.. pens];
    }

    /// <summary>Where WinUI put each character, from the text pointers of the rendered block.</summary>
    private static (double[] Pens, (Rect Backward, Rect Forward) End) DrawnPens(RichTextBlock block)
    {
        if (block.Blocks.FirstOrDefault() is not Paragraph paragraph)
        {
            return ([], (Rect.Empty, Rect.Empty));
        }

        var pens = new List<double>();
        Run? last = null;
        foreach (var run in paragraph.Inlines.OfType<Run>())
        {
            for (var j = 0; j < run.Text.Length; j++)
            {
                var position = run.ContentStart.GetPositionAtOffset(j, LogicalDirection.Forward);
                pens.Add(position.GetCharacterRect(LogicalDirection.Forward).X);
            }

            last = run;
        }

        return last is null
            ? ([.. pens], (Rect.Empty, Rect.Empty))
            : ([.. pens], (last.ContentEnd.GetCharacterRect(LogicalDirection.Backward), last.ContentEnd.GetCharacterRect(LogicalDirection.Forward)));
    }

    private static double TextBlockBaseline(string text, TypeRole role)
    {
        var probe = new TextBlock
        {
            Text = text,
            FontFamily = BassoonType.FontFamily,
            FontSize = role.Size,
            FontWeight = role.Weight,
            IsTextScaleFactorEnabled = false,
            Foreground = new SolidColorBrush(Colors.Black),
        };
        probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return probe.BaselineOffset;
    }
}
#endif
