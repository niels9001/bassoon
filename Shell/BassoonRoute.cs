namespace Bassoon;

/// <summary>The pages the top pivots and the bar switch between. These are the shell's routes.</summary>
internal enum BassoonPage
{
    Quickplay,
    Collection,

    /// <summary>Full-window playback. Reached from the bar, not from a pivot.</summary>
    NowPlaying,
}

/// <summary>The views of Collection &gt; Music, in pivot order.</summary>
internal enum MusicView
{
    Artists,
    Genres,
    Albums,
    Songs,
    Playlists,
}
