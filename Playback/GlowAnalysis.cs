using System.Runtime.InteropServices;

namespace Bassoon;

/// <summary>
/// The bottom glow's levels for one song: the seven bar heights for every block of audio, in DIP
/// above the window's bottom edge. The glow looks them up by playback position, so a pinned
/// position always draws the same glow.
/// </summary>
internal sealed class GlowLevels
{
    private readonly float[] _heights;

    public GlowLevels(double blockSeconds, float[] heights)
    {
        BlockSeconds = blockSeconds;
        _heights = heights;
    }

    /// <summary>How long one block of audio lasts, in seconds.</summary>
    public double BlockSeconds { get; }

    public int Blocks => _heights.Length / BassoonMetrics.GlowBars;

    /// <summary>The height of <paramref name="bar"/> after <paramref name="block"/>. Outside the song the bars rest on the floor.</summary>
    public double Height(long block, int bar) =>
        block < 0 || block >= Blocks
            ? BassoonMetrics.GlowFloorHeight
            : _heights[(int)((block * BassoonMetrics.GlowBars) + bar)];
}

/// <summary>
/// Measures a song for the bottom glow. MediaPlayer offers no way to tap the samples it plays,
/// so each song is decoded once on a worker thread, ahead of the music, and its levels are kept
/// in a small cache.
/// </summary>
internal static partial class GlowAnalysis
{
    private const int CacheSize = 24;

    private static readonly Lock s_gate = new();
    private static readonly Dictionary<string, GlowLevels?> s_cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Queue<string> s_order = new();

    /// <summary>
    /// Finds a finished analysis. A song that couldn't be measured is cached too, with null
    /// levels, so it isn't decoded again.
    /// </summary>
    public static bool TryGet(string path, out GlowLevels? levels)
    {
        lock (s_gate)
        {
            return s_cache.TryGetValue(path, out levels);
        }
    }

    /// <summary>
    /// Measures a song, or returns its cached levels. Returns null when the song can't be
    /// decoded. A cancelled request throws and caches nothing.
    /// </summary>
    public static async Task<GlowLevels?> AnalyseAsync(string path, CancellationToken cancel)
    {
        if (TryGet(path, out var cached))
        {
            return cached;
        }

        GlowLevels? levels;
        try
        {
            levels = await Task.Run(() => AnalyseFileAsync(path, cancel), cancel).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException
            or ArgumentException or InvalidOperationException or NotSupportedException or COMException)
        {
            levels = null;
        }

        Store(path, levels);
        return levels;
    }

    private static void Store(string path, GlowLevels? levels)
    {
        lock (s_gate)
        {
            if (s_cache.TryAdd(path, levels))
            {
                s_order.Enqueue(path);
                while (s_order.Count > CacheSize)
                {
                    s_cache.Remove(s_order.Dequeue());
                }
            }
            else
            {
                s_cache[path] = levels;
            }
        }
    }
}
