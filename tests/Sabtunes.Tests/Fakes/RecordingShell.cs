using Sabtunes.App.Services;

namespace Sabtunes.Tests.Fakes;

/// <summary>Records what would be opened in Explorer or the browser.</summary>
internal sealed class RecordingShell : IShell
{
    public List<string> Shown { get; } = [];

    public List<Uri> Pages { get; } = [];

    public void ShowInFolder(string path) => Shown.Add(path);

    public void OpenFolder(string path) => Shown.Add(path);

    public bool OpenWebPage(Uri page)
    {
        Pages.Add(page);
        return true;
    }
}
