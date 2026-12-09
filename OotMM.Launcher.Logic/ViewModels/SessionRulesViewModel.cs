using OotMM.Core;
using OotMM.Core.Relay;
using OotMM.Launcher.Models;
using OotMM.Launcher.Session;

namespace OotMM.Launcher.ViewModels;

public sealed class SessionRulesViewModel : ViewModelBase
{
    public const int HostMode = 0;
    public const int PlayerMode = 1;
    public const int SoloMode = 2;

    private static readonly string[] TrackerLabels =
    [
        "Off",
        "Current area only",
        "Current area; the whole game after that game's Stone of Agony",
        "Nothing until that game's Stone of Agony, then current area",
        "Nothing until that game's Stone of Agony, then the whole game",
        "The whole game from the start",
    ];

    private static readonly string[] CheckInfoLabels =
    [
        "Off",
        "Gossip hints only",
        "Gossip hints, then contents filters after that game's Stone of Agony",
        "Contents filters after that game's Stone of Agony",
        "Contents filters always",
    ];

    private static readonly string[] DeathLinkLabels = ["Off", "Team", "Global"];

    private static readonly Dictionary<string, string[]> SectionKeys = new()
    {
        ["tracker"] = ["tracker", "areas", "info", "cross", "hints", "map"],
        ["combat"] = ["pvp", "pvpDamage", "ff"],
        ["deathlink"] = ["deathLink"],
        ["traps"] = ["traps"],
        ["speed"] = ["speed", "speedMin", "speedMax"],
    };

    private static readonly RelayRules Defaults = new();

    private readonly UiSettings _settings;
    private readonly Func<bool> _homeMultiworld;
    private readonly Func<RelayEngine?> _engine;
    private SessionCoordinator? _coordinator;
    private Func<bool> _hostsSession = () => false;
    private RelayRules? _draft;
    private bool _open;
    private TrapSettingsViewModel _traps;
    private string _section = "tracker";
    private int _revision;
    private string _signature = "";

    public SessionRulesViewModel(UiSettings settings, Func<bool> homeMultiworld, Func<RelayEngine?> engine)
    {
        _settings = settings;
        _homeMultiworld = homeMultiworld;
        _engine = engine;
        ReplaceTraps(settings.ToRelayRules().Traps);
    }

    public int Mode => _coordinator is { } coordinator
        ? coordinator.Session.Seed.IsMultiworld ? _hostsSession() ? HostMode : PlayerMode : SoloMode
        : _homeMultiworld() ? _settings.HostRelay ? HostMode : PlayerMode : SoloMode;

    public bool IsPlayer => Mode == PlayerMode;

    public bool IsSolo => Mode == SoloMode;

    public bool InSession => _coordinator is not null;

    public bool HasRules => Applied is not null;

    public bool Editable => !IsPlayer && _draft is not null;

    public int Revision => _revision;

    public string Section
    {
        get => _section;
        set => Set(ref _section, value);
    }

    public TrapSettingsViewModel Traps => _traps;

    public string ConnectionStatus => _settings.HostRelay
        ? $"Hosting on port {_settings.RelayPort}"
        : $"Joining {(_settings.MultiworldAddress.Trim().Length > 0 ? _settings.MultiworldAddress.Trim() : "a relay")}";

    public string RelayPortText => _settings.RelayPort.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public string MultiworldAddress => _settings.MultiworldAddress;

    public string PlayerName => _settings.PlayerName;

    public bool HostRelay => _settings.HostRelay;

    public bool Dirty => _draft is not null && Applied is { } applied && !_draft.SameAs(applied);

    public bool CanApply => Dirty && _traps.KnockbackError.Length == 0;

    public int ChangedCount => SummaryKeys().Count(SummaryChanged);

    public int TrackerCount => TrackerLabels.Length;

    public int CheckInfoCount => CheckInfoLabels.Length;

    public string TrackerLabel(int index) => TrackerLabels[index];

    public string CheckInfoLabel(int index) => CheckInfoLabels[index];

    public int Tracker
    {
        get => (int)Shown.Tracker;
        set => Edit(r => r.Tracker = Enum.IsDefined((TrackerPreset)value) ? (TrackerPreset)value : r.Tracker);
    }

    public int CheckInfo
    {
        get => (int)Shown.CheckInfo;
        set => Edit(r => r.CheckInfo = Enum.IsDefined((CheckInfo)value) ? (CheckInfo)value : r.CheckInfo);
    }

    public bool CrossWorldHints
    {
        get => Shown.CrossWorldHints;
        set => Edit(r => r.CrossWorldHints = value);
    }

    public bool DiscoveredAreas
    {
        get => Shown.DiscoveredAreas;
        set => Edit(r => r.DiscoveredAreas = value);
    }

    public bool Hints
    {
        get => Shown.Hints;
        set => Edit(r => r.Hints = value);
    }

    public bool EntranceMap
    {
        get => Shown.EntranceMap;
        set => Edit(r => r.EntranceMap = value);
    }

    public bool Pvp
    {
        get => Shown.Pvp;
        set => Edit(r =>
        {
            r.Pvp = value;
            r.FriendlyFire = value && r.FriendlyFire;
        });
    }

    public int PvpDamage
    {
        get => Shown.PvpDamagePercent;
        set => Edit(r => r.PvpDamagePercent = Core.Relay.PvpDamage.Clamp(value));
    }

    public bool FriendlyFire
    {
        get => Shown.FriendlyFire;
        set => Edit(r => r.FriendlyFire = value && r.Pvp);
    }

    public int DeathLink
    {
        get => (int)Shown.DeathLink;
        set => Edit(r => r.DeathLink = Enum.IsDefined((DeathLinkMode)value) ? (DeathLinkMode)value : r.DeathLink);
    }

    public bool TimerEnabled
    {
        get => Shown.TimerEnabled;
        set => Edit(r => r.TimerEnabled = value);
    }

    public int TimerMin
    {
        get => Shown.TimerMinPercent;
        set => Edit(r => r.TimerMinPercent = Math.Clamp(value, 0, 100));
    }

    public int TimerMax
    {
        get => Shown.TimerMaxPercent;
        set => Edit(r => r.TimerMaxPercent = Math.Clamp(value, 100, 1000));
    }

    public bool UsesHints => CheckInfos.UsesHints(Shown.CheckInfo);

    public bool IsChanged(string key) => IsChanged(Shown, key);

    public bool SectionChanged(string section) =>
        SectionKeys.TryGetValue(section, out var keys) && keys.Where(key => !IsSolo || key is not ("cross" or "hints" or "map")).Any(IsChanged);

    public string SummaryLabel(string key) => key switch
    {
        "tracker" => "Tracker",
        "info" => "Check info",
        "pvp" => "PvP",
        "deathlink" => "Death link",
        "traps" => "Traps",
        "speed" => "Game speed",
        _ => throw new ArgumentOutOfRangeException(nameof(key), key),
    };

    public string SummaryValue(string key)
    {
        if (Applied is not { } rules)
        {
            return "";
        }

        return key switch
        {
            "tracker" => TrackerLabels[(int)rules.Tracker]
                         + (rules.DiscoveredAreas && rules.Tracker != TrackerPreset.Off ? ", discovered areas only" : ""),
            "info" => CheckInfoLabels[(int)rules.CheckInfo]
                      + (!IsSolo && CheckInfos.UsesHints(rules.CheckInfo) && rules.CrossWorldHints ? ", cross-world" : ""),
            "pvp" => rules.Pvp
                ? $"On, {rules.PvpDamagePercent}% damage" + (rules.FriendlyFire ? ", friendly fire" : "")
                : "Off",
            "deathlink" => DeathLinkLabels[(int)rules.DeathLink],
            "traps" => rules.Traps.IsOriginal ? "Original" : "Custom",
            "speed" => rules.TimerEnabled ? $"{rules.TimerMinPercent}% to {rules.TimerMaxPercent}%" : "Fixed at 100%",
            _ => throw new ArgumentOutOfRangeException(nameof(key), key),
        };
    }

    public bool SummaryChanged(string key) => Applied is { } rules && key switch
    {
        "tracker" => IsChanged(rules, "tracker") || IsChanged(rules, "areas"),
        "info" => IsChanged(rules, "info") || (!IsSolo && IsChanged(rules, "cross")),
        "pvp" => IsChanged(rules, "pvp") || IsChanged(rules, "pvpDamage") || IsChanged(rules, "ff"),
        "deathlink" => IsChanged(rules, "deathLink"),
        "traps" => IsChanged(rules, "traps"),
        "speed" => IsChanged(rules, "speed") || IsChanged(rules, "speedMin") || IsChanged(rules, "speedMax"),
        _ => throw new ArgumentOutOfRangeException(nameof(key), key),
    };

    public int SummaryCount => SummaryKeys().Length;

    public string SummaryKey(int index) => SummaryKeys() is var keys && index < keys.Length ? keys[index] : "";

    public void Open(string section)
    {
        Section = section;
        _open = true;
        _draft = IsPlayer ? null : Applied?.Clone();
        ReplaceTraps(Shown.Traps);
        RaiseAll();
    }

    public void Close()
    {
        _open = false;
        _draft = null;
        ReplaceTraps(Shown.Traps);
        RaiseAll();
    }

    public void ResetPage()
    {
        if (_draft is null)
        {
            return;
        }

        switch (_section)
        {
            case "tracker":
                _draft.Tracker = Defaults.Tracker;
                _draft.CheckInfo = Defaults.CheckInfo;
                _draft.DiscoveredAreas = Defaults.DiscoveredAreas;
                if (!IsSolo)
                {
                    _draft.CrossWorldHints = Defaults.CrossWorldHints;
                    _draft.Hints = Defaults.Hints;
                    _draft.EntranceMap = Defaults.EntranceMap;
                }

                break;
            case "combat":
                _draft.Pvp = Defaults.Pvp;
                _draft.PvpDamagePercent = Defaults.PvpDamagePercent;
                _draft.FriendlyFire = Defaults.FriendlyFire;
                break;
            case "deathlink":
                _draft.DeathLink = Defaults.DeathLink;
                break;
            case "traps":
                _draft.Traps = new TrapTuning().Normalized();
                ReplaceTraps(_draft.Traps);
                break;
            case "speed":
                _draft.TimerEnabled = Defaults.TimerEnabled;
                _draft.TimerMinPercent = Defaults.TimerMinPercent;
                _draft.TimerMaxPercent = Defaults.TimerMaxPercent;
                break;
            default:
                return;
        }

        RaiseAll();
    }

    public void Apply()
    {
        if (_draft is null || !CanApply)
        {
            return;
        }

        _settings.SetRelayRules(_draft);
        _settings.Save();
        if (Mode == HostMode && _engine() is { } engine)
        {
            engine.SubmitRules(_settings.ToRelayRules());
        }
        else if (Mode == SoloMode && _coordinator is { } coordinator)
        {
            coordinator.ApplySoloRules(_settings.ToRelayRules().Traps);
        }

        _draft = _settings.ToRelayRules();
        RaiseAll();
    }

    internal void BindSession(SessionCoordinator coordinator, Func<bool> hostsSession)
    {
        _coordinator = coordinator;
        _hostsSession = hostsSession;
        Close();
    }

    internal void UnbindSession(SessionCoordinator coordinator)
    {
        if (_coordinator != coordinator)
        {
            return;
        }

        _coordinator = null;
        _hostsSession = () => false;
        Close();
    }

    public void Refresh()
    {
        var signature = Signature();
        if (signature == _signature)
        {
            return;
        }

        _signature = signature;
        if (IsPlayer)
        {
            _draft = null;
            ReplaceTraps(Shown.Traps);
        }
        else if (_draft is null)
        {
            _draft = _open ? Applied?.Clone() : null;
            ReplaceTraps(Shown.Traps);
        }

        RaiseAll();
    }

    private RelayRules? Applied => IsPlayer
        ? _coordinator?.Multiworld?.ReceivedRules
        : _settings.ToRelayRules();

    private RelayRules Shown => _draft ?? Applied ?? Defaults;

    private string Signature() =>
        string.Join('|', Mode, InSession, _settings.HostRelay, _settings.RelayPort, _settings.MultiworldAddress,
                    _settings.PlayerName, Applied is { } rules
                        ? string.Join('|', rules.Summary().Append($"{rules.PvpDamagePercent}|{rules.FriendlyFire}|{rules.TimerMinPercent}|{rules.TimerMaxPercent}"))
                        : "none");

    private string[] SummaryKeys() => IsSolo
        ? ["tracker", "info", "traps"]
        : ["tracker", "info", "pvp", "deathlink", "traps", "speed"];

    private static bool IsChanged(RelayRules rules, string key) => key switch
    {
        "tracker" => rules.Tracker != Defaults.Tracker,
        "info" => rules.CheckInfo != Defaults.CheckInfo,
        "cross" => rules.CrossWorldHints != Defaults.CrossWorldHints,
        "areas" => rules.DiscoveredAreas != Defaults.DiscoveredAreas,
        "hints" => rules.Hints != Defaults.Hints,
        "map" => rules.EntranceMap != Defaults.EntranceMap,
        "pvp" => rules.Pvp != Defaults.Pvp,
        "pvpDamage" => rules.PvpDamagePercent != Defaults.PvpDamagePercent,
        "ff" => rules.FriendlyFire != Defaults.FriendlyFire,
        "deathLink" => rules.DeathLink != Defaults.DeathLink,
        "traps" => !rules.Traps.IsOriginal,
        "speed" => rules.TimerEnabled != Defaults.TimerEnabled,
        "speedMin" => rules.TimerMinPercent != Defaults.TimerMinPercent,
        "speedMax" => rules.TimerMaxPercent != Defaults.TimerMaxPercent,
        _ => throw new ArgumentOutOfRangeException(nameof(key), key),
    };

    private void Edit(Action<RelayRules> edit)
    {
        if (_draft is null || IsPlayer)
        {
            return;
        }

        edit(_draft);
        RaiseAll();
    }

    private TrapSettingsViewModel NewTraps(TrapTuning traps) => new(traps, edited =>
    {
        if (_draft is not null && !IsPlayer)
        {
            _draft.Traps = edited;
            RaiseAll();
        }
    });

    [System.Diagnostics.CodeAnalysis.MemberNotNull(nameof(_traps))]
    private void ReplaceTraps(TrapTuning traps)
    {
        _traps = NewTraps(traps);
        _traps.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TrapSettingsViewModel.KnockbackError))
            {
                Raise(nameof(CanApply));
            }
        };
        Raise(nameof(Traps));
    }

    private void RaiseAll()
    {
        _revision++;
        foreach (var name in new[]
                 {
                     nameof(Mode), nameof(IsPlayer), nameof(IsSolo), nameof(InSession), nameof(HasRules), nameof(Editable),
                     nameof(Tracker), nameof(CheckInfo), nameof(CrossWorldHints), nameof(DiscoveredAreas), nameof(Hints), nameof(EntranceMap),
                     nameof(Pvp), nameof(PvpDamage), nameof(FriendlyFire), nameof(DeathLink), nameof(TimerEnabled),
                     nameof(TimerMin), nameof(TimerMax), nameof(UsesHints), nameof(Dirty), nameof(CanApply),
                     nameof(ChangedCount), nameof(SummaryCount), nameof(ConnectionStatus), nameof(RelayPortText),
                     nameof(MultiworldAddress), nameof(PlayerName), nameof(HostRelay), nameof(Revision),
                 })
        {
            Raise(name);
        }
    }
}
