using System.Globalization;

namespace OotMM.Core.Relay;

public sealed class ServerProperties
{
    public RelayRules Rules { get; } = new();
    public int Port { get; set; } = RelayProtocol.DefaultPort;
    public List<string> Warnings { get; } = [];
    public bool Created { get; private set; }

    public static ServerProperties Load(string path)
    {
        if (!File.Exists(path))
        {
            var defaults = new ServerProperties();
            try
            {
                File.WriteAllText(path, Render(defaults.Rules, defaults.Port));
                defaults.Created = true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                defaults.Warnings.Add($"cannot write default settings file {path}: {ex.Message}");
            }

            return defaults;
        }

        return Parse(File.ReadAllLines(path));
    }

    public static ServerProperties Parse(IEnumerable<string> lines)
    {
        var config = new ServerProperties();
        var rules = config.Rules;
        var lineNo = 0;
        var checkInfoSet = false;
        var legacyContentFiltersOff = false;
        foreach (var raw in lines)
        {
            lineNo++;
            var line = raw.Trim();
            if (line.Length == 0 || line[0] is '#' or ';')
            {
                continue;
            }

            void Warn(string message) => config.Warnings.Add($"server.properties line {lineNo}: {message}");

            var eq = line.IndexOf('=');
            if (eq < 0)
            {
                Warn($"expected key=value, got '{line}'");
                continue;
            }

            var key = line[..eq].Trim().ToLowerInvariant();
            var value = line[(eq + 1)..].Trim();
            switch (key)
            {
                case "port" when ushort.TryParse(value, out var port) && port > 0:
                    config.Port = port;
                    break;
                case "port":
                    Warn($"invalid port '{value}'");
                    break;
                case "death-link":
                    if (DeathLinkModes.Parse(value) is { } deathLink)
                    {
                        rules.DeathLink = deathLink;
                    }
                    else
                    {
                        Warn($"invalid death-link value '{value}' (expected off, team or global)");
                    }

                    break;
                case "tracker":
                    if (TrackerPresets.Parse(value) is { } preset)
                    {
                        rules.Tracker = preset;
                    }
                    else
                    {
                        Warn($"invalid tracker value '{value}' (expected off, area, areaThenGame, noneThenArea, noneThenGame or all)");
                    }

                    break;
                case "check-info":
                    if (CheckInfos.Parse(value) is { } info)
                    {
                        rules.CheckInfo = info;
                        checkInfoSet = true;
                    }
                    else
                    {
                        Warn($"invalid check-info value '{value}' (expected off, hints, hintsThenStone, stone or always)");
                    }

                    break;
                case "content-filters":
                    legacyContentFiltersOff = value.ToLowerInvariant() is "false" or "0" or "no" or "off";
                    Warn("content-filters is replaced by check-info");
                    break;
                case "pvp-damage" when int.TryParse(value, out var pvpDamage)
                                       && pvpDamage is >= PvpDamage.MinPercent and <= PvpDamage.MaxPercent:
                    rules.PvpDamagePercent = pvpDamage;
                    break;
                case "pvp-damage":
                    Warn($"invalid pvp-damage value '{value}' (expected {PvpDamage.MinPercent}-{PvpDamage.MaxPercent})");
                    break;
                case "pvp" or "friendly-fire" or "timer-enabled" or "manifest-bootstrap" or "entrance-map"
                    or "hints" or "cross-world-hints" or "discovered-areas":
                {
                    var lowered = value.ToLowerInvariant();
                    var parsed = lowered is "true" or "1" or "yes" or "on";
                    if (!parsed && lowered is not ("false" or "0" or "no" or "off"))
                    {
                        Warn($"invalid {key} value '{value}'");
                        break;
                    }

                    switch (key)
                    {
                        case "pvp": rules.Pvp = parsed; break;
                        case "friendly-fire": rules.FriendlyFire = parsed; break;
                        case "manifest-bootstrap": rules.AllowManifestBootstrap = parsed; break;
                        case "entrance-map": rules.EntranceMap = parsed; break;
                        case "hints": rules.Hints = parsed; break;
                        case "cross-world-hints": rules.CrossWorldHints = parsed; break;
                        case "discovered-areas": rules.DiscoveredAreas = parsed; break;
                        default: rules.TimerEnabled = parsed; break;
                    }

                    break;
                }
                case "timer-min" or "timer-max" when int.TryParse(value, out var percent)
                                                     && percent is >= 0 and <= 1000:
                    if (key == "timer-min")
                    {
                        rules.TimerMinPercent = percent;
                    }
                    else
                    {
                        rules.TimerMaxPercent = percent;
                    }

                    break;
                case "timer-min" or "timer-max":
                    Warn($"invalid {key} value '{value}' (expected 0-1000)");
                    break;
                case "trap-ice-breakout" or "trap-ice-damage" or "trap-fire-damage" or "trap-shock-damage"
                    when int.TryParse(value, out var trapValue):
                    switch (key)
                    {
                        case "trap-ice-breakout": rules.Traps.IceBreakoutPercent = trapValue; break;
                        case "trap-ice-damage": rules.Traps.IceDamagePercent = trapValue; break;
                        case "trap-fire-damage": rules.Traps.FireDamagePercent = trapValue; break;
                        default: rules.Traps.ShockDamagePercent = trapValue; break;
                    }

                    rules.Traps = rules.Traps.Normalized();
                    break;
                case "trap-fire-seconds" or "trap-shock-seconds"
                    when double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds):
                    if (key == "trap-fire-seconds")
                    {
                        rules.Traps.FireSeconds = seconds;
                    }
                    else
                    {
                        rules.Traps.ShockSeconds = seconds;
                    }

                    rules.Traps = rules.Traps.Normalized();
                    break;
                case "trap-knockback":
                    if (TrapTuning.TryParseKnockback(value, out _, out var knockbackError))
                    {
                        rules.Traps.Knockback = value;
                    }
                    else
                    {
                        Warn($"invalid trap-knockback: {knockbackError}");
                    }

                    break;
                case "trap-ice-breakout" or "trap-ice-damage" or "trap-fire-damage" or "trap-shock-damage"
                    or "trap-fire-seconds" or "trap-shock-seconds":
                    Warn($"invalid {key} value '{value}'");
                    break;
                default:
                    Warn($"unknown key '{key}'");
                    break;
            }
        }

        if (legacyContentFiltersOff && !checkInfoSet)
        {
            rules.CheckInfo = CheckInfo.Hints;
        }

        if (rules.TimerMinPercent > rules.TimerMaxPercent)
        {
            config.Warnings.Add(
                $"server.properties: timer-min {rules.TimerMinPercent} is above timer-max {rules.TimerMaxPercent}; players can only use timer-min");
        }

        return config;
    }

    public static string Render(RelayRules rules, int port)
    {
        static string Bool(bool value) => value ? "true" : "false";
        static string Seconds(double value) => value.ToString(CultureInfo.InvariantCulture);

        return "# OoTMM multiworld server settings\n"
               + "# Players connect by entering <this machine's address>:<port> in the\n"
               + "# launcher's multiworld host box. Clients are roomed by seed, so one\n"
               + "# server can host any number of concurrent multiworld sessions.\n"
               + "# These are the launcher's Session rules, grouped the same way.\n\n"
               + "# ---- Connection ----\n\n"
               + "# TCP port the relay listens on (1-65535).\n"
               + $"port={port}\n\n"
               + "# Register each player's seed manifest automatically when they first join.\n"
               + "# Set false only when the room was provisioned with --register-manifest.\n"
               + $"manifest-bootstrap={Bool(rules.AllowManifestBootstrap)}\n\n"
               + "# ---- Tracker and hints ----\n\n"
               + "# Which checks the launcher's tracker lists. Each game follows its own Stone of Agony.\n"
               + "# off: no tracker. area: the current area. areaThenGame: the current area, then the\n"
               + "# whole game with the stone. noneThenArea: nothing, then the current area with the\n"
               + "# stone. noneThenGame: nothing, then the whole game with the stone. all: the whole\n"
               + "# game from the start.\n"
               + $"tracker={TrackerPresets.Tag(rules.Tracker)}\n\n"
               + "# What the tracker tells about checks. off: nothing. hints: gossip hints players have read.\n"
               + "# hintsThenStone: gossip hints, then contents filters once that game's Stone of Agony is\n"
               + "# owned. stone: contents filters once that game's Stone of Agony is owned. always: contents\n"
               + "# filters from the start.\n"
               + $"check-info={CheckInfos.Tag(rules.CheckInfo)}\n\n"
               + "# With check-info hints or hintsThenStone: a gossip hint a player reads about another\n"
               + "# player's world is also given to that player, now or when they next join.\n"
               + $"cross-world-hints={Bool(rules.CrossWorldHints)}\n\n"
               + "# Whether the tracker's Current area only follows entrances a player has gone through.\n"
               + "# Entrances the seed does not shuffle always count.\n"
               + $"discovered-areas={Bool(rules.DiscoveredAreas)}\n\n"
               + "# Requirement buttons: whether players may use the \"?\" on tracker rows, which lists\n"
               + "# what a check needs. Players turn it on in Options.\n"
               + $"hints={Bool(rules.Hints)}\n\n"
               + "# Whether players may use the launcher's Map tab, which marks each shuffled\n"
               + "# entrance once they have gone through it.\n"
               + $"entrance-map={Bool(rules.EntranceMap)}\n\n"
               + "# ---- PvP ----\n\n"
               + "# Player-vs-player combat between players in different teams.\n"
               + $"pvp={Bool(rules.Pvp)}\n\n"
               + "# How hard PvP hits land, in percent. At 100 a Master Sword slash costs\n"
               + $"# one heart. Allowed range {PvpDamage.MinPercent}-{PvpDamage.MaxPercent}.\n"
               + $"pvp-damage={rules.PvpDamagePercent}\n\n"
               + "# With PvP on, whether teammates can hurt each other.\n"
               + $"friendly-fire={Bool(rules.FriendlyFire)}\n\n"
               + "# ---- Death link ----\n\n"
               + "# Shared deaths: off, team (teammates die together) or global (every\n"
               + "# player in the session dies together).\n"
               + $"death-link={DeathLinkModes.Tag(rules.DeathLink)}\n\n"
               + "# ---- Traps ----\n\n"
               + "# Trap tuning for every player in the session. The defaults are the original values.\n"
               + "# Ice break-out effort in percent (25-400).\n"
               + "# Damage is dealt over time while the trap lasts, in percent of the original rate (0-1000).\n"
               + $"trap-ice-breakout={rules.Traps.IceBreakoutPercent}\n"
               + $"trap-ice-damage={rules.Traps.IceDamagePercent}\n"
               + $"trap-fire-damage={rules.Traps.FireDamagePercent}\n"
               + "# Longest fire burn in seconds (0-30) and shock length in seconds (0.5-10).\n"
               + $"trap-fire-seconds={Seconds(rules.Traps.FireSeconds)}\n"
               + $"trap-shock-damage={rules.Traps.ShockDamagePercent}\n"
               + $"trap-shock-seconds={Seconds(rules.Traps.ShockSeconds)}\n"
               + "# Knockback chances as chance:distance or chance:min-max, for example 25:200, 50:60-120.\n"
               + "# The original is 100:0-600. Leftover chance uses the original random knockback.\n"
               + $"trap-knockback={rules.Traps.Knockback}\n\n"
               + "# ---- Game speed ----\n\n"
               + "# Each launcher offers a game-speed slider constrained to [timer-min, timer-max]\n"
               + "# percent (100 = original speed). timer-enabled=false fixes it at 100.\n"
               + $"timer-enabled={Bool(rules.TimerEnabled)}\n"
               + $"timer-min={rules.TimerMinPercent}\n"
               + $"timer-max={rules.TimerMaxPercent}\n";
    }
}
