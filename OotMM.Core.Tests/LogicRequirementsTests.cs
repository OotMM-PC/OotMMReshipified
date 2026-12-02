using OotMM.Core;
using Xunit;

namespace OotMM.Core.Tests;

public sealed class LogicRequirementsTests : IDisposable
{
    private const string SeedJson = """
        {
          "logic": {
            "version": 2,
            "logicMode": "allLocations",
            "exprs": [
              ["t"],
              ["has", "OOT_HOOKSHOT", 1],
              ["has", "OOT_BOMB_BAG", 2],
              ["ev", "OOT_DRAIN_WELL"],
              ["or", [2, 3]],
              ["and", [1, 4]],
              ["price", 0, 99],
              ["price", 0, 5],
              ["and", [6, 1]],
              ["or", [7, 0]],
              ["age", 1],
              ["f"],
              ["and", [1, 2]],
              ["or", [1, 12]],
              ["oottime", 1],
              ["oottime", 2],
              ["and", [14, 1]],
              ["and", [15, 1, 2]],
              ["or", [16, 17]],
              ["ev", "MM_ARROWS"],
              ["renew", "MM_ARROWS_10"],
              ["renew", "SHARED_ARROW_30"],
              ["or", [19, 20, 21]],
              ["has", "MM_BOW", 1],
              ["and", [23, 22]],
              ["and", [10, 1]],
              ["or", [10, 25]],
              ["has", "OOT_I0", 1],
              ["has", "OOT_I1", 1],
              ["has", "OOT_I2", 1],
              ["has", "OOT_I3", 1],
              ["has", "OOT_I4", 1],
              ["has", "OOT_I5", 1],
              ["has", "OOT_I6", 1],
              ["has", "OOT_I7", 1],
              ["has", "OOT_I8", 1],
              ["has", "OOT_I9", 1],
              ["has", "OOT_I10", 1],
              ["has", "OOT_I11", 1],
              ["has", "OOT_I12", 1],
              ["or", [27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39]],
              ["and", [1, 40]],
              ["or", [1, 41]],
              ["age", 0],
              ["age", 0],
              ["and", [43, 1]],
              ["and", [44, 1, 2]],
              ["or", [45, 46]],
              ["has", "MM_BOMB_BAG", 1],
              ["ev", "MM_BOMBS_OR_BOMBCHU"],
              ["renew", "MM_BOMBS_10"],
              ["and", [48, 49]],
              ["and", [48, 50]],
              ["or", [51, 52]],
              ["ev", "MM_FROG_1"],
              ["ev", "MM_FROG_2"],
              ["and", [54, 55]]
            ],
            "areas": {
              "OOT SPAWN": {
                "g": 0, "t": 3, "a": 0,
                "x": { "Second Area": 0 },
                "l": { "Free Check": 0, "Hookshot Check": 5, "Cheap Shop": 9, "Priced Check": 8, "Shared Check": 1, "Age Check": 10, "Two Rules": 1, "False Here": 11, "Superset Check": 13, "Time Check": 18, "Ammo Check": 24, "Condition Only": 26, "Many Ways": 40, "No Extra Ways": 42, "Same Age": 47, "Bomb Ways": 53, "Frog Choir": 56 }
              },
              "Second Area": { "g": 0, "t": 3, "a": 0, "l": { "Shared Check": 1, "Hookshot Check": 0, "Two Rules": 2, "False Here": 2 } }
            },
            "prices": [20],
            "songEventsOot": [0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0],
            "songEventsMm": [0,0,0,0,0,0,0,0,0,0,0,0,0],
            "specials": {},
            "masksRegular": [],
            "renewableLocations": [],
            "licenseLocations": []
          }
        }
        """;

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"ootmm-requirements-{Guid.NewGuid():N}.json");
    private readonly LogicSolver _solver = new();

    public LogicRequirementsTests()
    {
        File.WriteAllText(_path, SeedJson);
        Assert.True(_solver.LoadFromSeedFile(_path));
    }

    public void Dispose() => File.Delete(_path);

    private static string Name(string id, int count) => count > 1 ? $"{id} x{count}" : id;

    private static (string, bool?) Item(string text, bool met) => (text, met);

    private static IEnumerable<(string, bool?)> Terms(IEnumerable<LogicSolver.RequirementTerm> terms) =>
        terms.Select(term => (term.Text, term.Met));

    [Fact]
    public void ChecksThatNeedNoItemsHaveNoHint()
    {
        var none = new LogicSolver.Input();
        var events = new HashSet<string>();
        Assert.Empty(_solver.Requirements("Free Check", none, events, Name));
        Assert.Empty(_solver.Requirements("Cheap Shop", none, events, Name));
        Assert.Empty(_solver.Requirements("Age Check", none, events, Name));
        Assert.Empty(_solver.Requirements("Hookshot Check", none, events, Name));
        Assert.Empty(_solver.Requirements("Unknown Check", none, events, Name));
    }

    [Fact]
    public void RulesFoldFixedPricesAndMarkWhatIsAlreadyMet()
    {
        var input = new LogicSolver.Input();
        input.Items["OOT_BOMB_BAG"] = 2;
        var priced = Assert.Single(_solver.Requirements("Priced Check", input, new HashSet<string>(), Name));
        Assert.Equal([Item("OOT_HOOKSHOT", false)], Terms(priced.Common));
        Assert.Empty(priced.Ways);
        Assert.False(priced.Truncated);

        var shared = Assert.Single(_solver.Requirements("Shared Check", input, new HashSet<string>(), Name));
        Assert.Equal("OOT SPAWN", shared.Area);
    }

    [Fact]
    public void EveryAreaWithItsOwnRuleIsListedAndImpossibleAreasAreSkipped()
    {
        var none = new LogicSolver.Input();
        var events = new HashSet<string>();
        var two = _solver.Requirements("Two Rules", none, events, Name);
        Assert.Equal(["OOT SPAWN", "Second Area"], two.Select(r => r.Area));
        var falseHere = Assert.Single(_solver.Requirements("False Here", none, events, Name));
        Assert.Equal("Second Area", falseHere.Area);
        Assert.True(_solver.HasHint("Two Rules"));
        Assert.False(_solver.HasHint("Free Check"));
    }

    [Fact]
    public void ItemNamesUseProgressiveTiersAndCounts()
    {
        var seed = new Seed
        {
            Format = Seed.CurrentFormat,
            GeneratorVersion = Seed.RequiredGeneratorVersion,
            SeedId = "names",
            PlayerId = 1,
            Placements =
            [
                new ItemPlacement(new CheckRef(Game.Oot, "A", "OOT A", [], null, "", null), new ItemRef(Game.Oot, "OOT_BOMB_BAG", "Bomb Bag"), null, 1, 1, false),
                new ItemPlacement(new CheckRef(Game.Oot, "B", "OOT B", [], null, "", null), new ItemRef(Game.Oot, "OOT_RUPEE_GREEN", "Green Rupee"), null, 1, 1, false),
            ],
        };
        var name = HintItemNames.For(seed);
        Assert.Equal("Bomb Bag", name("OOT_BOMB_BAG", 1));
        Assert.Equal("Big Bomb Bag", name("OOT_BOMB_BAG", 2));
        Assert.Equal("Green Rupee x2", name("OOT_RUPEE_GREEN", 2));
        Assert.Equal("Magic bean x3 (OoT)", name("OOT_MAGIC_BEAN", 3));
    }

    [Fact]
    public void NestedRulesBecomeWaysWithSharedItemsPulledOut()
    {
        var solver = new LogicSolver();
        File.WriteAllText(_path, SeedJson.Replace("\"Hookshot Check\": 0", "\"Other\": 0"));
        Assert.True(solver.LoadFromSeedFile(_path));
        var input = new LogicSolver.Input();
        input.Items["OOT_HOOKSHOT"] = 1;

        var requirement = Assert.Single(solver.Requirements("Hookshot Check", input, new HashSet<string> { "OOT_DRAIN_WELL" }, Name));

        Assert.Equal([Item("OOT_HOOKSHOT", true)], Terms(requirement.Common));
        Assert.Equal(2, requirement.Ways.Count);
        Assert.Equal([Item("Drain well (OoT)", true)], Terms(requirement.Ways[0]));
        Assert.Equal([Item("OOT_BOMB_BAG x2", false)], Terms(requirement.Ways[1]));
    }

    [Fact]
    public void WaysThatNeedMoreThanAnotherWayAreDropped()
    {
        var requirement = Assert.Single(_solver.Requirements("Superset Check", new LogicSolver.Input(), new HashSet<string>(), Name));

        Assert.Equal([Item("OOT_HOOKSHOT", false)], Terms(requirement.Common));
        Assert.Empty(requirement.Ways);
    }

    [Fact]
    public void DifferentTimesOfDayStayDifferentWays()
    {
        var requirement = Assert.Single(_solver.Requirements("Time Check", new LogicSolver.Input(), new HashSet<string>(), Name));

        Assert.Equal([Item("OOT_HOOKSHOT", false)], Terms(requirement.Common));
        Assert.Equal(2, requirement.Ways.Count);
        Assert.True(requirement.Ways[0].Single().Condition);
        Assert.True(requirement.Ways[1][0].Condition);
        Assert.Equal(Item("OOT_BOMB_BAG x2", false), (requirement.Ways[1][1].Text, requirement.Ways[1][1].Met));
    }

    [Fact]
    public void SourcesOfTheSameAmmoFoldIntoOneItem()
    {
        var input = new LogicSolver.Input();
        input.Renewables["SHARED_ARROW_30"] = 1;

        var requirement = Assert.Single(_solver.Requirements("Ammo Check", input, new HashSet<string>(), Name));

        Assert.Equal(["MM_BOW", "Arrows (MM)"], requirement.Common.Select(term => term.Text));
        Assert.Equal([false, true], requirement.Common.Select(term => term.Met));
        Assert.Empty(requirement.Ways);
    }

    [Fact]
    public void RulesThatConditionsAloneSatisfyHaveNoHint()
    {
        Assert.False(_solver.HasHint("Condition Only"));
        Assert.Empty(_solver.Requirements("Condition Only", new LogicSolver.Input(), new HashSet<string>(), Name));
    }

    [Fact]
    public void OnlyWaysThatSurviveAreReportedAsCut()
    {
        var none = new LogicSolver.Input();
        var events = new HashSet<string>();

        var many = Assert.Single(_solver.Requirements("Many Ways", none, events, Name));
        Assert.Equal(12, many.Ways.Count);
        Assert.True(many.Truncated);

        var absorbed = Assert.Single(_solver.Requirements("No Extra Ways", none, events, Name));
        Assert.Equal([Item("OOT_HOOKSHOT", false)], Terms(absorbed.Common));
        Assert.Empty(absorbed.Ways);
        Assert.False(absorbed.Truncated);
    }

    [Fact]
    public void TheSameConditionWrittenTwiceIsOneCondition()
    {
        var requirement = Assert.Single(_solver.Requirements("Same Age", new LogicSolver.Input(), new HashSet<string>(), Name));

        Assert.Equal(["As child", "OOT_HOOKSHOT"], requirement.Common.Select(term => term.Text));
        Assert.Empty(requirement.Ways);
    }

    [Fact]
    public void WaysThatDifferOnlyInAmmoSourceMergeAndKeepTheOwnedSource()
    {
        var input = new LogicSolver.Input();
        input.Renewables["MM_BOMBS_10"] = 1;

        var requirement = Assert.Single(_solver.Requirements("Bomb Ways", input, new HashSet<string>(), Name));

        Assert.Equal([Item("MM_BOMB_BAG", false), Item("MM_BOMBS_10 (refillable)", true)], Terms(requirement.Common));
        Assert.Empty(requirement.Ways);
    }

    [Fact]
    public void NumberedEventsThatAreAllNeededStaySeparate()
    {
        var requirement = Assert.Single(_solver.Requirements("Frog Choir", new LogicSolver.Input(),
            new HashSet<string> { "MM_FROG_1" }, Name));

        Assert.Equal([Item("Frog 1 (MM)", true), Item("Frog 2 (MM)", false)], Terms(requirement.Common));
    }
}
