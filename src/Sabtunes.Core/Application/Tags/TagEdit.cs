namespace Sabtunes.Core.Application.Tags;

/// <summary>
/// Changes to make to the tags of one or more files. Whatever is not named stays as it is.
/// </summary>
/// <param name="Values">The fields to change and their new values, normalized by <see cref="TagText"/>.</param>
/// <param name="Cover">The change to the cover, or <see langword="null"/> to leave it.</param>
public sealed record TagEdit(IReadOnlyDictionary<TagField, string> Values, CoverEdit? Cover)
{
    /// <summary>Gets a value indicating whether there is nothing to change.</summary>
    public bool IsEmpty => Values.Count == 0 && Cover is null;

    /// <summary>Leaves out what a file already has, so it is not rewritten for nothing.</summary>
    /// <param name="current">The file's tags.</param>
    /// <returns>What is left to change.</returns>
    public TagEdit Without(FileTags current)
    {
        ArgumentNullException.ThrowIfNull(current);

        var values = Values
            .Where(change => !string.Equals(current.Values.GetValueOrDefault(change.Key, ""), change.Value, StringComparison.Ordinal))
            .ToDictionary();
        var isSameCover = Cover is not null && FileCover.AreSame(Cover.Image, current.Cover);
        return new TagEdit(values, isSameCover ? null : Cover);
    }
}
