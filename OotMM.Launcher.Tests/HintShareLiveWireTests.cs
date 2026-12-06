using System.Reflection;
using OotMM.Core;
using OotMM.Core.Relay;
using OotMM.Launcher.Session;

namespace OotMM.Launcher.Tests;

public sealed class HintShareLiveWireTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("ootmm-hint-share-").FullName;
    private readonly CancellationTokenSource _stop = new();
    private readonly List<(SessionCoordinator Coordinator, MultiworldSync Sync)> _players = [];
    private Thread? _thread;
    private RelayEngine? _engine;

    private static readonly GossipHint AboutWorldTwo =
        new(Game.Oot, 0x1E, "OOT Gossip Kokiri Forest", GossipHintKind.ItemExact, "Bow in World 2 is in Kokiri Forest")
        {
            CheckWorld = 2,
            Checks = [new GossipHintCheck(Game.Oot, "OOT_CHECK_A", "Bow"), new GossipHintCheck(Game.Oot, "OOT_GONE", "Bow")],
            Shared = new GossipHintShared("Bow is in Kokiri Forest", "", ""),
        };

    public void Dispose()
    {
        foreach (var (coordinator, _) in _players)
        {
            coordinator.Dispose();
        }

        _stop.Cancel();
        _thread?.Join(TimeSpan.FromSeconds(5));
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private int StartEngine(RelayRules rules)
    {
        var engine = new RelayEngine(Path.Combine(_root, "store"), rules) { Log = _ => { } };
        _engine = engine;
        _thread = new Thread(() => engine.Run(0, _stop.Token)) { IsBackground = true };
        _thread.Start();
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (engine.BoundPort == 0 && DateTime.UtcNow < deadline)
        {
            Thread.Sleep(10);
        }

        Assert.NotEqual(0, engine.BoundPort);
        return engine.BoundPort;
    }

    private (SessionCoordinator Coordinator, MultiworldSync Sync) Join(int port, ushort playerId)
    {
        var side = Directory.CreateDirectory(Path.Combine(_root, $"p{playerId}")).FullName;
        var seedPath = Path.Combine(side, "seed.json");
        File.WriteAllText(seedPath, "{}");
        var session = new Core.Session
        {
            SeedPath = seedPath,
            OotExe = Path.Combine(side, "oot", "soh.exe"),
            MmExe = Path.Combine(side, "mm", "2ship.exe"),
            Seed = new Seed
            {
                Format = Seed.CurrentFormat,
                GeneratorVersion = Seed.RequiredGeneratorVersion,
                SeedId = "hint-share-live",
                SettingsHash = "settings",
                TeamId = "team",
                PlayerId = playerId,
                PlayerCount = 2,
                SessionEpoch = 4,
                GossipHints = playerId == 1 ? [AboutWorldTwo] : [],
                Placements =
                [
                    new ItemPlacement(new CheckRef(Game.Oot, "OOT_CHECK_A", "", [], null, "", null),
                                      new ItemRef(Game.Oot, "OOT_BOW", "Bow"), null, playerId, playerId, false),
                ],
            },
            V4Planned = true,
        };
        Assert.Null(SessionPaths.PrepareSession(session));
        var sync = new MultiworldSync(session, "127.0.0.1", (ushort)port, $"p{playerId}");
        var player = (new SessionCoordinator(session, sync, startingGame: Game.Oot), sync);
        _players.Add(player);
        return player;
    }

    private void Leave((SessionCoordinator Coordinator, MultiworldSync Sync) player)
    {
        _players.Remove(player);
        player.Coordinator.Dispose();
    }

    private void PumpUntil(Func<bool> done, int seconds = 10)
    {
        var none = new HashSet<string>();
        var deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < deadline && !done())
        {
            foreach (var (_, sync) in _players)
            {
                sync.Tick(none, "");
            }

            Thread.Sleep(20);
        }
    }

    private static void Read(SessionCoordinator coordinator) =>
        typeof(SessionCoordinator).GetMethod("HandleHintRead", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(coordinator, [Game.Oot, 0x1Eu, 1ul]);

    private static void Call(SessionCoordinator coordinator, string method, params object[] args) =>
        typeof(SessionCoordinator).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(coordinator, args);

    private static List<string> ReadKeys(SessionCoordinator coordinator) =>
        (List<string>)typeof(SessionCoordinator).GetField("_readHints", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(coordinator)!;

    private static RelayRules Sharing => new() { CrossWorldHints = true, CheckInfo = CheckInfo.Hints };

    [Fact]
    public void AHintAboutAnotherWorldReachesThatPlayerInTheirWording()
    {
        var port = StartEngine(Sharing);
        var reader = Join(port, 1);
        var target = Join(port, 2);
        PumpUntil(() => reader.Sync.Live && target.Sync.Live);

        Read(reader.Coordinator);
        PumpUntil(() => target.Coordinator.ReadHints.Count == 1 && reader.Coordinator.SentTo(AboutWorldTwo) == 2);

        var received = Assert.Single(target.Coordinator.ReadHints);
        Assert.Equal("Bow is in Kokiri Forest", received.Text);
        Assert.Equal([new GossipHintCheck(Game.Oot, "OOT_CHECK_A", "Bow")], received.Checks);
        Assert.Equal(1, target.Coordinator.ReceivedFrom(received));
        Assert.Equal(0, target.Coordinator.SentTo(received));
        Assert.Equal(2, reader.Coordinator.SentTo(AboutWorldTwo));
        Assert.Equal(0, reader.Coordinator.ReceivedFrom(AboutWorldTwo));

        var facts = GossipHintFacts.From(target.Coordinator.ReadHints, 2, target.Coordinator.ReceivedFrom);
        var entry = Assert.Single(facts.Entries);
        Assert.Equal(GossipHintGroup.Items, entry.Group);
        Assert.Equal(["Player 1 at their Gossip Kokiri Forest"], entry.Stones);
        Assert.Equal("Bow", facts.HintedItems["oot:OOT_CHECK_A"]);
    }

    [Fact]
    public void AnOfflinePlayerGetsTheHintWhenTheyJoinAndKeepsItAcrossRestarts()
    {
        var port = StartEngine(Sharing);
        var reader = Join(port, 1);
        PumpUntil(() => reader.Sync.Live);
        Read(reader.Coordinator);
        PumpUntil(() => reader.Coordinator.SentTo(AboutWorldTwo) == 2);
        Assert.Equal(2, reader.Coordinator.SentTo(AboutWorldTwo));

        var target = Join(port, 2);
        PumpUntil(() => target.Coordinator.ReadHints.Count == 1);
        Assert.Single(target.Coordinator.ReadHints);
        Leave(target);

        var again = Join(port, 2);
        Call(again.Coordinator, "SyncCompletedFromState", true);
        Assert.Equal(["p1:oot:30"], ReadKeys(again.Coordinator));
        PumpUntil(() => again.Sync.Live && again.Sync.CrossWorldHints == true);
        PumpUntil(() => false, seconds: 1);
        var restored = Assert.Single(again.Coordinator.ReadHints);
        Assert.Equal(1, again.Coordinator.ReceivedFrom(restored));
    }

    [Fact]
    public void WithSharingOffNothingIsSentOrReceived()
    {
        var port = StartEngine(new RelayRules { CheckInfo = CheckInfo.Hints });
        var reader = Join(port, 1);
        var target = Join(port, 2);
        PumpUntil(() => reader.Sync.Live && target.Sync.Live);

        Read(reader.Coordinator);
        PumpUntil(() => false, seconds: 1);

        Assert.Empty(target.Coordinator.ReadHints);
        Assert.Equal(0, reader.Coordinator.SentTo(AboutWorldTwo));
        Assert.Single(reader.Coordinator.ReadHints);
        Assert.False(File.Exists(HintShareStore.PathFor(Path.Combine(_root, "store"), "hint-share-live~team")));
    }

    [Fact]
    public void ReceivedHintsHideWhileTheServerTurnsSharingOff()
    {
        var port = StartEngine(Sharing);
        var reader = Join(port, 1);
        var target = Join(port, 2);
        PumpUntil(() => reader.Sync.Live && target.Sync.Live);
        Read(reader.Coordinator);
        PumpUntil(() => target.Coordinator.ReadHints.Count == 1);
        var revision = target.Coordinator.HintRevision;

        _engine!.SubmitCommand("/rule cross-world-hints off");
        PumpUntil(() => target.Sync.CrossWorldHints == false);
        Assert.Empty(target.Coordinator.ReadHints);
        Assert.True(target.Coordinator.HintRevision > revision);

        _engine.SubmitCommand("/rule cross-world-hints on");
        PumpUntil(() => target.Coordinator.ReadHints.Count == 1);
        Assert.Single(target.Coordinator.ReadHints);
    }

    [Fact]
    public void AReceivedHintThatCannotBeSavedIsRetriedAndStoredOnce()
    {
        var port = StartEngine(Sharing);
        var target = Join(port, 2);
        var line = HintShare.Build(new Seed
        {
            Format = Seed.CurrentFormat,
            GeneratorVersion = Seed.RequiredGeneratorVersion,
            SeedId = "hint-share-live",
            TeamId = "team",
            PlayerId = 1,
            PlayerCount = 2,
        }, AboutWorldTwo)!;
        var statePath = target.Coordinator.Session.StatePath;
        var blocker = Path.Combine(_root, "blocker");
        File.WriteAllText(blocker, "file blocks state directory");
        typeof(Core.Session).GetProperty("StatePath")!.SetValue(target.Coordinator.Session, Path.Combine(blocker, "state.json"));

        Call(target.Coordinator, "OnHintShareReceived", line);
        Call(target.Coordinator, "OnHintShareReceived", line);
        Assert.Empty(ReadKeys(target.Coordinator));

        typeof(Core.Session).GetProperty("StatePath")!.SetValue(target.Coordinator.Session, statePath);
        Call(target.Coordinator, "RetryUnsavedHints");
        Call(target.Coordinator, "OnHintShareReceived", line);
        Assert.Equal(["p1:oot:30"], ReadKeys(target.Coordinator));
        Assert.Contains("receivedHints", File.ReadAllText(statePath));
    }
}
