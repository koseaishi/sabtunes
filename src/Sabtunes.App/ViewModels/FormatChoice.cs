using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// A choice of formats in the view menu of a page.
/// </summary>
/// <param name="Formats">The formats to show, or <see cref="AudioFormats.None"/> for any.</param>
/// <param name="Label">The text on its button.</param>
/// <param name="IsPicked">Whether the page shows these now.</param>
public sealed record FormatChoice(AudioFormats Formats, string Label, bool IsPicked);
