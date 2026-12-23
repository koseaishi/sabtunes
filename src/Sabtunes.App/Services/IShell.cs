namespace Sabtunes.App.Services;

/// <summary>
/// Hands things over to Windows itself.
/// </summary>
public interface IShell
{
    /// <summary>Opens Explorer with a file selected (or its folder, when the file is gone).</summary>
    /// <param name="path">The file.</param>
    void ShowInFolder(string path);
}
