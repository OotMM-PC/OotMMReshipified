using OotMM.Core;
using OotMM.Launcher.ViewModels;

namespace OotMM.Launcher.Tests;

public sealed class TrackerAreaTests
{
    private static CheckRowViewModel Row(string id, string place) =>
        new("OOT", id, "item", id) { InLogic = true, Places = [place] };

    private static readonly Dictionary<string, string> Names = new()
    {
        ["OOT_HYRULE_FIELD"] = "Hyrule Field", ["OOT_GROTTOS:i0"] = "Grotto", ["OOT_MARKET"] = "Market",
    };

    private static TrackerArea Around(string place, CurrentAreaMode mode, bool discoveredOnly) => (place, mode, discoveredOnly) switch
    {
        (_, CurrentAreaMode.Place, _) => new(Names[place], new HashSet<string> { place }),
        ("OOT_HYRULE_FIELD" or "OOT_GROTTOS:i0", _, true) => new("Hyrule Field", new HashSet<string> { "OOT_HYRULE_FIELD", place }),
        ("OOT_HYRULE_FIELD" or "OOT_GROTTOS:i0", CurrentAreaMode.Doors, _) => new("Hyrule Field", new HashSet<string> { "OOT_HYRULE_FIELD", "OOT_GROTTOS:i0" }),
        ("OOT_HYRULE_FIELD" or "OOT_GROTTOS:i0", CurrentAreaMode.Nearby, _) =>
            new("Hyrule Field and nearby", new HashSet<string> { "OOT_HYRULE_FIELD", "OOT_GROTTOS:i0", "OOT_MARKET" }),
        _ => new(Names[place], new HashSet<string> { place }),
    };

    private static TrackerTabViewModel Tracker(TrackerTabViewModel? tracker = null)
    {
        tracker ??= new TrackerTabViewModel();
        tracker.SetChecks([Row("field", "OOT_HYRULE_FIELD"), Row("grotto", "OOT_GROTTOS:i0"), Row("market", "OOT_MARKET")]);
        tracker.UpdateStats(0, solverLoaded: true, isMultiworld: false);
        tracker.SetAreaSource(Around);
        return tracker;
    }

    private static TrackerScope At(string place, string name) =>
        TrackerScope.Empty with
        {
            Oot = TrackerLevel.Area, Mm = TrackerLevel.Area, CurrentGame = Game.Oot,
            CurrentPlaceId = place, CurrentPlaceName = name, Areas = true,
        };

    private static string[] Visible(TrackerTabViewModel tracker) => tracker.VisibleChecks.Select(c => c.CheckId).Order().ToArray();

    [Fact]
    public void CurrentAreaCoversThePlacesBehindItsDoors()
    {
        var tracker = Tracker();
        tracker.SetScope(At("OOT_HYRULE_FIELD", "Hyrule Field"));
        Assert.Equal(["field", "grotto"], Visible(tracker));
        Assert.Equal("2 in logic in Hyrule Field", tracker.InLogicText);

        tracker.SetScope(At("OOT_GROTTOS:i0", "Grotto"));
        Assert.Equal(["field", "grotto"], Visible(tracker));
        Assert.Equal("2 in logic in Hyrule Field", tracker.InLogicText);

        tracker.SetScope(At("OOT_MARKET", "Market"));
        Assert.Equal(["market"], Visible(tracker));
        Assert.Equal("1 in logic in Market", tracker.InLogicText);
    }

    [Fact]
    public void TheCurrentAreaDropdownStartsAtDoorsAndSwitchesModes()
    {
        var settings = new OotMM.Launcher.Models.UiSettings();
        var runtime = RuntimeViewModel.CreatePreview(settings, new SessionRulesViewModel(settings, () => false, () => null), () => { }, _ => { }, _ => { }, 1.0);
        Assert.Equal((int)CurrentAreaMode.Doors, runtime.Options.CurrentAreaIndex);
        var tracker = Tracker(runtime.Tracker);
        tracker.SetScope(At("OOT_GROTTOS:i0", "Grotto"));
        Assert.Equal(["field", "grotto"], Visible(tracker));

        runtime.Options.CurrentAreaIndex = (int)CurrentAreaMode.Place;
        Assert.Equal((int)CurrentAreaMode.Place, settings.CurrentArea);
        Assert.Equal(["grotto"], Visible(tracker));
        Assert.Equal("1 in logic in Grotto", tracker.InLogicText);

        runtime.Options.CurrentAreaIndex = (int)CurrentAreaMode.Nearby;
        Assert.Equal(["field", "grotto", "market"], Visible(tracker));
        Assert.Equal("3 in logic in Hyrule Field and nearby", tracker.InLogicText);

        runtime.Options.CurrentAreaIndex = 9;
        Assert.Equal((int)CurrentAreaMode.Nearby, runtime.Options.CurrentAreaIndex);

        runtime.Options.CurrentAreaIndex = (int)CurrentAreaMode.Doors;
        Assert.Equal(["field", "grotto"], Visible(tracker));
    }

    [Fact]
    public void TheDiscoveredAreasRuleAndNewEntrancesRebuildTheArea()
    {
        var tracker = Tracker();
        tracker.SetScope(At("OOT_HYRULE_FIELD", "Hyrule Field"));
        Assert.Equal(["field", "grotto"], Visible(tracker));

        tracker.SetScope(At("OOT_HYRULE_FIELD", "Hyrule Field") with { DiscoveredAreas = true });
        Assert.Equal(["field"], Visible(tracker));

        var calls = 0;
        tracker.SetAreaSource((place, mode, discoveredOnly) => { calls++; return Around(place, mode, discoveredOnly); });
        tracker.SetScope(At("OOT_HYRULE_FIELD", "Hyrule Field") with { DiscoveredAreas = true, AreaRevision = 1 });
        Assert.Equal(2, calls);
    }

    [Fact]
    public void WithoutAreaDataOnlyThePlaceCounts()
    {
        var tracker = Tracker();
        tracker.SetAreaSource(null);
        tracker.SetScope(At("OOT_HYRULE_FIELD", "Hyrule Field"));
        Assert.Equal(["field"], Visible(tracker));
    }
}
