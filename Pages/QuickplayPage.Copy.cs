using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using static Microsoft.UI.Reactor.Factories;

namespace Zune;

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
        ZunePalette palette,
        double dx,
        double columnDx,
        bool welcome,
        bool placeholder,
        bool pinned,
        double headingDy = 0,
        double headingOpacity = 1)
    {
        var hc = palette.IsHighContrast;
        Brush plain = ZuneBrushes.Solid(palette.Text);
        var grey = hc ? plain : ZuneBrushes.Vertical(ZuneQuickplay.HeadingTop, ZuneQuickplay.HeadingBottom);
        var greyCopy = hc ? palette.Text : ZuneQuickplay.PinsCopyColor;

        // The headings' own 0.8 is in their brush, so this multiplies it.
        Element Entering(Element heading) => headingDy == 0 && headingOpacity >= 1
            ? heading
            : heading.Translation(0, (float)headingDy, 0).Opacity(headingOpacity);

        // Leaving for Now Playing fades the headings, the welcome heading too, apart from the
        // rest of the page.
        static Element Leaving(Element heading) => heading
            .OnMountAdd(QuickplayHeadings.Mounted)
            .OnUnmountAdd(QuickplayHeadings.Unmounted);

        Element GreyHeading(ZuneQuickplay.Line line) => Leaving(Entering(Heading(px, line, grey)));

        var parts = new List<Element?> { GreyHeading(Shift(ZuneQuickplay.PinsHeading, dx)).WithKey("pins") };

        for (var i = 0; i < ZuneQuickplay.PinsCopy.Length && !pinned; i++)
        {
            var (text, baseline) = ZuneQuickplay.PinsCopy[i];
            var pen = ZuneQuickplay.PinsCopyRight + dx - TextMeasure.Width(text, ZuneType.PinsCopy);
            parts.Add(Text(px, new ZuneQuickplay.Line(text, pen, baseline), ZuneType.PinsCopy, greyCopy).WithKey($"pins{i}"));
        }

        if (welcome)
        {
            parts.Add(Leaving(Heading(px, Shift(ZuneQuickplay.WelcomeHeading, dx), hc
                    ? plain
                    : ZuneBrushes.Vertical(ZuneQuickplay.WelcomeTop, ZuneQuickplay.WelcomeBottom, ZuneQuickplay.WelcomeEnd)))
                .WithKey("welcome"));
            for (var i = 0; i < ZuneQuickplay.WelcomeCopy.Length; i++)
            {
                var line = Shift(ZuneQuickplay.WelcomeCopy[i], dx);
                parts.Add(Text(px, line, ZuneType.WelcomeCopy, hc ? palette.Text : ZuneQuickplay.WelcomeCopyColor).WithKey($"welcome{i}"));
            }

            for (var i = 0; i < ZuneQuickplay.GoToCaption.Length; i++)
            {
                var line = Shift(ZuneQuickplay.GoToCaption[i], dx);
                parts.Add(Text(px, line, ZuneType.GoToCaption, hc ? palette.Text : ZuneQuickplay.GoToCaptionColor).WithKey($"goto{i}"));
            }
        }

        parts.Add(GreyHeading(Shift(ZuneQuickplay.NewHeading, columnDx)).WithKey("new"));
        parts.Add(GreyHeading(Shift(ZuneQuickplay.HistoryHeading, columnDx)).WithKey("history"));
        if (placeholder)
        {
            for (var i = 0; i < ZuneQuickplay.HistoryPlaceholderCopy.Length; i++)
            {
                var line = Shift(ZuneQuickplay.HistoryPlaceholderCopy[i], columnDx);
                parts.Add(Text(px, line, ZuneType.PinsCopy, greyCopy).WithKey($"ph{i}"));
            }
        }

        return Canvas([.. parts]).IsHitTestVisible(false);
    }

    private static ZuneQuickplay.Line Shift(ZuneQuickplay.Line line, double dx) => line with { Pen = line.Pen + dx };

    private static Element Heading(PixelSnap px, ZuneQuickplay.Line line, Brush brush) =>
        ZuneType.Text(line.Text, ZuneType.QuickplayHeading, brush)
            .AutomationName(line.Text)
            .HeadingLevel(AutomationHeadingLevel.Level2)
            .Canvas(line.Pen, px.TopForBaseline(ZuneType.QuickplayHeading, line.Baseline));

    private static Element Text(PixelSnap px, ZuneQuickplay.Line line, TypeRole role, Color color) =>
        ZuneType.Text(line.Text, role, color).Canvas(line.Pen, px.TopForBaseline(role, line.Baseline));
}
