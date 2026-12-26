namespace Sabtunes.Core.Application.Tags;

/// <summary>
/// The tags of several files seen together.
/// </summary>
/// <param name="Values">Each field's value, or <see langword="null"/> when the files differ.</param>
/// <param name="Cover">The cover of the first file that has one.</param>
/// <param name="HasDifferentCovers">Whether the files do not all have that cover.</param>
/// <param name="Failures">The files that could not be read.</param>
public sealed record TagSheet(
    IReadOnlyDictionary<TagField, string?> Values,
    byte[]? Cover,
    bool HasDifferentCovers,
    IReadOnlyList<TagFailure> Failures);
