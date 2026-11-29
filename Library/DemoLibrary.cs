using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zune;

/// <summary>
/// The fictional library that ships with the sample. The art is bundled; the audio is
/// optional and comes from scripts/fetch-demo-audio.ps1.
/// </summary>
internal static class DemoLibrary
{
    /// <summary>The artist and album that play by default.</summary>
    public const string DefaultAlbumId = "sunset-grid";

    public const int DefaultTrackNumber = 2;

    public static string Root { get; } = Path.Combine(AppContext.BaseDirectory, "Assets", "DemoLibrary");

    /// <summary>Where the fetch script saves the demo audio by default.</summary>
    public static string AudioFolder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ReactorZune", "DemoAudio");

    public static MusicLibrary Load()
    {
        using var stream = File.OpenRead(Path.Combine(Root, "manifest.json"));
        var manifest = JsonSerializer.Deserialize(stream, DemoManifestContext.Default.DemoManifest)
            ?? throw new InvalidDataException("The demo library manifest is empty.");
        return Build(manifest);
    }

    public static Track? DefaultTrack(MusicLibrary library)
        => library.FindTrack(TrackId(DefaultAlbumId, DefaultTrackNumber));

    private static string TrackId(string albumId, int number) => $"{albumId}/{number}";

    private static MusicLibrary Build(DemoManifest manifest)
    {
        var artists = new List<Artist>(manifest.Artists.Count);
        foreach (var source in manifest.Artists)
        {
            var artist = new Artist(source.Id, source.Name, source.Genre, AssetPath(source.Image));
            foreach (var albumSource in source.Albums)
            {
                // The albums pane lists the newest addition first, so every album carries an
                // explicit date rather than inheriting one from its place in the file.
                var dateAdded = albumSource.DateAdded
                    ?? throw new InvalidDataException($"Demo album '{albumSource.Id}' has no dateAdded.");
                var coverless = FidelityOptions.Current.NoArt?.Contains(albumSource.Id, StringComparer.OrdinalIgnoreCase) == true;
                var album = new Album(
                    albumSource.Id,
                    albumSource.Title,
                    albumSource.Year > 0 ? albumSource.Year : null,
                    artist,
                    coverless ? null : AssetPath(albumSource.Cover),
                    dateAdded);
                foreach (var track in albumSource.Tracks)
                {
                    album.Add(new Track(
                        TrackId(album.Id, track.Number),
                        album,
                        track.Number,
                        track.Title,
                        TimeSpan.FromSeconds(track.Duration),
                        string.IsNullOrEmpty(track.Audio) ? null : Path.Combine(AudioFolder, track.Audio)));
                }

                artist.Add(album);
            }

            artists.Add(artist);
        }

        return new MusicLibrary(artists, MusicLibrarySource.Demo);
    }

    private static string? AssetPath(string? relative)
    {
        if (string.IsNullOrEmpty(relative))
        {
            return null;
        }

        var path = Path.Combine(Root, relative.Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(path) ? path : null;
    }
}

internal sealed class DemoManifest
{
    public int Version { get; init; }

    public List<DemoArtist> Artists { get; init; } = [];
}

internal sealed class DemoArtist
{
    public string Id { get; init; } = "";

    public string Name { get; init; } = "";

    public string Genre { get; init; } = "";

    public string? Image { get; init; }

    public List<DemoAlbum> Albums { get; init; } = [];
}

internal sealed class DemoAlbum
{
    public string Id { get; init; } = "";

    public string Title { get; init; } = "";

    public int Year { get; init; }

    /// <summary>When the album joined the collection; the albums pane sorts newest first.</summary>
    public DateTimeOffset? DateAdded { get; init; }

    public string? Cover { get; init; }

    public List<DemoTrack> Tracks { get; init; } = [];
}

internal sealed class DemoTrack
{
    public int Number { get; init; }

    public string Title { get; init; } = "";

    /// <summary>Length in seconds.</summary>
    public int Duration { get; init; }

    public string? Audio { get; init; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(DemoManifest))]
internal sealed partial class DemoManifestContext : JsonSerializerContext;
