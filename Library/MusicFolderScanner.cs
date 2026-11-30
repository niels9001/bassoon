using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using Windows.Storage;
using FileAttributes = System.IO.FileAttributes;

namespace Bassoon;

/// <summary>
/// Builds the library from the user's Music folder. The last scan's index shows at once; then
/// the folder is listed, only new or changed files have their tags read, and the library is
/// published again every half second while that runs, so a large first scan fills in as it goes.
/// </summary>
internal static class MusicFolderScanner
{
    private const int TagReaders = 4;
    private const int ArtReaders = 2;
    private const string UnknownArtist = "Unknown Artist";
    private const string UnknownAlbum = "Unknown Album";

    /// <summary>
    /// Files OneDrive keeps only in the cloud (recall on data access, recall on open). Reading
    /// one downloads it, so the scan leaves them out rather than pull a cloud library down.
    /// </summary>
    private const FileAttributes CloudOnly = (FileAttributes)0x00400000 | (FileAttributes)0x00040000;

    private static readonly TimeSpan PublishInterval = TimeSpan.FromMilliseconds(500);

    private static readonly HashSet<string> AudioExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".m4a", ".aac", ".wma", ".flac", ".wav", ".ogg", ".opus",
    };

    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png" };

    /// <summary>Folder images that hold an album's cover, best first.</summary>
    private static readonly string[] CoverNames = ["folder", "cover", "front", "albumart"];

    /// <summary>The user's Music folder, which a normal run scans.</summary>
    public static string Root { get; } = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);

    /// <summary>
    /// Scans <paramref name="root"/>, calling <paramref name="publish"/> with each new version of
    /// the library. The result tells the caller whether to show the demo library instead.
    /// </summary>
    /// <param name="showIndex">
    /// Publish the saved index before listing the folder. A rescan of a library that is already
    /// on screen skips it, and publishes nothing at all when the folder hasn't changed.
    /// </param>
    public static async Task<ScanResult> ScanAsync(string root, Action<MusicLibrary> publish, bool showIndex, CancellationToken cancel)
    {
        if (string.IsNullOrEmpty(root))
        {
            return ScanResult.Unavailable;
        }

        var index = LibraryIndex.TryLoad(root);
        var covers = new ConcurrentDictionary<string, IndexedArt>(StringComparer.Ordinal);
        foreach (var saved in index?.Art ?? [])
        {
            if (saved.File is null || File.Exists(ArtCache.PathOf(saved.File)))
            {
                covers.TryAdd(saved.AlbumId, saved);
            }
        }

        var shown = false;
        if (showIndex && index is { Tracks.Count: > 0 })
        {
            publish(Build(index.Tracks, covers));
            shown = true;
        }

        var listing = List(root, cancel);
        if (listing is null)
        {
            // The folder can't be read right now, or is gone for a while (a network or removable
            // drive). Keep the index and its covers for when it is back.
            return shown ? ScanResult.Found : ScanResult.Unavailable;
        }

        if (listing.Songs.Count == 0)
        {
            Forget();
            return ScanResult.Empty;
        }

        // Songs the index already knows stay listed while the changed ones are read again. Paths
        // compare exactly, as track ids do, so case-sensitive folders can't produce a duplicate.
        var known = new Dictionary<string, IndexedTrack>(StringComparer.Ordinal);
        foreach (var track in index?.Tracks ?? [])
        {
            known.TryAdd(track.Path, track);
        }

        var songs = listing.Songs;
        var tracks = new IndexedTrack?[songs.Count];
        var stale = new List<int>();
        for (var i = 0; i < songs.Count; i++)
        {
            var file = songs[i];
            if (known.TryGetValue(file.FullName, out var old))
            {
                tracks[i] = old;
                if (old.Size == file.Length && old.Modified == file.LastWriteTimeUtc.Ticks)
                {
                    continue;
                }
            }

            stale.Add(i);
        }

        var changed = stale.Count > 0 || songs.Count != (index?.Tracks.Count ?? 0);
        if (stale.Count > 0)
        {
            var progress = new Progress();
            var work = Parallel.ForEachAsync(
                stale,
                new ParallelOptions { MaxDegreeOfParallelism = TagReaders, CancellationToken = cancel },
                async (i, token) =>
                {
                    var file = songs[i];
                    tracks[i] = await ReadAsync(file, tracks[i]?.Added ?? FirstSeen(file), token).ConfigureAwait(false);
                    Interlocked.Increment(ref progress.Done);
                });
            await PublishWhileAsync(work, progress, () => Build(tracks.OfType<IndexedTrack>(), covers), publish, cancel)
                .ConfigureAwait(false);
        }

        var final = tracks.OfType<IndexedTrack>().ToList();
        var albums = GroupByAlbum(final);
        var jobs = new List<ArtJob>();
        foreach (var (albumId, albumTracks) in albums)
        {
            var image = FolderImage(albumTracks, listing.Covers);
            var signature = string.Create(
                CultureInfo.InvariantCulture,
                $"{albumTracks.Count}:{albumTracks.Max(t => t.Modified)}:{image?.FullName}:{image?.LastWriteTimeUtc.Ticks}");
            if (!covers.TryGetValue(albumId, out var old) || old.Signature != signature)
            {
                jobs.Add(new ArtJob(albumId, signature, image?.FullName, albumTracks[0].Path));
            }
        }

        if (jobs.Count > 0)
        {
            changed = true;
            var progress = new Progress();
            var work = Parallel.ForEachAsync(
                jobs,
                new ParallelOptions { MaxDegreeOfParallelism = ArtReaders, CancellationToken = cancel },
                async (job, token) =>
                {
                    var name = $"{job.AlbumId}-{Hash(job.Signature)}.jpg";
                    var made = await ArtCache.CreateAsync(name, job.Image, job.TrackPath, token).ConfigureAwait(false);
                    covers[job.AlbumId] = new IndexedArt { AlbumId = job.AlbumId, File = made ? name : null, Signature = job.Signature };
                    Interlocked.Increment(ref progress.Done);
                });
            await PublishWhileAsync(work, progress, () => Build(final, covers), publish, cancel).ConfigureAwait(false);
        }

        if (!changed)
        {
            return ScanResult.Found;
        }

        cancel.ThrowIfCancellationRequested();
        publish(Build(final, covers));

        var art = albums.Keys.Select(id => covers.GetValueOrDefault(id)).OfType<IndexedArt>().ToList();
        try
        {
            new LibraryIndex { Root = root, Tracks = final, Art = art }.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The library is on screen; without a saved index the next start reads the tags again.
        }

        ArtCache.Prune(art.Select(a => a.File).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase));
        return ScanResult.Found;
    }

    /// <summary>Lists the songs, and each folder's best cover image, under <paramref name="root"/>.</summary>
    private static Listing? List(string root, CancellationToken cancel)
    {
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            MaxRecursionDepth = 16,
            AttributesToSkip = FileAttributes.Offline | CloudOnly,
        };

        var songs = new List<FileInfo>();
        var covers = new Dictionary<string, (int Rank, FileInfo File)>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var file in new DirectoryInfo(root).EnumerateFiles("*", options))
            {
                cancel.ThrowIfCancellationRequested();
                var extension = file.Extension;
                if (AudioExtensions.Contains(extension))
                {
                    // Hidden songs and the "._" companions macOS leaves on shared drives aren't music.
                    if ((file.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0 && !file.Name.StartsWith("._", StringComparison.Ordinal))
                    {
                        songs.Add(file);
                    }

                    continue;
                }

                // Cover images may be hidden: some players save folder.jpg that way.
                if (ImageExtensions.Contains(extension) && file.DirectoryName is { } directory)
                {
                    var rank = Array.FindIndex(CoverNames, name => string.Equals(name, Path.GetFileNameWithoutExtension(file.Name), StringComparison.OrdinalIgnoreCase));
                    if (rank >= 0 && (!covers.TryGetValue(directory, out var best) || rank < best.Rank))
                    {
                        covers[directory] = (rank, file);
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            return null;
        }

        songs.Sort(static (a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.FullName, b.FullName));
        return new Listing(songs, covers.ToDictionary(p => p.Key, p => p.Value.File, StringComparer.OrdinalIgnoreCase));
    }

    private static async Task<IndexedTrack> ReadAsync(FileInfo file, DateTimeOffset added, CancellationToken cancel)
    {
        var title = Path.GetFileNameWithoutExtension(file.Name);
        string? artist = null, albumArtist = null, album = null, genre = null;
        int year = 0, number = 0;
        double seconds = 0;
        try
        {
            var storage = await StorageFile.GetFileFromPathAsync(file.FullName).AsTask(cancel).ConfigureAwait(false);
            var tags = await storage.Properties.GetMusicPropertiesAsync().AsTask(cancel).ConfigureAwait(false);
            title = Clean(tags.Title) ?? title;
            artist = Clean(tags.Artist);
            albumArtist = Clean(tags.AlbumArtist);
            album = Clean(tags.Album);
            genre = tags.Genre.Select(Clean).FirstOrDefault(g => g is not null);
            year = (int)Math.Min(tags.Year, 9999u);
            number = (int)Math.Min(tags.TrackNumber, 9999u);
            seconds = tags.Duration.TotalSeconds;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or COMException)
        {
            // Tags that can't be read leave the song listed under its file name.
        }

        return new IndexedTrack
        {
            Path = file.FullName,
            Size = file.Length,
            Modified = file.LastWriteTimeUtc.Ticks,
            Added = added,
            Title = title,
            Artist = artist,
            AlbumArtist = albumArtist,
            Album = album,
            Genre = genre,
            Year = year,
            Number = number,
            Seconds = seconds,
        };
    }

    /// <summary>
    /// Publishes the library each interval while <paramref name="work"/> runs, whenever it has
    /// made progress since the last time.
    /// </summary>
    private static async Task PublishWhileAsync(Task work, Progress progress, Func<MusicLibrary> build, Action<MusicLibrary> publish, CancellationToken cancel)
    {
        var published = 0;
        while (await Task.WhenAny(work, Task.Delay(PublishInterval, CancellationToken.None)).ConfigureAwait(false) != work)
        {
            cancel.ThrowIfCancellationRequested();
            var done = Volatile.Read(ref progress.Done);
            if (done != published)
            {
                published = done;
                publish(build());
            }
        }

        await work.ConfigureAwait(false);
    }

    private static MusicLibrary Build(IEnumerable<IndexedTrack> tracks, IReadOnlyDictionary<string, IndexedArt> covers)
    {
        var byArtist = new Dictionary<string, Dictionary<string, List<IndexedTrack>>>(StringComparer.Ordinal);
        foreach (var track in tracks)
        {
            var artistKey = Normalize(ArtistName(track));
            if (!byArtist.TryGetValue(artistKey, out var albums))
            {
                byArtist[artistKey] = albums = new Dictionary<string, List<IndexedTrack>>(StringComparer.Ordinal);
            }

            var albumId = AlbumId(artistKey, track);
            if (!albums.TryGetValue(albumId, out var list))
            {
                albums[albumId] = list = [];
            }

            list.Add(track);
        }

        var artists = new List<Artist>(byArtist.Count);
        foreach (var (artistKey, albums) in byArtist)
        {
            var first = albums.Values.First()[0];
            var artist = new Artist(artistKey, ArtistName(first), CommonGenre(albums.Values), imagePath: null);
            foreach (var (albumId, albumTracks) in albums)
            {
                var year = albumTracks.Max(t => t.Year);
                var cover = covers.TryGetValue(albumId, out var art) && art.File is { } file ? ArtCache.PathOf(file) : null;
                var album = new Album(
                    albumId,
                    albumTracks[0].Album ?? UnknownAlbum,
                    year > 0 ? year : null,
                    artist,
                    cover,
                    albumTracks.Max(t => t.Added));
                foreach (var track in albumTracks)
                {
                    album.Add(new Track(
                        track.Path, album, track.Number, track.Title, TimeSpan.FromSeconds(track.Seconds), track.Path, hasAudio: true));
                }

                artist.Add(album);
            }

            artists.Add(artist);
        }

        return new MusicLibrary(artists, MusicLibrarySource.MusicFolder);
    }

    private static Dictionary<string, List<IndexedTrack>> GroupByAlbum(IEnumerable<IndexedTrack> tracks)
    {
        var albums = new Dictionary<string, List<IndexedTrack>>(StringComparer.Ordinal);
        foreach (var track in tracks)
        {
            var id = AlbumId(Normalize(ArtistName(track)), track);
            if (!albums.TryGetValue(id, out var list))
            {
                albums[id] = list = [];
            }

            list.Add(track);
        }

        return albums;
    }

    /// <summary>The first cover image found in the folders the album's songs sit in.</summary>
    private static FileInfo? FolderImage(List<IndexedTrack> tracks, Dictionary<string, FileInfo> covers)
    {
        foreach (var track in tracks)
        {
            if (Path.GetDirectoryName(track.Path) is { } directory && covers.TryGetValue(directory, out var image))
            {
                return image;
            }
        }

        return null;
    }

    /// <summary>The album artist when the tags name one, so a compilation stays one album.</summary>
    private static string ArtistName(IndexedTrack track) => track.AlbumArtist ?? track.Artist ?? UnknownArtist;

    /// <summary>A stable id for the album, the same on every scan, made from its artist and title.</summary>
    private static string AlbumId(string artistKey, IndexedTrack track)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(artistKey + "\n" + Normalize(track.Album ?? UnknownAlbum)));
        return "a" + Convert.ToHexStringLower(hash.AsSpan(0, 8));
    }

    private static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)).AsSpan(0, 4));

    /// <summary>The genre most of the artist's songs carry, or the first of the most common ones.</summary>
    private static string CommonGenre(IEnumerable<List<IndexedTrack>> albums)
    {
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        string? best = null;
        var bestCount = 0;
        foreach (var track in albums.SelectMany(a => a))
        {
            if (track.Genre is not { } genre)
            {
                continue;
            }

            var count = counts[genre] = counts.GetValueOrDefault(genre) + 1;
            if (count > bestCount)
            {
                (best, bestCount) = (genre, count);
            }
        }

        return best ?? "";
    }

    private static string Normalize(string name) => name.Trim().ToLowerInvariant();

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>When a file joined the collection: copying or downloading it sets its creation time.</summary>
    private static DateTimeOffset FirstSeen(FileInfo file) => new(file.CreationTimeUtc);

    /// <summary>Forgets an earlier scan once the folder has no songs.</summary>
    private static void Forget()
    {
        LibraryIndex.Delete();
        ArtCache.Prune(new HashSet<string>());
    }

    private sealed record Listing(List<FileInfo> Songs, Dictionary<string, FileInfo> Covers);

    private sealed record ArtJob(string AlbumId, string Signature, string? Image, string TrackPath);

    private sealed class Progress
    {
        public int Done;
    }
}

/// <summary>What a scan of the Music folder found.</summary>
internal enum ScanResult
{
    /// <summary>
    /// The folder's songs are on screen: freshly scanned, or from the saved index while the
    /// folder can't be read.
    /// </summary>
    Found,

    /// <summary>The folder was listed and holds no songs. The saved index and covers are gone.</summary>
    Empty,

    /// <summary>The folder can't be read right now and nothing was published.</summary>
    Unavailable,
}
