namespace Sabtunes.Core.Application.Tags;

/// <summary>
/// A file whose tags could not be read or changed.
/// </summary>
/// <param name="Path">The file.</param>
/// <param name="Reason">Why, for the user.</param>
public sealed record TagFailure(string Path, string Reason);
