using Sabtunes.App.Services;

namespace Sabtunes.Tests.Fakes;

internal sealed class FakeDefaultPlayer : IDefaultPlayer
{
    public bool CanBecome { get; init; }

    public int SettingsCount { get; private set; }

    public void OpenWindowsSettings() => SettingsCount++;
}
