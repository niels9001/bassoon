namespace Bassoon;

internal sealed partial class QuickplayPage
{
    /// <summary>One pinned item as its tile shows it: the cover, the caption and the songs a click plays.</summary>
    /// <remarks>
    /// An album shows itself. An artist shows their newest album's cover under their name and plays
    /// every song of theirs; a song shows its album's cover under its own title and plays alone.
    /// </remarks>
    private sealed record PinnedTile(QuickplayPin Pin, Album Cover, string Title, IReadOnlyList<Track> Tracks);

    /// <summary>The pins column's tiles in tile order, newest pin first.</summary>
    private sealed record PinnedTiles(IReadOnlyList<PinnedTile> Items)
    {
        public IReadOnlyList<Album> Covers { get; } = [.. Items.Select(tile => tile.Cover)];

        public IReadOnlyList<string> Titles { get; } = [.. Items.Select(tile => tile.Title)];

        public int Count => Items.Count;
    }

    /// <summary>
    /// The pins whose items are in <paramref name="library"/>, up to a column's worth. A pin whose
    /// item has left the library keeps its place in the saved list but shows no tile.
    /// </summary>
    private static PinnedTiles Pinned(MusicLibrary library, IReadOnlyList<QuickplayPin> pins)
    {
        var tiles = new List<PinnedTile>(BassoonQuickplay.PinTiles.Length);
        foreach (var pin in pins)
        {
            if (tiles.Count == BassoonQuickplay.PinTiles.Length)
            {
                break;
            }

            PinnedTile? tile = pin.Kind switch
            {
                QuickplayPinKind.Album when library.FindAlbum(pin.Id) is { } album =>
                    new PinnedTile(pin, album, album.Title, album.Tracks),
                QuickplayPinKind.Artist when library.FindArtist(pin.Id) is { Albums.Count: > 0 } artist =>
                    new PinnedTile(pin, artist.Albums[0], artist.Name, [.. artist.Albums.SelectMany(a => a.Tracks)]),
                QuickplayPinKind.Track when library.FindTrack(pin.Id) is { } track =>
                    new PinnedTile(pin, track.Album, track.Title, [track]),
                _ => null,
            };
            if (tile is not null)
            {
                tiles.Add(tile);
            }
        }

        return new PinnedTiles(tiles);
    }

    /// <summary>A pinned tile's context menu: the menu of the album, artist or song it pins.</summary>
    private static void PinMenu(ContextMenus menus, MusicLibrary library, PinnedTile tile, Action play, ContextAnchor anchor)
    {
        switch (tile.Pin.Kind)
        {
            case QuickplayPinKind.Album when library.FindAlbum(tile.Pin.Id) is { } album:
                menus.ForAlbum(album, play, anchor);
                break;
            case QuickplayPinKind.Artist when library.FindArtist(tile.Pin.Id) is { } artist:
                menus.ForArtist(artist, play, anchor);
                break;
            case QuickplayPinKind.Track when library.FindTrack(tile.Pin.Id) is { } track:
                menus.ForTrack(track, play, anchor);
                break;
        }
    }
}
