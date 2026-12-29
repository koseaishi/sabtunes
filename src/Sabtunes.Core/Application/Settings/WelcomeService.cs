namespace Sabtunes.Core.Application.Settings;

/// <summary>
/// Decides whether to greet the user with the choices of the first start. The settings outlive the app, so somebody who
/// installs it again is greeted again, with the choices as they were.
/// </summary>
public sealed class WelcomeService
{
    private readonly UserSettingsService _settings;
    private readonly PreferencesService _preferences;
    private readonly IInstallation _installation;

    /// <summary>Initializes a new instance of the <see cref="WelcomeService"/> class.</summary>
    /// <param name="settings">Remembers who was greeted.</param>
    /// <param name="preferences">Knows whether anything was chosen yet.</param>
    /// <param name="installation">Tells installations apart.</param>
    public WelcomeService(UserSettingsService settings, PreferencesService preferences, IInstallation installation)
    {
        _settings = settings;
        _preferences = preferences;
        _installation = installation;
    }

    /// <summary>Gets a value indicating whether the user is to be asked now.</summary>
    public bool IsDue => !_preferences.AreChosen
        || (_installation.Id.Length > 0 && !_settings.Current.WelcomedInstallations.Contains(_installation.Id));

    /// <summary>Remembers that the user was asked.</summary>
    /// <returns>A task that completes once that is stored.</returns>
    public Task FinishAsync()
    {
        var id = _installation.Id;
        return id.Length == 0
            ? Task.CompletedTask
            : Task.Run(() => _settings.Update(settings => settings with { WelcomedInstallations = [.. settings.WelcomedInstallations.Except([id]), id] }));
    }
}
