namespace Sabtunes.Core.Application.Settings;

/// <summary>
/// Loads and saves <see cref="UserSettings"/>.
/// </summary>
/// <remarks>Blocking file I/O: call from a background thread.</remarks>
public interface IUserSettingsStore
{
    /// <summary>Loads the settings, or defaults when none are saved or the file is unreadable.</summary>
    /// <returns>The settings.</returns>
    UserSettings Load();

    /// <summary>Saves the settings atomically.</summary>
    /// <param name="settings">The settings to save.</param>
    void Save(UserSettings settings);
}
