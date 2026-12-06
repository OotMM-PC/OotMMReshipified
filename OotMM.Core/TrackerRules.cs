using OotMM.Core.Relay;

namespace OotMM.Core;

public static class StoneOfAgony
{
    public static string ItemId(Seed seed, Game game)
    {
        if (seed.GetBoolSetting("sharedStoneAgony"))
        {
            return "SHARED_STONE_OF_AGONY";
        }

        return game == Game.Mm && seed.GetBoolSetting("stoneAgonyMm") ? "MM_STONE_OF_AGONY" : "OOT_STONE_OF_AGONY";
    }

    public static string Name(Seed seed, Game game) => ItemId(seed, game) switch
    {
        "SHARED_STONE_OF_AGONY" => "Stone of Agony",
        "MM_STONE_OF_AGONY" => "MM Stone of Agony",
        _ => "OoT Stone of Agony",
    };

    public static bool Owned(Seed seed, Game game, Func<string, bool> owns) => owns(ItemId(seed, game));
}

public enum TrackerLevel
{
    None,
    Area,
    Game,
}

public enum TrackerView
{
    CurrentArea,
    CurrentGame,
    Oot,
    Mm,
    Both,
}

public static class TrackerRules
{
    public static readonly IReadOnlyList<TrackerView> AllViews =
        [TrackerView.CurrentArea, TrackerView.CurrentGame, TrackerView.Oot, TrackerView.Mm, TrackerView.Both];

    public static string ViewLabel(TrackerView view) => view switch
    {
        TrackerView.CurrentArea => "Current area",
        TrackerView.CurrentGame => "Current game",
        TrackerView.Oot => "Ocarina of Time",
        TrackerView.Mm => "Majora's Mask",
        _ => "Both games",
    };

    public static (TrackerLevel Without, TrackerLevel With) Steps(TrackerPreset preset) => preset switch
    {
        TrackerPreset.Area => (TrackerLevel.Area, TrackerLevel.Area),
        TrackerPreset.AreaThenGame => (TrackerLevel.Area, TrackerLevel.Game),
        TrackerPreset.NoneThenArea => (TrackerLevel.None, TrackerLevel.Area),
        TrackerPreset.NoneThenGame => (TrackerLevel.None, TrackerLevel.Game),
        TrackerPreset.All => (TrackerLevel.Game, TrackerLevel.Game),
        _ => (TrackerLevel.None, TrackerLevel.None),
    };

    public static TrackerLevel Level(TrackerPreset preset, bool stone, bool seedHasPlaces)
    {
        var (without, with) = Steps(preset);
        var level = stone ? with : without;
        return level == TrackerLevel.Area && !seedHasPlaces ? TrackerLevel.Game : level;
    }

    public static IReadOnlyList<TrackerView> Views(TrackerLevel oot, TrackerLevel mm, Game? current, bool areas)
    {
        TrackerLevel LevelOf(Game game) => game == Game.Oot ? oot : mm;
        var views = new List<TrackerView>();
        if (areas && current is { } game && LevelOf(game) != TrackerLevel.None)
        {
            views.Add(TrackerView.CurrentArea);
        }

        if (current is { } active && LevelOf(active) == TrackerLevel.Game)
        {
            views.Add(TrackerView.CurrentGame);
        }

        if (oot == TrackerLevel.Game)
        {
            views.Add(TrackerView.Oot);
        }

        if (mm == TrackerLevel.Game)
        {
            views.Add(TrackerView.Mm);
        }

        if (oot == TrackerLevel.Game && mm == TrackerLevel.Game)
        {
            views.Add(TrackerView.Both);
        }

        return views;
    }

    public static TrackerView? Effective(TrackerView preferred, IReadOnlyList<TrackerView> views) =>
        views.Contains(preferred) ? preferred : views.Count > 0 ? views[0] : null;

    public static bool ContentsUsable(CheckInfo info, bool stone, bool csmcNever) =>
        !csmcNever && info switch
        {
            CheckInfo.Always => true,
            CheckInfo.Stone or CheckInfo.HintsThenStone => stone,
            _ => false,
        };

    public static bool HintsActive(CheckInfo info, bool stone, bool csmcNever) =>
        info == CheckInfo.Hints || (info == CheckInfo.HintsThenStone && !ContentsUsable(info, stone, csmcNever));

    public static string UnlockLine(TrackerPreset preset, bool stone, string stoneName, Game game, bool seedHasPlaces)
    {
        if (stone)
        {
            return "";
        }

        var without = Level(preset, false, seedHasPlaces);
        var with = Level(preset, true, seedHasPlaces);
        if (without == with)
        {
            return "";
        }

        return with == TrackerLevel.Game
            ? $"Find the {stoneName} to see all of {GameInfo.Title(game)}."
            : $"Find the {stoneName} to see {GameInfo.Title(game)} checks in your current area.";
    }

    public const string TooOldSeedNote = "This seed is too old for Current area; regenerate it to track by area.";
}
