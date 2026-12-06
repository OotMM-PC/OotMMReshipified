namespace OotMM.Core.Relay;

public sealed class HintShareStore
{
    private readonly HashSet<string> _keys = new(StringComparer.Ordinal);
    private readonly List<(HintShare Share, string Line)> _shares = [];
    private bool _loaded;

    public static string PathFor(string dir, string room) =>
        Path.Combine(dir, $"room_{V4RoomStore.SafeRoomName(room)}.hints.jsonl");

    public IEnumerable<string> LinesFor(int targetPlayer) =>
        _shares.Where(entry => entry.Share.TargetPlayer == targetPlayer).Select(entry => entry.Line);

    public bool Contains(string key) => _keys.Contains(key);

    public bool Load(string dir, string room)
    {
        if (_loaded)
        {
            return true;
        }

        var path = PathFor(dir, room);
        string text;
        try
        {
            if (!File.Exists(path))
            {
                _loaded = true;
                return true;
            }

            text = File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        var lines = text.Split('\n');
        var torn = lines[^1].Length > 0;
        var loaded = new List<(HintShare, string)>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var raw in lines[..^1])
        {
            var line = raw.TrimEnd('\r');
            if (HintShare.Parse(line) is not { } share || !keys.Add(share.Key))
            {
                return false;
            }

            loaded.Add((share, line));
        }

        if (torn && !DurableFile.WriteAtomic(path, string.Concat(loaded.Select(entry => entry.Item2 + "\n"))))
        {
            return false;
        }

        _shares.AddRange(loaded);
        _keys.UnionWith(keys);
        _loaded = true;
        return true;
    }

    public bool Append(string dir, string room, HintShare share, string line)
    {
        if (!_loaded || _keys.Contains(share.Key))
        {
            return false;
        }

        try
        {
            Directory.CreateDirectory(dir);
            using var stream = new FileStream(PathFor(dir, room), FileMode.Append, FileAccess.Write);
            stream.Write(System.Text.Encoding.UTF8.GetBytes(line + "\n"));
            stream.Flush(flushToDisk: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _shares.Clear();
            _keys.Clear();
            _loaded = false;
            return false;
        }

        _shares.Add((share, line));
        _keys.Add(share.Key);
        return true;
    }
}
