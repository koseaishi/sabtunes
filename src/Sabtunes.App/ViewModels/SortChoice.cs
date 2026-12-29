using Sabtunes.Core.Application.Library;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// An order in the view menu of a page.
/// </summary>
/// <param name="Order">The order, or <see langword="null"/> for a playlist's own.</param>
/// <param name="Label">The text on its button.</param>
/// <param name="Hint">What it does, in words.</param>
/// <param name="IsPicked">Whether the page has this order now.</param>
public sealed record SortChoice(AlbumSortOrder? Order, string Label, string Hint, bool IsPicked);
