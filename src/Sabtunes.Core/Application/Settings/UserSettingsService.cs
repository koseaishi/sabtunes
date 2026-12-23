namespace Sabtunes.Core.Application.Settings;

/// <summary>
/// The one owner of the user settings: loads them once and writes every change, so separate parts of the
/// app (window placement, library folders, the playback session) never overwrite each other's values.
/// </summary>
/// <remarks>Thread-safe. Loading and saving block on file I/O, so prefer calling it off the UI thread.</remarks>
public sealed class UserSettingsService
{
    private readonly IUserSettingsStore _store;
    private readonly object _gate = new();
    private UserSettings? _current;

    /// <summary>Initializes a new instance of the <see cref="UserSettingsService"/> class.</summary>
    /// <param name="store">Where settings are kept.</param>
    public UserSettingsService(IUserSettingsStore store)
    {
        _store = store;
    }

    /// <summary>Gets the settings, loading them on first use.</summary>
    public UserSettings Current
    {
        get
        {
            lock (_gate)
            {
                return _current ??= _store.Load();
            }
        }
    }

    /// <summary>Changes and saves the settings.</summary>
    /// <param name="change">Returns the new settings from the current ones, e.g. with a <c>with</c> expression.</param>
    /// <returns>The saved settings.</returns>
    public UserSettings Update(Func<UserSettings, UserSettings> change)
    {
        ArgumentNullException.ThrowIfNull(change);

        lock (_gate)
        {
            var updated = change(_current ??= _store.Load());
            _store.Save(updated);
            _current = updated;
            return updated;
        }
    }
}
