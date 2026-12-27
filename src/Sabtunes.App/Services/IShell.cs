namespace Sabtunes.App.Services;

/// <summary>
/// Hands things over to Windows itself.
/// </summary>
public interface IShell
{
    /// <summary>Opens Explorer with a file selected (or its folder, when the file is gone).</summary>
    /// <param name="path">The file.</param>
    void ShowInFolder(string path);

    /// <summary>Opens a folder in Explorer, making it first when it does not exist.</summary>
    /// <param name="path">The folder.</param>
    void OpenFolder(string path);

    /// <summary>Opens a web page in the user's browser.</summary>
    /// <param name="page">The page.</param>
    /// <returns><see langword="false"/> when no browser opened.</returns>
    bool OpenWebPage(Uri page);
}
