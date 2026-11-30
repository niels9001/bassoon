namespace Bassoon;

/// <summary>
/// Draws the Now Playing mosaic into device-pixel buffers. A <see cref="Scene"/> places the
/// tiles a window shows and holds each cover, decoded once at the size its tile is drawn at
/// and reduced to grey. A <see cref="Frame"/> gives each tile its opacity and size for one
/// moment, so the same scene draws every frame of the entry and of a tile swap.
/// <list type="bullet">
/// <item><see cref="DrawColour"/> maps the covers through the fixed reference wash into opaque
/// colour. --fixture uses it.</item>
/// <item><see cref="DrawShade"/> draws how much of the live wash each pixel lets through, as
/// black at the remaining opacity, to lie over the wash texture.</item>
/// </list>
/// Tile edges blend with the black gutters by how much of each pixel they cover.
/// </summary>
internal static class MosaicRenderer
{
    /// <summary>One tile that reaches into the window, placed in device pixels.</summary>
    internal sealed class SceneTile
    {
        /// <summary>The tile's position in the list the scene was prepared from.</summary>
        public required int Index { get; init; }

        public required MosaicTile Tile { get; set; }

        public required double X0 { get; init; }

        public required double Y0 { get; init; }

        public required double X1 { get; init; }

        public required double Y1 { get; init; }

        /// <summary>The cover's side in pixels: the tile's drawn size, rounded up.</summary>
        public required int Size { get; init; }

        public required float[] Grey { get; set; }

        public double CentreX => (X0 + X1) / 2;

        public double CentreY => (Y0 + Y1) / 2;

        public double Half => (X1 - X0) / 2;

        /// <summary>Whether any of the tile itself, not just its backing, is inside the window.</summary>
        public bool Shows(int pixelWidth, int pixelHeight) => X1 > 0 && Y1 > 0 && X0 < pixelWidth && Y0 < pixelHeight;
    }

    /// <summary>The tiles one window shows, and the reference wash for its size.</summary>
    internal sealed class Scene(int pixelWidth, int pixelHeight, double scale, SceneTile[] tiles, Wash wash)
    {
        public int PixelWidth { get; } = pixelWidth;

        public int PixelHeight { get; } = pixelHeight;

        /// <summary>Device pixels per DIP.</summary>
        public double Scale { get; } = scale;

        public SceneTile[] Tiles { get; } = tiles;

        internal Wash Wash { get; } = wash;
    }

    /// <summary>What changes from frame to frame.</summary>
    internal sealed class Frame
    {
        public Frame(int tiles)
        {
            Opacity = new float[tiles];
            Size = new float[tiles];
            Backing = new float[tiles];
            Reset();
        }

        /// <summary>Each scene tile's opacity, from 0 to 1.</summary>
        public float[] Opacity { get; }

        /// <summary>Each scene tile's size, as a share of its full size, about its centre.</summary>
        public float[] Size { get; }

        /// <summary>
        /// The opacity of each scene tile's black backing. It follows the tile in the entry, and
        /// stays while a swap darkens the cover.
        /// </summary>
        public float[] Backing { get; }

        /// <summary>The grey plate's opacity where no tile backing covers it. The dark page shows through the rest.</summary>
        public float Plate { get; set; }

        /// <summary>Per-channel tint of the colour frame. The live wash carries its own.</summary>
        public float TintRed { get; set; }

        public float TintGreen { get; set; }

        public float TintBlue { get; set; }

        /// <summary>The resting state: every tile and its backing in place, the plate in, no tint.</summary>
        public void Reset()
        {
            Array.Fill(Opacity, 1f);
            Array.Fill(Size, 1f);
            Array.Fill(Backing, 1f);
            Plate = 1f;
            TintRed = TintGreen = TintBlue = 1f;
        }
    }

    public static (int Width, int Height) PixelSize(double width, double height, double scale)
        => ((int)Math.Round(width * scale), (int)Math.Round(height * scale));

    /// <summary>A scene with no tiles yet. The plate and the wash still draw.</summary>
    public static Scene? Empty(double width, double height, double scale)
    {
        var (pixelWidth, pixelHeight) = PixelSize(width, height, scale);
        return pixelWidth <= 0 || pixelHeight <= 0
            ? null
            : new Scene(pixelWidth, pixelHeight, scale, [], new Wash(width, height, scale, pixelWidth));
    }

    /// <summary>Places the tiles that reach into the window and decodes their covers, off the UI thread.</summary>
    public static async Task<Scene?> PrepareAsync(IReadOnlyList<MosaicTile> tiles, double width, double height, double scale, CancellationToken cancel)
    {
        var (pixelWidth, pixelHeight) = PixelSize(width, height, scale);
        if (pixelWidth <= 0 || pixelHeight <= 0)
        {
            return null;
        }

        // A tile just outside the window still reaches in with its backing.
        var reach = BassoonNowPlaying.TileBacking * scale;
        var placed = new List<(int Index, MosaicTile Tile, double X0, double Y0, double Edge, int Size)>();
        for (var index = 0; index < tiles.Count; index++)
        {
            var tile = tiles[index];
            if (tile.Album.CoverPath is null)
            {
                continue;
            }

            var edge = BassoonNowPlaying.TileSize(tile.Span) * scale;
            var x0 = BassoonNowPlaying.ColumnLeft(tile.Column) * scale;
            var y0 = BassoonNowPlaying.RowTop(tile.Row) * scale;
            if (x0 + edge + reach <= 0 || y0 + edge + reach <= 0 || x0 - reach >= pixelWidth || y0 - reach >= pixelHeight)
            {
                continue;
            }

            placed.Add((index, tile, x0, y0, edge, (int)Math.Ceiling(edge - 1e-9)));
        }

        var keys = placed.Select(p => (Path: p.Tile.Album.CoverPath!, p.Size)).Distinct().ToArray();
        var decoded = await Task.WhenAll(keys.Select(key => DecodeGreyAsync(key.Path, key.Size))).ConfigureAwait(false);
        cancel.ThrowIfCancellationRequested();
        var greys = new Dictionary<(string Path, int Size), float[]?>();
        for (var i = 0; i < keys.Length; i++)
        {
            greys[keys[i]] = decoded[i];
        }

        var visible = new List<SceneTile>(placed.Count);
        foreach (var p in placed)
        {
            if (greys[(p.Tile.Album.CoverPath!, p.Size)] is { } grey)
            {
                visible.Add(new SceneTile
                {
                    Index = p.Index,
                    Tile = p.Tile,
                    X0 = p.X0,
                    Y0 = p.Y0,
                    X1 = p.X0 + p.Edge,
                    Y1 = p.Y0 + p.Edge,
                    Size = p.Size,
                    Grey = grey,
                });
            }
        }

        return new Scene(pixelWidth, pixelHeight, scale, [.. visible], new Wash(width, height, scale, pixelWidth));
    }

    /// <summary>Decodes a cover at <paramref name="size"/> pixels square and reduces it to grey.</summary>
    public static async Task<float[]?> DecodeGreyAsync(string path, int size)
        => ToGrey(await ImagePipeline.DecodeSquareAsync(path, size).ConfigureAwait(false));

    /// <summary>
    /// Draws rows [<paramref name="rowFrom"/>, <paramref name="rowTo"/>) through the reference
    /// wash, as opaque BGRA. With every tile at rest this is the still reference frame.
    /// </summary>
    public static void DrawColour(Scene scene, Frame frame, byte[] pixels, int rowFrom, int rowTo)
    {
        var pixelWidth = scene.PixelWidth;
        Parallel.For(
            Math.Max(0, rowFrom),
            Math.Min(scene.PixelHeight, rowTo),
            () => new Scratch(pixelWidth),
            (py, _, scratch) =>
            {
                ColourRow(py, scene, frame, scratch, pixels);
                return scratch;
            },
            _ => { });
    }

    /// <summary>
    /// Draws rows [<paramref name="rowFrom"/>, <paramref name="rowTo"/>) as premultiplied black
    /// whose opacity is the share of the wash a pixel hides.
    /// </summary>
    public static void DrawShade(Scene scene, Frame frame, byte[] pixels, int rowFrom, int rowTo)
    {
        var pixelWidth = scene.PixelWidth;
        Parallel.For(
            Math.Max(0, rowFrom),
            Math.Min(scene.PixelHeight, rowTo),
            () => new Scratch(pixelWidth),
            (py, _, scratch) =>
            {
                ShadeRow(py, scene, frame, scratch, pixels);
                return scratch;
            },
            _ => { });
    }

    private sealed class Scratch(int pixelWidth)
    {
        public float[] Sum { get; } = new float[pixelWidth * 3];

        public float[] Grey { get; } = new float[pixelWidth];

        public float[] Backing { get; } = new float[pixelWidth];

        /// <summary>The share of each pixel the dark page shows through.</summary>
        public float[] Page { get; } = new float[pixelWidth];

        public float[] White { get; } = new float[BassoonNowPlaying.WashColumns * 3];

        public float[] Black { get; } = new float[BassoonNowPlaying.WashColumns * 3];
    }

    private static void ColourRow(int py, Scene scene, Frame frame, Scratch scratch, byte[] pixels)
    {
        var pixelWidth = scene.PixelWidth;
        var wash = scene.Wash;
        var sum = scratch.Sum;
        var whiteRow = scratch.White;
        var blackRow = scratch.Black;
        Array.Clear(sum);
        Array.Clear(scratch.Backing);
        wash.Row(py, whiteRow, blackRow);
        var tiles = scene.Tiles;
        for (var j = 0; j < tiles.Length; j++)
        {
            var tile = tiles[j];
            var s = frame.Size[j];
            AddBacking(py, tile, s, frame.Backing[j], scene.Scale, scratch.Backing, pixelWidth);
            var u = frame.Opacity[j];
            if (u <= 0)
            {
                continue;
            }

            var exact = s >= 1;
            var (x0, y0, x1, y1) = Placement(tile, s);
            var yCover = Overlap(py, y0, y1);
            if (yCover <= 0)
            {
                continue;
            }

            var size = tile.Size;
            var grey = tile.Grey;
            var brightness = (float)tile.Tile.Brightness;
            var sy = exact ? SourceIndex(py, y0, y1, size) : 0;
            var yTaps = exact ? default : Taps(py, y0, y1, size);
            var first = Math.Max(0, (int)Math.Floor(x0));
            var last = Math.Min(pixelWidth - 1, (int)Math.Ceiling(x1) - 1);
            for (var px = first; px <= last; px++)
            {
                var cover = (float)(yCover * Overlap(px, x0, x1)) * brightness * u;
                if (cover <= 0)
                {
                    continue;
                }

                var g = exact
                    ? grey[sy * size + SourceIndex(px, x0, x1, size)]
                    : Bilinear(grey, size, Taps(px, x0, x1, size), yTaps);
                var i = wash.ColumnIndex[px];
                var f = wash.ColumnFraction[px];
                for (var c = 0; c < 3; c++)
                {
                    var white = whiteRow[i * 3 + c] + (whiteRow[(i + 1) * 3 + c] - whiteRow[i * 3 + c]) * f;
                    var black = blackRow[i * 3 + c] + (blackRow[(i + 1) * 3 + c] - blackRow[i * 3 + c]) * f;
                    sum[px * 3 + c] += cover * (black + g * (white - black));
                }
            }
        }

        // Where no backing covers it, the plate shows at its opacity and the page under the rest.
        var plate = (float)BassoonNowPlaying.PlateGrey;
        var plateOpacity = frame.Plate;
        var page = scratch.Page;
        for (var px = 0; px < pixelWidth; px++)
        {
            var rest = 1 - Math.Min(1f, scratch.Backing[px]);
            page[px] = rest * (1 - plateOpacity);
            var lit = rest * plateOpacity;
            if (lit <= 0)
            {
                continue;
            }

            var i = wash.ColumnIndex[px];
            var f = wash.ColumnFraction[px];
            for (var c = 0; c < 3; c++)
            {
                var white = whiteRow[i * 3 + c] + (whiteRow[(i + 1) * 3 + c] - whiteRow[i * 3 + c]) * f;
                var black = blackRow[i * 3 + c] + (blackRow[(i + 1) * 3 + c] - blackRow[i * 3 + c]) * f;
                sum[px * 3 + c] += lit * (black + plate * (white - black));
            }
        }

        // The wash's tint doesn't reach the page.
        var pageColour = BassoonColors.DarkBase;
        var row = py * pixelWidth * 4;
        for (var px = 0; px < pixelWidth; px++)
        {
            // The sums are red, green, blue; the buffer is blue, green, red.
            var o = row + px * 4;
            pixels[o] = ToByte(sum[px * 3 + 2] * frame.TintBlue + page[px] * pageColour.B);
            pixels[o + 1] = ToByte(sum[px * 3 + 1] * frame.TintGreen + page[px] * pageColour.G);
            pixels[o + 2] = ToByte(sum[px * 3] * frame.TintRed + page[px] * pageColour.R);
            pixels[o + 3] = 255;
        }
    }

    private static void ShadeRow(int py, Scene scene, Frame frame, Scratch scratch, byte[] pixels)
    {
        var pixelWidth = scene.PixelWidth;

        // Sum holds the plain coverage; Grey the coverage times the cover's grey.
        var cover0 = scratch.Sum;
        var cover1 = scratch.Grey;
        Array.Clear(cover0, 0, pixelWidth);
        Array.Clear(cover1);
        Array.Clear(scratch.Backing);
        var tiles = scene.Tiles;
        for (var j = 0; j < tiles.Length; j++)
        {
            var tile = tiles[j];
            var s = frame.Size[j];
            AddBacking(py, tile, s, frame.Backing[j], scene.Scale, scratch.Backing, pixelWidth);
            var u = frame.Opacity[j];
            if (u <= 0)
            {
                continue;
            }

            var exact = s >= 1;
            var (x0, y0, x1, y1) = Placement(tile, s);
            var yCover = Overlap(py, y0, y1);
            if (yCover <= 0)
            {
                continue;
            }

            var size = tile.Size;
            var grey = tile.Grey;
            var brightness = (float)tile.Tile.Brightness;
            var sy = exact ? SourceIndex(py, y0, y1, size) : 0;
            var yTaps = exact ? default : Taps(py, y0, y1, size);
            var first = Math.Max(0, (int)Math.Floor(x0));
            var last = Math.Min(pixelWidth - 1, (int)Math.Ceiling(x1) - 1);
            for (var px = first; px <= last; px++)
            {
                var cover = (float)(yCover * Overlap(px, x0, x1)) * brightness * u;
                if (cover <= 0)
                {
                    continue;
                }

                var g = exact
                    ? grey[sy * size + SourceIndex(px, x0, x1, size)]
                    : Bilinear(grey, size, Taps(px, x0, x1, size), yTaps);
                cover0[px] += cover;
                cover1[px] += cover * g;
            }
        }

        // The plate lets the wash through like a tile; the page under the rest of an uncovered
        // pixel is premultiplied colour, which the wash doesn't reach.
        var k = (float)BassoonNowPlaying.WashFloor;
        var plate = k + (1 - k) * (float)BassoonNowPlaying.PlateGrey;
        var plateOpacity = frame.Plate;
        var pageColour = BassoonColors.DarkBase;
        var row = py * pixelWidth * 4;
        for (var px = 0; px < pixelWidth; px++)
        {
            var rest = 1 - Math.Min(1f, scratch.Backing[px]);
            var through = k * cover0[px] + (1 - k) * cover1[px] + plateOpacity * plate * rest;
            var page = (1 - plateOpacity) * rest;
            var o = row + px * 4;
            pixels[o] = ToByte(page * pageColour.B);
            pixels[o + 1] = ToByte(page * pageColour.G);
            pixels[o + 2] = ToByte(page * pageColour.R);
            pixels[o + 3] = ToByte(255 * (1 - Math.Clamp(through, 0f, 1f)));
        }
    }

    /// <summary>The tile's rectangle at size <paramref name="s"/>. At full size it is exactly where the layout put it.</summary>
    private static (double X0, double Y0, double X1, double Y1) Placement(SceneTile tile, float s)
    {
        if (s >= 1)
        {
            return (tile.X0, tile.Y0, tile.X1, tile.Y1);
        }

        var half = tile.Half * s;
        return (tile.CentreX - half, tile.CentreY - half, tile.CentreX + half, tile.CentreY + half);
    }

    /// <summary>Adds the coverage of the tile's black backing, which hides the plate.</summary>
    private static void AddBacking(int py, SceneTile tile, float s, float u, double scale, float[] backing, int pixelWidth)
    {
        if (u <= 0)
        {
            return;
        }

        var half = s * (tile.Half + BassoonNowPlaying.TileBacking * scale);
        var yCover = Overlap(py, tile.CentreY - half, tile.CentreY + half);
        if (yCover <= 0)
        {
            return;
        }

        var x0 = tile.CentreX - half;
        var x1 = tile.CentreX + half;
        var first = Math.Max(0, (int)Math.Floor(x0));
        var last = Math.Min(pixelWidth - 1, (int)Math.Ceiling(x1) - 1);
        for (var px = first; px <= last; px++)
        {
            backing[px] += u * (float)(yCover * Overlap(px, x0, x1));
        }
    }

    /// <summary>How much of the pixel [p, p + 1) the span [from, to) covers.</summary>
    private static double Overlap(int p, double from, double to) => Math.Max(0, Math.Min(p + 1, to) - Math.Max(p, from));

    private static int SourceIndex(int p, double from, double to, int size)
        => Math.Clamp((int)Math.Floor((p + 0.5 - from) / (to - from) * size), 0, size - 1);

    /// <summary>The two source texels either side of pixel <paramref name="p"/>'s centre, for linear filtering.</summary>
    private static (int I0, int I1, float F) Taps(int p, double from, double to, int size)
    {
        var v = (p + 0.5 - from) / (to - from) * size - 0.5;
        if (v <= 0)
        {
            return (0, 0, 0);
        }

        if (v >= size - 1)
        {
            return (size - 1, size - 1, 0);
        }

        var i = (int)v;
        return (i, i + 1, (float)(v - i));
    }

    private static float Bilinear(float[] grey, int size, (int I0, int I1, float F) x, (int I0, int I1, float F) y)
    {
        var top = grey[y.I0 * size + x.I0] + (grey[y.I0 * size + x.I1] - grey[y.I0 * size + x.I0]) * x.F;
        var bottom = grey[y.I1 * size + x.I0] + (grey[y.I1 * size + x.I1] - grey[y.I1 * size + x.I0]) * x.F;
        return top + (bottom - top) * y.F;
    }

    private static float[]? ToGrey(byte[]? bgra)
    {
        if (bgra is null)
        {
            return null;
        }

        var grey = new float[bgra.Length / 4];
        for (var i = 0; i < grey.Length; i++)
        {
            grey[i] = (float)((BassoonNowPlaying.GreyWeightBlue * bgra[i * 4]
                + BassoonNowPlaying.GreyWeightGreen * bgra[i * 4 + 1]
                + BassoonNowPlaying.GreyWeightRed * bgra[i * 4 + 2]) / 255.0);
        }

        return grey;
    }

    private static byte ToByte(float value) => (byte)Math.Clamp(MathF.Round(value), 0, 255);

    /// <summary>The reference wash nodes for one window size, with each pixel column's node pair precomputed.</summary>
    internal sealed class Wash
    {
        private readonly float[] _white;
        private readonly float[] _black;
        private readonly double[] _rows;
        private readonly double _scale;

        public Wash(double width, double height, double scale, int pixelWidth)
        {
            _scale = scale;
            _white = Unpack(BassoonNowPlaying.WashWhite);
            _black = Unpack(BassoonNowPlaying.WashBlack);
            _rows = BassoonNowPlaying.WashNodes(height, BassoonNowPlaying.WashRows - 1);
            var columns = BassoonNowPlaying.WashNodes(width, BassoonNowPlaying.WashColumns - 1);
            ColumnIndex = new int[pixelWidth];
            ColumnFraction = new float[pixelWidth];
            for (var px = 0; px < pixelWidth; px++)
            {
                (ColumnIndex[px], ColumnFraction[px]) = Locate(columns, (px + 0.5) / scale - 0.5);
            }
        }

        public int[] ColumnIndex { get; }

        public float[] ColumnFraction { get; }

        /// <summary>Interpolates every node column to the pixel row's position.</summary>
        public void Row(int py, float[] white, float[] black)
        {
            var (j, f) = Locate(_rows, (py + 0.5) / _scale - 0.5);
            var stride = BassoonNowPlaying.WashColumns * 3;
            for (var k = 0; k < stride; k++)
            {
                white[k] = _white[j * stride + k] + (_white[(j + 1) * stride + k] - _white[j * stride + k]) * f;
                black[k] = _black[j * stride + k] + (_black[(j + 1) * stride + k] - _black[j * stride + k]) * f;
            }
        }

        /// <summary>The node interval a position falls in, and how far along it.</summary>
        internal static (int Index, float Fraction) Locate(double[] nodes, double position)
        {
            var v = Math.Clamp(position, nodes[0], nodes[^1]);
            var i = 0;
            while (i < nodes.Length - 2 && v > nodes[i + 1])
            {
                i++;
            }

            return (i, (float)((v - nodes[i]) / (nodes[i + 1] - nodes[i])));
        }

        private static float[] Unpack(uint[] rgb)
        {
            var channels = new float[rgb.Length * 3];
            for (var i = 0; i < rgb.Length; i++)
            {
                channels[i * 3] = (rgb[i] >> 16) & 0xFF;
                channels[i * 3 + 1] = (rgb[i] >> 8) & 0xFF;
                channels[i * 3 + 2] = rgb[i] & 0xFF;
            }

            return channels;
        }
    }
}
