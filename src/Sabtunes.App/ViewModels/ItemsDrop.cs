namespace Sabtunes.App.ViewModels;

/// <summary>
/// Items dropped on a list, and where.
/// </summary>
/// <param name="Items">The dragged view models (albums, song rows, queue rows, playlists), in display order.</param>
/// <param name="Index">The drop position between rows, counted in the target list's rows.</param>
/// <param name="Target">The row the items were dropped onto, for lists that take drops into a row.</param>
public sealed record ItemsDrop(IReadOnlyList<object> Items, int Index, object? Target = null);
