namespace Sabtunes.App.ViewModels;

/// <summary>
/// Stars picked for songs in a menu.
/// </summary>
/// <param name="Items">The rows of the songs.</param>
/// <param name="Stars">The stars; 0 for none.</param>
public sealed record SongRatingPick(IReadOnlyList<object> Items, int Stars);
