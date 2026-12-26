namespace Sabtunes.Core.Application.Tags;

/// <summary>
/// A change to the cover picture stored in files.
/// </summary>
/// <param name="Image">The new JPEG or PNG picture, or <see langword="null"/> to remove the cover.</param>
public sealed record CoverEdit(byte[]? Image);
