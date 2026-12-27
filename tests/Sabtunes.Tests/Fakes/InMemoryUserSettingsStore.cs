using Sabtunes.Core.Application.Settings;

namespace Sabtunes.Tests.Fakes;

/// <summary>Settings that are never written to disk.</summary>
internal sealed class InMemoryUserSettingsStore : IUserSettingsStore
{
    public UserSettings Stored { get; set; } = new();

    public UserSettings Load() => Stored;

    public void Save(UserSettings settings) => Stored = settings;
}
