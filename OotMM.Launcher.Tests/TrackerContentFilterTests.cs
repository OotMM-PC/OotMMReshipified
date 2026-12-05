using OotMM.Core;
using OotMM.Launcher.ViewModels;

namespace OotMM.Launcher.Tests;

public sealed class TrackerContentFilterTests
{
    private static CheckRowViewModel Row(string tag, string id, ContentClass content, bool required = false,
                                         bool collected = false, bool inLogic = true) =>
        new(tag, id, "item", id) { InLogic = inLogic, Content = content, Required = required, Collected = collected };

    internal static TrackerScope WholeGames(bool ootContents = true, bool mmContents = true) =>
        TrackerScope.Empty with
        {
            Oot = TrackerLevel.Game, Mm = TrackerLevel.Game, OotContents = ootContents, MmContents = mmContents,
        };

    private static TrackerTabViewModel Tracker(bool withRequiredData = false, TrackerScope? scope = null)
    {
        var tracker = new TrackerTabViewModel { HideCollected = false };
        tracker.SetChecks(
        [
            Row("OOT", "oot-major", ContentClass.Major, required: true),
            Row("OOT", "oot-key", ContentClass.Key),
            Row("OOT", "oot-junk", ContentClass.Normal),
            Row("MM", "mm-major", ContentClass.Major),
            Row("MM", "mm-token", ContentClass.Spider),
            Row("MM", "mm-major-done", ContentClass.Major, collected: true),
            Row("MM", "mm-major-far", ContentClass.Major, inLogic: false),
        ], withRequiredData);
        tracker.SetScope(scope ?? WholeGames());
        return tracker;
    }

    private static void Show(TrackerTabViewModel tracker, TrackerView view) =>
        tracker.ViewIndex = Array.IndexOf(tracker.ViewLabels.Split('|'), TrackerRules.ViewLabel(view));

    private static int Bit(string labels, string bits, string label)
    {
        var index = Array.FindIndex(labels.Split('|'), entry => entry == label || entry.StartsWith(label + " ("));
        return index < 0 ? 0 : 1 << int.Parse(bits.Split('|')[index]);
    }

    private static int OotBit(TrackerTabViewModel tracker, string label) =>
        Bit(tracker.OotContentLabels, tracker.OotContentBits, label);

    private static int MmBit(TrackerTabViewModel tracker, string label) =>
        Bit(tracker.MmContentLabels, tracker.MmContentBits, label);

    private static IEnumerable<string> Visible(TrackerTabViewModel tracker) =>
        tracker.VisibleChecks.Select(c => c.CheckId);

    [Fact]
    public void ContentsStayClosedUntilTheScopeAllowsThem()
    {
        var tracker = Tracker(scope: WholeGames(ootContents: false, mmContents: false));
        Show(tracker, TrackerView.Both);
        var majors = 1 << 2;

        tracker.OotContentFilterMask = majors;
        tracker.MmContentFilterMask = majors;

        Assert.False(tracker.ShowOotContentFilter);
        Assert.False(tracker.ShowMmContentFilter);
        Assert.Equal(0, tracker.OotContentFilterMask);
        Assert.Equal(0, tracker.MmContentFilterMask);
        Assert.Equal(6, tracker.VisibleChecks.Count);
    }

    [Fact]
    public void ChoicesDropEmptyKindsButKeepTheOnesSelected()
    {
        var tracker = Tracker();
        Show(tracker, TrackerView.Both);

        Assert.Equal("Any contents|Major items (2)|Skulltula tokens (1)", tracker.MmContentLabels);
        tracker.MmContentFilterMask = MmBit(tracker, "Skulltula tokens");

        tracker.VisibleChecks.First(c => c.CheckId == "mm-token").Collected = true;
        tracker.HideCollected = true;

        Assert.Equal("Any contents|Major items (1)|Skulltula tokens (0)", tracker.MmContentLabels);
        Assert.Equal(MmBit(tracker, "Skulltula tokens"), tracker.MmContentFilterMask);
    }

    [Fact]
    public void CountsFollowTheOtherFilters()
    {
        var tracker = Tracker();
        Show(tracker, TrackerView.Both);
        Assert.Contains("Major items (2)", tracker.MmContentLabels.Split('|'));

        tracker.OnlyInLogic = false;
        Assert.Contains("Major items (3)", tracker.MmContentLabels.Split('|'));

        tracker.HideCollected = true;
        Assert.Contains("Major items (2)", tracker.MmContentLabels.Split('|'));

        tracker.OnlyInLogic = true;
        Assert.Contains("Major items (1)", tracker.MmContentLabels.Split('|'));

        tracker.FilterText = "token";
        Assert.DoesNotContain(tracker.MmContentLabels.Split('|'), label => label.StartsWith("Major items"));
        Assert.Contains("Skulltula tokens (1)", tracker.MmContentLabels.Split('|'));
    }

    [Fact]
    public void EachGameFollowsItsOwnFilter()
    {
        var tracker = Tracker();
        Show(tracker, TrackerView.Both);

        tracker.MmContentFilterMask = MmBit(tracker, "Skulltula tokens");
        Assert.Equal(["oot-major", "oot-key", "oot-junk", "mm-token"], Visible(tracker));

        tracker.OotContentFilterMask = OotBit(tracker, "Small keys");
        Assert.Equal(["oot-key", "mm-token"], Visible(tracker));
    }

    [Fact]
    public void SeveralChoicesShowTheirUnion()
    {
        var tracker = Tracker();
        Show(tracker, TrackerView.Oot);

        tracker.OotContentFilterMask = OotBit(tracker, "Major items") | OotBit(tracker, "Small keys");

        Assert.Equal(["oot-major", "oot-key"], Visible(tracker));
    }

    [Fact]
    public void WayOfTheHeroJoinsTheUnionAndStrayBitsAreDropped()
    {
        var tracker = Tracker(withRequiredData: true);
        Show(tracker, TrackerView.Oot);

        tracker.OotContentFilterMask =
            1 | OotBit(tracker, "Way of the Hero") | OotBit(tracker, "Small keys") | (1 << 20);

        Assert.Equal(OotBit(tracker, "Way of the Hero") | OotBit(tracker, "Small keys"), tracker.OotContentFilterMask);
        Assert.Equal(["oot-major", "oot-key"], Visible(tracker));
    }

    [Fact]
    public void WayOfTheHeroIsOfferedOnlyWhenTheSeedCarriesItEvenWithNothingLeft()
    {
        Assert.Equal(0, OotBit(Tracker(), "Way of the Hero"));

        var tracker = Tracker(withRequiredData: true);
        Show(tracker, TrackerView.Mm);
        Assert.Contains("Way of the Hero (0)", tracker.MmContentLabels.Split('|'));

        Show(tracker, TrackerView.Oot);
        tracker.OotContentFilterMask = OotBit(tracker, "Way of the Hero");
        Assert.Equal(["oot-major"], Visible(tracker));
    }

    [Fact]
    public void OneGamesContentsDoNotOpenTheOther()
    {
        var tracker = Tracker(scope: WholeGames(ootContents: false));
        Show(tracker, TrackerView.Both);

        tracker.OotContentFilterMask = 1 << 2;
        tracker.MmContentFilterMask = MmBit(tracker, "Major items");

        Assert.False(tracker.ShowOotContentFilter);
        Assert.True(tracker.ShowMmContentFilter);
        Assert.Equal(0, tracker.OotContentFilterMask);
        Assert.Equal(["oot-major", "oot-key", "oot-junk", "mm-major", "mm-major-done"], Visible(tracker));
    }

    [Fact]
    public void AFilterOnlyShowsForTheGamesBeingListed()
    {
        var tracker = Tracker();
        Show(tracker, TrackerView.Both);
        Assert.True(tracker.ShowOotContentFilter);
        Assert.True(tracker.ShowMmContentFilter);

        Show(tracker, TrackerView.Mm);

        Assert.False(tracker.ShowOotContentFilter);
        Assert.True(tracker.ShowMmContentFilter);
    }

    [Fact]
    public void MatchesHiddenByOtherFiltersAreCounted()
    {
        var tracker = Tracker();
        tracker.HideCollected = true;
        Show(tracker, TrackerView.Mm);

        tracker.MmContentFilterMask = MmBit(tracker, "Major items");

        Assert.Equal(["mm-major"], Visible(tracker));
        Assert.Equal(2, tracker.HiddenMatches);
    }

    [Fact]
    public void LosingAccessClearsThatGamesFilter()
    {
        var tracker = Tracker();
        Show(tracker, TrackerView.Both);
        tracker.OotContentFilterMask = OotBit(tracker, "Small keys");
        tracker.MmContentFilterMask = MmBit(tracker, "Skulltula tokens");

        tracker.SetScope(WholeGames(ootContents: false));

        Assert.Equal(0, tracker.OotContentFilterMask);
        Assert.Equal(["oot-major", "oot-key", "oot-junk", "mm-token"], Visible(tracker));
    }
}
