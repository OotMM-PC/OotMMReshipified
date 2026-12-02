namespace OotMM.Core;

public static class HintItemNames
{
    public static Func<string, int, string> For(Seed seed)
    {
        var items = new Dictionary<string, ItemRef>(StringComparer.Ordinal);
        foreach (var item in seed.Placements.Select(placement => placement.Item)
                     .Concat(seed.StartingItems.Select(starting => starting.Item)))
        {
            items.TryAdd(item.Id, item);
        }

        return (id, count) =>
        {
            if (!items.TryGetValue(id, out var item))
            {
                return LogicSolver.ReadableName(id, count);
            }

            var first = ProgressiveItemNames.Resolve(seed, item.Game, item, new Dictionary<string, uint>());
            if (count <= 1)
            {
                return first;
            }

            var tier = ProgressiveItemNames.Resolve(seed, item.Game, item,
                new Dictionary<string, uint> { [id] = (uint)(count - 1) });
            return tier != first ? tier : $"{first} x{count}";
        };
    }
}
