namespace Sabtunes.Plugins.Converter;

/// <summary>
/// A song on the list.
/// </summary>
/// <param name="Path">The file.</param>
/// <param name="Name">Where the new file goes, below the chosen folder and without an extension: <c>Artist\Album\01 Song</c>.</param>
internal sealed record SongToConvert(string Path, string Name);
