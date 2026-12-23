namespace Sabtunes.App.Services;

/// <summary>
/// File dialogs and folders the Theme Studio needs.
/// </summary>
public interface IThemeFiles
{
    /// <summary>Asks for a theme file to import.</summary>
    /// <returns>The chosen path, or <see langword="null"/> when cancelled.</returns>
    string? PickFileToImport();

    /// <summary>Asks where to export a theme.</summary>
    /// <param name="suggestedName">The file name to suggest, without extension.</param>
    /// <returns>The chosen path, or <see langword="null"/> when cancelled.</returns>
    string? PickExportPath(string suggestedName);

    /// <summary>Opens the folder of saved themes in Explorer.</summary>
    void OpenThemesFolder();
}
