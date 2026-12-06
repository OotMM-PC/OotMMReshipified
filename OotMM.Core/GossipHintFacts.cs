namespace OotMM.Core;

public enum GossipHintGroup
{
    Paths,
    Foolish,
    Items,
    OtherWorlds,
}

/// <summary>One listed hint; identical sentences read at several stones share an entry.</summary>
public sealed record GossipHintEntry(GossipHint Hint, GossipHintGroup Group, IReadOnlyList<string> Stones, int SentTo = 0);

public sealed class GossipHintFacts
{
    private GossipHintFacts(
        IReadOnlyDictionary<string, IReadOnlyList<string>> pathLabels,
        IReadOnlySet<string> foolishRegions,
        IReadOnlyDictionary<string, string> hintedItems,
        IReadOnlyList<GossipHintEntry> entries,
        int junk)
    {
        PathLabels = pathLabels;
        FoolishRegions = foolishRegions;
        HintedItems = hintedItems;
        Entries = entries;
        Junk = junk;
    }

    public static GossipHintFacts Empty { get; } = From([], 1);

    /// <summary>Region key to the path names hints put it on.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> PathLabels { get; }

    public IReadOnlySet<string> FoolishRegions { get; }

    /// <summary>Check key to the item an item hint says it holds.</summary>
    public IReadOnlyDictionary<string, string> HintedItems { get; }

    /// <summary>Non-junk hints, newest first.</summary>
    public IReadOnlyList<GossipHintEntry> Entries { get; }

    public int Junk { get; }

    public static string StoneName(string stone) =>
        stone.StartsWith("OOT ", StringComparison.Ordinal) ? stone[4..]
        : stone.StartsWith("MM ", StringComparison.Ordinal) ? stone[3..]
        : stone;

    public static bool IsAboutWorld(GossipHint hint, int playerId) => hint.Kind switch
    {
        GossipHintKind.ItemExact => hint.CheckWorld == playerId,
        GossipHintKind.Junk => true,
        _ => hint.Region?.World == playerId,
    };

    public static GossipHintFacts From(IReadOnlyList<GossipHint> readOldestFirst, int playerId,
                                       Func<GossipHint, int>? receivedFrom = null, Func<GossipHint, int>? sentTo = null)
    {
        var paths = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var foolish = new HashSet<string>(StringComparer.Ordinal);
        var items = new Dictionary<string, string>(StringComparer.Ordinal);
        var entries = new List<GossipHintEntry>();
        var byText = new Dictionary<string, int>(StringComparer.Ordinal);
        var junk = 0;
        for (var i = readOldestFirst.Count - 1; i >= 0; i--)
        {
            var hint = readOldestFirst[i];
            if (hint.Kind == GossipHintKind.Junk)
            {
                junk++;
                continue;
            }

            var from = receivedFrom?.Invoke(hint) ?? 0;
            var stone = from > 0 ? $"Player {from} at their {StoneName(hint.Stone)}" : StoneName(hint.Stone);
            var sent = sentTo?.Invoke(hint) ?? 0;
            if (byText.TryGetValue(hint.Text, out var index))
            {
                ((List<string>)entries[index].Stones).Add(stone);
                if (sent > 0)
                {
                    entries[index] = entries[index] with { SentTo = sent };
                }

                continue;
            }

            byText[hint.Text] = entries.Count;
            var ours = IsAboutWorld(hint, playerId);
            entries.Add(new GossipHintEntry(hint, !ours ? GossipHintGroup.OtherWorlds : hint.Kind switch
            {
                GossipHintKind.Path => GossipHintGroup.Paths,
                GossipHintKind.Foolish => GossipHintGroup.Foolish,
                _ => GossipHintGroup.Items,
            }, new List<string> { stone }, sent));
            if (!ours)
            {
                continue;
            }

            switch (hint.Kind)
            {
                case GossipHintKind.Path when hint.Region is { } region && hint.PathText.Length > 0:
                    var label = HintText.Plain(hint.PathText);
                    if (!paths.TryGetValue(region.Name, out var labels))
                    {
                        paths[region.Name] = labels = [];
                    }

                    if (!labels.Contains(label))
                    {
                        labels.Add(label);
                    }

                    break;
                case GossipHintKind.Foolish when hint.Region is { } region:
                    foolish.Add(region.Name);
                    break;
                case GossipHintKind.ItemExact:
                    foreach (var check in hint.Checks)
                    {
                        items.TryAdd(Identity.CheckKey(check.Game, check.CheckId), check.ItemName);
                    }

                    break;
            }
        }

        return new GossipHintFacts(
            paths.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<string>)pair.Value, StringComparer.Ordinal),
            foolish,
            items,
            entries,
            junk);
    }
}
