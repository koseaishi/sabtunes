namespace Sabtunes.Plugins.CoverSearch;

/// <summary>
/// A release that may have a cover in the archive.
/// </summary>
/// <param name="Id">Its MusicBrainz release group id.</param>
/// <param name="Title">The album title.</param>
/// <param name="Artist">Who made it, as credited.</param>
/// <param name="Year">The year it first came out, or empty when unknown.</param>
public sealed record FoundCover(Guid Id, string Title, string Artist, string Year);
