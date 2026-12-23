namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Edits to a playlist's entry list. Positions index the list as it is before the edit.
/// </summary>
public static class PlaylistEdits
{
    /// <summary>Inserts entries.</summary>
    /// <param name="entries">The entries.</param>
    /// <param name="added">The entries to insert.</param>
    /// <param name="index">Where; past the end appends.</param>
    /// <returns>The new list.</returns>
    public static List<string> Insert(IReadOnlyList<string> entries, IReadOnlyList<string> added, int index)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(added);

        var result = entries.ToList();
        result.InsertRange(Math.Clamp(index, 0, result.Count), added);
        return result;
    }

    /// <summary>Removes entries.</summary>
    /// <param name="entries">The entries.</param>
    /// <param name="positions">The positions to remove; out-of-range ones are ignored.</param>
    /// <returns>The new list.</returns>
    public static List<string> Remove(IReadOnlyList<string> entries, IReadOnlyCollection<int> positions)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(positions);

        var removed = positions.ToHashSet();
        return entries.Where((_, position) => !removed.Contains(position)).ToList();
    }

    /// <summary>Moves entries to a place, keeping their order.</summary>
    /// <param name="entries">The entries.</param>
    /// <param name="positions">The positions to move; out-of-range ones are ignored.</param>
    /// <param name="index">The drop position in the list before moving; past the end appends.</param>
    /// <returns>The new list.</returns>
    public static List<string> Move(IReadOnlyList<string> entries, IReadOnlyCollection<int> positions, int index)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(positions);

        var moving = positions.Where(position => position >= 0 && position < entries.Count).Distinct().Order().ToList();
        if (moving.Count == 0)
        {
            return entries.ToList();
        }

        // Moved entries that were above the drop point no longer push it down.
        var target = Math.Clamp(index, 0, entries.Count) - moving.Count(position => position < index);
        var kept = Remove(entries, moving);
        kept.InsertRange(target, moving.Select(position => entries[position]));
        return kept;
    }
}
