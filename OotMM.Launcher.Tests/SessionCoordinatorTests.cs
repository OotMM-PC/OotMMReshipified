using System.Reflection;
using OotMM.Core;
using OotMM.Launcher.Session;

namespace OotMM.Launcher.Tests;

public sealed class SessionCoordinatorTests
{
    [Theory]
    [InlineData(0u, "Fairy Ocarina")]
    [InlineData(1u, "Ocarina of Time")]
    public void CollectionLogUsesTheDurableResolvedTierWithoutLoggingRetries(uint prior, string expected)
    {
        var directory = Path.Combine(Path.GetTempPath(), "ootmm-reward-log-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        try
        {
            using var coordinator = new SessionCoordinator(RewardSession(directory), startingGame: Game.Mm);
            var inventory = (SessionInventory)typeof(SessionCoordinator)
                .GetField("_inventory", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(coordinator)!;
            Assert.True(inventory.TrySetDebugValue("OOT_OCARINA", prior));
            var messages = new List<string>();
            coordinator.EventLogged += messages.Add;

            Invoke(coordinator, "HandleCheckCollected", "mm:MM_REWARD_ALIAS", true);
            Invoke(coordinator, "HandleCheckCollected", "mm:MM_REWARD", true);

            Assert.Equal($"[MM] Reward: found {expected}", Assert.Single(messages));
            Assert.Equal(expected, Rewards(coordinator)["mm:MM_REWARD"].Name);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void CheckRewardRetryAndReopenPreserveTheOriginallyResolvedTier()
    {
        var directory = Path.Combine(Path.GetTempPath(), "ootmm-reward-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        try
        {
            var session = RewardSession(directory);
            using (var coordinator = new SessionCoordinator(session, startingGame: Game.Mm))
            {
                Invoke(coordinator, "HandleCheckCollected", "mm:MM_REWARD", true);
                Assert.Single(coordinator.CompletedChecks);
                var inventory = (SessionInventory)typeof(SessionCoordinator)
                    .GetField("_inventory", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(coordinator)!;
                Assert.True(inventory.TrySetDebugValue("OOT_OCARINA", 2));
                Invoke(coordinator, "HandleCheckCollected", "mm:MM_REWARD", true);
                Assert.Single(coordinator.CompletedChecks);
                Assert.Equal("Fairy Ocarina", Rewards(coordinator)["mm:MM_REWARD"].Name);
            }
            using var reopened = new SessionCoordinator(session, startingGame: Game.Mm);
            Invoke(reopened, "SyncCompletedFromState", true);
            Invoke(reopened, "HandleCheckCollected", "mm:MM_REWARD", true);
            Assert.Single(reopened.CompletedChecks);
            Assert.Equal("Fairy Ocarina", Rewards(reopened)["mm:MM_REWARD"].Name);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void CheckRewardRejectsAnotherGamesRequestAndFailedDurability()
    {
        var directory = Path.Combine(Path.GetTempPath(), "ootmm-reward-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        try
        {
            var session = RewardSession(directory);
            using var coordinator = new SessionCoordinator(session, startingGame: Game.Oot);
            Invoke(coordinator, "HandleCheckCollected", "mm:MM_REWARD", true);
            Assert.Empty(coordinator.CompletedChecks);
            Assert.Empty(Rewards(coordinator));
            var blocker = Path.Combine(directory, "blocker");
            File.WriteAllText(blocker, "file blocks state directory");
            typeof(OotMM.Core.Session).GetProperty("StatePath")!.SetValue(session, Path.Combine(blocker, "state.json"));
            Invoke(coordinator, "HandleCheckCollected", "mm:MM_REWARD", false);
            Assert.Empty(coordinator.CompletedChecks);
            Assert.Empty(Rewards(coordinator));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void ACheckThatCouldNotBeSavedIsRetriedUntilItIsRecorded()
    {
        var directory = Path.Combine(Path.GetTempPath(), "ootmm-reward-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        try
        {
            var session = RewardSession(directory);
            var statePath = session.StatePath;
            using var coordinator = new SessionCoordinator(session, startingGame: Game.Mm);
            var messages = new List<string>();
            coordinator.EventLogged += messages.Add;
            var blocker = Path.Combine(directory, "blocker");
            File.WriteAllText(blocker, "file blocks state directory");
            typeof(OotMM.Core.Session).GetProperty("StatePath")!.SetValue(session, Path.Combine(blocker, "state.json"));

            Assert.False((bool)InvokeResult(coordinator, "HandleCheckCollected", "mm:MM_REWARD_ALIAS", true));
            Invoke(coordinator, "QueueUnsavedCheck", "mm:MM_REWARD_ALIAS", true);
            Invoke(coordinator, "RetryUnsavedChecks");
            Assert.Empty(coordinator.CompletedChecks);
            Assert.Single(UnsavedChecks(coordinator));

            typeof(OotMM.Core.Session).GetProperty("StatePath")!.SetValue(session, statePath);
            Invoke(coordinator, "RetryUnsavedChecks");

            Assert.Equal(["mm:MM_REWARD"], coordinator.CompletedChecks);
            Assert.Equal("Fairy Ocarina", Rewards(coordinator)["mm:MM_REWARD"].Name);
            Assert.Empty(UnsavedChecks(coordinator));
            Assert.Contains("mm:MM_REWARD", File.ReadAllText(statePath));
            Assert.Equal(["Could not save progress to disk.", "Progress saved again.", "[MM] Reward: found Fairy Ocarina"], messages);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void ARetriedCheckFromAGameNoLongerRunningIsRecordedWithoutAPrompt()
    {
        var directory = Path.Combine(Path.GetTempPath(), "ootmm-reward-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        try
        {
            using var coordinator = new SessionCoordinator(RewardSession(directory), startingGame: Game.Oot);
            Invoke(coordinator, "QueueUnsavedCheck", "mm:MM_REWARD", true);
            Invoke(coordinator, "RetryUnsavedChecks");

            Assert.Equal(["mm:MM_REWARD"], coordinator.CompletedChecks);
            Assert.Empty(UnsavedChecks(coordinator));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static System.Collections.ICollection UnsavedChecks(SessionCoordinator coordinator) =>
        (System.Collections.ICollection)typeof(SessionCoordinator)
            .GetField("_unsavedChecks", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(coordinator)!;

    private static object InvokeResult(SessionCoordinator coordinator, string method, params object[] args) =>
        typeof(SessionCoordinator).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(coordinator, args)!;

    [Fact]
    public void CheckAliasesResolveOnceToTheCanonicalDurableReward()
    {
        var directory = Path.Combine(Path.GetTempPath(), "ootmm-reward-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        try
        {
            var session = RewardSession(directory);
            using (var coordinator = new SessionCoordinator(session, startingGame: Game.Mm))
            {
                Invoke(coordinator, "HandleCheckCollected", "mm:MM_REWARD_ALIAS", true);
                Invoke(coordinator, "HandleCheckCollected", "mm:Reward", true);
                Invoke(coordinator, "HandleCheckCollected", "mm:MM_REWARD", true);
                Assert.Equal(["mm:MM_REWARD"], coordinator.CompletedChecks);
                Assert.Single(Rewards(coordinator));
                Assert.Equal("Fairy Ocarina", Rewards(coordinator)["mm:MM_REWARD"].Name);
                var inventory = (SessionInventory)typeof(SessionCoordinator)
                    .GetField("_inventory", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(coordinator)!;
                Invoke(coordinator, "ReconcileInventory");
                Assert.Equal(1u, inventory.Items["OOT_OCARINA"]);
            }
            using var reopened = new SessionCoordinator(session, startingGame: Game.Mm);
            Invoke(reopened, "SyncCompletedFromState", true);
            Invoke(reopened, "HandleCheckCollected", "mm:MM_REWARD_ALIAS", true);
            Assert.Equal(["mm:MM_REWARD"], reopened.CompletedChecks);
            Assert.Equal("Fairy Ocarina", Rewards(reopened)["mm:MM_REWARD"].Name);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void CheckRewardCannotAcceptAPlacementFromAnotherProgressionWorld()
    {
        var directory = Path.Combine(Path.GetTempPath(), "ootmm-reward-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        try
        {
            var session = RewardSession(directory, sourcePlayer: 2);
            using var coordinator = new SessionCoordinator(session, startingGame: Game.Mm);
            Invoke(coordinator, "HandleCheckCollected", "mm:MM_REWARD", true);
            Invoke(coordinator, "HandleCheckCollected", "mm:MM_REWARD_ALIAS", false);
            Assert.Empty(coordinator.CompletedChecks);
            Assert.Empty(Rewards(coordinator));
            Assert.False(File.Exists(session.StatePath));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void LegacyAliasesAndMalformedResolutionDoNotLoseValidDurableProgress()
    {
        var directory = Path.Combine(Path.GetTempPath(), "ootmm-reward-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        try
        {
            var session = RewardSession(directory);
            File.WriteAllText(session.StatePath, """
                {"completedChecks":["mm:MM_REWARD_ALIAS","mm:Reward","mm:UNKNOWN"],
                 "resolvedCheckRewards":{
                   "mm:Reward":7,
                   "mm:MM_REWARD":{"Game":0,"Id":"OOT_OCARINA","Name":null},
                   "mm:MM_REWARD_ALIAS":{"Game":0,"Id":"OOT_OCARINA","Name":"Fairy Ocarina"}}}
                """);
            using var coordinator = new SessionCoordinator(session, startingGame: Game.Mm);
            Invoke(coordinator, "SyncCompletedFromState", true);
            Assert.Equal(["mm:MM_REWARD"], coordinator.CompletedChecks);
            Assert.Equal("Fairy Ocarina", Rewards(coordinator)["mm:MM_REWARD"].Name);
            Invoke(coordinator, "HandleCheckCollected", "mm:MM_REWARD_ALIAS", true);
            Assert.Single(Rewards(coordinator));
            using var saved = System.Text.Json.JsonDocument.Parse(File.ReadAllText(session.StatePath));
            Assert.Equal("mm:MM_REWARD", saved.RootElement.GetProperty("completedChecks")[0].GetString());
            Assert.Single(saved.RootElement.GetProperty("resolvedCheckRewards").EnumerateObject());
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void ForceUnlockRecordsAndGrantsTheCheckWithoutARestart()
    {
        var directory = Path.Combine(Path.GetTempPath(), "ootmm-force-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        try
        {
            var session = RewardSession(directory);
            using var coordinator = new SessionCoordinator(session, startingGame: Game.Oot);
            var inventory = (SessionInventory)typeof(SessionCoordinator)
                .GetField("_inventory", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(coordinator)!;

            Assert.False(coordinator.ForceUnlock("mm:MM_UNKNOWN"));
            Assert.True(coordinator.ForceUnlock("mm:MM_REWARD_ALIAS"));
            Assert.False(coordinator.ForceUnlock("mm:MM_REWARD"));

            Assert.Equal(["mm:MM_REWARD"], coordinator.CompletedChecks);
            Assert.Equal(1u, inventory.Items.GetValueOrDefault("OOT_OCARINA"));
            using var saved = System.Text.Json.JsonDocument.Parse(File.ReadAllText(session.StatePath));
            Assert.Equal("mm:MM_REWARD", saved.RootElement.GetProperty("completedChecks")[0].GetString());
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static OotMM.Core.Session RewardSession(string directory, ushort sourcePlayer = 1,
                                                    IReadOnlyList<TrackerPlace>? places = null,
                                                    IReadOnlyList<GossipHint>? hints = null)
    {
        var seed = new Seed
        {
            Format = Seed.CurrentFormat, GeneratorVersion = Seed.RequiredGeneratorVersion,
            SeedId = "reward-retry",
            Places = places ?? [],
            GossipHints = hints ?? [],
            Placements =
            [
                new(new CheckRef(Game.Mm, "MM_REWARD", "Reward", ["MM_REWARD_ALIAS"], null, "npc", null),
                    new ItemRef(Game.Oot, "OOT_OCARINA", "Progressive Ocarina"), null, 1, sourcePlayer, true),
            ],
        };
        var session = new OotMM.Core.Session
        {
            Seed = seed, SeedPath = "unused-seed.json", OotExe = "unused-soh.exe", MmExe = "unused-2ship.exe",
        };
        typeof(OotMM.Core.Session).GetProperty("StatePath")!.SetValue(session, Path.Combine(directory, "state.json"));
        typeof(OotMM.Core.Session).GetProperty("DebugItemsPath")!.SetValue(session, Path.Combine(directory, "debug.json"));
        return session;
    }

    private static Dictionary<string, ItemRef> Rewards(SessionCoordinator coordinator) =>
        (Dictionary<string, ItemRef>)typeof(SessionCoordinator)
            .GetField("_resolvedCheckRewards", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(coordinator)!;

    private static void Invoke(SessionCoordinator coordinator, string method, params object[] args) =>
        typeof(SessionCoordinator).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(coordinator, args);

    [Fact]
    public void TheCurrentPlaceFollowsLocationReportsUntilGameplayEnds()
    {
        var directory = Path.Combine(Path.GetTempPath(), "ootmm-location-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        try
        {
            var session = RewardSession(directory, places:
            [
                new TrackerPlace("OOT_GROTTOS:i1", Game.Oot, "Grotto One", [new TrackerPlaceScene(Game.Oot, 62)], 1, null, null),
                new TrackerPlace("OOT_GROTTOS:i2", Game.Oot, "Grotto Two", [new TrackerPlaceScene(Game.Oot, 62)], 2, null, null),
                new TrackerPlace("OOT_KOKIRI_FOREST", Game.Oot, "Kokiri Forest", [new TrackerPlaceScene(Game.Oot, 85)], null, null, null),
            ]);
            using var coordinator = new SessionCoordinator(session, startingGame: Game.Oot);
            var changes = 0;
            coordinator.StateChanged += () => changes++;

            Assert.Null(coordinator.CurrentPlace);
            Invoke(coordinator, "HandleLocation", new GameLocation(Game.Oot, 85, 0x0EE));
            Assert.Equal("Kokiri Forest", coordinator.CurrentPlace?.Name);
            Assert.Equal(1, changes);

            Invoke(coordinator, "HandleLocation", new GameLocation(Game.Oot, 85, 0x0EE, 1));
            Assert.Equal(1, changes);
            Assert.Equal(1, coordinator.CurrentLocation?.Room);

            Invoke(coordinator, "HandleLocation", new GameLocation(Game.Oot, 62, 0x05A0, 0, 1));
            Invoke(coordinator, "HandleLocation", new GameLocation(Game.Oot, 62, 0x05A0, 0, 2));
            Assert.Equal("Grotto Two", coordinator.CurrentPlace?.Name);
            Assert.Equal(3, changes);

            Invoke(coordinator, "ClearLocation");
            Invoke(coordinator, "ClearLocation");
            Assert.Null(coordinator.CurrentLocation);
            Assert.Null(coordinator.CurrentPlace);
            Assert.Equal(4, changes);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static readonly GossipHint[] Hints =
    [
        new(Game.Oot, 3, "OOT Gossip Kokiri Forest", GossipHintKind.Foolish, "first"),
        new(Game.Mm, 0x45, "MM Gossip Moon Trial Deku Back", GossipHintKind.Path, "second"),
    ];

    private static void UseStatePath(OotMM.Core.Session session, string path) =>
        typeof(OotMM.Core.Session).GetProperty("StatePath")!.SetValue(session, path);

    [Fact]
    public void ReadHintsAreKeptInReadOrderOnlyOnceSaved()
    {
        var directory = Path.Combine(Path.GetTempPath(), "ootmm-hints-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        try
        {
            var session = RewardSession(directory, hints: Hints);
            var statePath = session.StatePath;
            using (var coordinator = new SessionCoordinator(session, startingGame: Game.Oot))
            {
                var blocker = Path.Combine(directory, "blocker");
                File.WriteAllText(blocker, "file blocks state directory");
                UseStatePath(session, Path.Combine(blocker, "state.json"));
                Invoke(coordinator, "HandleHintRead", Game.Mm, 0x45u, 1ul);
                Assert.Empty(coordinator.ReadHints);
                Assert.Equal(0, coordinator.HintRevision);

                UseStatePath(session, statePath);
                Invoke(coordinator, "HandleHintRead", Game.Mm, 0x45u, 2ul);
                Invoke(coordinator, "HandleHintRead", Game.Oot, 3u, 3ul);
                Invoke(coordinator, "HandleHintRead", Game.Mm, 0x45u, 4ul);
                Invoke(coordinator, "HandleHintRead", Game.Oot, 99u, 5ul);
                Assert.Equal(["second", "first"], coordinator.ReadHints.Select(hint => hint.Text));
                Assert.Equal(2, coordinator.HintRevision);
            }

            using var reopened = new SessionCoordinator(session, startingGame: Game.Oot);
            Invoke(reopened, "SyncCompletedFromState", true);
            Assert.Equal(["second", "first"], reopened.ReadHints.Select(hint => hint.Text));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void FoolishMarksPersistAndRefuseCollectedOrForeignChecks()
    {
        var directory = Path.Combine(Path.GetTempPath(), "ootmm-foolish-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        try
        {
            var session = RewardSession(directory);
            using (var coordinator = new SessionCoordinator(session, startingGame: Game.Oot))
            {
                Assert.False(coordinator.MarkFoolish("mm:MM_UNKNOWN", true));
                Assert.True(coordinator.MarkFoolish("MM:MM_REWARD", true));
                Assert.False(coordinator.MarkFoolish("mm:MM_REWARD", true));
                Assert.Equal(["mm:MM_REWARD"], coordinator.FoolishMarks);
            }

            using (var reopened = new SessionCoordinator(session, startingGame: Game.Oot))
            {
                Invoke(reopened, "SyncCompletedFromState", true);
                Assert.Equal(["mm:MM_REWARD"], reopened.FoolishMarks);
                Assert.True(reopened.MarkFoolish("mm:MM_REWARD", false));
                Assert.True(reopened.ForceUnlock("mm:MM_REWARD"));
                Assert.False(reopened.MarkFoolish("mm:MM_REWARD", true));
                Assert.Empty(reopened.FoolishMarks);
            }
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void SoloResetDropsTheOtherGamesPurchaseVitals()
    {
        var directory = Path.Combine(Path.GetTempPath(), "ootmm-reset-vitals-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        try
        {
            var session = RewardSession(directory, hints: Hints);
            foreach (var (property, file) in new[]
                     {
                         ("SessionDir", ""), ("OotInbox", "oot.inbox"), ("OotOutbox", "oot.outbox"),
                         ("MmInbox", "mm.inbox"), ("MmOutbox", "mm.outbox"),
                         ("OotOutboxCursor", "oot.cursor"), ("MmOutboxCursor", "mm.cursor"),
                     })
            {
                typeof(OotMM.Core.Session).GetProperty(property)!.SetValue(session, Path.Combine(directory, file));
            }
            string[] dropped = ["state.json.vitals.oot", "state.json.vitals.mm", "state.json.vitals.oot.used"];
            foreach (var name in dropped.Append("unrelated.json"))
            {
                File.WriteAllText(Path.Combine(directory, name), "{}");
            }
            using var coordinator = new SessionCoordinator(session, startingGame: Game.Mm);
            Invoke(coordinator, "QueueUnsavedCheck", "mm:MM_REWARD", true);
            Assert.True(coordinator.MarkFoolish("mm:MM_REWARD", true));
            Invoke(coordinator, "HandleHintRead", Game.Oot, 3u, 1ul);
            Assert.Single(coordinator.ReadHints);

            Assert.True(coordinator.ResetSeedProgress());

            Assert.Empty(UnsavedChecks(coordinator));
            Assert.Empty(coordinator.FoolishMarks);
            Assert.Empty(coordinator.ReadHints);
            Assert.All(dropped, name => Assert.False(File.Exists(Path.Combine(directory, name))));
            Assert.True(File.Exists(Path.Combine(directory, "unrelated.json")));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void RefusedMultiworldResetPreservesPendingStartup(int players)
    {
        var seed = new Seed
        {
            Format = Seed.CurrentFormat, GeneratorVersion = Seed.RequiredGeneratorVersion,
            SeedId = "reset-refusal", PlayerCount = (ushort)players,
        };
        var session = new OotMM.Core.Session
        {
            Seed = seed, SeedPath = "unused-seed.json", OotExe = "unused-soh.exe", MmExe = "unused-2ship.exe",
        };
        using var startup = new CancellationTokenSource();
        using var coordinator = new SessionCoordinator(session);
        var field = typeof(SessionCoordinator).GetField("_startupCancellation", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field.SetValue(coordinator, startup);
        var messages = new List<string>();
        coordinator.EventLogged += messages.Add;

        Assert.False(coordinator.ResetSeedProgress());
        Assert.False(startup.IsCancellationRequested);
        Assert.Contains(messages, message => message.StartsWith("Reset refused:"));
    }

    [Theory]
    [InlineData(unchecked((int)0xC0000005), 3, 0, true)]
    [InlineData(unchecked((int)0xC0000005), 3, 1, true)]
    [InlineData(unchecked((int)0xC0000005), 3, 2, false)]
    [InlineData(unchecked((int)0xC0000005), 45, 0, false)]
    [InlineData(0, 3, 0, false)]
    public void StartupCrashesRelaunchTheSameEntryALimitedNumberOfTimes(int exitCode, int seconds, int retries,
                                                                       bool expected)
    {
        Assert.Equal(expected, SessionCoordinator.ShouldRelaunchAfterStartupCrash(
            exitCode, TimeSpan.FromSeconds(seconds), retries));
        Assert.False(SessionCoordinator.ShouldRelaunchAfterStartupCrash(null, TimeSpan.Zero, 0));
    }
}
