using Sabtunes.Core.Application.Settings;

namespace Sabtunes.Tests.Fakes;

internal static class TestPreferences
{
    /// <summary>Makes preferences that are not stored.</summary>
    public static PreferencesService Create(Preferences? preferences = null) =>
        new(new UserSettingsService(new InMemoryUserSettingsStore { Stored = new UserSettings { Preferences = preferences } }));
}
