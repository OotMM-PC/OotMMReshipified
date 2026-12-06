using OotMM.Core;
using OotMM.Core.Relay;
using Xunit;

namespace OotMM.Core.Tests;

public class HintShareTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ootmm-hintshare-" + Guid.NewGuid().ToString("N")[..8]);

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static Seed MakeSeed(ushort playerId) => new()
    {
        Format = Seed.CurrentFormat,
        GeneratorVersion = Seed.RequiredGeneratorVersion,
        SeedId = "share-test",
        TeamId = "team",
        PlayerId = playerId,
        PlayerCount = 3,
    };

    private static GossipHint ItemHint(int world, uint stoneKey = 0x25) =>
        new(Game.Mm, stoneKey, "MM Moon Stone", GossipHintKind.ItemExact, "%rHookshot%w in World 2 holds it")
        {
            CheckWorld = world,
            Checks = [new GossipHintCheck(Game.Mm, "MM_REWARD", "Hookshot")],
            Shared = new GossipHintShared("They say \"%rHookshot%w\" — ünïcode \\ <b>", "", ""),
        };

    [Fact]
    public void AHintAboutAnotherWorldTravelsInThatPlayersWording()
    {
        var frame = HintShare.Build(MakeSeed(1), ItemHint(2));

        var share = HintShare.Parse(frame!);
        Assert.NotNull(share);
        Assert.Equal(("share-test", "team", 1, 2), (share.SeedId, share.TeamId, share.SourcePlayer, share.TargetPlayer));
        Assert.Equal("p1:mm:37", share.Key);
        Assert.Equal("They say \"%rHookshot%w\" — ünïcode \\ <b>", share.Hint.Text);
        Assert.Equal((Game.Mm, 0x25u, "MM Moon Stone", GossipHintKind.ItemExact, 2),
                     (share.Hint.StoneGame, share.Hint.StoneKey, share.Hint.Stone, share.Hint.Kind, share.Hint.CheckWorld));
        Assert.Equal([new GossipHintCheck(Game.Mm, "MM_REWARD", "Hookshot")], share.Hint.Checks);
        Assert.Null(share.Hint.Shared);
        Assert.Equal(RelayProtocol.HintShare, RelayProtocol.ExtractStringField(frame!, "type"));
        Assert.Equal("share-test", RelayProtocol.ExtractStringField(frame!, "seedId"));
    }

    [Fact]
    public void RegionAndPathWordingComeFromTheSharedCopy()
    {
        var hint = new GossipHint(Game.Oot, 3, "OOT Lost Woods", GossipHintKind.Path, "reader")
        {
            Region = new GossipHintRegion("DEKU_TREE", "Deku Tree in World 3", 3),
            PathText = "Way of the Hero",
            Shared = new GossipHintShared("Deku Tree is on the Way of the Hero for Player 1", "Deku Tree", "Way of the Hero for Player 1"),
        };

        var share = HintShare.Parse(HintShare.Build(MakeSeed(1), hint)!)!;

        Assert.Equal(new GossipHintRegion("DEKU_TREE", "Deku Tree", 3), share.Hint.Region);
        Assert.Equal("Way of the Hero for Player 1", share.Hint.PathText);
        Assert.Equal(3, share.TargetPlayer);
    }

    [Fact]
    public void OnlyHintsWithSharedWordingAreBuilt()
    {
        Assert.NotNull(HintShare.Build(MakeSeed(1), ItemHint(2)));
        Assert.Null(HintShare.Build(MakeSeed(1), ItemHint(2) with { Shared = null }));
    }

    [Fact]
    public void FramesThatDoNotDescribeTheirTargetAreRefused()
    {
        var frame = HintShare.Build(MakeSeed(1), ItemHint(2))!;
        Assert.Null(HintShare.Parse(frame.Replace("\"checkWorld\":2", "\"checkWorld\":3")));
        Assert.Null(HintShare.Parse(frame.Replace("\"kind\":\"item-exact\"", "\"kind\":\"junk\"")));
        Assert.Null(HintShare.Parse(frame.Replace("\"stoneGame\":\"mm\"", "\"stoneGame\":\"tp\"")));
        Assert.Null(HintShare.Parse(frame.Replace("\"checkId\":\"MM_REWARD\"", "\"checkId\":\"TP_REWARD\"")));
        Assert.Null(HintShare.Parse(frame.Replace("\"sourcePlayer\":1", "\"sourcePlayer\":2")));
        Assert.Null(HintShare.Parse(frame[..^1]));
    }

    [Fact]
    public void TheStoreKeepsTheFirstCopyAndRepairsATornTail()
    {
        var frame = HintShare.Build(MakeSeed(1), ItemHint(2))!;
        var other = HintShare.Build(MakeSeed(1), ItemHint(3, stoneKey: 0x26))!;
        var store = new HintShareStore();
        Assert.True(store.Load(_dir, "room"));
        Assert.True(store.Append(_dir, "room", HintShare.Parse(frame)!, frame));
        Assert.False(store.Append(_dir, "room", HintShare.Parse(frame)!, frame));
        Assert.True(store.Append(_dir, "room", HintShare.Parse(other)!, other));
        File.AppendAllText(HintShareStore.PathFor(_dir, "room"), other[..20]);

        var reloaded = new HintShareStore();
        Assert.True(reloaded.Load(_dir, "room"));
        Assert.Equal([frame], reloaded.LinesFor(2));
        Assert.Equal([other], reloaded.LinesFor(3));
        Assert.Equal(2, File.ReadAllLines(HintShareStore.PathFor(_dir, "room")).Length);
    }

    [Fact]
    public void TheStoreRefusesCorruptCommittedLines()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(HintShareStore.PathFor(_dir, "room"), "{\"type\":\"nope\"}\n");
        Assert.False(new HintShareStore().Load(_dir, "room"));
    }
}
