using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zune;

/// <summary>
/// What the last Music folder scan found, kept between runs so the next start shows the
/// collection at once and only reads the files that changed since.
/// </summary>
internal sealed class LibraryIndex
{
    public const int CurrentVersion = 1;

    /// <summary>Where the index and the cover cache live.</summary>
    public static string Folder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ReactorZune");

    public static string FilePath { get; } = Path.Combine(Folder, "library.json");

    public int Version { get; init; } = CurrentVersion;

    /// <summary>The folder that was scanned. An index of another folder is ignored.</summary>
    public string Root { get; init; } = "";

    public List<IndexedTrack> Tracks { get; init; } = [];

    public List<IndexedArt> Art { get; init; } = [];

    /// <summary>The saved index of <paramref name="root"/>, or null when there is none to trust.</summary>
    public static LibraryIndex? TryLoad(string root)
    {
        try
        {
            using var stream = File.OpenRead(FilePath);
            var index = JsonSerializer.Deserialize(stream, LibraryIndexContext.Default.LibraryIndex);
            return index is { Version: CurrentVersion } && string.Equals(index.Root, root, StringComparison.OrdinalIgnoreCase)
                ? index
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <summary>Saves the index through a temporary file, so a crash never leaves half of one.</summary>
    public void Save()
    {
        Directory.CreateDirectory(Folder);
        var temp = FilePath + ".tmp";
        using (var stream = File.Create(temp))
        {
            JsonSerializer.Serialize(stream, this, LibraryIndexContext.Default.LibraryIndex);
        }

        File.Move(temp, FilePath, overwrite: true);
    }

    public static void Delete()
    {
        try
        {
            File.Delete(FilePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A stale index names another folder or files that are gone; the next scan replaces it.
        }
    }
}

/// <summary>One song file and the tags read from it.</summary>
internal sealed class IndexedTrack
{
    public string Path { get; init; } = "";

    public long Size { get; init; }

    /// <summary>Last write time, in UTC ticks. A different size or time means the tags are read again.</summary>
    public long Modified { get; init; }

    /// <summary>When the scan first saw the file. The albums pane and Quickplay's new column sort by it.</summary>
    public DateTimeOffset Added { get; init; }

    public string Title { get; init; } = "";

    public string? Artist { get; init; }

    public string? AlbumArtist { get; init; }

    public string? Album { get; init; }

    public string? Genre { get; init; }

    public int Year { get; init; }

    public int Number { get; init; }

    public double Seconds { get; init; }
}

/// <summary>The cover cached for one album, or a remembered miss.</summary>
internal sealed class IndexedArt
{
    public string AlbumId { get; init; } = "";

    /// <summary>The file name in the cover cache, or null when the album has no art.</summary>
    public string? File { get; init; }

    /// <summary>
    /// The album's song count and newest song, and the folder image it came from. While these
    /// match, the cover (or its absence) is reused.
    /// </summary>
    public string Signature { get; init; } = "";
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(LibraryIndex))]
internal sealed partial class LibraryIndexContext : JsonSerializerContext;
