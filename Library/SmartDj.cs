namespace Bassoon;

/// <summary>
/// Builds a Smart DJ mix: a queue of songs from the collection that sound like an artist, an
/// album or a song. The seed plays first. The rest come from the same genre and era, widening to
/// the same genre, then to the same era, then to anything, until there are enough to choose from.
/// </summary>
/// <remarks>
/// The original analysed the songs themselves; genre and release year stand in for that here.
/// The mix avoids two songs in a row by the same artist where it can, and keeps the seed's artist
/// to about a third of it. When the collection has songs that can play, songs without audio are
/// left out. Captures shuffle the same way every run.
/// </remarks>
internal static class SmartDj
{
    /// <summary>The longest mix.</summary>
    public const int MaxTracks = 40;

    // Each widening step stops once this many songs are in the running.
    private const int MinPool = 10;

    // How many years either side of the seed's release still count as its era, with and without
    // the same genre.
    private const int CloseYears = 5;
    private const int NearYears = 3;

    /// <summary>A mix that starts with a song from <paramref name="artist"/>'s albums, newest first.</summary>
    public static IReadOnlyList<Track> Mix(MusicLibrary library, Artist artist) =>
        Mix(library, artist, artist.Albums.SelectMany(a => a.Tracks), artist.Albums.FirstOrDefault(a => a.Year is not null)?.Year);

    /// <summary>A mix that starts with <paramref name="album"/>.</summary>
    public static IReadOnlyList<Track> Mix(MusicLibrary library, Album album) =>
        Mix(library, album.Artist, album.Tracks, album.Year);

    /// <summary>A mix that starts with <paramref name="track"/>.</summary>
    public static IReadOnlyList<Track> Mix(MusicLibrary library, Track track) =>
        Mix(library, track.Artist, [track], track.Album.Year);

    private static IReadOnlyList<Track> Mix(MusicLibrary library, Artist artist, IEnumerable<Track> seed, int? year)
    {
        var playableOnly = library.PlayableTrackCount > 0;
        var first = seed.FirstOrDefault(t => t.HasAudio || !playableOnly);
        var candidates = library.Tracks
            .Where(t => (t.HasAudio || !playableOnly) && t != first)
            .ToList();

        var random = FidelityOptions.Current.UseFixture || FidelityOptions.Current.Capturing ? new Random(1) : Random.Shared;
        var pool = new List<Track>();
        var inPool = new HashSet<Track>();
        void Widen(Func<Track, bool> match)
        {
            if (pool.Count >= MinPool)
            {
                return;
            }

            var step = candidates.Where(t => !inPool.Contains(t) && match(t)).ToArray();
            random.Shuffle(step);
            foreach (var track in step)
            {
                inPool.Add(track);
                pool.Add(track);
            }
        }

        var genre = artist.Genre;
        bool SameGenre(Track t) => genre.Length > 0 && string.Equals(t.Artist.Genre, genre, StringComparison.OrdinalIgnoreCase);
        bool Within(Track t, int years) => year is { } y && t.Album.Year is { } other && Math.Abs(other - y) <= years;

        Widen(t => SameGenre(t) && Within(t, CloseYears));
        Widen(SameGenre);
        Widen(t => Within(t, NearYears));
        Widen(static _ => true);

        var mix = new List<Track>();
        if (first is not null)
        {
            mix.Add(first);
        }

        // The seed's artist gets about a third of the mix, or more when nobody else is left.
        var target = Math.Min(MaxTracks, mix.Count + pool.Count);
        var others = pool.Count(t => t.Artist.Id != artist.Id);
        var cap = Math.Max((target + 2) / 3, target - others);
        var fromArtist = mix.Count(t => t.Artist.Id == artist.Id);
        bool Allowed(Track t) => t.Artist.Id != artist.Id || fromArtist < cap;

        while (mix.Count < target)
        {
            var previous = mix.Count > 0 ? mix[^1].Artist.Id : null;
            var next = pool.FindIndex(t => t.Artist.Id != previous && Allowed(t));
            if (next < 0)
            {
                next = pool.FindIndex(Allowed);
            }

            if (next < 0)
            {
                break;
            }

            var track = pool[next];
            pool.RemoveAt(next);
            mix.Add(track);
            if (track.Artist.Id == artist.Id)
            {
                fromArtist++;
            }
        }

        return mix;
    }
}
