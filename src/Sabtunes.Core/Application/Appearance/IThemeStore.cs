namespace Sabtunes.Core.Application.Appearance;

/// <summary>
/// Keeps the theme in use and the user's saved themes.
/// </summary>
public interface IThemeStore
{
    /// <summary>Loads the theme that was in use when the app last closed.</summary>
    /// <returns>The theme, or <see langword="null"/> when none was stored or it is unreadable.</returns>
    Theme? LoadActive();

    /// <summary>Stores the theme in use.</summary>
    /// <param name="theme">The theme.</param>
    void SaveActive(Theme theme);

    /// <summary>Loads every saved theme in one pass, sorted by name.</summary>
    /// <returns>The themes; unreadable files are skipped.</returns>
    IReadOnlyList<Theme> LoadAllSaved();

    /// <summary>Loads a saved theme.</summary>
    /// <param name="name">The theme's name.</param>
    /// <returns>The theme, or <see langword="null"/> when it does not exist or is unreadable.</returns>
    Theme? LoadSaved(string name);

    /// <summary>Saves a theme under its name, replacing a saved theme with the same name.</summary>
    /// <param name="theme">The theme.</param>
    void Save(Theme theme);

    /// <summary>Deletes a saved theme. Does nothing when it does not exist.</summary>
    /// <param name="name">The theme's name.</param>
    void Delete(string name);

    /// <summary>Reads a theme file from anywhere, e.g. one shared by someone else.</summary>
    /// <param name="path">The file path.</param>
    /// <returns>The theme, or <see langword="null"/> when the file is not a readable theme.</returns>
    Theme? ReadFile(string path);

    /// <summary>Writes a theme to a file anywhere, to share or back it up.</summary>
    /// <param name="theme">The theme.</param>
    /// <param name="path">The file path.</param>
    void WriteFile(Theme theme, string path);
}
