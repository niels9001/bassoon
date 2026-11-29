namespace Zune;

/// <summary>
/// The order the live wash moves through its palettes, and where in its drift it starts.
/// Each Now Playing entry draws a new one, so the wash never opens the same way twice.
/// </summary>
internal sealed class WashPalette
{
    private readonly Random _random;
    private readonly List<int> _order = [];

    public WashPalette(int seed)
    {
        _random = new Random(seed);
        Phase = _random.NextDouble() * ZuneNowPlaying.WashDriftPeriod;
    }

    /// <summary>Seconds into the drift at the wash's time zero.</summary>
    public double Phase { get; }

    /// <summary>The palette at <paramref name="seconds"/>, cross-faded across each change.</summary>
    public (double R, double G, double B) At(double seconds)
    {
        var k = Math.Max(0, (int)Math.Floor(seconds / ZuneNowPlaying.WashPaletteEvery));
        var current = Palette(k);
        var into = seconds - k * ZuneNowPlaying.WashPaletteEvery;
        if (k == 0 || into >= ZuneNowPlaying.WashPaletteFade)
        {
            return current;
        }

        var previous = Palette(k - 1);
        var f = into / ZuneNowPlaying.WashPaletteFade;
        return (
            previous.R + (current.R - previous.R) * f,
            previous.G + (current.G - previous.G) * f,
            previous.B + (current.B - previous.B) * f);
    }

    // Drawn as they are needed, so any time maps to the same palette however the clock
    // gets there. A palette can follow itself.
    private (double R, double G, double B) Palette(int k)
    {
        while (_order.Count <= k)
        {
            _order.Add(_random.Next(ZuneNowPlaying.WashPalettes.Length));
        }

        return ZuneNowPlaying.WashPalettes[_order[k]];
    }
}

/// <summary>
/// The live wash as a coarse texture: each texel holds the white point of the node grid at
/// its position. The texture is stretched with linear filtering under the mosaic's shade
/// layer, which lets through k + (1 − k) · grey of it where covers are and none in the gutters.
/// </summary>
internal sealed class WashField
{
    private readonly (int Index, float Fraction)[] _x;
    private readonly (int Index, float Fraction)[] _y;
    private readonly float[] _nodes = new float[ZuneNowPlaying.WashColumns * ZuneNowPlaying.WashRows * 3];

    public WashField(double width, double height)
    {
        Columns = Texels(width);
        Rows = Texels(height);
        _x = Place(ZuneNowPlaying.WashNodes(width, ZuneNowPlaying.WashColumns - 1), Columns);
        _y = Place(ZuneNowPlaying.WashNodes(height, ZuneNowPlaying.WashRows - 1), Rows);
        Pixels = new byte[Columns * Rows * 4];
    }

    /// <summary>
    /// Where the texture's top-left corner goes, in DIPs: texel i's centre then lands on the
    /// wash position i · <see cref="ZuneNowPlaying.WashTexelDip"/>, which is pixel centres minus half a DIP.
    /// </summary>
    public static double Offset => 0.5 - ZuneNowPlaying.WashTexelDip / 2;

    /// <summary>Texels across.</summary>
    public int Columns { get; }

    /// <summary>Texels down.</summary>
    public int Rows { get; }

    /// <summary>The texture, opaque BGRA.</summary>
    public byte[] Pixels { get; }

    /// <summary>The texture's size on screen, in DIPs.</summary>
    public double Width => Columns * ZuneNowPlaying.WashTexelDip;

    public double Height => Rows * ZuneNowPlaying.WashTexelDip;

    /// <summary>
    /// Draws the wash <paramref name="seconds"/> after its time zero, tinted per channel.
    /// Each node is clamped to white before the cover grey multiplies it.
    /// </summary>
    public void Draw(double seconds, (double R, double G, double B) tint, WashPalette palette)
    {
        var colour = palette.At(seconds);
        var angle = 2 * Math.PI * (seconds + palette.Phase) / ZuneNowPlaying.WashDriftPeriod;
        var harmonics = ZuneNowPlaying.WashDriftCos.Length;
        Span<double> cos = stackalloc double[harmonics];
        Span<double> sin = stackalloc double[harmonics];
        for (var h = 0; h < harmonics; h++)
        {
            cos[h] = Math.Cos((h + 1) * angle);
            sin[h] = Math.Sin((h + 1) * angle);
        }

        for (var n = 0; n < ZuneNowPlaying.WashShape.Length; n++)
        {
            var d = 0.0;
            for (var h = 0; h < harmonics; h++)
            {
                d += ZuneNowPlaying.WashDriftCos[h][n] * cos[h] + ZuneNowPlaying.WashDriftSin[h][n] * sin[h];
            }

            var gain = ZuneNowPlaying.WashShape[n] * Math.Exp(d);
            _nodes[n * 3] = (float)Math.Min(255, tint.R * colour.R * gain);
            _nodes[n * 3 + 1] = (float)Math.Min(255, tint.G * colour.G * gain);
            _nodes[n * 3 + 2] = (float)Math.Min(255, tint.B * colour.B * gain);
        }

        var stride = ZuneNowPlaying.WashColumns * 3;
        for (var ty = 0; ty < Rows; ty++)
        {
            var (j, fy) = _y[ty];
            var row = ty * Columns * 4;
            for (var tx = 0; tx < Columns; tx++)
            {
                var (i, fx) = _x[tx];
                var o = row + tx * 4;
                for (var c = 0; c < 3; c++)
                {
                    var a = j * stride + i * 3 + c;
                    var b = a + stride;
                    var top = _nodes[a] + (_nodes[a + 3] - _nodes[a]) * fx;
                    var bottom = _nodes[b] + (_nodes[b + 3] - _nodes[b]) * fx;
                    var value = top + (bottom - top) * fy;

                    // The nodes are red, green, blue; the texture is blue, green, red.
                    Pixels[o + 2 - c] = (byte)Math.Clamp(MathF.Round(value), 0, 255);
                }

                Pixels[o + 3] = 255;
            }
        }
    }

    private static int Texels(double extent)
        => Math.Max(2, (int)Math.Ceiling((extent - 1) / ZuneNowPlaying.WashTexelDip) + 1);

    private static (int Index, float Fraction)[] Place(double[] nodes, int count)
    {
        var placed = new (int Index, float Fraction)[count];
        for (var i = 0; i < count; i++)
        {
            placed[i] = MosaicRenderer.Wash.Locate(nodes, i * ZuneNowPlaying.WashTexelDip);
        }

        return placed;
    }
}
