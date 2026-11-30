using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bassoon;

/// <summary>
/// What the app remembers between runs: the volume, shuffle and repeat, the last queue with
/// its song and position, the albums played, the Quickplay pins, and whether Quickplay shows
/// its welcome block.
/// </summary>
/// <remarks>
/// Only a plain run reads and writes it (no switch, or only <c>--demo</c>, <c>--graphics</c> and
/// <c>--reduced-motion</c>). A run with a test switch starts from the defaults and leaves the
/// file alone, so a capture never depends on what was played before it.
/// </remarks>
internal sealed class SavedState
{
    public const int CurrentVersion = 1;

    /// <summary>The most albums the history keeps.</summary>
    public const int HistoryLimit = 50;

    private static readonly Lock WriteGate = new();
    private static readonly Lazy<SavedState> Loaded = new(() => (Enabled ? TryLoad() : null) ?? new SavedState());
    private static long _sequence;
    private static long _written;

    public static string FilePath { get; } = Path.Combine(LibraryIndex.Folder, "state.json");

    /// <summary>
    /// Whether this run remembers: true for a plain run, or one with only the switches a user
    /// might pass (<c>--demo</c>, <c>--graphics</c> and <c>--reduced-motion</c>).
    /// </summary>
    public static bool Enabled { get; } = FidelityOptions.Current with
    {
        UseDemo = false,
        Graphics = GraphicsMode.Auto,
        ReducedMotion = false,
    } == new FidelityOptions();

    /// <summary>What the last run left, read once; the defaults when there is nothing to trust or this run doesn't remember.</summary>
    public static SavedState Startup => Loaded.Value;

    public int Version { get; init; } = CurrentVersion;

    /// <summary>Volume, 0 to 100.</summary>
    public int Volume { get; init; } = 50;

    public bool Shuffle { get; init; }
    public bool Repeat { get; init; }

    /// <summary>The queue, as track ids. Empty when nothing was queued.</summary>
    public List<string> Queue { get; init; } = [];

    public int Index { get; init; } = -1;

    /// <summary>Where the song was, in seconds.</summary>
    public double Position { get; init; }

    /// <summary>Paused, Stopped or Ended. A song that was playing is remembered as paused.</summary>
    public PlaybackState State { get; init; } = PlaybackState.Paused;

    /// <summary>The albums played, as ids, the last played first.</summary>
    public List<string> History { get; init; } = [];

    /// <summary>What is pinned to Quickplay, the last pinned first. Missing from a file written before pins.</summary>
    public List<QuickplayPin>? Pins { get; init; }

    /// <summary>Whether Quickplay shows its welcome block. There is no switch for it in the app; edit the file.</summary>
    public bool Welcome { get; init; } = true;

    /// <summary>Numbers a save, on the thread that took it. A write never replaces one taken later.</summary>
    public static long NextSequence() => Interlocked.Increment(ref _sequence);

    /// <summary>
    /// Writes <paramref name="state"/> through a temporary file, so a crash never leaves half of
    /// one. Safe on any thread: a write taken before the last one written is dropped.
    /// </summary>
    public static void Write(SavedState state, long sequence)
    {
        lock (WriteGate)
        {
            if (sequence <= _written)
            {
                return;
            }

            _written = sequence;
            try
            {
                Directory.CreateDirectory(LibraryIndex.Folder);
                var temp = FilePath + ".tmp";
                using (var stream = File.Create(temp))
                {
                    JsonSerializer.Serialize(stream, state, SavedStateContext.Default.SavedState);
                }

                File.Move(temp, FilePath, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Forgetting is better than failing; the next save tries again.
            }
        }
    }

    private static SavedState? TryLoad()
    {
        try
        {
            using var stream = File.OpenRead(FilePath);
            var state = JsonSerializer.Deserialize(stream, SavedStateContext.Default.SavedState);
            return state is { Version: CurrentVersion, Queue: not null, History: not null } ? state : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    WriteIndented = true)]
[JsonSerializable(typeof(SavedState))]
internal sealed partial class SavedStateContext : JsonSerializerContext;