using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

/// <summary>How the pointer relates to one album tile.</summary>
internal enum TileState
{
    Normal,
    Hover,
    Pressed,
}

/// <summary>One album tile. <see cref="Left"/> and <see cref="Top"/> are the art's corner in page DIPs.</summary>
internal sealed record AlbumTileProps
{
    public required Album Album { get; init; }

    public double Left { get; init; }

    public double Top { get; init; }

    public TileGeometry Geometry { get; init; } = TileGeometry.Small;

    /// <summary>The caption's second line: the artist, the release year, or both.</summary>
    public string SecondLine { get; init; } = string.Empty;

    public TileState State { get; init; }

    public bool Selected { get; init; }

    public bool NoShadow { get; init; }

    /// <summary>When the page switch that brings this tile in started, or null when it is settled.</summary>
    public long? MotionStart { get; init; }

    /// <summary>The tile's place in the entrance, in reading order from the first visible tile.</summary>
    public int MotionIndex { get; init; }
}

/// <summary>
/// An album tile drawn in absolute page coordinates on a zero-size canvas: shadow, frame, art,
/// hover darken, glow, play button and the two caption lines. It takes no input; the grid's hit
/// surface maps the pointer to tiles.
/// </summary>
internal sealed class AlbumTile : Component<AlbumTileProps>
{
    public override Element Render()
    {
        var p = Props;
        var palette = UseContext(BassoonContexts.Palette);
        var px = UseContext(BassoonContexts.Pixels);
        var reducedMotion = UseContext(BassoonContexts.ReducedMotion);
        var g = p.Geometry;
        var decodeSize = (int)Math.Round(g.Size * px.Scale);
        var path = p.Album.CoverPath;
        var (art, setArt) = UseState<Brush?>(null);
        UseEffect(() =>
        {
            if (path is null)
            {
                setArt(null);
                return () => { };
            }

            var gate = FidelityGate.Begin();
            var cancel = new CancellationTokenSource();
            _ = LoadArtAsync(path, decodeSize, setArt, gate, cancel.Token);
            return () =>
            {
                cancel.Cancel();
                cancel.Dispose();
            };
        }, path ?? string.Empty, decodeSize);

        var hover = p.State == TileState.Hover;
        var pressed = p.State == TileState.Pressed;
        var lit = hover || pressed;
        var shadows = !p.NoShadow && palette.ShowGlow;
        var size = g.Size;
        var stroke = px.StrokeWidth(1);
        var ink = palette.IsHighContrast ? 1 : px.StrokeInk(1);

        // The art lands on whole device pixels; the hover border hugs it on every side.
        var ax0 = px.Snap(p.Left);
        var ay0 = px.Snap(p.Top);
        var ax1 = px.Snap(p.Left + size);
        var ay1 = px.Snap(p.Top + size);

        Element? shadow = null;
        if (shadows && (p.Selected || hover))
        {
            var placed = TileShadow.For(
                p.Selected ? TileShadowKind.Selection : TileShadowKind.Hover, p.Left, p.Top, size, px.Scale);
            shadow = Rectangle().Paint(placed.Brush).Width(placed.Width).Height(placed.Height)
                .Canvas(placed.Left, placed.Top).WithKey("shadow");
        }

        Element? frame = null;
        Element? gap = null;
        if (p.Selected)
        {
            // The frame is a hairline placed by its centre, 5.5 DIP outside the art.
            var outset = BassoonMetrics.TileSelectionGap + (BassoonMetrics.TileSelectionFrame / 2);
            var fx0 = px.StrokeStart(p.Left - outset, 1);
            var fy0 = px.StrokeStart(p.Top - outset, 1);
            var fx1 = px.StrokeStart(p.Left + size + outset, 1) + stroke;
            var fy1 = px.StrokeStart(p.Top + size + outset, 1) + stroke;
            frame = Box(fx0, fy0, fx1, fy1, BassoonColors.Ink(palette.TileSelectionFrame, palette.Page, ink)).WithKey("frame");
            gap = Box(fx0 + stroke, fy0 + stroke, fx1 - stroke, fy1 - stroke, palette.Page).WithKey("gap");
        }

        Element? border = null;
        if (hover)
        {
            var color = p.Selected ? palette.TileSelectedHoverBorder : palette.TileHoverBorder;
            border = Box(ax0 - stroke, ay0 - stroke, ax1 + stroke, ay1 + stroke, BassoonColors.Ink(color, palette.Page, ink))
                .WithKey("border");
        }

        Element? cover = art is not null
            ? Rectangle().Paint(art).Width(ax1 - ax0).Height(ay1 - ay0).Canvas(ax0, ay0).WithKey("art")
            : path is null
                ? Box(ax0, ay0, ax1, ay1, palette.TileNoArt).WithKey("art")
                : null;

        // The darken stays mounted from hover into press so its fade-out can run.
        Element? darken = null;
        if (lit)
        {
            var overlay = Box(ax0, ay0, ax1, ay1, BassoonColors.TileOverlay).Opacity(pressed ? 0 : 1);
            darken = (reducedMotion ? overlay : overlay.OpacityTransition(TimeSpan.FromMilliseconds(BassoonMotion.PressDarkenFadeMs)))
                .WithKey("darken");
        }

        var wash = pressed
            ? Rectangle().Paint(BassoonBrushes.PressWash).Width(ax1 - ax0).Height(ay1 - ay0).Canvas(ax0, ay0).WithKey("wash")
            : null;
        var glow = hover && palette.ShowGlow
            ? Rectangle().Paint(BassoonBrushes.TileGlow).Width(ax1 - ax0).Height(ay1 - ay0).Canvas(ax0, ay0).WithKey("glow")
            : null;

        Element? play = null;
        if (lit)
        {
            var (gx, gox) = px.Split(p.Left + g.PlayLeft);
            var (gy, goy) = px.Split(p.Top + g.PlayTop);
            play = BassoonGlyphs.Draw(BassoonGlyph.TilePlay, px, BassoonColors.TilePlay, palette.Page, gox, goy, palette.IsHighContrast)
                .Canvas(gx, gy).WithKey("play");
        }

        // The caption box hangs past the cover by the pen offset on both sides.
        var pen = p.Left + BassoonMetrics.TileCaptionPenOffset;
        var fadeWidth = size - (2 * BassoonMetrics.TileCaptionPenOffset);
        var titleBaseline = p.Top + g.TitleBaseline;
        var title = BassoonType.Text(p.Album.Title, BassoonType.AlbumTitle, lit ? palette.AlbumCaptionHover : palette.AlbumTitle, fadeWidth)
            .Canvas(pen, px.TopForBaseline(BassoonType.AlbumTitle, titleBaseline)).WithKey("title");
        var second = p.SecondLine.Length == 0
            ? null
            : BassoonType.Text(p.SecondLine, BassoonType.AlbumSubLine, lit ? palette.AlbumCaptionHover : palette.SubLine, fadeWidth)
                .Canvas(pen, px.TopForBaseline(BassoonType.AlbumSubLine, titleBaseline + BassoonMetrics.CaptionLinePitch))
                .WithKey("second");

        var tile = Canvas(shadow, frame, gap, border, cover, darken, wash, glow, play, title, second)
            .IsHitTestVisible(false)
            .AccessibilityHidden();

        // A switch into Collection brings the tile in on top of its pane's slide.
        var k = p.MotionIndex;
        var slide = BassoonMotion.TileSlide(k);
        var fade = BassoonMotion.TileFade(k);
        return Component<Clocked, ClockedProps>(new ClockedProps
        {
            Start = k < BassoonMotion.TileEntranceLimit ? p.MotionStart : null,
            EndMs = Math.Max(slide.EndMs, fade.EndMs),
            Content = t => t >= slide.EndMs && t >= fade.EndMs
                ? tile
                : tile.Opacity(SwitchMotion.Opacity(fade, t)).Translation((float)SwitchMotion.Slide(slide, t), 0, 0),
        });
    }

    private static RectangleElement Box(double x0, double y0, double x1, double y1, Color fill) =>
        Rectangle().Paint(BassoonBrushes.Solid(fill)).Width(x1 - x0).Height(y1 - y0).Canvas(x0, y0);

    private static async Task LoadArtAsync(string path, int size, Action<Brush?> publish, IDisposable gate, CancellationToken cancel)
    {
        try
        {
            var pixels = await ImagePipeline.DecodeSquareAsync(path, size);
            if (!cancel.IsCancellationRequested)
            {
                publish(pixels is null ? null : Bitmaps.Brush(pixels, size, size));
            }
        }
        finally
        {
            gate.Dispose();
        }
    }
}
