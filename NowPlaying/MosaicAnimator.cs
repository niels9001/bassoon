using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Bassoon;

/// <summary>
/// Plays the Now Playing mosaic on the <see cref="MotionClock"/>. It prepares the scene for
/// the window, runs the entry and the tile swaps, and redraws into bitmaps it keeps, so a
/// frame only rewrites pixels. One lives as long as its mosaic component. Call it on the UI
/// thread.
/// </summary>
/// <remarks>
/// Under --fixture the mosaic is drawn in colour through the reference wash and never swaps
/// tiles, so every frame is a function of the clock alone. Live, the covers are drawn as a
/// shade over the drifting wash texture.
/// </remarks>
internal sealed class MosaicAnimator : IDisposable
{
    /// <summary>How long a resize settles before the covers are decoded again.</summary>
    private static readonly TimeSpan s_resizeSettle = TimeSpan.FromMilliseconds(50);

    /// <summary>Between entries and swaps the slow wash redraws at most this often.</summary>
    private const double WashIdleSeconds = 1.0 / 30;

    private MosaicLayout? _layout;
    private MosaicTile[] _tiles = [];
    private bool _fixture;
    private double _width;
    private double _height;
    private double _scale = 1;
    private CancellationTokenSource? _preparing;

    private MosaicRenderer.Scene? _scene;
    private MosaicRenderer.Frame? _frame;
    private byte[]? _pixels;
    private WriteableBitmap? _bitmap;
    private double _bitmapScale;
    private WashField? _washField;
    private WriteableBitmap? _washBitmap;
    private (double Width, double Height) _washSize;
    private WashPalette _palette = new(Random.Shared.Next());

    private long _origin = MotionClock.Now;
    private long? _entryStart;
    private double[] _starts = [];
    private double _entryEnd;
    private bool _entering;
    private double _lastWash = double.NegativeInfinity;

    private double _nextSwap = BassoonNowPlaying.SwapEverySeconds;
    private Swap? _swap;

    private Action? _stopTicker;
    private int _version;
    private bool _disposed;

    /// <summary>The on-screen tiles of the latest entry and when each starts, in ms after t₀.</summary>
    public static IReadOnlyList<(int Column, int Row, int Span, double StartMs)> LastSchedule { get; private set; } = [];

    /// <summary>Called with a new version number whenever <see cref="Mosaic"/> or <see cref="Wash"/> changes.</summary>
    public Action<int>? Changed { get; set; }

    /// <summary>Albums a swap can bring in.</summary>
    public IReadOnlyList<Album> Albums { get; set; } = [];

    /// <summary>The covers: a colour frame under --fixture, otherwise the shade over <see cref="Wash"/>.</summary>
    public PlacedBrush? Mosaic { get; private set; }

    /// <summary>The live wash texture, or null under --fixture.</summary>
    public PlacedBrush? Wash { get; private set; }

    /// <summary>Sets what to draw. A new layout or size decodes the covers again while the old frame stays up.</summary>
    public void Prepare(MosaicLayout layout, bool fixture, double width, double height, double scale)
    {
        if (!ReferenceEquals(layout, _layout))
        {
            _tiles = [.. layout.Tiles];
        }

        _layout = layout;
        _fixture = fixture;
        _width = width;
        _height = height;
        _scale = scale;
        _swap = null;
        _preparing?.Cancel();
        _preparing?.Dispose();
        _preparing = null;

        if (width <= 0 || height <= 0 || _tiles.Length == 0)
        {
            _scene = null;
            _frame = null;
            Mosaic = null;
            Wash = null;
            _bitmap = null;
            _washField = null;
            Changed?.Invoke(++_version);
            return;
        }

        var settle = _scene is not null;
        if (_scene is null)
        {
            // Nothing is up yet: draw the plate and the wash at once, before the covers land.
            _scene = MosaicRenderer.Empty(width, height, scale);
            _frame = new MosaicRenderer.Frame(0);
            EnsureTargets();
            Draw();
        }

        var cancel = new CancellationTokenSource();
        _preparing = cancel;
        _ = PrepareAsync([.. _tiles], width, height, scale, settle, cancel.Token);
    }

    /// <summary>Starts the entry at <paramref name="start"/> (a <see cref="MotionClock.Now"/> reading), or shows the end state for null.</summary>
    public void StartEntry(long? start)
    {
        _entryStart = start;
        _swap = null;
        if (start is not { } from)
        {
            _entering = false;
            _origin = MotionClock.Now;
            _nextSwap = BassoonNowPlaying.SwapEverySeconds;
            Draw();
            return;
        }

        _origin = from;
        _palette = new WashPalette(_fixture ? BassoonNowPlaying.FixtureSeed : Random.Shared.Next());
        var random = _fixture ? new Random(BassoonNowPlaying.FixtureSeed) : Random.Shared;
        _starts = new double[_tiles.Length];
        for (var i = 0; i < _starts.Length; i++)
        {
            _starts[i] = BassoonNowPlaying.TileStartEarliest
                + random.NextDouble() * (BassoonNowPlaying.TileStartLatest - BassoonNowPlaying.TileStartEarliest);
        }

        var tilesIn = (_starts.Length > 0 ? _starts.Max() : 0) + BassoonNowPlaying.TileEntrySeconds;
        _entryEnd = Math.Max(tilesIn, Math.Max(BassoonNowPlaying.EntryTintTo, BassoonNowPlaying.PlateInTo));
        _entering = true;
        _nextSwap = BassoonNowPlaying.EntrySeconds + BassoonNowPlaying.SwapEverySeconds;
        PublishSchedule();
        Draw();
    }

    /// <summary>
    /// Runs the clock-driven redraws while the page shows, and stops them while it's hidden. A
    /// still mosaic (reduced motion) is drawn once, settled, and never swaps a cover or moves
    /// its wash.
    /// </summary>
    public void SetActive(bool active, bool still)
    {
        _stopTicker?.Invoke();
        _stopTicker = null;
        if (!active || _disposed)
        {
            return;
        }

        if (still)
        {
            // Settle anything caught halfway, so no tile freezes half faded.
            _entering = false;
            _swap = null;
        }
        else
        {
            _stopTicker = Ticker.Start(BassoonNowPlaying.FrameInterval, Tick);
        }

        Draw();
    }

    public void Dispose()
    {
        _disposed = true;
        _stopTicker?.Invoke();
        _stopTicker = null;
        _preparing?.Cancel();
        _preparing?.Dispose();
        _preparing = null;
    }

    private async Task PrepareAsync(MosaicTile[] tiles, double width, double height, double scale, bool settle, CancellationToken cancel)
    {
        using var gate = FidelityGate.Begin();
        try
        {
            if (settle)
            {
                await Task.Delay(s_resizeSettle, cancel);
            }

            var scene = await MosaicRenderer.PrepareAsync(tiles, width, height, scale, cancel);

            // Back on the UI thread, where the bitmaps live.
            if (scene is null || cancel.IsCancellationRequested || _disposed)
            {
                return;
            }

            _scene = scene;
            _frame = new MosaicRenderer.Frame(scene.Tiles.Length);
            PublishSchedule();
            EnsureTargets();
            Draw();
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void Tick()
    {
        if (_scene is null || _frame is null || _disposed)
        {
            return;
        }

        var t = MotionClock.SecondsSince(_origin);
        if (_entering)
        {
            Draw();
            if (t >= _entryEnd)
            {
                _entering = false;
            }

            return;
        }

        if (_fixture)
        {
            return;
        }

        if (_swap is null && t >= _nextSwap)
        {
            StartSwap(t);
        }

        if (_swap is { } swap)
        {
            StepSwap(swap, t);
            var tile = _scene.Tiles[swap.Tile];
            var reach = BassoonNowPlaying.TileBacking * _scene.Scale;
            _frame.Opacity[swap.Tile] = swap.Opacity;
            MosaicRenderer.DrawShade(
                _scene, _frame, _pixels!, (int)Math.Floor(tile.Y0 - reach), (int)Math.Ceiling(tile.Y1 + reach));
            Bitmaps.Update(_bitmap!, _pixels!);
        }

        if (MotionClock.IsStepped || _swap is not null || t - _lastWash >= WashIdleSeconds)
        {
            DrawWash(t, (1, 1, 1));
        }
    }

    /// <summary>Draws the whole frame for the clock's current time.</summary>
    private void Draw()
    {
        if (_scene is not { } scene || _frame is not { } frame || _pixels is null || _bitmap is null)
        {
            return;
        }

        var t = MotionClock.SecondsSince(_origin);
        var tint = ApplyEntry(scene, frame, t);
        if (_swap is { } swap)
        {
            frame.Opacity[swap.Tile] = swap.Opacity;
        }

        if (_fixture)
        {
            frame.TintRed = (float)tint.R;
            frame.TintGreen = (float)tint.G;
            frame.TintBlue = (float)tint.B;
            MosaicRenderer.DrawColour(scene, frame, _pixels, 0, scene.PixelHeight);
        }
        else
        {
            MosaicRenderer.DrawShade(scene, frame, _pixels, 0, scene.PixelHeight);
            DrawWash(t, tint);
        }

        Bitmaps.Update(_bitmap, _pixels);
    }

    /// <summary>Sets each tile's opacity and size, and the plate, for entry time <paramref name="t"/>; returns the wash tint.</summary>
    private (double R, double G, double B) ApplyEntry(MosaicRenderer.Scene scene, MosaicRenderer.Frame frame, double t)
    {
        frame.Reset();
        if (!_entering || t >= _entryEnd)
        {
            return (1, 1, 1);
        }

        frame.Plate = (float)BassoonNowPlaying.PlateIn(t);
        for (var j = 0; j < scene.Tiles.Length; j++)
        {
            var index = scene.Tiles[j].Index;
            var start = index < _starts.Length ? _starts[index] : double.NegativeInfinity;
            var p = Math.Clamp((t - start) / BassoonNowPlaying.TileEntrySeconds, 0, 1);
            var u = 1 - (1 - p) * (1 - p);
            frame.Opacity[j] = (float)u;
            frame.Backing[j] = (float)u;
            frame.Size[j] = p >= 1
                ? 1f
                : (float)(BassoonNowPlaying.TileStartScale + (1 - BassoonNowPlaying.TileStartScale) * u);
        }

        var f = Math.Clamp(
            (t - BassoonNowPlaying.EntryTintFrom) / (BassoonNowPlaying.EntryTintTo - BassoonNowPlaying.EntryTintFrom), 0, 1);
        if (f >= 1)
        {
            return (1, 1, 1);
        }

        var tint = BassoonNowPlaying.EntryTint;
        return (tint.R + (1 - tint.R) * f, tint.G + (1 - tint.G) * f, tint.B + (1 - tint.B) * f);
    }

    private void DrawWash(double t, (double R, double G, double B) tint)
    {
        if (_washField is null || _washBitmap is null)
        {
            return;
        }

        _washField.Draw(t, tint, _palette);
        Bitmaps.Update(_washBitmap, _washField.Pixels);
        _lastWash = t;
    }

    /// <summary>Makes the bitmaps and brushes match the scene, and tells the component when they change.</summary>
    private void EnsureTargets()
    {
        var scene = _scene!;
        var changed = false;
        if (_bitmap is null || _bitmap.PixelWidth != scene.PixelWidth || _bitmap.PixelHeight != scene.PixelHeight
            || _bitmapScale != scene.Scale)
        {
            _pixels = new byte[scene.PixelWidth * scene.PixelHeight * 4];
            _bitmap = new WriteableBitmap(scene.PixelWidth, scene.PixelHeight);
            _bitmapScale = scene.Scale;
            Mosaic = new PlacedBrush(
                new ImageBrush { ImageSource = _bitmap, Stretch = Stretch.Fill },
                0,
                0,
                scene.PixelWidth / scene.Scale,
                scene.PixelHeight / scene.Scale);
            changed = true;
        }

        if (_fixture)
        {
            if (Wash is not null)
            {
                _washField = null;
                _washBitmap = null;
                Wash = null;
                changed = true;
            }
        }
        else if (_washField is null || _washSize != (_width, _height))
        {
            _washField = new WashField(_width, _height);
            _washBitmap = new WriteableBitmap(_washField.Columns, _washField.Rows);
            _washSize = (_width, _height);
            Wash = new PlacedBrush(
                new ImageBrush { ImageSource = _washBitmap, Stretch = Stretch.Fill },
                WashField.Offset,
                WashField.Offset,
                _washField.Width,
                _washField.Height);
            changed = true;
        }

        if (changed)
        {
            Changed?.Invoke(++_version);
        }
    }

    private void PublishSchedule()
    {
        if (_scene is not { } scene || _entryStart is null)
        {
            return;
        }

        LastSchedule = [.. scene.Tiles
            .Where(tile => tile.Shows(scene.PixelWidth, scene.PixelHeight))
            .Select(tile => (
                tile.Tile.Column,
                tile.Tile.Row,
                tile.Tile.Span,
                (tile.Index < _starts.Length ? _starts[tile.Index] : 0) * 1000))];
    }

    // ── Tile swaps ───────────────────────────────────────────────────────────────────────────
    // Live only. Every few seconds one on-screen tile fades to black, takes an album that
    // isn't showing, and fades back in. A resize ends a swap in flight; one that has already
    // taken its new album keeps it, because the album is written into the tile list.

    private sealed class Swap
    {
        public required int Tile { get; init; }

        public required Album Album { get; init; }

        public required double Start { get; init; }

        public float[]? Grey { get; set; }

        public bool Decoded { get; set; }

        public double? InStart { get; set; }

        public float Opacity { get; set; } = 1;
    }

    private void StartSwap(double t)
    {
        var scene = _scene!;
        _nextSwap = t + BassoonNowPlaying.SwapEverySeconds;
        var shown = new List<int>();
        for (var j = 0; j < scene.Tiles.Length; j++)
        {
            if (scene.Tiles[j].Shows(scene.PixelWidth, scene.PixelHeight))
            {
                shown.Add(j);
            }
        }

        var onScreen = shown.Select(j => scene.Tiles[j].Tile.Album).ToHashSet();
        var candidates = Albums.Where(album => album.CoverPath is not null && !onScreen.Contains(album)).ToList();
        if (shown.Count == 0 || candidates.Count == 0)
        {
            return;
        }

        var random = Random.Shared;
        var large = shown.Where(j => scene.Tiles[j].Tile.Span > 1).ToList();
        var small = shown.Where(j => scene.Tiles[j].Tile.Span == 1).ToList();
        var pool = large.Count > 0 && (small.Count == 0 || random.NextDouble() < BassoonNowPlaying.SwapLargeShare)
            ? large
            : small;
        var swap = new Swap
        {
            Tile = pool[random.Next(pool.Count)],
            Album = candidates[random.Next(candidates.Count)],
            Start = t,
        };
        _swap = swap;
        _ = DecodeSwapAsync(swap, scene.Tiles[swap.Tile].Size);
    }

    private static async Task DecodeSwapAsync(Swap swap, int size)
    {
        swap.Grey = await MosaicRenderer.DecodeGreyAsync(swap.Album.CoverPath!, size);
        swap.Decoded = true;
    }

    private void StepSwap(Swap swap, double t)
    {
        var into = t - swap.Start;
        if (swap.InStart is null)
        {
            if (into < BassoonNowPlaying.SwapOutSeconds)
            {
                swap.Opacity = (float)(1 - into / BassoonNowPlaying.SwapOutSeconds);
                return;
            }

            // Black until the new cover is decoded. One that fails to decode fades the old one back.
            swap.Opacity = 0;
            if (!swap.Decoded)
            {
                return;
            }

            if (swap.Grey is { } grey)
            {
                var tile = _scene!.Tiles[swap.Tile];
                tile.Grey = grey;
                tile.Tile = tile.Tile with { Album = swap.Album };
                if (tile.Index < _tiles.Length)
                {
                    _tiles[tile.Index] = tile.Tile;
                }
            }

            swap.InStart = into;
        }

        var p = (into - swap.InStart.Value) / BassoonNowPlaying.SwapInSeconds;
        if (p >= 1)
        {
            swap.Opacity = 1;
            _swap = null;
            return;
        }

        swap.Opacity = (float)Math.Max(0, p);
    }
}
