using Sabtunes.Core.Application.Settings;

namespace Sabtunes.Tests.Fakes;

/// <summary>Settings that are never written to disk.</summary>
internal sealed class InMemoryUserSettingsStore : IUserSettingsStore
{
    public UserSettings Stored { get; set; } = new();

    /// <summary>Gets or sets a value indicating whether the file cannot be written.</summary>
    public bool IsLocked { get; set; }

    public UserSettings Load() => Stored;

    public void Save(UserSettings settings)
    {
        if (IsLocked)
        {
            throw new IOException("The file is locked.");
        }

        Stored = settings;
    }
}
