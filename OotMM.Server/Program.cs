using OotMM.Core;
using OotMM.Core.Relay;


var exeDir = AppContext.BaseDirectory;
var propsPath = Path.Combine(exeDir, "server.properties");
var config = ServerProperties.Load(propsPath);
var storeDir = Path.Combine(exeDir, "world_state");

if (args.Contains("--register-manifest"))
{
    var seeds = new List<string>();
    for (var i = 0; i < args.Length; i++)
    {
        if (args[i] == "--register-manifest")
        {
            continue;
        }

        if (args[i] == "--world-state")
        {
            if (++i >= args.Length)
            {
                Console.Error.WriteLine("ootmm_server: --world-state requires a directory");
                return 2;
            }

            storeDir = Path.GetFullPath(args[i]);
        }
        else if (args[i].StartsWith('-'))
        {
            Console.Error.WriteLine($"ootmm_server: invalid offline option '{args[i]}'");
            return 2;
        }
        else
        {
            seeds.Add(args[i]);
        }
    }

    var report = new RelayEngine(storeDir, config.Rules).ProvisionRoomManifests(seeds);
    Console.WriteLine($"[provision] {report.Message}");
    return report.Success ? 0 : 1;
}

var portSet = false;
foreach (var arg in args)
{
    switch (arg)
    {
        case "-h" or "--help" or "/?":
            Console.WriteLine("OoTMM dedicated multiworld server (protocol v4)\n"
                              + "usage: ootmm_server [port] [--pvp] [--friendly-fire] [--pvp-damage=<percent>]\n"
                              + "                    [--death-link=off|team|global] [--tracker=<preset>]\n"
                              + "                    [--check-info=off|hints|hintsThenStone|stone|always]\n"
                              + "                    [--cross-world-hints] [--no-entrance-map] [--no-hints]\n"
                              + "       ootmm_server --register-manifest [--world-state <dir>]\n"
                              + "                    <player1-seed> ... <playerN-seed>\n\n"
                              + "Normal settings load from server.properties next to the executable.");
            return 0;
        case "--pvp":
            config.Rules.Pvp = true;
            continue;
        case "--friendly-fire":
            config.Rules.FriendlyFire = true;
            continue;
        case "--death-link":
            config.Rules.DeathLink = DeathLinkMode.Global;
            continue;
        case "--no-entrance-map":
            config.Rules.EntranceMap = false;
            continue;
        case "--no-hints":
            config.Rules.Hints = false;
            continue;
        case "--cross-world-hints":
            config.Rules.CrossWorldHints = true;
            continue;
    }

    if (arg.StartsWith("--pvp-damage=", StringComparison.Ordinal))
    {
        if (!int.TryParse(arg["--pvp-damage=".Length..], out var pvpDamage)
            || pvpDamage is < PvpDamage.MinPercent or > PvpDamage.MaxPercent)
        {
            Console.Error.WriteLine(
                $"ootmm_server: invalid argument '{arg}' (expected {PvpDamage.MinPercent}-{PvpDamage.MaxPercent})");
            return 2;
        }

        config.Rules.PvpDamagePercent = pvpDamage;
        continue;
    }

    if (arg.StartsWith("--death-link=", StringComparison.Ordinal))
    {
        if (DeathLinkModes.Parse(arg["--death-link=".Length..]) is not { } mode)
        {
            Console.Error.WriteLine($"ootmm_server: invalid argument '{arg}' (expected off, team or global)");
            return 2;
        }

        config.Rules.DeathLink = mode;
        continue;
    }

    if (arg.StartsWith("--tracker=", StringComparison.Ordinal))
    {
        if (TrackerPresets.Parse(arg["--tracker=".Length..]) is not { } preset)
        {
            Console.Error.WriteLine(
                $"ootmm_server: invalid argument '{arg}' (expected off, area, areaThenGame, noneThenArea, noneThenGame or all)");
            return 2;
        }

        config.Rules.Tracker = preset;
        continue;
    }

    if (arg.StartsWith("--check-info=", StringComparison.Ordinal))
    {
        if (CheckInfos.Parse(arg["--check-info=".Length..]) is not { } info)
        {
            Console.Error.WriteLine($"ootmm_server: invalid argument '{arg}' (expected off, hints, hintsThenStone, stone or always)");
            return 2;
        }

        config.Rules.CheckInfo = info;
        continue;
    }

    if (portSet || !ushort.TryParse(arg, out var port) || port == 0)
    {
        Console.Error.WriteLine($"ootmm_server: invalid argument '{arg}' (expected a port 1-65535)");
        return 2;
    }

    config.Port = port;
    portSet = true;
}

Console.WriteLine("OoTMM dedicated multiworld server");
Console.WriteLine("[server] type /help for admin commands");

var engine = new RelayEngine(storeDir, config.Rules);
var console = new Thread(() =>
{
    while (Console.ReadLine() is { } line)
    {
        if (line.Length > 0)
        {
            engine.SubmitCommand(line);
        }
    }
})
{ IsBackground = true };
console.Start();

return engine.Run(config.Port, CancellationToken.None);

file sealed class ServerProperties
{
    public RelayRules Rules { get; } = new();
    public int Port { get; set; } = RelayProtocol.DefaultPort;

    public static ServerProperties Load(string path)
    {
        var config = new ServerProperties();
        if (!File.Exists(path))
        {
            WriteDefaults(path, config);
            Console.WriteLine($"[server] created default settings file: {path}");
            return config;
        }

        var lineNo = 0;
        var checkInfoSet = false;
        var legacyContentFiltersOff = false;
        foreach (var raw in File.ReadAllLines(path))
        {
            lineNo++;
            var line = raw.Trim();
            if (line.Length == 0 || line[0] is '#' or ';')
            {
                continue;
            }

            var eq = line.IndexOf('=');
            if (eq < 0)
            {
                Console.Error.WriteLine($"[server] server.properties line {lineNo}: expected key=value, got '{line}'");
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
                    Console.Error.WriteLine($"[server] server.properties line {lineNo}: invalid port '{value}'");
                    break;
                case "death-link":
                    if (DeathLinkModes.Parse(value) is { } deathLink)
                    {
                        config.Rules.DeathLink = deathLink;
                    }
                    else
                    {
                        Console.Error.WriteLine(
                            $"[server] server.properties line {lineNo}: invalid death-link value '{value}' (expected off, team or global)");
                    }

                    break;
                case "tracker":
                    if (TrackerPresets.Parse(value) is { } preset)
                    {
                        config.Rules.Tracker = preset;
                    }
                    else
                    {
                        Console.Error.WriteLine(
                            $"[server] server.properties line {lineNo}: invalid tracker value '{value}' (expected off, area, areaThenGame, noneThenArea, noneThenGame or all)");
                    }

                    break;
                case "check-info":
                    if (CheckInfos.Parse(value) is { } info)
                    {
                        config.Rules.CheckInfo = info;
                        checkInfoSet = true;
                    }
                    else
                    {
                        Console.Error.WriteLine(
                            $"[server] server.properties line {lineNo}: invalid check-info value '{value}' (expected off, hints, hintsThenStone, stone or always)");
                    }

                    break;
                case "content-filters":
                    legacyContentFiltersOff = value.ToLowerInvariant() is "false" or "0" or "no" or "off";

                    Console.Error.WriteLine(
                        $"[server] server.properties line {lineNo}: content-filters is replaced by check-info");
                    break;
                case "pvp-damage" when int.TryParse(value, out var pvpDamage)
                                       && pvpDamage is >= PvpDamage.MinPercent and <= PvpDamage.MaxPercent:
                    config.Rules.PvpDamagePercent = pvpDamage;
                    break;
                case "pvp-damage":
                    Console.Error.WriteLine(
                        $"[server] server.properties line {lineNo}: invalid pvp-damage value '{value}' (expected {PvpDamage.MinPercent}-{PvpDamage.MaxPercent})");
                    break;
                case "pvp" or "friendly-fire" or "timer-enabled" or "manifest-bootstrap" or "entrance-map"
                    or "hints" or "cross-world-hints":
                {
                    var lowered = value.ToLowerInvariant();
                    var parsed = lowered is "true" or "1" or "yes" or "on";
                    if (!parsed && lowered is not ("false" or "0" or "no" or "off"))
                    {
                        Console.Error.WriteLine(
                            $"[server] server.properties line {lineNo}: invalid {key} value '{value}'");
                        break;
                    }

                    switch (key)
                    {
                        case "pvp": config.Rules.Pvp = parsed; break;
                        case "friendly-fire": config.Rules.FriendlyFire = parsed; break;
                        case "manifest-bootstrap": config.Rules.AllowManifestBootstrap = parsed; break;
                        case "entrance-map": config.Rules.EntranceMap = parsed; break;
                        case "hints": config.Rules.Hints = parsed; break;
                        case "cross-world-hints": config.Rules.CrossWorldHints = parsed; break;
                        default: config.Rules.TimerEnabled = parsed; break;
                    }

                    break;
                }
                case "timer-min" or "timer-max" when int.TryParse(value, out var percent)
                                                     && percent is >= 0 and <= 1000:
                    if (key == "timer-min")
                    {
                        config.Rules.TimerMinPercent = percent;
                    }
                    else
                    {
                        config.Rules.TimerMaxPercent = percent;
                    }

                    break;
                case "timer-min" or "timer-max":
                    Console.Error.WriteLine(
                        $"[server] server.properties line {lineNo}: invalid {key} value '{value}' (expected 0-1000)");
                    break;
                case "trap-ice-breakout" or "trap-ice-damage" or "trap-fire-damage" or "trap-shock-damage"
                    when int.TryParse(value, out var trapValue):
                    switch (key)
                    {
                        case "trap-ice-breakout": config.Rules.Traps.IceBreakoutPercent = trapValue; break;
                        case "trap-ice-damage": config.Rules.Traps.IceDamagePercent = trapValue; break;
                        case "trap-fire-damage": config.Rules.Traps.FireDamagePercent = trapValue; break;
                        default: config.Rules.Traps.ShockDamagePercent = trapValue; break;
                    }

                    config.Rules.Traps = config.Rules.Traps.Normalized();
                    break;
                case "trap-fire-seconds" or "trap-shock-seconds"
                    when double.TryParse(value, System.Globalization.NumberStyles.Float,
                                         System.Globalization.CultureInfo.InvariantCulture, out var seconds):
                    if (key == "trap-fire-seconds")
                    {
                        config.Rules.Traps.FireSeconds = seconds;
                    }
                    else
                    {
                        config.Rules.Traps.ShockSeconds = seconds;
                    }

                    config.Rules.Traps = config.Rules.Traps.Normalized();
                    break;
                case "trap-knockback":
                    if (TrapTuning.TryParseKnockback(value, out _, out var knockbackError))
                    {
                        config.Rules.Traps.Knockback = value;
                    }
                    else
                    {
                        Console.Error.WriteLine(
                            $"[server] server.properties line {lineNo}: invalid trap-knockback: {knockbackError}");
                    }

                    break;
                case "trap-ice-breakout" or "trap-ice-damage" or "trap-fire-damage" or "trap-shock-damage"
                    or "trap-fire-seconds" or "trap-shock-seconds":
                    Console.Error.WriteLine($"[server] server.properties line {lineNo}: invalid {key} value '{value}'");
                    break;
                default:
                    Console.Error.WriteLine($"[server] server.properties line {lineNo}: unknown key '{key}'");
                    break;
            }
        }

        if (legacyContentFiltersOff && !checkInfoSet)
        {
            config.Rules.CheckInfo = CheckInfo.Hints;
        }

        return config;
    }

    private static void WriteDefaults(string path, ServerProperties config)
    {
        try
        {
            File.WriteAllText(path,
                "# OoTMM multiworld server settings\n"
                + "# Players connect by entering <this machine's address>:<port> in the\n"
                + "# launcher's multiworld host box. Clients are roomed by seed, so one\n"
                + "# server can host any number of concurrent multiworld sessions.\n\n"
                + "# TCP port the relay listens on (1-65535).\n"
                + $"port={config.Port}\n\n"
                + "# Player-vs-player combat for every session on this server. A server\n"
                + "# rule; players cannot override it from their launchers.\n"
                + $"pvp={(config.Rules.Pvp ? "true" : "false")}\n\n"
                + "# With PvP on, whether teammates can hurt each other.\n"
                + $"friendly-fire={(config.Rules.FriendlyFire ? "true" : "false")}\n\n"
                + "# How hard PvP hits land, in percent. At 100 a Master Sword slash costs\n"
                + $"# one heart. Allowed range {PvpDamage.MinPercent}-{PvpDamage.MaxPercent}.\n"
                + $"pvp-damage={config.Rules.PvpDamagePercent}\n\n"
                + "# Shared deaths: off, team (teammates die together) or global (every\n"
                + "# player in the session dies together).\n"
                + $"death-link={DeathLinkModes.Tag(config.Rules.DeathLink)}\n\n"
                + "# Timer (game speed) feature: each launcher offers a game-speed slider\n"
                + "# constrained to [timer-min, timer-max] percent (100 = vanilla speed).\n"
                + $"timer-enabled={(config.Rules.TimerEnabled ? "true" : "false")}\n"
                + $"timer-min={config.Rules.TimerMinPercent}\n"
                + $"timer-max={config.Rules.TimerMaxPercent}\n\n"
                + "# Register each player's seed manifest automatically when they first join.\n"
                + "# Set false only when the room was provisioned with --register-manifest.\n"
                + $"manifest-bootstrap={(config.Rules.AllowManifestBootstrap ? "true" : "false")}\n\n"
                + "# Which checks the launcher's tracker lists. Each game follows its own Stone of Agony.\n"
                + "# off: no tracker. area: the current area. areaThenGame: the current area, then the\n"
                + "# whole game with the stone. noneThenArea: nothing, then the current area with the\n"
                + "# stone. noneThenGame: nothing, then the whole game with the stone. all: the whole\n"
                + "# game from the start. A server rule; players cannot override it.\n"
                + $"tracker={TrackerPresets.Tag(config.Rules.Tracker)}\n\n"
                + "# What the tracker tells about checks. off: nothing. hints: gossip hints players have read.\n"
                + "# hintsThenStone: gossip hints, then contents filters once that game's Stone of Agony is\n"
                + "# owned. stone: contents filters once that game's Stone of Agony is owned. always: contents\n"
                + "# filters from the start.\n"
                + $"check-info={CheckInfos.Tag(config.Rules.CheckInfo)}\n\n"
                + "# With check-info hints or hintsThenStone: a gossip hint a player reads about another\n"
                + "# player's world is also given to that player, now or when they next join.\n"
                + $"cross-world-hints={(config.Rules.CrossWorldHints ? "true" : "false")}\n\n"
                + "# Whether players may use the launcher's Map tab, which marks each shuffled\n"
                + "# entrance once they have gone through it. A server rule; players cannot override it.\n"
                + $"entrance-map={(config.Rules.EntranceMap ? "true" : "false")}\n\n"
                + "# Whether players may use the hint buttons in the launcher's tracker, which show what a check\n"
                + "# requires. Players turn it on in Options. A server rule; players cannot override it.\n"
                + $"hints={(config.Rules.Hints ? "true" : "false")}\n\n"
                + "# Trap tuning for every player in the session. The defaults are the original values.\n"
                + "# Ice break-out effort in percent (25-400).\n"
                + "# Damage is dealt over time while the trap lasts, in percent of the original rate (0-1000).\n"
                + $"trap-ice-breakout={config.Rules.Traps.IceBreakoutPercent}\n"
                + $"trap-ice-damage={config.Rules.Traps.IceDamagePercent}\n"
                + $"trap-fire-damage={config.Rules.Traps.FireDamagePercent}\n"
                + "# Longest fire burn in seconds (0-30) and shock length in seconds (0.5-10).\n"
                + $"trap-fire-seconds={config.Rules.Traps.FireSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture)}\n"
                + $"trap-shock-damage={config.Rules.Traps.ShockDamagePercent}\n"
                + $"trap-shock-seconds={config.Rules.Traps.ShockSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture)}\n"
                + "# Knockback chances as chance:distance or chance:min-max, for example 25:200, 50:60-120.\n"
                + "# The original is 100:0-600. Leftover chance uses the original random knockback.\n"
                + $"trap-knockback={config.Rules.Traps.Knockback}\n");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
