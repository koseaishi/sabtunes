using System.Collections;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// Reads a command parameter that is either one row or a list's selected items.
/// </summary>
internal static class Selection
{
    /// <summary>Gets the selected rows in list order (a list's SelectedItems are in click order).</summary>
    /// <typeparam name="T">The row type.</typeparam>
    /// <param name="parameter">A single row, or a list of selected items.</param>
    /// <param name="rows">All rows, in display order.</param>
    /// <returns>The selected rows, in display order.</returns>
    public static List<T> InOrder<T>(object? parameter, IReadOnlyList<T> rows)
        where T : class
    {
        var selected = parameter switch
        {
            T row => [row],
            IEnumerable items => items.OfType<T>().ToHashSet(),
            _ => new HashSet<T>(),
        };
        return rows.Where(selected.Contains).ToList();
    }

    /// <summary>Gets the ids of the albums an album command was given.</summary>
    /// <param name="parameter">One tile (double-click), or the grid's selected tiles (menu, keys).</param>
    /// <returns>The album ids.</returns>
    public static List<long> AlbumIds(object? parameter) => parameter switch
    {
        AlbumTileViewModel album => [album.AlbumId],
        IEnumerable items => items.OfType<AlbumTileViewModel>().Select(album => album.AlbumId).ToList(),
        _ => [],
    };
}
