namespace Sabtunes.App.Services;

/// <summary>
/// What Windows opens music files with.
/// </summary>
public interface IDefaultPlayer
{
    /// <summary>Gets a value indicating whether the user could pick Sabtunes and has not yet.</summary>
    bool CanBecome { get; }

    /// <summary>Opens the page of the Windows settings where the user picks. Apps are not allowed to do it themselves.</summary>
    void OpenWindowsSettings();
}
