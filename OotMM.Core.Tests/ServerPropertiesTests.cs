using OotMM.Core.Relay;
using Xunit;

namespace OotMM.Core.Tests;

public class ServerPropertiesTests
{
    [Fact]
    public void EmptyFileGivesDefaults()
    {
        var config = ServerProperties.Parse([]);
        Assert.Equal(RelayProtocol.DefaultPort, config.Port);
        Assert.True(config.Rules.SameAs(new RelayRules()));
        Assert.Empty(config.Warnings);
    }

    [Fact]
    public void EveryKeyIsRead()
    {
        var config = ServerProperties.Parse(
        [
            "# comment",
            "; comment",
            "port=43000",
            "manifest-bootstrap=false",
            "tracker=noneThenGame",
            "check-info=hintsThenStone",
            "cross-world-hints=on",
            "discovered-areas=on",
            "hints=no",
            "entrance-map=0",
            "pvp=true",
            "pvp-damage=250",
            "friendly-fire=yes",
            "death-link=global",
            "trap-ice-breakout=200",
            "trap-ice-damage=300",
            "trap-fire-damage=400",
            "trap-fire-seconds=2.5",
            "trap-shock-damage=500",
            "trap-shock-seconds=3",
            "trap-knockback=25:200, 50:60-120",
            "timer-enabled=false",
            "timer-min=50",
            "timer-max=400",
        ]);

        var rules = config.Rules;
        Assert.Empty(config.Warnings);
        Assert.Equal(43000, config.Port);
        Assert.False(rules.AllowManifestBootstrap);
        Assert.Equal(TrackerPreset.NoneThenGame, rules.Tracker);
        Assert.Equal(CheckInfo.HintsThenStone, rules.CheckInfo);
        Assert.True(rules.CrossWorldHints);
        Assert.True(rules.DiscoveredAreas);
        Assert.False(rules.Hints);
        Assert.False(rules.EntranceMap);
        Assert.True(rules.Pvp);
        Assert.Equal(250, rules.PvpDamagePercent);
        Assert.True(rules.FriendlyFire);
        Assert.Equal(DeathLinkMode.Global, rules.DeathLink);
        Assert.Equal(200, rules.Traps.IceBreakoutPercent);
        Assert.Equal(300, rules.Traps.IceDamagePercent);
        Assert.Equal(400, rules.Traps.FireDamagePercent);
        Assert.Equal(2.5, rules.Traps.FireSeconds);
        Assert.Equal(500, rules.Traps.ShockDamagePercent);
        Assert.Equal(3, rules.Traps.ShockSeconds);
        Assert.Equal("25:200, 50:60-120", rules.Traps.Knockback);
        Assert.False(rules.TimerEnabled);
        Assert.Equal(50, rules.TimerMinPercent);
        Assert.Equal(400, rules.TimerMaxPercent);
    }

    [Theory]
    [InlineData("port=0")]
    [InlineData("port=99999")]
    [InlineData("death-link=sometimes")]
    [InlineData("tracker=sideways")]
    [InlineData("check-info=maybe")]
    [InlineData("pvp=perhaps")]
    [InlineData("pvp-damage=5")]
    [InlineData("pvp-damage=1001")]
    [InlineData("timer-min=-1")]
    [InlineData("timer-max=2000")]
    [InlineData("trap-ice-damage=lots")]
    [InlineData("trap-fire-seconds=long")]
    [InlineData("trap-knockback=far")]
    [InlineData("colour=blue")]
    [InlineData("no equals sign")]
    public void BadLinesWarnAndKeepDefaults(string line)
    {
        var config = ServerProperties.Parse(["pvp=false", line]);
        var warning = Assert.Single(config.Warnings);
        Assert.StartsWith("server.properties line 2: ", warning);
        Assert.Equal(RelayProtocol.DefaultPort, config.Port);
        Assert.True(config.Rules.SameAs(new RelayRules()));
    }

    [Theory]
    [InlineData(new[] { "content-filters=false" }, CheckInfo.Hints)]
    [InlineData(new[] { "content-filters=true" }, CheckInfo.Hints)]
    [InlineData(new[] { "content-filters=false", "check-info=always" }, CheckInfo.Always)]
    public void OldContentFiltersKeyMapsToCheckInfoWithAWarning(string[] lines, CheckInfo expected)
    {
        var config = ServerProperties.Parse(lines);
        Assert.Equal(expected, config.Rules.CheckInfo);
        Assert.Contains(config.Warnings, warning => warning.Contains("content-filters is replaced by check-info"));
    }

    [Fact]
    public void SlowestAboveFastestWarns()
    {
        var config = ServerProperties.Parse(["timer-min=300", "timer-max=200"]);
        Assert.Contains(config.Warnings, warning => warning.Contains("timer-min 300 is above timer-max 200"));
    }

    [Fact]
    public void RenderedFileReadsBackToTheSameRules()
    {
        var rules = new RelayRules
        {
            Pvp = true,
            FriendlyFire = true,
            PvpDamagePercent = 70,
            DeathLink = DeathLinkMode.Team,
            TimerEnabled = false,
            TimerMinPercent = 25,
            TimerMaxPercent = 500,
            AllowManifestBootstrap = false,
            Tracker = TrackerPreset.Area,
            CheckInfo = CheckInfo.Always,
            EntranceMap = false,
            Hints = false,
            CrossWorldHints = true,
            DiscoveredAreas = true,
            Traps = new TrapTuning { IceBreakoutPercent = 50, FireSeconds = 1.5, Knockback = "10:5-10" },
        };

        var text = ServerProperties.Render(rules, 41000);
        var config = ServerProperties.Parse(text.Split('\n'));

        Assert.Empty(config.Warnings);
        Assert.Equal(41000, config.Port);
        Assert.True(config.Rules.SameAs(rules));
    }

    [Fact]
    public void RenderedFileIsGroupedLikeTheSessionRulesDialog()
    {
        var text = ServerProperties.Render(new RelayRules(), RelayProtocol.DefaultPort);
        string[] groups = ["Connection", "Tracker and hints", "PvP", "Death link", "Traps", "Game speed"];
        var positions = groups.Select(group => text.IndexOf($"# ---- {group} ----", StringComparison.Ordinal)).ToList();
        Assert.DoesNotContain(-1, positions);
        Assert.Equal(positions.OrderBy(position => position), positions);
        Assert.True(text.IndexOf("timer-max=", StringComparison.Ordinal) > positions[^1]);
        Assert.True(text.IndexOf("tracker=", StringComparison.Ordinal) > positions[1]);
    }

    [Fact]
    public void LoadCreatesTheDefaultsFileWhenMissing()
    {
        var path = Path.Combine(Path.GetTempPath(), "ootmm-props-" + Guid.NewGuid().ToString("N")[..8] + ".properties");
        try
        {
            var created = ServerProperties.Load(path);
            Assert.True(created.Created);
            Assert.True(File.Exists(path));

            var loaded = ServerProperties.Load(path);
            Assert.False(loaded.Created);
            Assert.Empty(loaded.Warnings);
            Assert.True(loaded.Rules.SameAs(new RelayRules()));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
