using OotMM.Core;
using OotMM.Launcher.ViewModels;

namespace OotMM.Launcher.Tests;

public sealed class TrackerViewTests
{
    private static CheckRowViewModel Row(string tag, string id, string place, bool inLogic = true) =>
        new(tag, id, "item", id) { InLogic = inLogic, Places = [place] };

    private static TrackerTabViewModel Tracker()
    {
        var tracker = new TrackerTabViewModel();
        tracker.SetChecks(
        [
            Row("OOT", "kf-1", "OOT_KOKIRI_FOREST"),
            Row("OOT", "kf-2", "OOT_KOKIRI_FOREST", inLogic: false),
            Row("OOT", "dt-1", "dungeon:DT"),
            Row("MM", "sct-1", "MM_CLOCK_TOWN_SOUTH"),
            Row("MM", "gossip", "MM_GROTTOS:r0"),
        ]);
        tracker.UpdateStats(0, solverLoaded: true, isMultiworld: false);
        return tracker;
    }

    private static TrackerScope At(TrackerLevel oot, TrackerLevel mm, Game? game, string? place, string name = "") =>
        TrackerScope.Empty with { Oot = oot, Mm = mm, CurrentGame = game, CurrentPlaceId = place, CurrentPlaceName = name, Areas = true };

    private static string[] Views(TrackerTabViewModel tracker) =>
        tracker.ViewLabels.Length == 0 ? [] : tracker.ViewLabels.Split('|');

    [Fact]
    public void AreaViewListsOnlyTheChecksOfThePlaceTheGameReports()
    {
        var tracker = Tracker();
        tracker.SetScope(At(TrackerLevel.Area, TrackerLevel.Area, Game.Oot, "OOT_KOKIRI_FOREST", "Kokiri Forest"));

        Assert.Equal(["Current area"], Views(tracker));
        Assert.False(tracker.ShowViewPicker);
        Assert.Equal("Current area", tracker.ViewLabel);
        Assert.Equal(["kf-1"], tracker.VisibleChecks.Select(c => c.CheckId));
        Assert.Equal("1 in logic in Kokiri Forest", tracker.InLogicText);

        tracker.SetScope(At(TrackerLevel.Area, TrackerLevel.Area, Game.Mm, "MM_GROTTOS:r0", "Gossip Grotto"));

        Assert.Equal(["gossip"], tracker.VisibleChecks.Select(c => c.CheckId));
    }

    [Fact]
    public void AnAreaWithoutChecksSaysSo()
    {
        var tracker = Tracker();
        tracker.SetScope(At(TrackerLevel.Area, TrackerLevel.Area, Game.Oot, "OOT_LON_LON_RANCH", "Lon Lon Ranch"));

        Assert.Empty(tracker.VisibleChecks);
        Assert.Equal("No checks in this area.", tracker.EmptyListText);
        Assert.Equal("0 in logic in Lon Lon Ranch", tracker.InLogicText);
    }

    [Fact]
    public void WithoutAReportedPlaceTheTrackerWaits()
    {
        var tracker = Tracker();
        tracker.SetScope(At(TrackerLevel.Area, TrackerLevel.Area, null, null) with { Waiting = true });

        Assert.False(tracker.HasView);
        Assert.Empty(Views(tracker));
        Assert.Empty(tracker.VisibleChecks);
        Assert.Equal("Waiting for the game to say where you are.", tracker.WaitingText);

        tracker.SetScope(At(TrackerLevel.None, TrackerLevel.None, Game.Oot, "OOT_KOKIRI_FOREST"));
        Assert.False(tracker.HasView);
        Assert.Equal("Nothing to track yet.", tracker.WaitingText);
    }

    [Fact]
    public void GameLevelOffersEveryViewThatGameAllows()
    {
        var tracker = Tracker();
        tracker.SetScope(At(TrackerLevel.Game, TrackerLevel.Area, Game.Mm, "MM_CLOCK_TOWN_SOUTH", "South Clock Town"));
        Assert.Equal(["Current area", "Ocarina of Time"], Views(tracker));

        tracker.SetScope(At(TrackerLevel.Game, TrackerLevel.Game, Game.Mm, "MM_CLOCK_TOWN_SOUTH", "South Clock Town"));
        Assert.Equal(["Current area", "Current game", "Ocarina of Time", "Majora's Mask", "Both games"], Views(tracker));

        tracker.ViewIndex = 1;
        Assert.Equal(["sct-1", "gossip"], tracker.VisibleChecks.Select(c => c.CheckId));
        Assert.Equal("2 in logic in Majora's Mask", tracker.InLogicText);

        tracker.ViewIndex = 2;
        Assert.Equal("2 in logic in Ocarina of Time", tracker.InLogicText);

        tracker.ViewIndex = 4;
        Assert.Equal(4, tracker.VisibleChecks.Count);
        Assert.Equal("4 checks in logic right now", tracker.InLogicText);
    }

    [Fact]
    public void ALostViewFallsBackAndThePlayersChoiceReturnsWithIt()
    {
        var tracker = Tracker();
        var both = At(TrackerLevel.Game, TrackerLevel.Game, Game.Oot, "OOT_KOKIRI_FOREST", "Kokiri Forest");
        tracker.SetScope(both);
        tracker.ViewIndex = Array.IndexOf(Views(tracker), "Majora's Mask");

        tracker.SetScope(both with { Mm = TrackerLevel.Area });
        Assert.Equal("Current area", tracker.ViewLabel);

        tracker.SetScope(both);
        Assert.Equal("Majora's Mask", tracker.ViewLabel);
    }

    [Fact]
    public void WalkingToAnotherAreaReturnsTheListToTheTopOnlyInTheAreaView()
    {
        var tracker = Tracker();
        var forest = At(TrackerLevel.Game, TrackerLevel.Game, Game.Oot, "OOT_KOKIRI_FOREST", "Kokiri Forest");
        tracker.SetScope(forest);
        var token = tracker.ScrollResetToken;

        tracker.SetScope(forest with { CurrentPlaceId = "dungeon:DT", CurrentPlaceName = "Deku Tree" });
        Assert.NotEqual(token, tracker.ScrollResetToken);

        tracker.ViewIndex = Array.IndexOf(Views(tracker), "Current game");
        token = tracker.ScrollResetToken;
        tracker.SetScope(forest);
        Assert.Equal(token, tracker.ScrollResetToken);

        tracker.SetScope(forest with { CurrentGame = Game.Mm, CurrentPlaceId = "MM_CLOCK_TOWN_SOUTH" });
        Assert.NotEqual(token, tracker.ScrollResetToken);
    }

    [Fact]
    public void NoticesAreShownAsGiven()
    {
        var tracker = Tracker();
        tracker.SetScope(TrackerScope.Empty with { Notes = "Find the OoT Stone of Agony to see all of Ocarina of Time." });

        Assert.Equal("Find the OoT Stone of Agony to see all of Ocarina of Time.", tracker.NoticeText);
    }
}
