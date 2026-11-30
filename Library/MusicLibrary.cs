namespace Bassoon;

/// <summary>
/// A read-only snapshot of a music collection. It is built once, off the UI thread, and
/// never changes; a rescan builds a new snapshot.
/// </summary>
internal sealed class MusicLibrary
{
    private readonly Dictionary<string, Artist> _artistsById;
    private readonly Dictionary<string, Album> _albumsById;
    private readonly Dictionary<string, Track> _tracksById;

    public MusicLibrary(IReadOnlyList<Artist> artists, MusicLibrarySource source)
    {
        Source = source;

        var albums = new List<Album>();
        var tracks = new List<Track>();
        foreach (var artist in artists)
        {
            foreach (var album in artist.Albums)
            {
                album.Seal();
                albums.Add(album);
                tracks.AddRange(album.Tracks);
            }

            artist.Seal();
        }

        var sortedArtists = artists.ToList();
        sortedArtists.Sort(static (a, b) => CompareTitles(a.Name, b.Name));
        Artists = sortedArtists;

        // The order albums joined the collection, newest first.
        albums.Sort(static (a, b) => b.DateAdded.CompareTo(a.DateAdded));
        AlbumsByDateAdded = albums;

        tracks.Sort(Track.ByTitle);
        Tracks = tracks;

        _artistsById = artists.ToDictionary(a => a.Id, StringComparer.Ordinal);
        _albumsById = albums.ToDictionary(a => a.Id, StringComparer.Ordinal);
        _tracksById = tracks.ToDictionary(t => t.Id, StringComparer.Ordinal);
        PlayableTrackCount = tracks.Count(t => t.HasAudio);
    }

    public static MusicLibrary Empty { get; } = new([], MusicLibrarySource.None);

    public MusicLibrarySource Source { get; }

    public bool IsDemo => Source == MusicLibrarySource.Demo;

    /// <summary>Artists A-Z, numerals first.</summary>
    public IReadOnlyList<Artist> Artists { get; }

    public IReadOnlyList<Album> AlbumsByDateAdded { get; }

    /// <summary>Every track, A-Z by title.</summary>
    public IReadOnlyList<Track> Tracks { get; }

    /// <summary>Tracks whose audio file was on disk when the snapshot was built.</summary>
    public int PlayableTrackCount { get; }

    public Artist? FindArtist(string id) => _artistsById.GetValueOrDefault(id);

    public Album? FindAlbum(string id) => _albumsById.GetValueOrDefault(id);

    public Track? FindTrack(string id) => _tracksById.GetValueOrDefault(id);

    /// <summary>
    /// Title order for lists. Ordinal, ignoring case, so numerals sort before letters and the
    /// result never depends on the user's locale.
    /// </summary>
    public static int CompareTitles(string a, string b)
    {
        var order = StringComparer.OrdinalIgnoreCase.Compare(a, b);
        return order != 0 ? order : StringComparer.Ordinal.Compare(a, b);
    }
}

internal enum MusicLibrarySource
{
    None,

    /// <summary>The user's Music folder.</summary>
    MusicFolder,

    /// <summary>The fictional library that ships with the sample.</summary>
    Demo,
}

internal sealed class Artist(string id, string name, string genre, string? imagePath)
{
    private readonly List<Album> _albums = [];

    public string Id { get; } = id;

    public string Name { get; } = name;

    public string Genre { get; } = genre;

    /// <summary>Full path of a wide picture of the artist, or null when there is none.</summary>
    public string? ImagePath { get; } = imagePath;

    /// <summary>Albums by release year, newest first.</summary>
    public IReadOnlyList<Album> Albums => _albums;

    public int TrackCount { get; private set; }

    internal void Add(Album album) => _albums.Add(album);

    internal void Seal()
    {
        _albums.Sort(static (a, b) =>
        {
            var order = (b.Year ?? 0).CompareTo(a.Year ?? 0);
            return order != 0 ? order : MusicLibrary.CompareTitles(a.Title, b.Title);
        });
        TrackCount = _albums.Sum(a => a.Tracks.Count);
    }
}

internal sealed class Album(string id, string title, int? year, Artist artist, string? coverPath, DateTimeOffset dateAdded)
{
    private readonly List<Track> _tracks = [];

    public string Id { get; } = id;

    public string Title { get; } = title;

    public int? Year { get; } = year;

    public Artist Artist { get; } = artist;

    /// <summary>Full path of a square cover image, or null when there is none.</summary>
    public string? CoverPath { get; } = coverPath;

    public DateTimeOffset DateAdded { get; } = dateAdded;

    /// <summary>Tracks in disc order.</summary>
    public IReadOnlyList<Track> Tracks => _tracks;

    public TimeSpan Duration { get; private set; }

    internal void Add(Track track) => _tracks.Add(track);

    internal void Seal()
    {
        _tracks.Sort(static (a, b) =>
        {
            var order = a.Number.CompareTo(b.Number);
            return order != 0 ? order : MusicLibrary.CompareTitles(a.Title, b.Title);
        });
        Duration = TimeSpan.FromTicks(_tracks.Sum(t => t.Duration.Ticks));
    }
}

internal sealed class Track(string id, Album album, int number, string title, TimeSpan duration, string? audioPath, bool? hasAudio = null)
{
    public static readonly Comparison<Track> ByTitle = static (a, b) =>
    {
        var order = MusicLibrary.CompareTitles(a.Title, b.Title);
        return order != 0 ? order : StringComparer.Ordinal.Compare(a.Id, b.Id);
    };

    public string Id { get; } = id;

    public Album Album { get; } = album;

    public Artist Artist => Album.Artist;

    public int Number { get; } = number;

    public string Title { get; } = title;

    public TimeSpan Duration { get; } = duration;

    /// <summary>Full path of the audio file, or null when the library only describes it.</summary>
    public string? AudioPath { get; } = audioPath;

    /// <summary>
    /// Whether the audio file existed when the snapshot was built. A scan that has just listed
    /// the file says so up front, which saves a disk check per song.
    /// </summary>
    public bool HasAudio { get; } = hasAudio ?? (audioPath is not null && File.Exists(audioPath));
}
