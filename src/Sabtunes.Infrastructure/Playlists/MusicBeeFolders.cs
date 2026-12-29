namespace Sabtunes.Infrastructure.Playlists;

/// <summary>
/// Where MusicBee keeps its files.
/// </summary>
/// <param name="Settings">The folder with its settings, which name the libraries.</param>
/// <param name="UsualLibrary">The library it makes at first.</param>
public sealed record MusicBeeFolders(string Settings, string UsualLibrary)
{
    private const string Name = "MusicBee";

    /// <summary>Finds the folders of the user.</summary>
    /// <returns>The folders, which may not exist.</returns>
    public static MusicBeeFolders CreateDefault() => new(
        Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Name),
        Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), Name));
}
