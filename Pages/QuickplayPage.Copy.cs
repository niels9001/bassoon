using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

internal sealed partial class QuickplayPage
{
    /// <summary>
    /// The headings and copy, block by block from left to right. The pins block moves right by
    /// <paramref name="dx"/>, as does the welcome block when <paramref name="welcome"/> is set; the
    /// new and history headings move by <paramref name="columnDx"/>. Once something is pinned
    /// (<paramref name="pinned"/>), the pins column shows tiles under its heading instead of copy.
    /// Before anything has been played (<paramref name="placeholder"/>), the history column's
    /// first slot carries a line of copy. While the page enters, the grey headings (pins, new and
    /// history) sit <paramref name="headingDy"/> DIPs low at <paramref name="headingOpacity"/>;
    /// the welcome heading and the copy only move with the strip.
    /// </summary>
    private static Element Copy(
        PixelSnap px,
        BassoonPalette palette,
        double dx,
        double columnDx,
        bool welcome,
        bool placeholder,
        bool pinned,
        double headingDy = 0,
        double headingOpacity = 1)
    {
        var hc = palette.IsHighContrast;
        Brush plain = BassoonBrushes.Solid(palette.Text);
        var grey = hc ? plain : BassoonBrushes.Vertical(BassoonQuickplay.HeadingTop, BassoonQuickplay.HeadingBottom);
        var greyCopy = hc ? palette.Text : BassoonQuickplay.PinsCopyColor;

        // The headings' own 0.8 is in their brush, so this multiplies it.
        Element Entering(Element heading) => headingDy == 0 && headingOpacity >= 1
            ? heading
            : heading.Translation(0, (float)headingDy, 0).Opacity(headingOpacity);

        // Leaving for Now Playing fades the headings, the welcome heading too, apart from the
        // rest of the page.
        static Element Leaving(Element heading) => heading
            .OnMountAdd(QuickplayHeadings.Mounted)
            .OnUnmountAdd(QuickplayHeadings.Unmounted);

        Element GreyHeading(BassoonQuickplay.Line line) => Leaving(Entering(Heading(px, line, grey)));

        var parts = new List<Element?> { GreyHeading(Shift(BassoonQuickplay.PinsHeading, dx)).WithKey("pins") };

        for (var i = 0; i < BassoonQuickplay.PinsCopy.Length && !pinned; i++)
        {
            var (text, baseline) = BassoonQuickplay.PinsCopy[i];
            var pen = BassoonQuickplay.PinsCopyRight + dx - TextMeasure.Width(text, BassoonType.PinsCopy);
            parts.Add(Text(px, new BassoonQuickplay.Line(text, pen, baseline), BassoonType.PinsCopy, greyCopy).WithKey($"pins{i}"));
        }

        if (welcome)
        {
            parts.Add(Leaving(Heading(px, Shift(BassoonQuickplay.WelcomeHeading, dx), hc
                    ? plain
                    : BassoonBrushes.Vertical(BassoonQuickplay.WelcomeTop, BassoonQuickplay.WelcomeBottom, BassoonQuickplay.WelcomeEnd)))
                .WithKey("welcome"));
            for (var i = 0; i < BassoonQuickplay.WelcomeCopy.Length; i++)
            {
                var line = Shift(BassoonQuickplay.WelcomeCopy[i], dx);
                parts.Add(Text(px, line, BassoonType.WelcomeCopy, hc ? palette.Text : BassoonQuickplay.WelcomeCopyColor).WithKey($"welcome{i}"));
            }

            for (var i = 0; i < BassoonQuickplay.GoToCaption.Length; i++)
            {
                var line = Shift(BassoonQuickplay.GoToCaption[i], dx);
                parts.Add(Text(px, line, BassoonType.GoToCaption, hc ? palette.Text : BassoonQuickplay.GoToCaptionColor).WithKey($"goto{i}"));
            }
        }

        parts.Add(GreyHeading(Shift(BassoonQuickplay.NewHeading, columnDx)).WithKey("new"));
        parts.Add(GreyHeading(Shift(BassoonQuickplay.HistoryHeading, columnDx)).WithKey("history"));
        if (placeholder)
        {
            for (var i = 0; i < BassoonQuickplay.HistoryPlaceholderCopy.Length; i++)
            {
                var line = Shift(BassoonQuickplay.HistoryPlaceholderCopy[i], columnDx);
                parts.Add(Text(px, line, BassoonType.PinsCopy, greyCopy).WithKey($"ph{i}"));
            }
        }

        return Canvas([.. parts]).IsHitTestVisible(false);
    }

    private static BassoonQuickplay.Line Shift(BassoonQuickplay.Line line, double dx) => line with { Pen = line.Pen + dx };

    private static Element Heading(PixelSnap px, BassoonQuickplay.Line line, Brush brush) =>
        BassoonType.Text(line.Text, BassoonType.QuickplayHeading, brush)
            .AutomationName(line.Text)
            .HeadingLevel(AutomationHeadingLevel.Level2)
            .Canvas(line.Pen, px.TopForBaseline(BassoonType.QuickplayHeading, line.Baseline));

    private static Element Text(PixelSnap px, BassoonQuickplay.Line line, TypeRole role, Color color) =>
        BassoonType.Text(line.Text, role, color).Canvas(line.Pen, px.TopForBaseline(role, line.Baseline));
}
