using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Windows.Foundation;
using Windows.System;
using CoreVirtualKeyStates = Windows.UI.Core.CoreVirtualKeyStates;

namespace Bassoon;

/// <summary>Where a context menu opens, and where the focus goes when it closes.</summary>
/// <param name="At">The menu's top-left corner, in window DIPs.</param>
/// <param name="FromKeyboard">Opened with the menu key or Shift+F10 rather than a right-click.</param>
/// <param name="ReturnFocus">The element that had the focus, which gets it back.</param>
internal readonly record struct ContextAnchor(Point At, bool FromKeyboard, UIElement? ReturnFocus);

/// <summary>
/// The context menus on albums, artists and songs: play it, play a Smart DJ mix of it, pin it to
/// Quickplay or take it off, and add it to the songs playing now.
/// </summary>
/// <remarks>
/// The items keep the original's order. Its other items (playlists, burn lists, editing, album
/// info) open features the sample doesn't have, so they are left out rather than shown disabled.
/// A right-click opens the menu at the pointer; the menu key or Shift+F10 opens it under the
/// focused item.
/// </remarks>
internal sealed record ContextMenus(
    BassoonMenuService? Menus,
    PlaybackEngine Engine,
    MusicLibrary Library,
    Action<Action?> OpenNowPlaying)
{
    public void ForAlbum(Album album, Action play, ContextAnchor anchor) =>
        Open("Album options", anchor, play, () => SmartDj.Mix(Library, album),
            new QuickplayPin(QuickplayPinKind.Album, album.Id), album.Tracks);

    public void ForArtist(Artist artist, Action play, ContextAnchor anchor) =>
        Open("Artist options", anchor, play, () => SmartDj.Mix(Library, artist),
            new QuickplayPin(QuickplayPinKind.Artist, artist.Id), [.. artist.Albums.SelectMany(a => a.Tracks)]);

    public void ForTrack(Track track, Action play, ContextAnchor anchor) =>
        Open("Song options", anchor, play, () => SmartDj.Mix(Library, track),
            new QuickplayPin(QuickplayPinKind.Track, track.Id), [track]);

    /// <summary>Whether <paramref name="key"/> asks for the focused item's context menu: the menu key, or Shift+F10.</summary>
    public static bool IsMenuKey(VirtualKey key) =>
        key == VirtualKey.Application
        || (key == VirtualKey.F10
            && InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift).HasFlag(CoreVirtualKeyStates.Down));

    private void Open(
        string name,
        ContextAnchor anchor,
        Action play,
        Func<IReadOnlyList<Track>> mix,
        QuickplayPin pin,
        IReadOnlyList<Track> tracks)
    {
        if (Menus is not { } menus)
        {
            return;
        }

        var engine = Engine;
        var openNowPlaying = OpenNowPlaying;
        var pinItem = engine.IsPinned(pin)
            ? new BassoonMenuItem("Unpin from Quickplay", () => engine.Unpin(pin))
            : new BassoonMenuItem("Pin to Quickplay", () => engine.Pin(pin)) { Enabled = engine.CanPin };
        menus.Open(new BassoonMenuRequest(anchor.At,
        [
            new BassoonMenuItem("Play", play) { Enabled = tracks.Count > 0 },
            new BassoonMenuItem("Play Smart DJ mix", () =>
            {
                var queue = mix();
                if (queue.Count > 0)
                {
                    openNowPlaying(() => engine.PlayNow(queue, 0));
                }
            })
            {
                Enabled = Library.Tracks.Count > 0,
            },
            pinItem,
            new BassoonMenuItem("Add to now playing", () => engine.Enqueue(tracks)) { Enabled = tracks.Count > 0 },
        ])
        {
            Name = name,
            FromKeyboard = anchor.FromKeyboard,
            ReturnFocus = anchor.ReturnFocus,
        });
    }
}
