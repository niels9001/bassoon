using System.Diagnostics;

namespace Bassoon;

/// <summary>One mosaic tile: the cell its top-left corner sits in, how many cells it spans, and its cover.</summary>
internal readonly record struct MosaicTile(int Column, int Row, int Span, Album Album, double Brightness = 1);

/// <summary>
/// The Now Playing mosaic: a grid of 1×1, 3×3 and 4×4 cover tiles that covers every cell of a
/// fixed range exactly once. The range is large enough for any window size, and the renderer
/// draws only the tiles a window shows.
/// </summary>
internal sealed class MosaicLayout
{
    public const int MinColumn = -3;
    public const int MaxColumn = 59;
    public const int MinRow = -3;
    public const int MaxRow = 35;

    // The cells a reference-size window shows. Covers are assigned here first, so the
    // visible part of the mosaic uses every album before any repeats.
    private const int ViewMinColumn = -1;
    private const int ViewMaxColumn = 13;
    private const int ViewMinRow = -1;
    private const int ViewMaxRow = 9;

    private static readonly int s_launchSeed = Environment.TickCount;
    private static readonly Lock s_cacheGate = new();
    private static (MusicLibrary Library, bool Fixture, MosaicLayout Layout)? s_cache;

    private MosaicLayout(IReadOnlyList<MosaicTile> tiles) => Tiles = tiles;

    public static MosaicLayout Empty { get; } = new([]);

    public IReadOnlyList<MosaicTile> Tiles { get; }

    /// <summary>
    /// The layout for a library: generated once per launch, or the fixed reference layout
    /// when <paramref name="fixture"/> is set.
    /// </summary>
    public static MosaicLayout For(MusicLibrary library, bool fixture)
    {
        lock (s_cacheGate)
        {
            if (s_cache is { } cached && ReferenceEquals(cached.Library, library) && cached.Fixture == fixture)
            {
                return cached.Layout;
            }

            var layout = Generate(library, fixture, fixture ? BassoonNowPlaying.FixtureSeed : s_launchSeed);
            s_cache = (library, fixture, layout);
            return layout;
        }
    }

    private static MosaicLayout Generate(MusicLibrary library, bool fixture, int seed)
    {
        var albums = library.Artists
            .SelectMany(artist => artist.Albums)
            .Where(album => album.CoverPath is not null)
            .OrderBy(album => album.Id, StringComparer.Ordinal)
            .ToArray();
        if (albums.Length == 0)
        {
            return Empty;
        }

        var random = new Random(seed);
        var grid = new Grid();
        var slots = new List<Slot>();

        if (fixture)
        {
            foreach (var (code, column, row, span, brightness) in FixtureTiles)
            {
                var album = library.FindAlbum(FixtureAlbums[code]) is { CoverPath: not null } found ? found : null;
                if (grid.Fits(column, row, span))
                {
                    slots.Add(grid.Place(column, row, span, album, brightness));
                }
            }
        }

        var cellCount = grid.Columns * grid.Rows;
        PlaceLarge(grid, slots, random, span: 4, target: cellCount / BassoonNowPlaying.CellsPerLargeTile, coverage: 1);
        PlaceLarge(grid, slots, random, span: 3, target: int.MaxValue, coverage: BassoonNowPlaying.LargeTileCoverage);

        for (var row = MinRow; row <= MaxRow; row++)
        {
            for (var column = MinColumn; column <= MaxColumn; column++)
            {
                if (grid.Fits(column, row, 1))
                {
                    slots.Add(grid.Place(column, row, 1, album: null, brightness: 1));
                }
            }
        }

        AssignCovers(grid, slots, albums, random);
        Debug.Assert(grid.CoversEveryCellOnce(slots), "Every mosaic cell must belong to exactly one tile.");
        return new MosaicLayout([.. slots.Select(slot => new MosaicTile(slot.Column, slot.Row, slot.Span, slot.Album!, slot.Brightness))]);
    }

    private static void PlaceLarge(Grid grid, List<Slot> slots, Random random, int span, int target, double coverage)
    {
        var candidates = new List<(int Column, int Row)>();
        for (var row = MinRow; row <= MaxRow - span + 1; row++)
        {
            for (var column = MinColumn; column <= MaxColumn - span + 1; column++)
            {
                candidates.Add((column, row));
            }
        }

        Shuffle(candidates, random);
        var placed = 0;
        var cellCount = grid.Columns * grid.Rows;
        foreach (var (column, row) in candidates)
        {
            if (placed >= target || grid.LargeCells >= coverage * cellCount)
            {
                break;
            }

            if (grid.Fits(column, row, span))
            {
                slots.Add(grid.Place(column, row, span, album: null, brightness: 1));
                placed++;
            }
        }
    }

    /// <summary>
    /// Gives each tile without a cover the least-used album, preferring one that no
    /// neighbouring tile already shows. Ties break by a seeded order.
    /// </summary>
    private static void AssignCovers(Grid grid, List<Slot> slots, Album[] albums, Random random)
    {
        var rank = Enumerable.Range(0, albums.Length).ToArray();
        random.Shuffle(rank);
        var index = new Dictionary<Album, int>(albums.Length);
        for (var i = 0; i < albums.Length; i++)
        {
            index[albums[i]] = i;
        }

        var usage = new int[albums.Length];
        foreach (var slot in slots)
        {
            if (slot.Album is { } album && index.TryGetValue(album, out var i))
            {
                usage[i]++;
            }
        }

        var order = slots
            .Where(slot => slot.Album is null)
            .OrderBy(slot => slot.IntersectsView ? 0 : 1)
            .ThenBy(slot => slot.Span > 1 ? 0 : 1)
            .ThenBy(slot => slot.Row)
            .ThenBy(slot => slot.Column)
            .ToList();

        var neighbours = new HashSet<Album>();
        foreach (var slot in order)
        {
            neighbours.Clear();
            grid.CollectNeighbourAlbums(slot, neighbours);
            var best = -1;
            var bestCost = int.MaxValue;
            for (var i = 0; i < albums.Length; i++)
            {
                // A neighbour clash costs more than one extra use, so the visible frame still
                // shows every album before it shows any one twice.
                var cost = usage[i] * 4 + (neighbours.Contains(albums[i]) ? 3 : 0);
                if (cost < bestCost || (cost == bestCost && rank[i] < rank[best]))
                {
                    best = i;
                    bestCost = cost;
                }
            }

            slot.Album = albums[best];
            usage[best]++;
        }
    }

    private static void Shuffle<T>(List<T> items, Random random)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    private sealed class Slot(int column, int row, int span, Album? album, double brightness)
    {
        public int Column { get; } = column;
        public int Row { get; } = row;
        public int Span { get; } = span;
        public double Brightness { get; } = brightness;
        public Album? Album { get; set; } = album;

        public bool IntersectsView
            => Column <= ViewMaxColumn && Column + Span - 1 >= ViewMinColumn
            && Row <= ViewMaxRow && Row + Span - 1 >= ViewMinRow;
    }

    /// <summary>Which tile owns each cell.</summary>
    private sealed class Grid
    {
        private readonly Slot?[,] _owner = new Slot?[MaxColumn - MinColumn + 1, MaxRow - MinRow + 1];

        public int Columns => _owner.GetLength(0);
        public int Rows => _owner.GetLength(1);
        public int LargeCells { get; private set; }

        public bool Fits(int column, int row, int span)
        {
            if (column < MinColumn || row < MinRow || column + span - 1 > MaxColumn || row + span - 1 > MaxRow)
            {
                return false;
            }

            for (var r = row; r < row + span; r++)
            {
                for (var c = column; c < column + span; c++)
                {
                    if (_owner[c - MinColumn, r - MinRow] is not null)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public Slot Place(int column, int row, int span, Album? album, double brightness)
        {
            var slot = new Slot(column, row, span, album, brightness);
            for (var r = row; r < row + span; r++)
            {
                for (var c = column; c < column + span; c++)
                {
                    _owner[c - MinColumn, r - MinRow] = slot;
                }
            }

            if (span > 1)
            {
                LargeCells += span * span;
            }

            return slot;
        }

        public void CollectNeighbourAlbums(Slot slot, HashSet<Album> albums)
        {
            for (var i = 0; i < slot.Span; i++)
            {
                Add(slot.Column + i, slot.Row - 1);
                Add(slot.Column + i, slot.Row + slot.Span);
                Add(slot.Column - 1, slot.Row + i);
                Add(slot.Column + slot.Span, slot.Row + i);
            }

            void Add(int column, int row)
            {
                if (column >= MinColumn && column <= MaxColumn && row >= MinRow && row <= MaxRow
                    && _owner[column - MinColumn, row - MinRow]?.Album is { } album)
                {
                    albums.Add(album);
                }
            }
        }

        public bool CoversEveryCellOnce(List<Slot> slots)
        {
            var count = new int[Columns, Rows];
            foreach (var slot in slots)
            {
                for (var r = slot.Row; r < slot.Row + slot.Span; r++)
                {
                    for (var c = slot.Column; c < slot.Column + slot.Span; c++)
                    {
                        count[c - MinColumn, r - MinRow]++;
                    }
                }
            }

            foreach (var n in count)
            {
                if (n != 1)
                {
                    return false;
                }
            }

            return slots.All(slot => slot.Album is not null);
        }
    }

    // ── The reference layout ────────────────────────────────────────────────────────────────
    // The tiles a reference-size window shows, so a fixture capture can be compared with the
    // reference tile for tile. Cells it doesn't list are generated.

    private static readonly Dictionary<string, string> FixtureAlbums = new(StringComparer.Ordinal)
    {
        ["AA"] = "amber-after-hours",
        ["BR"] = "braided-rivers",
        ["BS"] = "beacon-season",
        ["FH"] = "felt-and-hammer",
        ["FL"] = "frost-letters",
        ["KS"] = "kerosene-summer",
        ["LT"] = "low-tide-hymns",
        ["MB"] = "mid-century-blue",
        ["MO"] = "morning-blinds",
        ["MP"] = "midnight-pool",
        ["NW"] = "northern-windows",
        ["PS"] = "pearl-signal",
        ["PW"] = "pinewood-sunrise",
        ["RA"] = "rain-on-the-attic",
        ["RL"] = "ribbonlight",
        ["SG"] = "sunset-grid",
        ["SR"] = "sunray-strut",
        ["TF"] = "taillights-in-fog",
        ["WC"] = "wildflowers-and-compasses",
    };

    private static readonly (string Code, int Column, int Row, int Span, double Brightness)[] FixtureTiles =
    [
        ("AA", 5, 1, 4, 1),
        ("FL", 4, -3, 3, 1),
        ("FL", -1, -2, 3, 1), ("FL", 7, -2, 3, 1), ("RA", 11, -2, 3, 1),
        ("PS", 2, 1, 3, 1), ("TF", -2, 2, 3, 1), ("KS", 10, 2, 3, 1),
        ("NW", 1, 4, 3, 1), ("BS", 13, 4, 3, 1), ("SG", -3, 5, 3, 1),
        ("TF", 9, 5, 3, 1), ("WC", 4, 7, 3, 1), ("LT", -1, 8, 3, 1),
        ("MB", 7, 8, 3, 1), ("TF", 11, 8, 3, 1),

        ("PS", 2, -1, 1, 1), ("SR", 3, -1, 1, 1), ("NW", 10, -1, 1, 1),
        ("MB", 2, 0, 1, 1), ("WC", 3, 0, 1, 1), ("NW", 4, 0, 1, 1), ("AA", 5, 0, 1, 1), ("RA", 6, 0, 1, 1), ("AA", 10, 0, 1, 1),
        ("PS", -1, 1, 1, 1), ("NW", 0, 1, 1, 1), ("FL", 1, 1, 1, 1), ("MP", 9, 1, 1, 1), ("FH", 10, 1, 1, 1),
        ("MO", 11, 1, 1, 1), ("BS", 12, 1, 1, 1), ("TF", 13, 1, 1, 1),
        ("BR", 1, 2, 1, 1), ("RL", 9, 2, 1, 1), ("RA", 13, 2, 1, 1),
        ("RA", 1, 3, 1, 1), ("WC", 9, 3, 1, 1), ("SG", 13, 3, 1, 1),
        ("FH", 4, 4, 1, 1), ("MP", 9, 4, 1, 1),
        ("BR", 0, 5, 1, 1), ("FH", 4, 5, 1, 1), ("BS", 5, 5, 1, 1), ("LT", 6, 5, 1, 1),
        ("SR", 7, 5, 1, BassoonNowPlaying.FixtureDimBrightness), ("RL", 8, 5, 1, 1), ("SG", 12, 5, 1, 1),
        ("MO", 0, 6, 1, 1), ("RA", 4, 6, 1, 1), ("RA", 5, 6, 1, 1), ("FL", 6, 6, 1, 1), ("MB", 7, 6, 1, 1),
        ("PS", 8, 6, 1, 1), ("FL", 12, 6, 1, 1),
        ("SR", 0, 7, 1, 1), ("PW", 2, 7, 1, 1), ("WC", 3, 7, 1, 1), ("PS", 7, 7, 1, 1), ("LT", 8, 7, 1, 1),
        ("FL", 12, 7, 1, 1), ("SG", 13, 7, 1, 1),
        ("WC", 2, 8, 1, 1), ("FH", 3, 8, 1, 1), ("MB", 10, 8, 1, 1),
        ("KS", 2, 9, 1, 1), ("SG", 3, 9, 1, 1), ("MO", 10, 9, 1, 1),
    ];
}
