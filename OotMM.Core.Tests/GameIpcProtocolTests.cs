using System.Text.Json;
using OotMM.Core;
using Xunit;

namespace OotMM.Core.Tests;

public class GameIpcProtocolTests
{
    [Theory]
    [InlineData("{\"type\":\"endgameReached\",\"boss\":\"ganon\"}", true, "ganon")]
    [InlineData("{\"type\":\"endgameReached\",\"boss\":\"majora\"}", true, "majora")]
    [InlineData("{\"type\":\"endgameReached\",\"boss\":\"twinrova\"}", false, "")]
    [InlineData("{\"type\":\"endgameReached\"}", false, "")]
    [InlineData("{\"type\":\"deathLink\",\"boss\":\"ganon\"}", false, "")]
    public void EndgameReached_AcceptsOnlyGanonAndMajora(string json, bool valid, string boss)
    {
        Assert.Equal(valid, GameIpcProtocol.TryParseEndgameReached(json, out var parsed));
        Assert.Equal(boss, parsed);
    }

    [Fact]
    public void InventoryDebugSet_ParsesValidatedItemAndValue()
    {
        Assert.True(GameIpcProtocol.TryParseInventoryDebugSet(
            """{"type":"inventoryDebugSet","itemId":"OOT_COIN_RED","value":4}""",
            out var update, out var error));
        Assert.Equal("", error);
        Assert.Equal(new InventoryDebugSet("OOT_COIN_RED", 4), update);

        Assert.False(GameIpcProtocol.TryParseInventoryDebugSet(
            """{"type":"inventoryDebugSet","itemId":"../bad","value":4}""",
            out _, out _));
    }

    [Fact]
    public void InventoryMessages_UseRevisionedItemMaps()
    {
        using var snapshot = JsonDocument.Parse(GameIpcProtocol.BuildInventorySnapshot(
            4, new Dictionary<string, uint> { ["OOT_COIN_RED"] = 2 }));
        Assert.Equal(
            GameIpcProtocol.MessageType.InventorySnapshot,
            snapshot.RootElement.GetProperty("type").GetString());
        Assert.Equal(4ul, snapshot.RootElement.GetProperty("revision").GetUInt64());
        Assert.Equal(2u, snapshot.RootElement.GetProperty("items").GetProperty("OOT_COIN_RED").GetUInt32());

        using var delta = JsonDocument.Parse(
            GameIpcProtocol.BuildInventoryDelta(5, "OOT_COIN_RED", 3));
        Assert.Equal(GameIpcProtocol.MessageType.InventoryDelta, delta.RootElement.GetProperty("type").GetString());
        Assert.Equal(5ul, delta.RootElement.GetProperty("revision").GetUInt64());
        Assert.Equal(3u, delta.RootElement.GetProperty("items").GetProperty("OOT_COIN_RED").GetUInt32());
    }

    [Theory]
    [InlineData("{\"type\":\"checkCollected\",\"check\":\"mm:MM_NPC\"}", false)]
    [InlineData("{\"type\":\"checkCollected\",\"check\":\"mm:MM_NPC\",\"present\":true}", true)]
    public void CheckReport_PresentationOptInPreservesCheckIdentity(string json, bool requested)
    {
        Assert.True(GameIpcProtocol.TryParseCheckCollected(json, out var key, out var present, out _));
        Assert.Equal("mm:MM_NPC", key);
        Assert.Equal(requested, present);
    }

    [Theory]
    [InlineData("{\"type\":\"checkCollected\",\"check\":\"mm:MM_NPC\",\"present\":1}")]
    [InlineData("{\"type\":\"checkCollected\",\"check\":\"mm:MM_NPC\",\"present\":\"true\"}")]
    public void CheckReport_RejectsInvalidPresentationFlag(string json)
    {
        Assert.False(GameIpcProtocol.TryParseCheckCollected(json, out _, out _, out _));
    }

    [Fact]
    public void CheckReward_UsesExistingItemPresentationWithCheckCorrelation()
    {
        using var document = JsonDocument.Parse(GameIpcProtocol.BuildPresentItem(
            new ItemRef(Game.Mm, "MM_DEED_LAND", "Land Title Deed"), Game.Mm, 1, 2,
            debug: false, viewerPlayer: 1, checkKey: "mm:MM_NPC"));
        Assert.Equal("presentItem", document.RootElement.GetProperty("type").GetString());
        Assert.Equal("mm:MM_NPC", document.RootElement.GetProperty("check").GetString());
        Assert.Equal(2, document.RootElement.GetProperty("recipientPlayer").GetInt32());
        Assert.False(document.RootElement.GetProperty("debug").GetBoolean());
    }

    [Fact]
    public void RemoteItem_CarriesBackgroundAndQuietFlags()
    {
        using var document = JsonDocument.Parse(GameIpcProtocol.BuildPresentItem(
            new ItemRef(Game.Oot, "OOT_HAMMER", "Hammer"), Game.Oot, 3, 2,
            debug: false, viewerPlayer: 2, background: true, quiet: true));
        Assert.True(document.RootElement.GetProperty("background").GetBoolean());
        Assert.True(document.RootElement.GetProperty("quiet").GetBoolean());
        Assert.Equal(3, document.RootElement.GetProperty("sourcePlayer").GetInt32());
    }

    [Fact]
    public void CheckReward_IsNeitherBackgroundNorQuiet()
    {
        using var document = JsonDocument.Parse(GameIpcProtocol.BuildPresentItem(
            new ItemRef(Game.Oot, "OOT_HAMMER", "Hammer"), Game.Oot, 2, 2,
            debug: false, viewerPlayer: 2, checkKey: "oot:CHECK"));
        Assert.False(document.RootElement.GetProperty("background").GetBoolean());
        Assert.False(document.RootElement.GetProperty("quiet").GetBoolean());
    }

    [Fact]
    public void DebugPresentItemRoundTrips()
    {
        const string json =
            """{"type":"debugPresentItem","itemId":"MM_HAMMER","recipientPlayer":2}""";

        Assert.True(GameIpcProtocol.TryParseDebugPresentItem(
            json, out var request, out var error), error);
        Assert.Equal("MM_HAMMER", request!.ItemId);
        Assert.Equal((ushort)2, request.RecipientPlayer);
    }

    [Theory]
    [InlineData("""{"type":"debugPresentItem","itemId":"MM_HAMMER"}""")]
    [InlineData("""{"type":"debugPresentItem","itemId":"MM_HAMMER","recipientPlayer":0}""")]
    public void DebugPresentItemRejectsInvalidRecipient(string json)
    {
        Assert.False(GameIpcProtocol.TryParseDebugPresentItem(
            json, out var request, out var error));
        Assert.Null(request);
        Assert.NotEmpty(error);
    }

    [Fact]
    public void PresentItemIncludesRoutingMetadata()
    {
        var json = GameIpcProtocol.BuildPresentItem(
            new ItemRef(Game.Mm, "MM_HAMMER", "Megaton Hammer (MM)"),
            Game.Mm,
            2,
            3,
            debug: true,
            viewerPlayer: 2);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        Assert.Equal("presentItem", root.GetProperty("type").GetString());
        Assert.Equal("MM_HAMMER", root.GetProperty("itemId").GetString());
        Assert.Equal("mm", root.GetProperty("itemGame").GetString());
        Assert.Equal("mm", root.GetProperty("destinationGame").GetString());
        Assert.Equal(2, root.GetProperty("sourcePlayer").GetInt32());
        Assert.Equal(3, root.GetProperty("recipientPlayer").GetInt32());
        Assert.Equal(2, root.GetProperty("viewerPlayer").GetInt32());
        Assert.True(root.GetProperty("debug").GetBoolean());
    }

    [Fact]
    public void TryParseHello_ReadsValidMessage()
    {
        const string json =
            """{"type":"hello","protocolMajor":1,"protocolMinor":0,"token":"secret","game":"mm","pid":42,"build":"test"}""";

        Assert.True(GameIpcProtocol.TryParseHello(json, out var hello, out var error), error);
        Assert.NotNull(hello);
        Assert.Equal(Game.Mm, hello!.Game);
        Assert.Equal(42, hello.Pid);
        Assert.Equal("secret", hello.Token);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"type":"hello","game":"bad"}""")]
    [InlineData("invalid")]
    public void TryParseHello_RejectsInvalidMessage(string json)
    {
        Assert.False(GameIpcProtocol.TryParseHello(json, out var hello, out var error));
        Assert.Null(hello);
        Assert.NotEmpty(error);
    }

    [Fact]
    public void BuildSettingsSnapshot_UsesSharedSettingNames()
    {
        var settings = new RosterMeta(true, true, false, 175, true, "syncing", 3);

        using var document = JsonDocument.Parse(GameIpcProtocol.BuildSettingsSnapshot(7, settings));
        var root = document.RootElement;
        Assert.Equal(GameIpcProtocol.MessageType.SettingsSnapshot, root.GetProperty("type").GetString());
        Assert.Equal(7, root.GetProperty("revision").GetInt64());
        Assert.Equal(175, root.GetProperty("settings").GetProperty("speedPercent").GetInt32());
        Assert.True(root.GetProperty("settings").GetProperty("speedSmooth").GetBoolean());
        Assert.False(root.GetProperty("settings").GetProperty("zTargetHold").GetBoolean());
    }

    [Fact]
    public void BuildSettingsSnapshot_CarriesZTargetHold()
    {
        var settings = new RosterMeta(true, false, false, 100, false, "healthy", 0, ZTargetHold: true);

        using var document = JsonDocument.Parse(GameIpcProtocol.BuildSettingsSnapshot(1, settings));
        Assert.True(document.RootElement.GetProperty("settings").GetProperty("zTargetHold").GetBoolean());
    }

    [Fact]
    public void BuildSettingsSnapshot_DefaultsQualityOfLifeOptions()
    {
        var settings = new RosterMeta(true, false, false, 100, false, "healthy", 0);

        using var document = JsonDocument.Parse(GameIpcProtocol.BuildSettingsSnapshot(1, settings));
        var values = document.RootElement.GetProperty("settings");
        Assert.False(values.GetProperty("fairySpotPads").GetBoolean());
        Assert.True(values.GetProperty("potRolling").GetBoolean());
        Assert.True(values.GetProperty("steadyDeityBeams").GetBoolean());
        Assert.True(values.GetProperty("stopTransformSlide").GetBoolean());
    }

    [Fact]
    public void BuildSettingsSnapshot_CarriesPvpDamage()
    {
        var plain = new RosterMeta(true, true, false, 100, false, "healthy", 0);
        var tuned = plain with { PvpDamagePercent = 250 };

        using var plainDocument = JsonDocument.Parse(GameIpcProtocol.BuildSettingsSnapshot(1, plain));
        using var tunedDocument = JsonDocument.Parse(GameIpcProtocol.BuildSettingsSnapshot(1, tuned));
        Assert.Equal(100, plainDocument.RootElement.GetProperty("settings").GetProperty("pvpDamage").GetInt32());
        Assert.Equal(250, tunedDocument.RootElement.GetProperty("settings").GetProperty("pvpDamage").GetInt32());
    }

    [Fact]
    public void BuildSettingsSnapshot_CarriesQualityOfLifeOptions()
    {
        var settings = new RosterMeta(true, false, false, 100, false, "healthy", 0,
                                      FairySpotPads: true, PotRolling: false, SteadyDeityBeams: false,
                                      StopTransformSlide: false);

        using var document = JsonDocument.Parse(GameIpcProtocol.BuildSettingsSnapshot(1, settings));
        var values = document.RootElement.GetProperty("settings");
        Assert.True(values.GetProperty("fairySpotPads").GetBoolean());
        Assert.False(values.GetProperty("potRolling").GetBoolean());
        Assert.False(values.GetProperty("steadyDeityBeams").GetBoolean());
        Assert.False(values.GetProperty("stopTransformSlide").GetBoolean());
    }

    [Fact]
    public void ReadType_RejectsNonObjectJson() =>
        Assert.Equal("", GameIpcProtocol.ReadType("[]"));

    [Fact]
    public void TryParseCrossGameTransition_ReadsNativeDestination()
    {
        const string json =
            """{"type":"crossGameTransition","fromGame":"oot","toGame":"mm","toEntrance":"MM_CLOCK_TOWN","toNativeId":55296,"ootAge":1}""";

        Assert.True(
            GameIpcProtocol.TryParseCrossGameTransition(json, out var transition, out var error),
            error);
        Assert.NotNull(transition);
        Assert.Equal(Game.Oot, transition!.FromGame);
        Assert.Equal(Game.Mm, transition.ToGame);
        Assert.Equal("MM_CLOCK_TOWN", transition.ToEntrance);
        Assert.Equal((uint)55296, transition.ToNativeId);
        Assert.Equal((uint)1, transition.OotAge);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"type":"crossGameTransition","fromGame":"oot","toGame":"oot","toEntrance":""}""")]
    [InlineData("""{"type":"crossGameTransition","fromGame":"oot","toGame":"oot","toEntrance":"OOT_MARKET"}""")]
    [InlineData("invalid")]
    public void TryParseCrossGameTransition_RejectsMalformedMessages(string json)
    {
        Assert.False(
            GameIpcProtocol.TryParseCrossGameTransition(json, out var transition, out var error));
        Assert.Null(transition);
        Assert.NotEmpty(error);
    }

    [Fact]
    public void TryParseRenewalGrant_ReadsItemAndRejectsOthers()
    {
        Assert.True(GameIpcProtocol.TryParseRenewalGrant(
            """{"type":"renewalGrant","itemId":"MM_BOMBS_5"}""", out var itemId));
        Assert.Equal("MM_BOMBS_5", itemId);
        Assert.False(GameIpcProtocol.TryParseRenewalGrant(
            """{"type":"renewalGrant","itemId":"bad id"}""", out _));
        Assert.False(GameIpcProtocol.TryParseRenewalGrant(
            """{"type":"checkCollected","check":"mm:MM_NPC"}""", out _));
    }

    [Fact]
    public void TryParseCheckCollected_ReadsValidKey()
    {
        Assert.True(GameIpcProtocol.TryParseCheckCollected(
            """{"type":"checkCollected","check":"oot:OOT_KOKIRI_SWORD_CHEST"}""",
            out var checkKey, out var error), error);
        Assert.Equal("oot:OOT_KOKIRI_SWORD_CHEST", checkKey);

        Assert.Equal("oot", GameIpcProtocol.SplitCheckKey(checkKey, out var checkId));
        Assert.Equal("OOT_KOKIRI_SWORD_CHEST", checkId);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"type":"checkCollected","check":""}""")]
    [InlineData("""{"type":"checkCollected","check":"OOT_NO_GAME_TAG"}""")]
    [InlineData("""{"type":"checkCollected","check":"bad:OOT_CHECK"}""")]
    [InlineData("""{"type":"checkCollected","check":"oot:"}""")]
    [InlineData("""{"type":"checkAccepted","check":"oot:OOT_CHECK"}""")]
    [InlineData("invalid")]
    public void TryParseCheckCollected_RejectsInvalidKeys(string json)
    {
        Assert.False(GameIpcProtocol.TryParseCheckCollected(json, out var checkKey, out var error));
        Assert.Equal("", checkKey);
        Assert.NotEmpty(error);
    }

    [Fact]
    public void CheckAcceptedAndSnapshot_EchoKeysVerbatim()
    {
        using var accepted = JsonDocument.Parse(
            GameIpcProtocol.BuildCheckAccepted("mm:MM_WOODFALL_CHEST"));
        Assert.Equal(
            GameIpcProtocol.MessageType.CheckAccepted,
            accepted.RootElement.GetProperty("type").GetString());
        Assert.Equal("mm:MM_WOODFALL_CHEST", accepted.RootElement.GetProperty("check").GetString());

        using var snapshot = JsonDocument.Parse(GameIpcProtocol.BuildCompletedChecks(
            ["oot:OOT_CHECK_A", "mm:MM_CHECK_B"]));
        Assert.Equal(
            GameIpcProtocol.MessageType.CompletedChecks,
            snapshot.RootElement.GetProperty("type").GetString());
        var checks = snapshot.RootElement.GetProperty("checks");
        Assert.Equal(2, checks.GetArrayLength());
        Assert.Equal("oot:OOT_CHECK_A", checks[0].GetString());
        Assert.Equal("mm:MM_CHECK_B", checks[1].GetString());
    }

    [Fact]
    public void BuildCompletedChecks_AllowsEmptySnapshot()
    {
        using var snapshot = JsonDocument.Parse(GameIpcProtocol.BuildCompletedChecks([]));
        Assert.Equal(0, snapshot.RootElement.GetProperty("checks").GetArrayLength());
    }

    [Fact]
    public void BuildCrossGameTransition_CreatesRecoverableAnchorPacket()
    {
        var seed = new Seed
        {
            Format = Seed.CurrentFormat,
            GeneratorVersion = Seed.RequiredGeneratorVersion,
            SeedId = "seed",
            SettingsHash = "settings",
            TeamId = "team",
            PlayerId = 2,
        };
        var transition = new CrossGameTransition(
            Game.Mm, Game.Oot, "OOT_TEMPLE_SHADOW", 55, 1);

        var packet = AnchorPackets.BuildCrossGameTransition(transition, seed);

        Assert.Equal(transition, AnchorPackets.ParseCrossGameTransition(packet));
        Assert.True(AnchorPackets.MatchesSeedIdentity(packet, seed));
    }

    [Fact]
    public void EntranceTaken_CarriesTheGameSourceAndSerial()
    {
        Assert.True(GameIpcProtocol.TryParseEntranceTaken(
            """{"type":"entranceTaken","game":"mm","source":36864,"serial":7}""",
            out var game, out var source, out var serial));

        Assert.Equal(Game.Mm, game);
        Assert.Equal(36864u, source);
        Assert.Equal(7ul, serial);
        Assert.Equal("""{"type":"entranceAccepted","serial":7}""", GameIpcProtocol.BuildEntranceAccepted(serial));
    }

    [Theory]
    [InlineData("""{"type":"entranceTaken","game":"mm","source":36864}""")]
    [InlineData("""{"type":"entranceTaken","game":"other","source":1,"serial":1}""")]
    [InlineData("""{"type":"entranceTaken","game":"oot","source":-1,"serial":1}""")]
    [InlineData("""{"type":"location","game":"oot","scene":81,"entrance":219}""")]
    [InlineData("not json")]
    public void EntranceTaken_RejectsAnythingElse(string json)
    {
        Assert.False(GameIpcProtocol.TryParseEntranceTaken(json, out _, out _, out _));
    }

    [Fact]
    public void HintRead_CarriesTheGameStoneAndSerial()
    {
        Assert.True(GameIpcProtocol.TryParseHintRead(
            """{"type":"hintRead","game":"mm","stoneKey":69,"serial":4}""",
            out var game, out var stoneKey, out var serial));

        Assert.Equal(Game.Mm, game);
        Assert.Equal(69u, stoneKey);
        Assert.Equal(4ul, serial);
        Assert.Equal("""{"type":"hintAccepted","serial":4}""", GameIpcProtocol.BuildHintAccepted(serial));
    }

    [Theory]
    [InlineData("""{"type":"hintRead","game":"oot","stoneKey":3}""")]
    [InlineData("""{"type":"hintRead","game":"tp","stoneKey":3,"serial":1}""")]
    [InlineData("""{"type":"hintRead","game":"oot","stoneKey":-3,"serial":1}""")]
    [InlineData("""{"type":"entranceTaken","game":"oot","source":3,"serial":1}""")]
    [InlineData("not json")]
    public void HintRead_RejectsAnythingElse(string json)
    {
        Assert.False(GameIpcProtocol.TryParseHintRead(json, out _, out _, out _));
    }

    [Fact]
    public void Location_CarriesTheSceneAndEntrance()
    {
        Assert.True(GameIpcProtocol.TryParseLocation(
            """{"type":"location","game":"oot","scene":81,"entrance":219}""", out var location));

        Assert.Equal(new GameLocation(Game.Oot, 81, 219), location);
        Assert.False(GameIpcProtocol.TryParseLocation("""{"type":"location","game":"oot","scene":81}""", out _));
        Assert.False(GameIpcProtocol.TryParseLocation("""{"type":"heartbeat"}""", out _));
    }

    [Fact]
    public void Location_CarriesTheRoomAndInstance()
    {
        Assert.True(GameIpcProtocol.TryParseLocation(
            """{"type":"location","game":"mm","scene":7,"entrance":5120,"room":4,"instance":3}""", out var location));

        Assert.Equal(new GameLocation(Game.Mm, 7, 5120, 4, 3), location);
    }

    [Fact]
    public void LocationCleared_NamesTheGameThatLeftGameplay()
    {
        Assert.True(GameIpcProtocol.TryParseLocationCleared("""{"type":"locationCleared","game":"mm"}""", out var game));
        Assert.Equal(Game.Mm, game);
        Assert.False(GameIpcProtocol.TryParseLocationCleared("""{"type":"locationCleared","game":"x"}""", out _));
        Assert.False(GameIpcProtocol.TryParseLocationCleared("""{"type":"location","game":"oot"}""", out _));
    }
}
