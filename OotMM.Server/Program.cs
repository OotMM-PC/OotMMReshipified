using OotMM.Core;
using OotMM.Core.Relay;


var exeDir = AppContext.BaseDirectory;
var propsPath = Path.Combine(exeDir, "server.properties");
var config = ServerProperties.Load(propsPath);
if (config.Created)
{
    Console.WriteLine($"[server] created default settings file: {propsPath}");
}

foreach (var warning in config.Warnings)
{
    Console.Error.WriteLine($"[server] {warning}");
}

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
                              + "                    [--cross-world-hints] [--discovered-areas] [--no-entrance-map] [--no-hints]\n"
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
        case "--discovered-areas":
            config.Rules.DiscoveredAreas = true;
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
