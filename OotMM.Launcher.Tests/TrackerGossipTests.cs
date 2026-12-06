using OotMM.Core;
using OotMM.Launcher.ViewModels;

namespace OotMM.Launcher.Tests;

public sealed class TrackerGossipTests
{
    private static CheckRowViewModel Row(string tag, string id, string region, bool collected = false) =>
        new(tag, $"{tag} {id}", "item", id) { InLogic = true, Region = region, Collected = collected, Places = [region] };

    private static GossipHint Hint(GossipHintKind kind, uint key, string text, string region = "", int world = 1,
                                   string regionText = "") =>
        new(Game.Oot, key, "OOT Gossip " + key, kind, text)
        {
            Region = region.Length > 0 ? new GossipHintRegion(region, regionText, world) : null,
        };

    private static readonly GossipHint[] Read =
    [
        Hint(GossipHintKind.Path, 1, "They say that %rLost Woods%w is on the way.", "OOT_LOST_WOODS",
             regionText: "%rLost Woods%w") with { PathText = "%gWay of the Hero%w" },
        Hint(GossipHintKind.Foolish, 2, "They say that the %rKakariko%w is a foolish choice.", "OOT_KAKARIKO",
             regionText: "the %rKakariko%w"),
        Hint(GossipHintKind.ItemExact, 3, "They say that the target gives the %bHookshot%w.") with
        {
            CheckWorld = 1, Checks = [new GossipHintCheck(Game.Oot, "OOT_TARGET", "Hookshot")],
        },
        Hint(GossipHintKind.Foolish, 4, "They say that Player 2's Clock Town is a foolish choice.", "MM_CLOCK_TOWN",
             world: 2, regionText: "Clock Town"),
        Hint(GossipHintKind.Junk, 5, "They say that you are pretty."),
    ];

    private static TrackerScope Scope(bool hints = true, TrackerLevel level = TrackerLevel.Game) =>
        TrackerScope.Empty with
        {
            Oot = level, Mm = level, OotHints = hints, MmHints = hints, CurrentGame = Game.Oot,
            CurrentPlaceId = "OOT_MARKET", OotUnlockStone = level == TrackerLevel.Game ? "" : "OoT Stone of Agony",
            Areas = true,
        };

    private static TrackerTabViewModel Tracker(TrackerScope? scope = null, params string[] marked)
    {
        var tracker = new TrackerTabViewModel { HideCollected = false, OnlyInLogic = false };
        tracker.SetChecks(
        [
            Row("OOT", "OOT_LW_A", "OOT_LOST_WOODS"),
            Row("OOT", "OOT_LW_B", "OOT_LOST_WOODS", collected: true),
            Row("OOT", "OOT_KAK", "OOT_KAKARIKO"),
            Row("OOT", "OOT_TARGET", "OOT_MARKET"),
            Row("MM", "MM_CT", "MM_CLOCK_TOWN"),
            Row("MM", "MM_WF", "MM_WOODFALL"),
        ]);
        tracker.SetScope(scope ?? Scope());
        tracker.SetGossip(GossipHintFacts.From(Read, 1), marked.ToHashSet());
        Show(tracker, TrackerView.Both);
        return tracker;
    }

    private static void Show(TrackerTabViewModel tracker, TrackerView view) =>
        tracker.ViewIndex = Array.IndexOf(tracker.ViewLabels.Split('|'), TrackerRules.ViewLabel(view));

    private static int Bit(TrackerTabViewModel tracker, string label)
    {
        var index = Array.FindIndex(tracker.GossipLabels.Split('|'), entry => entry.StartsWith(label));
        return 1 << int.Parse(tracker.GossipBits.Split('|')[index]);
    }

    private static CheckRowViewModel Find(TrackerTabViewModel tracker, string id) =>
        tracker.VisibleChecks.Single(row => row.CheckId == id);

    private static IEnumerable<string> Visible(TrackerTabViewModel tracker) =>
        tracker.VisibleChecks.Select(row => row.CheckId).Order();

    private static int RowOf(TrackerTabViewModel tracker, string text) =>
        tracker.GossipRows.ToList().FindIndex(row => row.Sentence.Contains(text));

    [Fact]
    public void RowsCarryTheMarksOfHintsAboutOurWorld()
    {
        var tracker = Tracker(marked: "mm:MM_WF");

        Assert.Equal("Way of the Hero", Find(tracker, "OOT_LW_A").PathTag);
        Assert.Equal("", Find(tracker, "OOT_LW_B").PathTag);
        Assert.Equal("foolish", Find(tracker, "OOT_KAK").FoolishTag);
        Assert.Equal("Hint: Hookshot", Find(tracker, "OOT_TARGET").ItemHint);
        Assert.Equal("", Find(tracker, "MM_CT").FoolishTag);
        Assert.Equal("marked foolish", Find(tracker, "MM_WF").FoolishTag);
    }

    [Fact]
    public void MarksWaitForTheSessionToShowHints()
    {
        var tracker = Tracker(Scope(hints: false), "mm:MM_WF");

        Assert.False(tracker.ShowGossipFilter);
        Assert.Equal("", Find(tracker, "OOT_LW_A").PathTag);
        Assert.Equal("", Find(tracker, "OOT_KAK").FoolishTag);
        Assert.Equal("marked foolish", Find(tracker, "MM_WF").FoolishTag);
    }

    [Fact]
    public void TheDropdownCountsOpenChecksAndCombinesItsChoices()
    {
        var tracker = Tracker();

        Assert.True(tracker.ShowGossipFilter);
        Assert.Equal("Any check|Needed areas (1)|Hinted items (1)|Hide foolish (1)|See read hints (4)…",
                     tracker.GossipLabels);

        tracker.GossipFilterMask = Bit(tracker, "Needed areas") | Bit(tracker, "Hinted items");
        Assert.Equal(["OOT_LW_A", "OOT_LW_B", "OOT_TARGET"], Visible(tracker));
        Assert.Equal("Needed areas, Hinted items", tracker.GossipSummary);

        tracker.GossipFilterMask = Bit(tracker, "Hide foolish");
        Assert.DoesNotContain("OOT_KAK", Visible(tracker));
        Assert.Equal("No foolish", tracker.GossipSummary);

        tracker.SetScope(Scope(hints: false));
        Assert.False(tracker.ShowGossipFilter);
        Assert.Equal(0, tracker.GossipFilterMask);
        Assert.Contains("OOT_KAK", Visible(tracker));
    }

    [Fact]
    public void AStoneSwitchesOnlyItsGameFromHintsToContents()
    {
        var tracker = Tracker(marked: "oot:OOT_KAK");
        tracker.SetScope(Scope() with { OotHints = false, OotContents = true });

        Assert.Equal("", Find(tracker, "OOT_LW_A").PathTag);
        Assert.Equal("", Find(tracker, "OOT_TARGET").ItemHint);
        Assert.Equal("marked foolish", Find(tracker, "OOT_KAK").FoolishTag);
        Assert.True(tracker.ShowOotContentFilter);
        Assert.True(tracker.ShowGossipFilter);
        Assert.Equal("Any check|See read hints (4)…", tracker.GossipLabels);

        tracker.SetScope(Scope() with { OotHints = false, MmHints = false, OotContents = true, MmContents = true });
        Assert.False(tracker.ShowGossipFilter);
    }

    [Fact]
    public void TheHintListGroupsMergedHintsAndHidesJunk()
    {
        var tracker = Tracker();
        tracker.GossipFilterMask = -1;

        Assert.True(tracker.GossipListOpen);
        Assert.Equal(["Paths", "Foolish", "Items", "Other players' worlds"],
                     tracker.GossipRows.Where(row => row.Heading.Length > 0).Select(row => row.Heading));
        Assert.Contains("<a href=\"region\">the <span style=\"color:#EB6657\">Kakariko</span></a>",
                        tracker.GossipRows[RowOf(tracker, "foolish choice")].Sentence);
        Assert.DoesNotContain("href", tracker.GossipRows[RowOf(tracker, "Player 2")].Sentence);
        Assert.True(tracker.GossipRows[RowOf(tracker, "target")].CanShowCheck);
        Assert.Equal("1 junk hint not listed.", tracker.GossipJunkText);
    }

    [Fact]
    public void SharedHintsNameWhoGaveThemAndWhoWasGivenThem()
    {
        var tracker = Tracker();
        var given = Read[1];
        var other = Read[3];
        tracker.SetGossip(GossipHintFacts.From(Read, 1, hint => hint == given ? 2 : 0, hint => hint == other ? 2 : 0),
                          new HashSet<string>());
        tracker.GossipFilterMask = -1;

        Assert.Equal("Player 2 at their Gossip 2", tracker.GossipRows[RowOf(tracker, "foolish choice")].Stones);
        Assert.EndsWith(" · sent to Player 2", tracker.GossipRows[RowOf(tracker, "Clock Town")].Stones);
        Assert.Equal("Gossip 1", tracker.GossipRows[RowOf(tracker, "on the way")].Stones);
    }

    [Fact]
    public void ARegionLinkShowsOnlyThatRegionUntilItIsCleared()
    {
        var tracker = Tracker();
        tracker.HideMarkedFoolish = true;
        tracker.ShowGossipRegion(RowOf(tracker, "Kakariko"));

        Assert.False(tracker.GossipListOpen);
        Assert.Equal(["OOT_KAK"], Visible(tracker));
        Assert.Equal("Kakariko", tracker.GossipSummary);
        Assert.EndsWith("|Only Kakariko|See read hints (4)…", tracker.GossipLabels);

        tracker.ShowAllMatches();
        Assert.False(tracker.HideMarkedFoolish);
        Assert.Equal("Any check", tracker.GossipSummary);
        Assert.Equal(6, tracker.VisibleChecks.Count);
    }

    [Fact]
    public void ARegionInAGameShowingContentsKeepsItsFilterUntilCleared()
    {
        var tracker = Tracker(Scope() with { MmHints = false, MmContents = true });
        tracker.SetGossip(GossipHintFacts.From(
        [
            .. Read,
            Hint(GossipHintKind.Foolish, 6, "They say that %rWoodfall%w is a foolish choice.", "MM_WOODFALL",
                 regionText: "%rWoodfall%w"),
        ], 1), new HashSet<string>());
        Show(tracker, TrackerView.Oot);
        tracker.ShowGossipRegion(RowOf(tracker, "Woodfall"));

        Assert.Equal(TrackerRules.ViewLabel(TrackerView.Mm), tracker.ViewLabel);
        Assert.Equal(["MM_WF"], Visible(tracker));
        Assert.True(tracker.ShowGossipFilter);
        Assert.Equal("Woodfall", tracker.GossipSummary);

        tracker.GossipFilterMask = 0;
        Assert.False(tracker.ShowGossipFilter);
        Assert.Equal(["MM_CT", "MM_WF"], Visible(tracker));
    }

    [Fact]
    public void ForgottenHintsTakeTheirSelectionsWithThem()
    {
        var tracker = Tracker();
        tracker.GossipFilterMask = Bit(tracker, "Needed areas");
        tracker.SetGossip(GossipHintFacts.Empty, new HashSet<string>());

        Assert.False(tracker.ShowGossipFilter);
        Assert.Equal(0, tracker.GossipFilterMask);
        Assert.Equal(6, tracker.VisibleChecks.Count);
    }

    [Fact]
    public void MarkingFindsTheRowByKeyAndSkipsCollectedChecks()
    {
        var tracker = Tracker(marked: "oot:OOT_KAK");
        var calls = new List<(string, bool)>();
        typeof(TrackerTabViewModel).GetProperty("FoolishMarker", System.Reflection.BindingFlags.Instance
                                                                 | System.Reflection.BindingFlags.NonPublic)!
            .SetValue(tracker, new Func<string, bool, bool>((key, marked) =>
            {
                calls.Add((key, marked));
                return true;
            }));

        tracker.ToggleFoolish("OOT:OOT_KAK");
        tracker.ToggleFoolish("OOT:OOT_TARGET");
        tracker.ToggleFoolish("OOT:OOT_LW_B");
        tracker.ToggleFoolish("OOT:OOT_MISSING");

        Assert.Equal([("oot:OOT_KAK", false), ("oot:OOT_TARGET", true)], calls);
    }

    [Fact]
    public void ShowCheckSearchesForItAndAsksTheViewToFlashIt()
    {
        var tracker = Tracker(marked: "oot:OOT_TARGET");
        tracker.HideMarkedFoolish = true;
        tracker.ShowGossipRegion(RowOf(tracker, "Kakariko"));
        tracker.GossipFilterMask |= Bit(tracker, "Needed areas");
        tracker.ShowGossipCheck(RowOf(tracker, "target"));

        Assert.Equal("OOT_TARGET", tracker.FilterText);
        Assert.Equal(["OOT_TARGET"], Visible(tracker));
        Assert.Equal("OOT:OOT_TARGET", tracker.FlashKey);
        Assert.Equal("Any check", tracker.GossipSummary);
        Assert.False(tracker.HideMarkedFoolish);
    }

    [Fact]
    public void ARuleLimitedToTheAreaExplainsWhatWouldShowMore()
    {
        var tracker = Tracker(Scope(level: TrackerLevel.Area));
        tracker.ShowGossipRegion(RowOf(tracker, "Kakariko"));
        Assert.Equal("Find the OoT Stone of Agony to see that place.", tracker.GossipNotice);
        Assert.Equal("Any check", tracker.GossipSummary);

        tracker.ClearGossipNotice();
        tracker.ShowGossipCheck(RowOf(tracker, "target"));
        Assert.Equal("", tracker.GossipNotice);
        Assert.Equal(["OOT_TARGET"], Visible(tracker));
    }

    [Fact]
    public void TheHideMarkedChoiceAppearsWithMarkedChecks()
    {
        var tracker = Tracker(null, "mm:MM_WF", "oot:OOT_LW_B");

        Assert.True(tracker.ShowHideMarked);
        Assert.Equal("Hide checks you marked foolish (1)", tracker.HideMarkedText);
        tracker.HideMarkedFoolish = true;
        Assert.DoesNotContain("MM_WF", Visible(tracker));
        Assert.Contains("OOT_LW_B", Visible(tracker));
        Assert.False(Tracker().ShowHideMarked);
    }
}
