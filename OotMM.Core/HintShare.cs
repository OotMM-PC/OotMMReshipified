using System.Text;
using System.Text.Json;

namespace OotMM.Core;

/// <summary>A gossip hint one player read about another player's world, worded for that player.</summary>
public sealed record HintShare(string SeedId, string TeamId, int SourcePlayer, int TargetPlayer, GossipHint Hint)
{
    public const int MaxLineBytes = 8192;
    public const uint MaxStoneKey = 0xFF;

    public string Key => KeyFor(SourcePlayer, Hint.StoneGame, Hint.StoneKey);

    public static string KeyFor(int sourcePlayer, Game game, uint stoneKey) =>
        $"p{sourcePlayer}:{GameInfo.ToSeedTag(game)}:{stoneKey}";

    public static GossipHintKind? KindOf(string tag) => tag switch
    {
        "path" => GossipHintKind.Path,
        "foolish" => GossipHintKind.Foolish,
        "item-exact" => GossipHintKind.ItemExact,
        "item-region" => GossipHintKind.ItemRegion,
        "junk" => GossipHintKind.Junk,
        _ => null,
    };

    public static Game? CheckGameOf(string checkId) =>
        checkId.StartsWith("MM_", StringComparison.Ordinal) ? Game.Mm
        : checkId.StartsWith("OOT_", StringComparison.Ordinal) ? Game.Oot
        : null;

    private static string TagOf(GossipHintKind kind) => kind switch
    {
        GossipHintKind.Path => "path",
        GossipHintKind.Foolish => "foolish",
        GossipHintKind.ItemExact => "item-exact",
        GossipHintKind.ItemRegion => "item-region",
        _ => "junk",
    };

    /// <summary>The relay frame for a read hint about another world; null when the hint cannot be shared.</summary>
    public static string? Build(Seed seed, GossipHint read) =>
        read.Shared is { } shared
            ? Encode(new HintShare(seed.SeedId, seed.TeamId, seed.PlayerId, read.TargetWorld, read with
            {
                Text = shared.Text,
                Region = read.Region is { } region ? region with { Text = shared.RegionText } : null,
                PathText = shared.PathText,
                Shared = null,
            }))
            : null;

    public static string? Encode(HintShare share)
    {
        var hint = share.Hint;
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteString("type", RelayProtocol.HintShare);
            json.WriteString("seedId", share.SeedId);
            json.WriteString("teamId", share.TeamId);
            json.WriteNumber("sourcePlayer", share.SourcePlayer);
            json.WriteNumber("targetPlayer", share.TargetPlayer);
            json.WriteString("stoneGame", GameInfo.ToSeedTag(hint.StoneGame));
            json.WriteNumber("stoneKey", hint.StoneKey);
            json.WriteStartObject("hint");
            json.WriteString("kind", TagOf(hint.Kind));
            json.WriteString("stone", hint.Stone);
            json.WriteString("text", hint.Text);
            if (hint.Region is { } region)
            {
                json.WriteStartObject("region");
                json.WriteString("name", region.Name);
                json.WriteString("text", region.Text);
                json.WriteNumber("world", region.World);
                json.WriteEndObject();
            }

            json.WriteString("pathText", hint.PathText);
            json.WriteNumber("checkWorld", hint.CheckWorld);
            json.WriteStartArray("checks");
            foreach (var check in hint.Checks)
            {
                json.WriteStartObject();
                json.WriteString("checkId", check.CheckId);
                json.WriteString("itemName", check.ItemName);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteEndObject();
            json.WriteEndObject();
        }

        var line = Encoding.UTF8.GetString(buffer.ToArray());
        return Encoding.UTF8.GetByteCount(line) <= MaxLineBytes ? line : null;
    }

    public static HintShare? Parse(string line)
    {
        if (Encoding.UTF8.GetByteCount(line) > MaxLineBytes)
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || Text(root, "type") != RelayProtocol.HintShare
                || Text(root, "seedId") is not { Length: > 0 } seedId
                || Text(root, "teamId") is not { } teamId
                || Number(root, "sourcePlayer") is not { } source || source is < 1 or > 65535
                || Number(root, "targetPlayer") is not { } target || target is < 1 or > 65535 || target == source
                || GameInfo.TryFromSeedTag(Text(root, "stoneGame") ?? "") is not { } stoneGame
                || Number(root, "stoneKey") is not { } stoneKey || stoneKey is < 0 or > (int)MaxStoneKey
                || !root.TryGetProperty("hint", out var body) || body.ValueKind != JsonValueKind.Object
                || KindOf(Text(body, "kind") ?? "") is not { } kind || kind == GossipHintKind.Junk
                || Text(body, "stone") is not { } stone
                || Text(body, "text") is not { Length: > 0 } text)
            {
                return null;
            }

            GossipHintRegion? region = null;
            if (body.TryGetProperty("region", out var regionBody))
            {
                if (regionBody.ValueKind != JsonValueKind.Object
                    || Text(regionBody, "name") is not { Length: > 0 } name
                    || Number(regionBody, "world") is not { } world)
                {
                    return null;
                }

                region = new GossipHintRegion(name, Text(regionBody, "text") ?? "", world);
            }

            var checks = new List<GossipHintCheck>();
            if (body.TryGetProperty("checks", out var checkArray))
            {
                if (checkArray.ValueKind != JsonValueKind.Array)
                {
                    return null;
                }

                foreach (var check in checkArray.EnumerateArray())
                {
                    if (check.ValueKind != JsonValueKind.Object
                        || Text(check, "checkId") is not { } checkId
                        || CheckGameOf(checkId) is not { } checkGame)
                    {
                        return null;
                    }

                    checks.Add(new GossipHintCheck(checkGame, checkId, Text(check, "itemName") ?? ""));
                }
            }

            var hint = new GossipHint(stoneGame, (uint)stoneKey, stone, kind, text)
            {
                Region = region,
                PathText = Text(body, "pathText") ?? "",
                CheckWorld = Number(body, "checkWorld") ?? 0,
                Checks = checks,
            };
            return hint.TargetWorld == target ? new HintShare(seedId, teamId, source, target, hint) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string StoredLine(Game game, uint stoneKey) =>
        $"{{\"type\":\"{RelayProtocol.HintShareStored}\",\"stoneGame\":\"{GameInfo.ToSeedTag(game)}\",\"stoneKey\":{stoneKey}}}";

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static int? Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)
            ? number
            : null;
}
