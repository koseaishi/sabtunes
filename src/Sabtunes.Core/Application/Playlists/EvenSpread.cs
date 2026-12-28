namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Shuffles items so that those of one group are spread evenly over the whole list, instead of in the runs chance makes.
/// </summary>
internal static class EvenSpread
{
    /// <summary>Shuffles items.</summary>
    /// <typeparam name="T">The kind of item.</typeparam>
    /// <param name="items">The items.</param>
    /// <param name="groupOf">Gets the group of an item.</param>
    /// <param name="random">The chance.</param>
    /// <returns>All items. Two of a group only follow each other when it has more than half of them.</returns>
    public static IReadOnlyList<T> Shuffle<T>(IEnumerable<T> items, Func<T, string> groupOf, Random random)
    {
        var groups = items.GroupBy(groupOf, StringComparer.Ordinal).Select(group => group.ToArray()).ToArray();
        random.Shuffle(groups);

        // From the smallest to the biggest: each goes between those already there, which only moves them further apart.
        IReadOnlyList<T> spread = groups.Where(group => group.Length == 1).Select(group => group[0]).ToArray();
        foreach (var group in groups.Where(group => group.Length > 1).OrderBy(group => group.Length))
        {
            spread = Insert(spread, group, random.NextDouble());
        }

        return spread;
    }

    // Start is where in its first stretch the group begins, from 0 to 1.
    private static T[] Insert<T>(IReadOnlyList<T> others, T[] group, double start)
    {
        var merged = new T[others.Count + group.Length];
        var stretch = (double)merged.Length / group.Length;
        var used = 0;
        for (var place = 0; place < merged.Length; place++)
        {
            var isNext = used < group.Length && place == (int)((used + start) * stretch);
            merged[place] = isNext ? group[used] : others[place - used];
            used += isNext ? 1 : 0;
        }

        return merged;
    }
}
