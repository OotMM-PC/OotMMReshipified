using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

using OotMM.Core.Models;

namespace OotMM.Launcher.Models;

public sealed class UiSettings
{
    public string SeedPath { get; set; } = "";
    public string OotExePath { get; set; } = "";
    public string MmExePath { get; set; } = "";

    public string MultiworldAddress { get; set; } = "127.0.0.1:42801";
    public string PlayerName { get; set; } = "";
    public bool HostRelay { get; set; }
    public int RelayPort { get; set; } = 42801;
    public bool EnablePvp { get; set; }
    public bool EnableFriendlyFire { get; set; }
    public int PvpDamagePercent { get; set; } = OotMM.Core.Relay.RelayRules.DefaultPvpDamagePercent;
    public OotMM.Core.Relay.DeathLinkMode DeathLink { get; set; }
    [JsonConverter(typeof(JsonStringEnumConverter<OotMM.Core.Relay.TrackerPreset>))]
    public OotMM.Core.Relay.TrackerPreset HostTrackerPreset { get; set; } = OotMM.Core.Relay.TrackerPreset.AreaThenGame;
    [JsonConverter(typeof(JsonStringEnumConverter<OotMM.Core.Relay.CheckInfo>))]
    public OotMM.Core.Relay.CheckInfo HostCheckInfo { get; set; } = OotMM.Core.Relay.CheckInfo.Hints;
    public bool HostEntranceMap { get; set; } = true;
    public bool HostHints { get; set; } = true;
    public bool HostCrossWorldHints { get; set; }
    public bool HostDiscoveredAreas { get; set; }
    public bool HostTimerEnabled { get; set; } = true;
    public int HostTimerMin { get; set; }
    public int HostTimerMax { get; set; } = 250;

    public bool HostContentFilters
    {
        set => HostCheckInfo = value ? OotMM.Core.Relay.CheckInfo.Stone : OotMM.Core.Relay.CheckInfo.Hints;
    }

    public bool EnableDeathLink
    {
        set
        {
            if (value)
            {
                DeathLink = OotMM.Core.Relay.DeathLinkMode.Global;
            }
        }
    }

    public List<string> PlayerModelOot { get; set; } = [];
    public List<string> PlayerModelMm { get; set; } = [];
    public bool PortOotAdultModel { get; set; } = true;
    public bool PortOotChildModel { get; set; }
    public int MaxModelSyncMb { get; set; } = ModelSyncPolicy.DefaultMaxMegabytes;

    public int Theme { get; set; }

    public bool DevMode { get; set; }
    public bool SpeedMatchFramerate { get; set; }
    public bool HoldToZTarget { get; set; }
    public bool RemoteItemPrompts { get; set; } = true;
    public bool FairySpotPads { get; set; }
    public bool PotRolling { get; set; } = true;
    public bool SteadyDeityBeams { get; set; } = true;
    public bool StopTransformSlide { get; set; } = true;
    public bool EntranceMap { get; set; } = true;
    public bool HintButton { get; set; }
    public int CurrentArea { get; set; } = (int)OotMM.Core.CurrentAreaMode.Doors;
    public OotMM.Core.TrapTuning Traps { get; set; } = new();

    public double UiScale { get; set; } = 1.0;
    public bool ShowSidebar { get; set; } = true;

    public OotMM.Core.Relay.RelayRules ToRelayRules()
    {
        var defaults = new OotMM.Core.Relay.RelayRules();
        return new OotMM.Core.Relay.RelayRules
        {
            Pvp = EnablePvp,
            FriendlyFire = EnablePvp && EnableFriendlyFire,
            PvpDamagePercent = OotMM.Core.Relay.PvpDamage.Clamp(PvpDamagePercent),
            DeathLink = Enum.IsDefined(DeathLink) ? DeathLink : defaults.DeathLink,
            TimerEnabled = HostTimerEnabled,
            TimerMinPercent = Math.Clamp(HostTimerMin, 0, 100),
            TimerMaxPercent = Math.Clamp(HostTimerMax, 100, 1000),
            Tracker = Enum.IsDefined(HostTrackerPreset) ? HostTrackerPreset : defaults.Tracker,
            CheckInfo = Enum.IsDefined(HostCheckInfo) ? HostCheckInfo : defaults.CheckInfo,
            EntranceMap = HostEntranceMap,
            Hints = HostHints,
            CrossWorldHints = HostCrossWorldHints,
            DiscoveredAreas = HostDiscoveredAreas,
            Traps = (Traps ?? new OotMM.Core.TrapTuning()).Normalized(),
        };
    }

    public void SetRelayRules(OotMM.Core.Relay.RelayRules rules)
    {
        EnablePvp = rules.Pvp;
        EnableFriendlyFire = rules.Pvp && rules.FriendlyFire;
        PvpDamagePercent = OotMM.Core.Relay.PvpDamage.Clamp(rules.PvpDamagePercent);
        DeathLink = rules.DeathLink;
        HostTimerEnabled = rules.TimerEnabled;
        HostTimerMin = Math.Clamp(rules.TimerMinPercent, 0, 100);
        HostTimerMax = Math.Clamp(rules.TimerMaxPercent, 100, 1000);
        HostTrackerPreset = rules.Tracker;
        HostCheckInfo = rules.CheckInfo;
        HostEntranceMap = rules.EntranceMap;
        HostHints = rules.Hints;
        HostCrossWorldHints = rules.CrossWorldHints;
        HostDiscoveredAreas = rules.DiscoveredAreas;
        Traps = rules.Traps.Normalized();
    }

    [JsonIgnore]
    private static string FilePath => Path.Combine(AppContext.BaseDirectory, "launcher.ui.json");

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
    };

    public static UiSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                return JsonSerializer.Deserialize<UiSettings>(File.ReadAllText(FilePath))
                       ?? new UiSettings();
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
        }

        return new UiSettings();
    }

    public void Save()
    {
        OotMM.Core.DurableFile.WriteAtomic(
            FilePath, JsonSerializer.Serialize(this, SerializerOptions));
    }
}
