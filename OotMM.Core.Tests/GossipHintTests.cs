using System.Text.Json.Nodes;
using Xunit;

namespace OotMM.Core.Tests;

public sealed class GossipHintTests
{
    private static Seed LoadWithHints(JsonArray gossip)
    {
        var root = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures",
                                                                "valid.v2.ootmm.json")))!.AsObject();
        root["hints"] = new JsonObject { ["gossip"] = gossip };
        return SeedLoader.LoadFromJson(root.ToJsonString());
    }

    private static JsonObject Stone(string type, uint key, string stone = "OOT Gossip Kokiri Forest") => new()
    {
        ["stone"] = stone,
        ["stoneGame"] = stone.StartsWith("MM ", StringComparison.Ordinal) ? "mm" : "oot",
        ["stoneKey"] = key,
        ["type"] = type,
        ["text"] = "They say that %rLost Woods%w is on the %gWay of the Hero%w.",
    };

    [Fact]
    public void TheLoaderReadsRegionsPathsAndHintedChecks()
    {
        var path = Stone("path", 3);
        path["region"] = new JsonObject { ["name"] = "OOT_LOST_WOODS", ["text"] = "%rLost Woods%w", ["world"] = 0 };
        path["pathText"] = "%gWay of the Hero%w";
        var exact = Stone("item-exact", 0x45, "MM Gossip Moon Trial Deku Back");
        exact["checkWorld"] = 2;
        exact["items"] = new JsonArray(new JsonObject { ["itemName"] = "Hookshot" }, new JsonObject { ["itemName"] = "Bow" });
        exact["checks"] = new JsonArray(new JsonObject { ["checkId"] = "OOT_LOST_WOODS_TARGET", ["item"] = 1 });
        exact["shared"] = new JsonObject { ["text"] = "%rBow%w is here" };
        path["shared"] = new JsonObject { ["text"] = "Lost Woods is on the way", ["regionText"] = "Lost Woods", ["pathText"] = "way" };
        var seed = LoadWithHints([path, exact, Stone("junk", 7)]);

        var read = seed.GossipHintAt(Game.Oot, 3)!;
        Assert.Equal(GossipHintKind.Path, read.Kind);
        Assert.Equal(new GossipHintRegion("OOT_LOST_WOODS", "%rLost Woods%w", 1), read.Region);
        Assert.Equal("%gWay of the Hero%w", read.PathText);
        Assert.Equal(new GossipHintShared("Lost Woods is on the way", "Lost Woods", "way"), read.Shared);
        Assert.Equal(1, read.TargetWorld);

        var item = seed.GossipHintAt(Game.Mm, 0x45)!;
        Assert.Equal(2, item.CheckWorld);
        Assert.Equal([new GossipHintCheck(Game.Oot, "OOT_LOST_WOODS_TARGET", "Bow")], item.Checks);
        Assert.Equal(new GossipHintShared("%rBow%w is here", "", ""), item.Shared);
        Assert.Equal(2, item.TargetWorld);

        Assert.Equal(GossipHintKind.Junk, seed.GossipHintAt(Game.Oot, 7)!.Kind);
        Assert.Null(seed.GossipHintAt(Game.Mm, 3));
    }

    [Fact]
    public void SeedsWithoutHintDetailsStillLoad()
    {
        var foolish = Stone("foolish", 5);
        foolish["region"] = new JsonObject { ["name"] = "OOT_KAKARIKO" };
        var hint = LoadWithHints([foolish]).GossipHintAt(Game.Oot, 5)!;
        Assert.Equal(new GossipHintRegion("OOT_KAKARIKO", "", 1), hint.Region);
        Assert.Empty(hint.Checks);
        Assert.Empty(hint.PathText);
        Assert.Null(hint.Shared);
    }

    [Fact]
    public void BrokenHintEntriesAreRejected()
    {
        var unknown = Stone("riddle", 1);
        Assert.Throws<SeedLoadException>(() => LoadWithHints([unknown]));

        var outOfRange = Stone("item-exact", 2);
        outOfRange["items"] = new JsonArray(new JsonObject { ["itemName"] = "Bow" });
        outOfRange["checks"] = new JsonArray(new JsonObject { ["checkId"] = "OOT_X", ["item"] = 1 });
        Assert.Throws<SeedLoadException>(() => LoadWithHints([outOfRange]));

        var foreign = Stone("item-exact", 3);
        foreign["items"] = new JsonArray(new JsonObject { ["itemName"] = "Bow" });
        foreign["checks"] = new JsonArray(new JsonObject { ["checkId"] = "TP_X", ["item"] = 0 });
        Assert.Throws<SeedLoadException>(() => LoadWithHints([foreign]));
    }

    [Fact]
    public void HintTextDropsOrColoursTheCodes()
    {
        const string text = "They say that %rLost Woods%w hides <the> %bBow%w.";
        Assert.Equal("They say that Lost Woods hides <the> Bow.", HintText.Plain(text));
        Assert.Equal("They say that <span style=\"color:#EB6657\">Lost Woods</span> hides &lt;the&gt; "
                     + "<span style=\"color:#7FA6EB\">Bow</span>.", HintText.Rich(text, Game.Oot));
        Assert.Equal("<span style=\"color:#F2D27C\">Spirit Temple</span>", HintText.Rich("%oSpirit Temple%w", Game.Oot));
        Assert.Equal("<span style=\"color:#F0A050\">Spirit Temple</span>", HintText.Rich("%oSpirit Temple%w", Game.Mm));
        Assert.Equal("100%", HintText.Plain("100%"));
    }

    private static GossipHint Hint(GossipHintKind kind, uint key, string stone, string text, string region = "",
                                   int world = 1) =>
        new(Game.Oot, key, stone, kind, text)
        {
            Region = region.Length > 0 ? new GossipHintRegion(region, region, world) : null,
        };

    [Fact]
    public void FactsCoverOnlyOurWorldAndMergeRepeatedSentences()
    {
        var path = Hint(GossipHintKind.Path, 1, "OOT Kokiri", "lw hero", "OOT_LOST_WOODS") with
        {
            PathText = "%gWay of the Hero%w",
        };
        var repeat = path with { StoneKey = 2, Stone = "OOT Storms Grotto" };
        var foolish = Hint(GossipHintKind.Foolish, 3, "OOT Lost Woods", "kak foolish", "OOT_KAKARIKO");
        var otherFoolish = Hint(GossipHintKind.Foolish, 4, "MM Mountain", "ct foolish p2", "MM_CLOCK_TOWN", world: 2);
        var exact = Hint(GossipHintKind.ItemExact, 5, "OOT Kakariko", "target hookshot") with
        {
            CheckWorld = 1, Checks = [new GossipHintCheck(Game.Oot, "OOT_LW_TARGET", "Hookshot")],
        };
        var junk = Hint(GossipHintKind.Junk, 6, "OOT Deku", "pretty");

        var facts = GossipHintFacts.From([path, repeat, foolish, otherFoolish, exact, junk], 1);

        Assert.Equal(["Way of the Hero"], facts.PathLabels["OOT_LOST_WOODS"]);
        Assert.Equal(["OOT_KAKARIKO"], facts.FoolishRegions);
        Assert.Equal("Hookshot", facts.HintedItems[Identity.CheckKey(Game.Oot, "OOT_LW_TARGET")]);
        Assert.Equal(1, facts.Junk);
        Assert.Equal(["target hookshot", "ct foolish p2", "kak foolish", "lw hero"],
                     facts.Entries.Select(entry => entry.Hint.Text));
        Assert.Equal(GossipHintGroup.OtherWorlds, facts.Entries[1].Group);
        Assert.Equal(["Storms Grotto", "Kokiri"], facts.Entries[3].Stones);
    }
}
