namespace Bassoon;

/// <summary>What a Quickplay pin points at.</summary>
internal enum QuickplayPinKind
{
    Album,
    Artist,
    Track,
}

/// <summary>Something pinned to Quickplay: an album, an artist or a song, by its library id.</summary>
internal sealed record QuickplayPin(QuickplayPinKind Kind, string Id);
