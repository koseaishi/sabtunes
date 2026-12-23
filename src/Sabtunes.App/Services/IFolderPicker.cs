namespace Sabtunes.App.Services;

/// <summary>
/// Asks the user to choose folders.
/// </summary>
public interface IFolderPicker
{
    /// <summary>Shows a folder picker allowing several folders.</summary>
    /// <returns>The chosen folders, or an empty list when cancelled.</returns>
    IReadOnlyList<string> PickFolders();
}
