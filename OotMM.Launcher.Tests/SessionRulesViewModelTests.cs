using OotMM.Core;
using OotMM.Core.Relay;
using OotMM.Launcher.Models;
using OotMM.Launcher.Services;
using OotMM.Launcher.ViewModels;

namespace OotMM.Launcher.Tests;

public sealed class SessionRulesViewModelTests
{
    private static SessionRulesViewModel Host(UiSettings settings)
    {
        settings.HostRelay = true;
        return new SessionRulesViewModel(settings, () => true, () => null);
    }

    [Fact]
    public void FriendlyFireRequiresPvp()
    {
        var settings = new UiSettings();
        var rules = Host(settings);
        rules.Open("combat");

        rules.FriendlyFire = true;
        Assert.False(rules.FriendlyFire);

        rules.Pvp = true;
        rules.FriendlyFire = true;
        Assert.True(rules.FriendlyFire);

        rules.Pvp = false;
        Assert.False(rules.FriendlyFire);
    }

    [Fact]
    public void EditsStayInTheDraftUntilApplied()
    {
        var settings = new UiSettings();
        var rules = Host(settings);
        rules.Open("tracker");
        Assert.False(rules.Dirty);
        Assert.False(rules.CanApply);

        rules.Tracker = (int)TrackerPreset.NoneThenGame;
        rules.CheckInfo = (int)CheckInfo.Always;
        rules.Tracker = 99;
        Assert.True(rules.Dirty);
        Assert.Equal(TrackerPreset.AreaThenGame, settings.HostTrackerPreset);
        Assert.Equal("Current area; the whole game after that game's Stone of Agony", rules.SummaryValue("tracker"));

        rules.Apply();
        Assert.False(rules.Dirty);
        Assert.Equal(TrackerPreset.NoneThenGame, settings.HostTrackerPreset);
        Assert.Equal(CheckInfo.Always, settings.HostCheckInfo);
        Assert.Equal("Nothing until that game's Stone of Agony, then the whole game", rules.SummaryValue("tracker"));
    }

    [Fact]
    public void ClosingDiscardsTheDraft()
    {
        var settings = new UiSettings();
        var rules = Host(settings);
        rules.Open("deathlink");
        rules.DeathLink = (int)DeathLinkMode.Global;
        rules.Close();

        Assert.Equal(DeathLinkMode.Off, settings.DeathLink);
        Assert.Equal((int)DeathLinkMode.Off, rules.DeathLink);
        rules.DeathLink = (int)DeathLinkMode.Team;
        Assert.Equal((int)DeathLinkMode.Off, rules.DeathLink);
    }

    [Fact]
    public void ResetPageOnlyTouchesThatSection()
    {
        var settings = new UiSettings { EnablePvp = true, PvpDamagePercent = 200, DeathLink = DeathLinkMode.Team };
        var rules = Host(settings);
        rules.Open("combat");
        rules.ResetPage();

        Assert.False(rules.Pvp);
        Assert.Equal(RelayRules.DefaultPvpDamagePercent, rules.PvpDamage);
        Assert.Equal((int)DeathLinkMode.Team, rules.DeathLink);
        Assert.True(rules.SectionChanged("deathlink"));
        Assert.False(rules.SectionChanged("combat"));
    }

    [Fact]
    public void ChangeMarksCountSummaryRowsChangedFromDefault()
    {
        var settings = new UiSettings
        {
            EnablePvp = true,
            DeathLink = DeathLinkMode.Global,
            Traps = new TrapTuning { FireSeconds = 3 },
            HostTimerMax = 500,
        };
        var rules = Host(settings);

        Assert.Equal(4, rules.ChangedCount);
        Assert.True(rules.SummaryChanged("pvp"));
        Assert.True(rules.SummaryChanged("traps"));
        Assert.True(rules.SummaryChanged("speed"));
        Assert.False(rules.SummaryChanged("tracker"));
        Assert.Equal("On, 100% damage", rules.SummaryValue("pvp"));
        Assert.Equal("Global", rules.SummaryValue("deathlink"));
        Assert.Equal("Custom", rules.SummaryValue("traps"));
        Assert.Equal("0% to 500%", rules.SummaryValue("speed"));
        Assert.True(rules.SectionChanged("traps"));
        Assert.False(rules.SectionChanged("tracker"));
        Assert.True(rules.IsChanged("speedMax"));
    }

    [Fact]
    public void ABadKnockbackBlocksApply()
    {
        var settings = new UiSettings();
        var rules = Host(settings);
        rules.Open("traps");
        rules.Traps.FireSeconds = 4;
        Assert.True(rules.CanApply);

        rules.Traps.KnockbackText = "far";
        Assert.True(rules.Dirty);
        Assert.False(rules.CanApply);
        rules.Apply();
        Assert.Equal(10, settings.Traps.FireSeconds);

        rules.Traps.KnockbackText = "50:100";
        Assert.True(rules.CanApply);
        rules.Apply();
        Assert.Equal(4, settings.Traps.FireSeconds);
        Assert.Equal("50:100", settings.Traps.Knockback);
    }

    [Fact]
    public void TrapSlidersUpdateTheDraftWithoutWaitingForRelease()
    {
        var rules = Host(new UiSettings());
        rules.Open("traps");
        rules.Traps.IceDamagePercent = 300;
        Assert.True(rules.Dirty);
        Assert.True(rules.IsChanged("traps"));
    }

    [Fact]
    public void ResetTrapsPageRebuildsTheTrapEditor()
    {
        var rules = Host(new UiSettings { Traps = new TrapTuning { ShockSeconds = 5 } });
        rules.Open("traps");
        var before = rules.Traps;
        rules.ResetPage();

        Assert.NotSame(before, rules.Traps);
        Assert.Equal(1, rules.Traps.ShockSeconds);
        Assert.True(rules.Dirty);
    }

    [Fact]
    public void SoloShowsOnlyRulesThatActInSolo()
    {
        var rules = new SessionRulesViewModel(new UiSettings { HostCrossWorldHints = true, HostCheckInfo = CheckInfo.Hints },
                                              () => false, () => null);
        Assert.True(rules.IsSolo);
        Assert.Equal(3, rules.SummaryCount);
        Assert.Equal(["tracker", "info", "traps"], Enumerable.Range(0, rules.SummaryCount).Select(rules.SummaryKey));
        Assert.Equal("Gossip hints only", rules.SummaryValue("info"));
    }

    [Fact]
    public void AJoinedPlayerCannotEditAndSeesNothingBeforeConnecting()
    {
        var settings = new UiSettings { HostRelay = false };
        var rules = new SessionRulesViewModel(settings, () => true, () => null);
        rules.Open("combat");

        Assert.True(rules.IsPlayer);
        Assert.False(rules.HasRules);
        Assert.False(rules.Editable);
        rules.Pvp = true;
        Assert.False(rules.Pvp);
        Assert.Equal("", rules.SummaryValue("pvp"));
        Assert.False(settings.EnablePvp);
    }

    [Fact]
    public void SwitchingToHostingWhileOpenStartsADraft()
    {
        var settings = new UiSettings { HostRelay = false };
        var rules = new SessionRulesViewModel(settings, () => true, () => null);
        rules.Open("connection");
        Assert.False(rules.Editable);

        settings.HostRelay = true;
        rules.Refresh();
        Assert.True(rules.Editable);
        rules.Pvp = true;
        Assert.True(rules.Dirty);

        settings.HostRelay = false;
        rules.Refresh();
        Assert.False(rules.Editable);
        Assert.False(rules.Dirty);

        rules.Close();
        settings.HostRelay = true;
        rules.Refresh();
        Assert.False(rules.Editable);
    }

    [Fact]
    public void SoloTrackerPageIgnoresHostOnlyHintRules()
    {
        var settings = new UiSettings { HostCrossWorldHints = true, HostEntranceMap = false };
        var rules = new SessionRulesViewModel(settings, () => false, () => null);
        rules.Open("tracker");
        Assert.False(rules.SectionChanged("tracker"));

        rules.Tracker = (int)TrackerPreset.All;
        rules.ResetPage();
        rules.CheckInfo = (int)CheckInfo.Always;
        rules.Apply();
        Assert.Equal(CheckInfo.Always, settings.HostCheckInfo);
        Assert.Equal(TrackerPreset.AreaThenGame, settings.HostTrackerPreset);
        Assert.True(settings.HostCrossWorldHints);
        Assert.False(settings.HostEntranceMap);

        rules.Open("traps");
        rules.Traps.FireSeconds = 4;
        Assert.True(rules.SectionChanged("traps"));
    }

    [Fact]
    public void TimerLimitsStayInTheirRanges()
    {
        var rules = Host(new UiSettings());
        rules.Open("speed");
        rules.TimerMin = 300;
        rules.TimerMax = 50;
        Assert.Equal(100, rules.TimerMin);
        Assert.Equal(100, rules.TimerMax);
    }

    [Fact]
    public void SettingsAreSanitisedIntoRelayRules()
    {
        var settings = System.Text.Json.JsonSerializer.Deserialize<UiSettings>(
            """{"DeathLink":7,"EnableFriendlyFire":true,"PvpDamagePercent":5000,"Traps":null,"HostTimerMin":400,"HostTimerMax":20}""")!;
        var rules = settings.ToRelayRules();

        Assert.Equal(DeathLinkMode.Off, rules.DeathLink);
        Assert.False(rules.FriendlyFire);
        Assert.Equal(PvpDamage.MaxPercent, rules.PvpDamagePercent);
        Assert.True(rules.Traps.IsOriginal);
        Assert.Equal(100, rules.TimerMinPercent);
        Assert.Equal(100, rules.TimerMaxPercent);
    }

    [Fact]
    public void HomeScreenSavesNeverRevertAppliedRules()
    {
        var settings = new UiSettings();
        var rules = Host(settings);
        var config = new ConfigViewModel(settings, new NoPicker(), () => { }, (_, _, _, _) => { }, rules);
        rules.Open("combat");
        rules.Pvp = true;
        rules.Apply();

        config.PlayerName = "Saria";
        Assert.True(settings.EnablePvp);
        Assert.Equal("Saria", settings.PlayerName);
    }

    [Theory]
    [InlineData("""{"HostContentFilters":false}""", CheckInfo.Hints)]
    [InlineData("""{"HostContentFilters":true}""", CheckInfo.Stone)]
    [InlineData("""{"HostCheckInfo":"Always"}""", CheckInfo.Always)]
    public void OldContentsFilterSettingsBecomeCheckInfo(string json, CheckInfo expected)
    {
        var settings = System.Text.Json.JsonSerializer.Deserialize<UiSettings>(json)!;
        Assert.Equal(expected, settings.HostCheckInfo);
        Assert.Equal(TrackerPreset.AreaThenGame, settings.HostTrackerPreset);
        Assert.DoesNotContain("HostContentFilters", System.Text.Json.JsonSerializer.Serialize(settings));
        Assert.Contains("\"HostCheckInfo\":\"" + expected + "\"", System.Text.Json.JsonSerializer.Serialize(settings));
    }

    [Theory]
    [InlineData("{}", DeathLinkMode.Off)]
    [InlineData("{\"EnableDeathLink\":false}", DeathLinkMode.Off)]
    [InlineData("{\"EnableDeathLink\":true}", DeathLinkMode.Global)]
    [InlineData("{\"DeathLink\":1}", DeathLinkMode.Team)]
    public void DeathLinkSettingLoadsFromCurrentAndOlderFiles(string json, DeathLinkMode expected)
    {
        var settings = System.Text.Json.JsonSerializer.Deserialize<UiSettings>(json)!;
        Assert.Equal(expected, settings.DeathLink);
        Assert.DoesNotContain("EnableDeathLink", System.Text.Json.JsonSerializer.Serialize(settings));
    }

    private sealed class NoPicker : IFilePicker
    {
        public Task<string?> PickFileAsync(string title, string filterName, params string[] patterns) =>
            Task.FromResult<string?>(null);
    }
}
