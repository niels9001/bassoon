using System;
using System.Collections.Generic;
using Microsoft.UI.Xaml.Media;

namespace Bassoon;

/// <summary>Which outline an album tile's drop shadow is cast from.</summary>
internal enum TileShadowKind
{
    /// <summary>The 1-DIP hover border just outside the tile.</summary>
    Hover,

    /// <summary>The selection frame, outside the page-coloured gap.</summary>
    Selection,
}

/// <summary>
/// Soft drop shadows behind album tiles. A shadow depends only on the scale, the tile size, the
/// kind and the tile's sub-pixel phase, so each one is rendered once and shared by every tile.
/// </summary>
internal static class TileShadow
{
    private const int Phases = 8;

    [ThreadStatic]
    private static Dictionary<Key, Rendered>? _cache;

    /// <summary>The distance, in DIPs, from the tile edge to the edge that casts the shadow.</summary>
    public static double Outset(TileShadowKind kind) => kind == TileShadowKind.Hover
        ? BassoonMetrics.TileHoverBorder
        : BassoonMetrics.TileSelectionGap + BassoonMetrics.TileSelectionFrame;

    /// <summary>The shadow for a <paramref name="tileSize"/>-DIP tile whose top-left corner is at (left, top) DIPs.</summary>
    public static PlacedBrush For(TileShadowKind kind, double left, double top, double tileSize, double scale)
    {
        var outset = Outset(kind);
        var size = (tileSize + 2 * outset) * scale;
        var (ix, phaseX) = Split((left - outset) * scale);
        var (iy, phaseY) = Split((top - outset) * scale);
        var cache = _cache ??= new();
        var key = new Key(scale, tileSize, phaseX, phaseY, kind);
        if (!cache.TryGetValue(key, out var shadow))
        {
            var fx = (double)phaseX / Phases;
            var fy = (double)phaseY / Phases;
            var buffer = Shadows.BoxShadow(
                fx, fy, fx + size, fy + size, BassoonMetrics.TileShadowSigma * scale, BassoonColors.TileShadowOpacity);
            shadow = new Rendered(
                Bitmaps.Brush(buffer.Pixels, buffer.Width, buffer.Height),
                buffer.Left, buffer.Top, buffer.Width, buffer.Height);
            cache[key] = shadow;
        }

        return new PlacedBrush(
            shadow.Brush,
            (ix + shadow.Left) / scale,
            (iy + shadow.Top) / scale,
            shadow.Width / scale,
            shadow.Height / scale);
    }

    private static (int Whole, int Phase) Split(double device)
    {
        var whole = (int)Math.Floor(device);
        var phase = (int)Math.Round((device - whole) * Phases);
        return phase == Phases ? (whole + 1, 0) : (whole, phase);
    }

    private readonly record struct Key(double Scale, double TileSize, int PhaseX, int PhaseY, TileShadowKind Kind);

    private sealed record Rendered(Brush Brush, double Left, double Top, double Width, double Height);
}
