namespace Sabtunes.Core.Application.Settings;

/// <summary>
/// Settings the user changes from the app.
/// </summary>
public sealed record UserSettings
{
    /// <summary>Gets the library folders.</summary>
    public IReadOnlyList<string> MusicFolders { get; init; } = [];
}
