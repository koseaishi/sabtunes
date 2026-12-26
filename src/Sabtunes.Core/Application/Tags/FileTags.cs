namespace Sabtunes.Core.Application.Tags;

/// <summary>
/// The editable tags stored in one file.
/// </summary>
/// <param name="Values">Every field's text; empty when the file does not have it.</param>
/// <param name="Cover">The cover picture stored in the file, or <see langword="null"/>.</param>
public sealed record FileTags(IReadOnlyDictionary<TagField, string> Values, byte[]? Cover);
