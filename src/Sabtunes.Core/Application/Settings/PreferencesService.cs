namespace Sabtunes.Core.Application.Settings;

/// <summary>
/// The user's <see cref="Preferences"/>.
/// </summary>
/// <remarks>Change them from the UI thread: the event is raised there.</remarks>
public sealed class PreferencesService
{
    private readonly UserSettingsService _settings;

    /// <summary>Initializes a new instance of the <see cref="PreferencesService"/> class.</summary>
    /// <param name="settings">Keeps them.</param>
    public PreferencesService(UserSettingsService settings)
    {
        _settings = settings;
    }

    /// <summary>Raised when one changed.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets a value indicating whether the user was asked already.</summary>
    public bool AreChosen => _settings.Current.Preferences is not null;

    /// <summary>Gets the preferences, or what they start as.</summary>
    public Preferences Current => _settings.Current.Preferences ?? new Preferences();

    /// <summary>Changes the preferences.</summary>
    /// <param name="change">Makes the new ones.</param>
    /// <returns>A task that completes once they are stored.</returns>
    public async Task ChangeAsync(Func<Preferences, Preferences> change)
    {
        ArgumentNullException.ThrowIfNull(change);

        await Task.Run(() => _settings.Update(settings => settings with { Preferences = change(settings.Preferences ?? new Preferences()) }))
            .ConfigureAwait(true);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
