using Windows.Foundation;
using Windows.UI;
using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

internal sealed partial class QuickplayTiles
{
    /// <summary>
    /// An album title over a tile, in capitals, measured from the tile's cell. Lines break between
    /// words to fit the box, and the last line sits on the lowest baseline, so a shorter title
    /// keeps its bottom line where a two-line one has it. A word too wide for the box is cut off
    /// at <paramref name="clip"/>, with no ellipsis.
    /// </summary>
    private static Element Caption(
        PixelSnap px, Color color, string title, bool large, BassoonQuickplay.Box cell, BassoonQuickplay.Box clip)
    {
        var role = large ? BassoonType.TileCaptionLarge : BassoonType.TileCaptionSmall;
        var pen = cell.Left + (large ? BassoonQuickplay.LargeCaptionPen : BassoonQuickplay.SmallCaptionPen);
        var wrap = large ? BassoonQuickplay.LargeCaptionWrap : BassoonQuickplay.SmallCaptionWrap;
        var baselines = large ? BassoonQuickplay.LargeCaptionBaselines : BassoonQuickplay.SmallCaptionBaselines;
        var pitch = baselines[^1] - baselines[0];
        var lines = Wrap(title, role, wrap);
        var parts = new Element?[lines.Count];
        for (var k = 0; k < lines.Count; k++)
        {
            var baseline = cell.Top + baselines[^1] - ((lines.Count - 1 - k) * pitch);
            parts[k] = BassoonType.Text(lines[k], role, color)
                .Canvas(pen, px.TopForBaseline(role, baseline))
                .WithKey($"line{k}");
        }

        var rect = new Rect(clip.Left, clip.Top, Math.Max(0, clip.Width), Math.Max(0, clip.Height));
        return Canvas(parts)
            .ClipTo(rect)
            .IsHitTestVisible(false)
            .AccessibilityHidden();
    }

    /// <summary>
    /// Breaks <paramref name="title"/> into lines no wider than <paramref name="wrap"/>. Each line
    /// takes at least one word, so a word wider than the box gets a line of its own.
    /// </summary>
    private static List<string> Wrap(string title, TypeRole role, double wrap)
    {
        var words = (title ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var lines = new List<string>(2);
        var line = string.Empty;
        foreach (var word in words)
        {
            if (line.Length == 0)
            {
                line = word;
                continue;
            }

            var candidate = line + " " + word;
            if (TextMeasure.Width(candidate, role) <= wrap + 1e-6)
            {
                line = candidate;
            }
            else
            {
                lines.Add(line);
                line = word;
            }
        }

        if (line.Length > 0)
        {
            lines.Add(line);
        }

        return lines;
    }

    /// <summary><paramref name="box"/> shrunk by <paramref name="by"/> DIPs on every side.</summary>
    private static BassoonQuickplay.Box Inset(BassoonQuickplay.Box box, double by)
        => new(box.Left + by, box.Top + by, box.Width - (2 * by), box.Height - (2 * by));
}
