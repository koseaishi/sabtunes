using Sabtunes.Core.Domain;

namespace Sabtunes.App.Services;

/// <summary>
/// Opens the small windows beside the main one. Each exists once; asking again brings it forward.
/// </summary>
public interface IToolWindows
{
    /// <summary>Opens the tag editor. One with unsaved changes keeps its own songs.</summary>
    /// <param name="tracks">The songs to edit.</param>
    void ShowTagEditor(IReadOnlyList<Track> tracks);

    /// <summary>Brings the tag editor forward if it is writing files, which closing the app would cut short.</summary>
    /// <returns>Whether files are being written.</returns>
    bool ShowRunningSave();

    /// <summary>Opens the settings.</summary>
    void ShowSettings();

    /// <summary>Asks whether a scan should also listen to the songs.</summary>
    void ShowScanQuestion();

    /// <summary>Opens the Theme Studio.</summary>
    void ShowThemeStudio();
}
