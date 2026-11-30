using System.Globalization;
using Microsoft.UI.Xaml.Media;
using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

/// <summary>Props for <see cref="QuickplayTiles"/>.</summary>
internal sealed record QuickplayTilesProps
{
    /// <summary>Where the tiles go, the large tile first.</summary>
    public required IReadOnlyList<BassoonQuickplay.Box> Boxes { get; init; }

    /// <summary>The albums to show, in tile order. Boxes beyond the last album stay empty.</summary>
    public required IReadOnlyList<Album> Albums { get; init; }

    /// <summary>
    /// What each tile's caption says, in tile order, where it isn't the album's title: a pinned
    /// artist or song borrows an album's cover but goes by its own name.
    /// </summary>
    public IReadOnlyList<string>? Titles { get; init; }

    /// <summary>How far right of <see cref="Boxes"/> the tiles are drawn, in DIPs.</summary>
    public double OffsetX { get; init; }

    /// <summary>The column's name, read out by assistive technology.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>The tiles run leftwards from the large one, so the Left key moves on to the next tile.</summary>
    public bool RightToLeft { get; init; }

    /// <summary>Plays tile N's item, when the tile is clicked or chosen from the keyboard.</summary>
    public Action<int>? OnPlay { get; init; }

    /// <summary>Opens tile N's context menu, on a right-click, the menu key or Shift+F10.</summary>
    public Action<int, ContextAnchor>? OnContext { get; init; }

    /// <summary>A tile drawn hovered whatever the pointer does, so a capture can show it.</summary>
    public int? ForcedHover { get; init; }

    /// <summary>Draws <see cref="ForcedHover"/> pressed instead of hovered.</summary>
    public bool ForcedPress { get; init; }

    /// <summary>Tile N's opacity while the column fades in. Null draws every tile opaque.</summary>
    public Func<int, double>? TileOpacity { get; init; }
}

/// <summary>
/// A column of album tiles on Quickplay: the covers, edge to edge, with no frame or shadow. The
/// covers decode together off the UI thread and appear in the same frame, so the block never
/// fills in one tile at a time. Hovering a tile frames and darkens it and shows its title, and
/// clicking it plays the album. A tile without a cover shows a faint box with its title.
/// </summary>
/// <remarks>
/// A tile on whole DIPs is drawn on the device pixels it rounds to. A tile that starts or ends
/// part way into a DIP keeps its exact edges: layout rounding would snap an element there, so
/// the cover is spread over every device pixel the box touches instead, and an edge pixel gets
/// the share of the box that covers it. When the set changes, or a tile moves to where its
/// bitmap has to be made again, a tile whose album was already showing keeps that cover until
/// the new set lands.
/// </remarks>
internal sealed partial class QuickplayTiles : Component<QuickplayTilesProps>
{
    /// <summary>Within this of a whole DIP, a position counts as whole.</summary>
    private const double WholeTolerance = 1e-9;

    /// <summary>The covers for one set of tiles, in tile order and keyed per tile, ready to draw.</summary>
    private sealed record TileArt(string[] Keys, Brush?[] Brushes);

    /// <summary>
    /// How one tile is drawn: its cover decodes at <see cref="Size"/> × <see cref="Size"/> and its
    /// bitmap fills the box at <see cref="Left"/>, <see cref="Top"/>, which lies on device pixels.
    /// <see cref="Exact"/> is set for a tile on fractional DIPs.
    /// </summary>
    private readonly record struct TilePlan(
        string? Path, int Size, double Left, double Top, double Width, double Height, Footprint? Exact);

    /// <summary>
    /// A box's exact edges in device pixels, and the whole device pixels it touches:
    /// <see cref="Columns"/> from <see cref="Column0"/> and <see cref="Rows"/> from <see cref="Row0"/>.
    /// </summary>
    private sealed record Footprint(
        double Left, double Top, double Right, double Bottom, int Column0, int Row0, int Columns, int Rows);

    public override Element Render()
    {
        var p = Props;
        var palette = UseContext(BassoonContexts.Palette);
        var px = UseContext(BassoonContexts.Pixels);
        var count = Math.Min(p.Boxes.Count, p.Albums.Count);
        var (hover, setHover) = UseState<int?>(null);
        var (pressed, setPressed) = UseState<int?>(null);
        var (focus, setFocus) = UseState(0);
        var (focusRing, setFocusRing) = UseState(false);
        var live = UseMemo(() => new Live());
        live.SetHover = setHover;
        live.SetPressed = setPressed;
        live.SetFocus = setFocus;
        live.SetFocusRing = setFocusRing;

        // A snapped tile's bitmap depends only on its size, so moving it keeps the art. An exact
        // tile bakes where its edges fall within device pixels into its bitmap.
        var plans = new TilePlan[count];
        var keys = new string[count];
        for (var i = 0; i < count; i++)
        {
            plans[i] = Plan(px, p.Boxes[i], p.OffsetX, p.Albums[i].CoverPath);
            keys[i] = Describe(p.Albums[i].Id, plans[i]);
        }

        var key = string.Join('|', keys);
        var (art, setArt) = UseState<TileArt?>(null);
        UseEffect(() =>
        {
            if (count == 0)
            {
                return () => { };
            }

            var gate = FidelityGate.Begin();
            var cancel = new CancellationTokenSource();
            _ = LoadAsync(keys, plans, setArt, gate, cancel.Token);
            return () =>
            {
                cancel.Cancel();
                cancel.Dispose();
            };
        }, key);

        var focused = Math.Clamp(focus, 0, Math.Max(0, count - 1));
        var (lit, litPressed) = Lit(hover, pressed, focusRing ? focused : null);

        // Until a set of covers has landed, nothing shows. The lit tile goes last, so its glow
        // lies over its neighbours.
        var visuals = new List<Element?>((count * 2) + 6);
        for (var i = 0; i < count && art is not null; i++)
        {
            if (i != lit && ArtFor(art, keys[i], p.Albums[i].Id) is (true, var brush))
            {
                Tile(visuals, px, palette, i, plans[i], brush, lit: false, pressed: false);
            }
        }

        if (lit is { } shown && shown < count && art is not null
            && ArtFor(art, keys[shown], p.Albums[shown].Id) is (true, var shownBrush))
        {
            Tile(visuals, px, palette, shown, plans[shown], shownBrush, lit: true, litPressed);
        }

        var children = new List<Element?>(3)
        {
            Canvas([.. visuals]).IsHitTestVisible(false).AccessibilityHidden().WithKey("visuals"),
        };
        if (count > 0)
        {
            if (focusRing)
            {
                children.Add(FocusRing(px, palette, Cell(focused)).WithKey("ring"));
            }

            children.Add(HitLayer(px, count, focused, live).WithKey("hit"));
        }

        return Canvas([.. children]);
    }

    private static TilePlan Plan(PixelSnap px, BassoonQuickplay.Box box, double offsetX, string? path)
    {
        var left = box.Left + offsetX;
        var right = left + box.Width;
        if (IsWhole(left) && IsWhole(box.Top) && IsWhole(box.Width) && IsWhole(box.Height))
        {
            // The art covers whole device pixels, so it decodes at the size it is drawn at. A
            // tile can come out a pixel taller than wide or the other way round; the square
            // decode then stretches by that pixel, which is invisible.
            var x0 = px.Snap(left);
            var y0 = px.Snap(box.Top);
            var x1 = px.Snap(right);
            var y1 = px.Snap(box.Bottom);
            var size = Math.Max(1, (int)Math.Round(Math.Max(x1 - x0, y1 - y0) * px.Scale));
            return new TilePlan(path, size, x0, y0, x1 - x0, y1 - y0, null);
        }

        var s = px.Scale;
        var dl = Device(left, s);
        var dt = Device(box.Top, s);
        var dr = Device(right, s);
        var db = Device(box.Bottom, s);
        var c0 = (int)Math.Floor(dl);
        var r0 = (int)Math.Floor(dt);
        var columns = (int)Math.Ceiling(dr) - c0;
        var rows = (int)Math.Ceiling(db) - r0;

        // At least one cover pixel per device pixel the box spans, so nothing is lost to the spread.
        var decode = Math.Max(1, (int)Math.Ceiling(Math.Max(dr - dl, db - dt) - WholeTolerance));
        return new TilePlan(
            path,
            decode,
            c0 / s,
            r0 / s,
            columns / s,
            rows / s,
            new Footprint(dl, dt, dr, db, c0, r0, columns, rows));
    }

    /// <summary>
    /// What one tile's bitmap depends on. An exact tile's edges are measured from the first device
    /// pixel it touches, so a move by whole device pixels keeps its bitmap.
    /// </summary>
    private static string Describe(string albumId, TilePlan plan) => plan.Exact is { } f
        ? string.Create(
            CultureInfo.InvariantCulture,
            $"{albumId}@{plan.Path}@{Phase(f.Left - f.Column0)},{Phase(f.Top - f.Row0)},{Phase(f.Right - f.Column0)},{Phase(f.Bottom - f.Row0)}")
        : string.Create(CultureInfo.InvariantCulture, $"{albumId}@{plan.Path}@{plan.Size}");

    private static double Phase(double device) => Math.Round(device, 6);

    /// <summary>
    /// The cover to draw for a tile: its own bitmap once it has landed, or meanwhile the album's
    /// bitmap from the set on screen. Not landed while nothing for the album has landed yet; a
    /// landed tile with no brush has no cover.
    /// </summary>
    private static (bool Landed, Brush? Brush) ArtFor(TileArt art, string key, string albumId)
    {
        var own = Array.IndexOf(art.Keys, key);
        if (own >= 0)
        {
            return (true, art.Brushes[own]);
        }

        var album = albumId + "@";
        for (var j = 0; j < art.Keys.Length; j++)
        {
            if (art.Keys[j].StartsWith(album, StringComparison.Ordinal))
            {
                return (true, art.Brushes[j]);
            }
        }

        return (false, null);
    }

    private static bool IsWhole(double dip) => Math.Abs(dip - Math.Round(dip)) < WholeTolerance;

    /// <summary>Tile <paramref name="index"/>'s caption: its own title if it has one, else its album's.</summary>
    private string TitleOf(int index) =>
        Props.Titles is { } titles && index < titles.Count ? titles[index] : Props.Albums[index].Title;

    private static double Device(double dip, double scale) => Math.Round(dip * scale, 9);

    private static async Task LoadAsync(
        string[] keys,
        TilePlan[] plans,
        Action<TileArt?> publish,
        IDisposable gate,
        CancellationToken cancel)
    {
        try
        {
            var decodes = new Task<byte[]?>[plans.Length];
            for (var i = 0; i < plans.Length; i++)
            {
                decodes[i] = plans[i].Path is { } path
                    ? ImagePipeline.DecodeSquareAsync(path, plans[i].Size)
                    : Task.FromResult<byte[]?>(null);
            }

            var covers = await Task.WhenAll(decodes);
            if (cancel.IsCancellationRequested)
            {
                return;
            }

            var placed = await Task.Run(() => Place(plans, covers));

            // Back on the UI thread, where the bitmaps have to be created.
            if (cancel.IsCancellationRequested)
            {
                return;
            }

            var brushes = new Brush?[plans.Length];
            for (var i = 0; i < plans.Length; i++)
            {
                var (data, width, height) = placed[i];
                brushes[i] = data is null ? null : Bitmaps.Brush(data, width, height);
            }

            publish(new TileArt(keys, brushes));
        }
        finally
        {
            gate.Dispose();
        }
    }

    /// <summary>
    /// Each tile's pixels and their size. A snapped tile draws its cover as decoded, and an exact
    /// tile spreads its cover over its footprint. A tile without a cover gets no pixels.
    /// </summary>
    private static (byte[]? Pixels, int Width, int Height)[] Place(TilePlan[] plans, byte[]?[] covers)
    {
        var placed = new (byte[]?, int, int)[plans.Length];
        for (var i = 0; i < plans.Length; i++)
        {
            var plan = plans[i];
            placed[i] = plan.Exact is { } f
                ? (covers[i] is { } cover ? Spread(cover, plan.Size, f) : null, f.Columns, f.Rows)
                : (covers[i], plan.Size, plan.Size);
        }

        return placed;
    }

    /// <summary>
    /// Spreads a <paramref name="size"/>-pixel square cover (premultiplied BGRA) over the device
    /// pixels of <paramref name="f"/>. Each device pixel takes every cover pixel by the area the
    /// two share, so a device pixel the box half covers comes out half transparent.
    /// </summary>
    private static byte[] Spread(byte[] cover, int size, Footprint f)
    {
        var across = Shares(f.Left - f.Column0, (f.Right - f.Left) / size, size, f.Columns);
        var down = Shares(f.Top - f.Row0, (f.Bottom - f.Top) / size, size, f.Rows);

        // Across first: each cover row becomes a row of device columns.
        var rows = new double[size * f.Columns * 4];
        for (var y = 0; y < size; y++)
        {
            for (var c = 0; c < f.Columns; c++)
            {
                double b = 0, g = 0, r = 0, a = 0;
                foreach (var (x, share) in across[c])
                {
                    var from = ((y * size) + x) * 4;
                    b += share * cover[from];
                    g += share * cover[from + 1];
                    r += share * cover[from + 2];
                    a += share * cover[from + 3];
                }

                var to = ((y * f.Columns) + c) * 4;
                rows[to] = b;
                rows[to + 1] = g;
                rows[to + 2] = r;
                rows[to + 3] = a;
            }
        }

        // Then down.
        var pixels = new byte[f.Columns * f.Rows * 4];
        for (var row = 0; row < f.Rows; row++)
        {
            for (var c = 0; c < f.Columns; c++)
            {
                double b = 0, g = 0, r = 0, a = 0;
                foreach (var (y, share) in down[row])
                {
                    var from = ((y * f.Columns) + c) * 4;
                    b += share * rows[from];
                    g += share * rows[from + 1];
                    r += share * rows[from + 2];
                    a += share * rows[from + 3];
                }

                var to = ((row * f.Columns) + c) * 4;
                pixels[to] = ToByte(b);
                pixels[to + 1] = ToByte(g);
                pixels[to + 2] = ToByte(r);
                pixels[to + 3] = ToByte(a);
            }
        }

        return pixels;
    }

    /// <summary>
    /// For each of <paramref name="count"/> device pixels, the cover pixels it overlaps and the
    /// width they share. Cover pixel i spans start + i·pitch to start + (i + 1)·pitch, measured in
    /// device pixels from the first one.
    /// </summary>
    private static (int Index, double Share)[][] Shares(double start, double pitch, int size, int count)
    {
        var shares = new (int, double)[count][];
        var overlaps = new List<(int, double)>(4);
        for (var c = 0; c < count; c++)
        {
            overlaps.Clear();
            for (var i = Math.Max(0, (int)Math.Floor((c - start) / pitch)); i < size; i++)
            {
                var from = start + (i * pitch);
                if (from >= c + 1)
                {
                    break;
                }

                var share = Math.Min(c + 1, from + pitch) - Math.Max(c, from);
                if (share > WholeTolerance)
                {
                    overlaps.Add((i, share));
                }
            }

            shares[c] = [.. overlaps];
        }

        return shares;
    }

    private static byte ToByte(double value) => (byte)Math.Clamp(Math.Round(value, MidpointRounding.AwayFromZero), 0, 255);
}
