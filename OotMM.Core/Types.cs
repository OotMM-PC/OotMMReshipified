namespace OotMM.Core;

public sealed record ItemRef(Game Game, string Id, string Name);

public sealed record CheckRef(
    Game Game,
    string Id,
    string Name,
    IReadOnlyList<string> Aliases,
    uint? SceneId,
    string Type,
    uint? Flag)
{
    /// <summary>The seed places this check is in; empty when it counts for the whole game only or the seed predates places.</summary>
    public IReadOnlyList<string> Places { get; init; } = [];

    public string Region { get; init; } = "";
}

public sealed record TrackerPlaceScene(Game Game, uint Scene);

public enum GossipHintKind
{
    Path,
    Foolish,
    ItemExact,
    ItemRegion,
    Junk,
}

/// <summary>A hint region; <see cref="World"/> is the 1-based player whose world it is in.</summary>
public sealed record GossipHintRegion(string Name, string Text, int World);

public sealed record GossipHintCheck(Game Game, string CheckId, string ItemName);

public sealed record GossipHintShared(string Text, string RegionText, string PathText);

public sealed record GossipHint(Game StoneGame, uint StoneKey, string Stone, GossipHintKind Kind, string Text)
{
    public GossipHintRegion? Region { get; init; }

    public string PathText { get; init; } = "";

    /// <summary>The 1-based world of an item hint's check.</summary>
    public int CheckWorld { get; init; }

    public IReadOnlyList<GossipHintCheck> Checks { get; init; } = [];

    public GossipHintShared? Shared { get; init; }

    public int TargetWorld => Kind switch
    {
        GossipHintKind.ItemExact => CheckWorld,
        GossipHintKind.Junk => 0,
        _ => Region?.World ?? 0,
    };
}

public sealed record TrackerPlace(
    string Id,
    Game Game,
    string Name,
    IReadOnlyList<TrackerPlaceScene> Scenes,
    uint? Instance,
    uint? Room,
    uint? Entrance)
{
    public bool IsKeyed => Instance is not null || Room is not null || Entrance is not null;

    public IReadOnlyList<TrackerPlaceLink> Doors { get; init; } = [];

    public IReadOnlyList<TrackerPlaceLink> Neighbours { get; init; } = [];
}

public sealed record TrackerPlaceLink(string Entrance, string To);

public enum CurrentAreaMode
{
    Place,
    Doors,
    Nearby,
}

public sealed record TrackerArea(string Name, IReadOnlySet<string> PlaceIds);

public sealed record ItemPlacement(
    CheckRef Check,
    ItemRef Item,
    ItemRef? Cloak,
    ushort OwnerPlayer,
    ushort SourcePlayer,
    bool Major)
{
    /// <summary>Whether the seed's analysis found this check required to finish; null when the seed carries no such data.</summary>
    public bool? Required { get; init; }

    public bool IsFor(ushort player) => OwnerPlayer == 0 || OwnerPlayer == player;
}

public sealed record EntranceMapping(
    Game FromGame,
    string From,
    uint? FromNativeId,
    Game ToGame,
    string To,
    uint? ToNativeId)
{
    public bool IsCrossGame => FromGame != ToGame;
}

public sealed record StartingItem(ItemRef Item, ushort Count);

public sealed record CrossGameTransition(
    Game FromGame,
    Game ToGame,
    string ToEntrance,
    uint? ToNativeId,
    uint? OotAge);
