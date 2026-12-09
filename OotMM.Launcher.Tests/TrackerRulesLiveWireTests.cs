using OotMM.Core;
using OotMM.Core.Relay;
using OotMM.Launcher.Session;

namespace OotMM.Launcher.Tests;

public sealed class TrackerRulesLiveWireTests : IDisposable
{
    private readonly string _root =
        Directory.CreateTempSubdirectory("ootmm-tracker-rules-").FullName;
    private readonly CancellationTokenSource _stop = new();
    private readonly List<MultiworldSync> _syncs = [];
    private Thread? _thread;
    private RelayEngine? _engine;

    public void Dispose()
    {
        foreach (var sync in _syncs)
        {
            sync.Dispose();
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

    private MultiworldSync Join(int port, ushort playerId, string teamId)
    {
        var side = Directory.CreateDirectory(Path.Combine(_root, $"{teamId}{playerId}")).FullName;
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
                SeedId = "tracker-rules-live",
                SettingsHash = "settings",
                TeamId = teamId,
                PlayerId = playerId,
                PlayerCount = 2,
                SessionEpoch = 4,
                Placements =
                [
                    new ItemPlacement(new CheckRef(Game.Oot, "CHECK_A", "", [], null, "", null),
                                      new ItemRef(Game.Oot, "OOT_BOW", "Bow"), null, playerId, playerId, false),
                ],
            },
            V4Planned = true,
        };
        Assert.Null(SessionPaths.PrepareSession(session));
        var sync = new MultiworldSync(session, "127.0.0.1", (ushort)port, $"{teamId}{playerId}");
        _syncs.Add(sync);
        return sync;
    }

    private void PumpUntil(Func<bool> done, int seconds = 10)
    {
        var none = new HashSet<string>();
        var deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < deadline && !done())
        {
            foreach (var sync in _syncs)
            {
                sync.Tick(none, "");
            }

            Thread.Sleep(20);
        }
    }

    [Fact]
    public void AJoinedClientFollowsTheHostsTrackerRulesLive()
    {
        var port = StartEngine(new RelayRules { Tracker = TrackerPreset.NoneThenGame, CheckInfo = CheckInfo.Off });
        var player = Join(port, 1, "team");
        var changes = 0;
        player.RulesChanged += () => changes++;
        PumpUntil(() => player.TrackerPreset is not null);

        Assert.Equal(TrackerPreset.NoneThenGame, player.TrackerPreset);
        Assert.Equal(CheckInfo.Off, player.CheckInfo);

        _engine!.SubmitCommand("/rule tracker all");
        _engine.SubmitCommand("/rule check-info always");
        PumpUntil(() => player.TrackerPreset == TrackerPreset.All && player.CheckInfo == CheckInfo.Always);

        Assert.Equal(TrackerPreset.All, player.TrackerPreset);
        Assert.Equal(CheckInfo.Always, player.CheckInfo);
        Assert.True(changes >= 2);
        Assert.False(player.DiscoveredAreas);

        var before = changes;
        _engine.SubmitCommand("/rule discovered-areas on");
        PumpUntil(() => player.DiscoveredAreas == true);
        Assert.True(changes > before);
    }
}
