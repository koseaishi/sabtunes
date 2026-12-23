using Sabtunes.App.Services;

namespace Sabtunes.Tests.Fakes;

/// <summary>Records the files shown in Explorer instead of opening it.</summary>
internal sealed class RecordingShell : IShell
{
    public List<string> Shown { get; } = [];

    public void ShowInFolder(string path) => Shown.Add(path);
}
