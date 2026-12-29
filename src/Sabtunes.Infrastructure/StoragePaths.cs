namespace Sabtunes.Infrastructure;

/// <summary>
/// Where Sabtunes keeps its database, thumbnails, settings and plugins.
/// </summary>
public sealed class StoragePaths
{
    private const string AppFolderName = "Sabtunes";
    private const string PluginFolderName = "plugins";

    /// <summary>Initializes a new instance of the <see cref="StoragePaths"/> class.</summary>
    /// <param name="dataRoot">The folder that holds all app data.</param>
    public StoragePaths(string dataRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataRoot);

        DataRoot = dataRoot;
        DatabasePath = Path.Join(dataRoot, "library.db");
        ThumbnailRoot = Path.Join(dataRoot, "thumbs");
        PlaylistCoverRoot = Path.Join(dataRoot, "playlist-covers");
        SoundGraphRoot = Path.Join(dataRoot, "sound-graphs");
        SettingsPath = Path.Join(dataRoot, "settings.json");
        ActiveThemePath = Path.Join(dataRoot, "theme.json");
        ThemesRoot = Path.Join(dataRoot, "themes");
        LastFmAccountPath = Path.Join(dataRoot, "lastfm.dat");
        PluginRoot = Path.Join(dataRoot, PluginFolderName);
        PluginDataRoot = Path.Join(dataRoot, "plugin-data");
    }

    /// <summary>Gets the folder that holds all app data.</summary>
    public string DataRoot { get; }

    /// <summary>Gets the SQLite database path.</summary>
    public string DatabasePath { get; }

    /// <summary>Gets the root of the sharded thumbnail cache.</summary>
    public string ThumbnailRoot { get; }

    /// <summary>Gets the folder of the covers drawn for playlists.</summary>
    public string PlaylistCoverRoot { get; }

    /// <summary>Gets the root of the sharded cache of songs' sound graphs.</summary>
    public string SoundGraphRoot { get; }

    /// <summary>Gets the folder of the models that tell songs' tags. They come with the app, unlike everything else here.</summary>
    public string TaggingModels { get; init; } = Path.Join(AppContext.BaseDirectory, "tagging");

    /// <summary>Gets the file the setup writes beside the program. It is missing when the app was not installed.</summary>
    public string InstallationIdPath { get; init; } = Path.Join(AppContext.BaseDirectory, "installation-id.txt");

    /// <summary>Gets the user settings file path.</summary>
    public string SettingsPath { get; }

    /// <summary>Gets the file that holds the theme in use.</summary>
    public string ActiveThemePath { get; }

    /// <summary>Gets the folder of the user's saved themes.</summary>
    public string ThemesRoot { get; }

    /// <summary>Gets the encrypted file that holds the connected Last.fm profile.</summary>
    public string LastFmAccountPath { get; }

    /// <summary>Gets the folder of the plugins the user added.</summary>
    public string PluginRoot { get; }

    /// <summary>Gets the folder where each plugin has a folder for its own files.</summary>
    public string PluginDataRoot { get; }

    /// <summary>Gets the folder of the plugins that come with Sabtunes, beside the program. It may not exist.</summary>
    public string BuiltInPluginRoot { get; init; } = Path.Join(AppContext.BaseDirectory, PluginFolderName);

    /// <summary>Creates the default paths under <c>%APPDATA%\Sabtunes</c>.</summary>
    /// <returns>The default storage paths.</returns>
    public static StoragePaths CreateDefault() =>
        new(Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppFolderName));
}
