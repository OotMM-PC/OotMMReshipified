using OotMM.Core.Relay;

namespace OotMM.Core.Tests;

public sealed class TrackerRulesTests
{
    private static Seed SeedWith(Dictionary<string, bool>? bools = null, IReadOnlyList<TrackerPlace>? places = null) =>
        new()
        {
            Format = Seed.CurrentFormat,
            GeneratorVersion = Seed.RequiredGeneratorVersion,
            SeedId = "S",
            PlayerId = 1,
            PlayerCount = 1,
            BoolSettings = bools ?? new Dictionary<string, bool>(),
            Places = places ?? [],
        };

    private static Func<string, bool> Owning(params string[] items) => items.Contains;

    [Fact]
    public void EachGameFollowsTheStoneTheSeedGivesIt()
    {
        var ootOnly = SeedWith();
        Assert.True(StoneOfAgony.Owned(ootOnly, Game.Mm, Owning("OOT_STONE_OF_AGONY")));
        Assert.Equal("OoT Stone of Agony", StoneOfAgony.Name(ootOnly, Game.Mm));

        var split = SeedWith(new() { ["stoneAgonyMm"] = true });
        Assert.True(StoneOfAgony.Owned(split, Game.Mm, Owning("MM_STONE_OF_AGONY")));
        Assert.False(StoneOfAgony.Owned(split, Game.Oot, Owning("MM_STONE_OF_AGONY")));
        Assert.False(StoneOfAgony.Owned(split, Game.Mm, Owning("OOT_STONE_OF_AGONY")));
        Assert.Equal("MM Stone of Agony", StoneOfAgony.Name(split, Game.Mm));
        Assert.Equal("OoT Stone of Agony", StoneOfAgony.Name(split, Game.Oot));

        var shared = SeedWith(new() { ["stoneAgonyMm"] = true, ["sharedStoneAgony"] = true });
        Assert.True(StoneOfAgony.Owned(shared, Game.Oot, Owning("SHARED_STONE_OF_AGONY")));
        Assert.True(StoneOfAgony.Owned(shared, Game.Mm, Owning("SHARED_STONE_OF_AGONY")));
        Assert.False(StoneOfAgony.Owned(shared, Game.Mm, Owning("MM_STONE_OF_AGONY")));
        Assert.Equal("Stone of Agony", StoneOfAgony.Name(shared, Game.Mm));
    }

    [Theory]
    [InlineData(TrackerPreset.Off, TrackerLevel.None, TrackerLevel.None)]
    [InlineData(TrackerPreset.Area, TrackerLevel.Area, TrackerLevel.Area)]
    [InlineData(TrackerPreset.AreaThenGame, TrackerLevel.Area, TrackerLevel.Game)]
    [InlineData(TrackerPreset.NoneThenArea, TrackerLevel.None, TrackerLevel.Area)]
    [InlineData(TrackerPreset.NoneThenGame, TrackerLevel.None, TrackerLevel.Game)]
    [InlineData(TrackerPreset.All, TrackerLevel.Game, TrackerLevel.Game)]
    public void ThePresetSetsEachGamesLevelBeforeAndAfterItsStone(TrackerPreset preset, TrackerLevel without,
                                                                   TrackerLevel with)
    {
        Assert.Equal(without, TrackerRules.Level(preset, false, true));
        Assert.Equal(with, TrackerRules.Level(preset, true, true));
        Assert.Equal(without == TrackerLevel.Area ? TrackerLevel.Game : without, TrackerRules.Level(preset, false, false));
        Assert.Equal(with == TrackerLevel.Area ? TrackerLevel.Game : with, TrackerRules.Level(preset, true, false));
    }

    [Fact]
    public void ViewsNeedAReportedGameForTheCurrentChoices()
    {
        Assert.Empty(TrackerRules.Views(TrackerLevel.Area, TrackerLevel.Area, null, true));
        Assert.Equal([TrackerView.CurrentArea], TrackerRules.Views(TrackerLevel.Area, TrackerLevel.Area, Game.Oot, true));
        Assert.Equal([TrackerView.Oot], TrackerRules.Views(TrackerLevel.Game, TrackerLevel.None, null, true));
        Assert.Equal([TrackerView.Oot], TrackerRules.Views(TrackerLevel.Game, TrackerLevel.None, Game.Mm, true));
        Assert.Equal([TrackerView.CurrentArea, TrackerView.CurrentGame, TrackerView.Oot],
                     TrackerRules.Views(TrackerLevel.Game, TrackerLevel.Area, Game.Oot, true));
        Assert.Equal([TrackerView.CurrentArea, TrackerView.Oot],
                     TrackerRules.Views(TrackerLevel.Game, TrackerLevel.Area, Game.Mm, true));
        Assert.Equal(TrackerRules.AllViews, TrackerRules.Views(TrackerLevel.Game, TrackerLevel.Game, Game.Mm, true));
        Assert.Equal([TrackerView.CurrentGame, TrackerView.Oot, TrackerView.Mm, TrackerView.Both],
                     TrackerRules.Views(TrackerLevel.Game, TrackerLevel.Game, Game.Mm, false));
    }

    [Fact]
    public void AnUnavailableChoiceFallsBackToTheFirstOne()
    {
        IReadOnlyList<TrackerView> views = [TrackerView.CurrentArea, TrackerView.Oot];
        Assert.Equal(TrackerView.Oot, TrackerRules.Effective(TrackerView.Oot, views));
        Assert.Equal(TrackerView.CurrentArea, TrackerRules.Effective(TrackerView.Both, views));
        Assert.Null(TrackerRules.Effective(TrackerView.Both, []));
    }

    [Theory]
    [InlineData(CheckInfo.Off, false, false, false)]
    [InlineData(CheckInfo.Off, true, false, false)]
    [InlineData(CheckInfo.Stone, false, false, false)]
    [InlineData(CheckInfo.Stone, true, false, true)]
    [InlineData(CheckInfo.Always, false, false, true)]
    [InlineData(CheckInfo.Always, true, true, false)]
    [InlineData(CheckInfo.Stone, true, true, false)]
    [InlineData(CheckInfo.Hints, true, false, false)]
    [InlineData(CheckInfo.HintsThenStone, false, false, false)]
    [InlineData(CheckInfo.HintsThenStone, true, false, true)]
    [InlineData(CheckInfo.HintsThenStone, true, true, false)]
    public void ContentsFollowCheckInfoTheStoneAndTheSeedsChests(CheckInfo info, bool stone, bool csmcNever,
                                                                 bool usable) =>
        Assert.Equal(usable, TrackerRules.ContentsUsable(info, stone, csmcNever));

    [Theory]
    [InlineData(CheckInfo.Off, false, false, false)]
    [InlineData(CheckInfo.Hints, false, false, true)]
    [InlineData(CheckInfo.Hints, true, false, true)]
    [InlineData(CheckInfo.HintsThenStone, false, false, true)]
    [InlineData(CheckInfo.HintsThenStone, true, false, false)]
    [InlineData(CheckInfo.HintsThenStone, true, true, true)]
    [InlineData(CheckInfo.Stone, false, false, false)]
    [InlineData(CheckInfo.Always, true, false, false)]
    public void HintsShowUntilTheContentsTakeOver(CheckInfo info, bool stone, bool csmcNever, bool hints)
    {
        Assert.Equal(hints, TrackerRules.HintsActive(info, stone, csmcNever));
    }

    [Fact]
    public void ContentFiltersOnlyCountForRulesThatCanShowContents()
    {
        Assert.False(CheckInfos.ContentFilters(CheckInfo.Off));
        Assert.False(CheckInfos.ContentFilters(CheckInfo.Hints));
        Assert.True(CheckInfos.ContentFilters(CheckInfo.HintsThenStone));
        Assert.True(CheckInfos.ContentFilters(CheckInfo.Stone));
        Assert.True(CheckInfos.ContentFilters(CheckInfo.Always));
        Assert.Equal(CheckInfo.HintsThenStone,
                     CheckInfos.FromMetaLine("""{"type":"sessionMeta","checkInfo":"hintsThenStone","contentFilters":true}"""));
    }

    [Fact]
    public void TheUnlockLineNamesWhatTheStoneWouldOpen()
    {
        Assert.Equal("Find the MM Stone of Agony to see all of Majora's Mask.",
                     TrackerRules.UnlockLine(TrackerPreset.AreaThenGame, false, "MM Stone of Agony", Game.Mm, true));
        Assert.Equal("Find the OoT Stone of Agony to see Ocarina of Time checks in your current area.",
                     TrackerRules.UnlockLine(TrackerPreset.NoneThenArea, false, "OoT Stone of Agony", Game.Oot, true));
        Assert.Equal("", TrackerRules.UnlockLine(TrackerPreset.AreaThenGame, true, "OoT Stone of Agony", Game.Oot, true));
        Assert.Equal("", TrackerRules.UnlockLine(TrackerPreset.All, false, "OoT Stone of Agony", Game.Oot, true));
        Assert.Equal("", TrackerRules.UnlockLine(TrackerPreset.AreaThenGame, false, "OoT Stone of Agony", Game.Oot, false));
        Assert.Equal("Find the OoT Stone of Agony to see all of Ocarina of Time.",
                     TrackerRules.UnlockLine(TrackerPreset.NoneThenArea, false, "OoT Stone of Agony", Game.Oot, false));
    }

    [Fact]
    public void OlderServersMapContentsFiltersOntoCheckInfo()
    {
        Assert.Equal(CheckInfo.Hints, CheckInfos.FromMetaLine("""{"type":"sessionMeta","contentFilters":false}"""));
        Assert.Equal(CheckInfo.Stone, CheckInfos.FromMetaLine("""{"type":"sessionMeta","contentFilters":true}"""));
        Assert.Equal(CheckInfo.Stone, CheckInfos.FromMetaLine("""{"type":"sessionMeta"}"""));
        Assert.Equal(CheckInfo.Always,
                     CheckInfos.FromMetaLine("""{"type":"sessionMeta","checkInfo":"always","contentFilters":true}"""));
        Assert.Equal(TrackerPreset.AreaThenGame, TrackerPresets.FromMetaLine("""{"type":"sessionMeta"}"""));
        Assert.Equal(TrackerPreset.NoneThenGame,
                     TrackerPresets.FromMetaLine("""{"type":"sessionMeta","trackerPreset":"noneThenGame"}"""));
    }

    [Fact]
    public void ThePresetAndCheckInfoTagsRoundTrip()
    {
        foreach (var preset in Enum.GetValues<TrackerPreset>())
        {
            Assert.Equal(preset, TrackerPresets.Parse(TrackerPresets.Tag(preset)));
        }

        foreach (var info in Enum.GetValues<CheckInfo>())
        {
            Assert.Equal(info, CheckInfos.Parse(CheckInfos.Tag(info)));
        }
    }

    [Fact]
    public void AReportedLocationResolvesToTheMostSpecificPlace()
    {
        static TrackerPlace Place(string id, Game game, uint scene, uint? instance = null, uint? room = null,
                                  uint? entrance = null, params uint[] more) =>
            new(id, game, id, [new TrackerPlaceScene(game, scene), .. more.Select(s => new TrackerPlaceScene(game, s))],
                instance, room, entrance);

        var seed = SeedWith(places:
        [
            Place("market", Game.Oot, 32, more: [33, 34]),
            Place("grotto:i6", Game.Oot, 62, instance: 6),
            Place("grotto:r11", Game.Oot, 62, room: 11),
            Place("bazaar:market", Game.Oot, 0x2C, entrance: 0x52C),
            Place("bazaar:kak", Game.Oot, 0x2C, entrance: 0x0B7),
            Place("mm-market", Game.Mm, 32),
        ]);

        Assert.True(seed.HasPlaces);
        Assert.False(SeedWith().HasPlaces);
        Assert.Equal("market", seed.PlaceAt(new GameLocation(Game.Oot, 34, 0x1D1))?.Id);
        Assert.Equal("mm-market", seed.PlaceAt(new GameLocation(Game.Mm, 32, 0))?.Id);
        Assert.Equal("grotto:i6", seed.PlaceAt(new GameLocation(Game.Oot, 62, 0x5A0, 0, 6))?.Id);
        Assert.Equal("grotto:r11", seed.PlaceAt(new GameLocation(Game.Oot, 62, 0x5A0, 11))?.Id);
        Assert.Null(seed.PlaceAt(new GameLocation(Game.Oot, 62, 0x5A0, 4)));
        Assert.Equal("bazaar:kak", seed.PlaceAt(new GameLocation(Game.Oot, 0x2C, 0x0B7))?.Id);
        Assert.Null(seed.PlaceAt(new GameLocation(Game.Oot, 85, 0)));
    }
}
