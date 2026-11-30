using System;
using System.Collections.Generic;
using System.Linq;

namespace Bassoon;

/// <summary>An order a Collection pane's sort link offers.</summary>
internal enum SortOrder
{
    AToZ,
    DateAdded,
    ByArtist,
    ReleaseYear,
    ByAlbum,
}

/// <summary>
/// The orders each Collection pane offers, their labels, and the sorts. The first order of each
/// set is the pane's default, and sorting by it returns the list as the library keeps it.
/// </summary>
internal static class LibrarySort
{
    /// <summary>The artists pane.</summary>
    public static readonly IReadOnlyList<SortOrder> ArtistOrders = [SortOrder.AToZ, SortOrder.DateAdded];

    /// <summary>The albums of the whole library: the ALBUMS view, and the artists view's middle pane with no artist picked.</summary>
    public static readonly IReadOnlyList<SortOrder> AlbumOrders = [SortOrder.DateAdded, SortOrder.AToZ, SortOrder.ByArtist, SortOrder.ReleaseYear];

    /// <summary>One artist's albums.</summary>
    public static readonly IReadOnlyList<SortOrder> ArtistAlbumOrders = [SortOrder.ReleaseYear, SortOrder.DateAdded, SortOrder.AToZ];

    /// <summary>Songs of the whole library or of one artist.</summary>
    public static readonly IReadOnlyList<SortOrder> SongOrders = [SortOrder.AToZ, SortOrder.ByArtist, SortOrder.DateAdded];

    /// <summary>One album's songs.</summary>
    public static readonly IReadOnlyList<SortOrder> AlbumSongOrders = [SortOrder.ByAlbum, SortOrder.AToZ];

    /// <summary>The order's label. The sort link's type role upper-cases it.</summary>
    public static string Label(SortOrder order) => order switch
    {
        SortOrder.DateAdded => "by date added",
        SortOrder.ByArtist => "by artist",
        SortOrder.ReleaseYear => "by release year",
        SortOrder.ByAlbum => "by album",
        _ => "a-z",
    };

    /// <summary><paramref name="chosen"/> when <paramref name="offered"/> has it, else the default.</summary>
    public static SortOrder Effective(SortOrder? chosen, IReadOnlyList<SortOrder> offered)
        => chosen is { } order && offered.Contains(order) ? order : offered[0];

    public static IReadOnlyList<Artist> Artists(IReadOnlyList<Artist> artists, SortOrder order, IReadOnlyList<SortOrder> offered)
        => order == offered[0] ? artists : order switch
        {
            SortOrder.DateAdded => Sorted(artists, static (a, b) =>
            {
                var by = LastAdded(b).CompareTo(LastAdded(a));
                return by != 0 ? by : CompareNames(a, b);
            }),
            _ => Sorted(artists, CompareNames),
        };

    public static IReadOnlyList<Album> Albums(IReadOnlyList<Album> albums, SortOrder order, IReadOnlyList<SortOrder> offered)
        => order == offered[0] ? albums : order switch
        {
            SortOrder.DateAdded => Sorted(albums, static (a, b) =>
            {
                var by = b.DateAdded.CompareTo(a.DateAdded);
                return by != 0 ? by : CompareAlbums(a, b);
            }),
            SortOrder.ByArtist => Sorted(albums, static (a, b) =>
            {
                var by = CompareNames(a.Artist, b.Artist);
                if (by == 0)
                {
                    by = Year(b).CompareTo(Year(a));
                }

                return by != 0 ? by : CompareAlbums(a, b);
            }),
            SortOrder.ReleaseYear => Sorted(albums, static (a, b) =>
            {
                var by = Year(b).CompareTo(Year(a));
                return by != 0 ? by : CompareAlbums(a, b);
            }),
            _ => Sorted(albums, static (a, b) =>
            {
                var by = MusicLibrary.CompareTitles(a.Title, b.Title);
                return by != 0 ? by : CompareAlbums(a, b);
            }),
        };

    public static IReadOnlyList<Track> Songs(IReadOnlyList<Track> songs, SortOrder order, IReadOnlyList<SortOrder> offered)
        => order == offered[0] ? songs : order switch
        {
            SortOrder.ByArtist => Sorted(songs, static (a, b) =>
            {
                var by = CompareNames(a.Artist, b.Artist);
                if (by == 0)
                {
                    by = Year(b.Album).CompareTo(Year(a.Album));
                }

                return by != 0 ? by : CompareInAlbums(a, b);
            }),
            SortOrder.DateAdded => Sorted(songs, static (a, b) =>
            {
                var by = b.Album.DateAdded.CompareTo(a.Album.DateAdded);
                return by != 0 ? by : CompareInAlbums(a, b);
            }),
            SortOrder.ByAlbum => Sorted(songs, CompareInAlbums),
            _ => Sorted(songs, Track.ByTitle),
        };

    /// <summary>When the artist's newest album was added.</summary>
    private static DateTimeOffset LastAdded(Artist artist)
        => artist.Albums.Count == 0 ? DateTimeOffset.MinValue : artist.Albums.Max(a => a.DateAdded);

    private static int Year(Album album) => album.Year ?? 0;

    private static int CompareNames(Artist a, Artist b)
    {
        var by = MusicLibrary.CompareTitles(a.Name, b.Name);
        return by != 0 ? by : StringComparer.Ordinal.Compare(a.Id, b.Id);
    }

    /// <summary>By title, then artist, so the order is total.</summary>
    private static int CompareAlbums(Album a, Album b)
    {
        var by = MusicLibrary.CompareTitles(a.Title, b.Title);
        if (by == 0)
        {
            by = MusicLibrary.CompareTitles(a.Artist.Name, b.Artist.Name);
        }

        return by != 0 ? by : StringComparer.Ordinal.Compare(a.Id, b.Id);
    }

    /// <summary>Album by album, each in disc order.</summary>
    private static int CompareInAlbums(Track a, Track b)
    {
        var by = ReferenceEquals(a.Album, b.Album) ? 0 : CompareAlbums(a.Album, b.Album);
        if (by == 0)
        {
            by = a.Number.CompareTo(b.Number);
        }

        return by != 0 ? by : Track.ByTitle(a, b);
    }

    private static List<T> Sorted<T>(IReadOnlyList<T> items, Comparison<T> compare)
    {
        var sorted = new List<T>(items);
        sorted.Sort(compare);
        return sorted;
    }
}
