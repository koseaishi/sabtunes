using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Settings;

/// <summary>
/// Keeps albums pinned when their title or artist changes. An album is known by its tags, so it then counts as another
/// one; its files tell which.
/// </summary>
public sealed class PinnedAlbumFollower
{
    private readonly ILibraryRepository _repository;
    private readonly UserSettingsService _settings;
    private readonly object _lock = new();

    // The files of each pinned album when it was last in the library.
    private readonly Dictionary<string, IReadOnlyList<string>> _pathsByKey = new(StringComparer.Ordinal);

    /// <summary>Initializes a new instance of the <see cref="PinnedAlbumFollower"/> class.</summary>
    /// <param name="repository">The library.</param>
    /// <param name="settings">Where the pins are kept.</param>
    public PinnedAlbumFollower(ILibraryRepository repository, UserSettingsService settings)
    {
        _repository = repository;
        _settings = settings;
    }

    /// <summary>
    /// Moves the pins of albums that were renamed since the last call, and remembers the files of all pinned ones. To
    /// be called when the library was read and when something was pinned. Reads the database.
    /// </summary>
    /// <param name="albums">Every album there is now.</param>
    public void Follow(IEnumerable<AlbumSummary> albums)
    {
        ArgumentNullException.ThrowIfNull(albums);

        lock (_lock)
        {
            var ids = albums.ToDictionary(album => album.Key, album => album.Id, StringComparer.Ordinal);
            var newKeys = FindNewKeys(ids);
            if (newKeys.Count > 0)
            {
                _settings.Update(settings => settings with { Pins = settings.Pins.Select(pin => Move(pin, newKeys)).Distinct().ToList() });
            }

            foreach (var key in PinnedKeys().Where(ids.ContainsKey))
            {
                // None while a scan has stored its songs under a new name and the albums were not read again yet.
                var paths = _repository.GetAlbumTracks(ids[key]).Select(track => track.Path).ToList();
                if (paths.Count > 0)
                {
                    _pathsByKey[key] = paths;
                }
            }
        }
    }

    // An album whose files are gone too, as when its drive is not connected, is not in here and stays pinned as it is.
    private Dictionary<string, string> FindNewKeys(Dictionary<string, long> ids)
    {
        var newKeys = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var key in PinnedKeys().Where(key => !ids.ContainsKey(key)))
        {
            // Its songs can be on several albums now; most of them decide.
            var newKey = _repository.GetTracksByPath(_pathsByKey.GetValueOrDefault(key, []))
                .GroupBy(track => track.AlbumKey, StringComparer.Ordinal)
                .OrderByDescending(tracks => tracks.Count())
                .FirstOrDefault()?.Key;
            if (newKey is not null && ids.ContainsKey(newKey))
            {
                newKeys[key] = newKey;
            }
        }

        return newKeys;
    }

    private IEnumerable<string> PinnedKeys() =>
        _settings.Current.Pins.Where(pin => pin.Kind == PinKind.Album).Select(pin => pin.Key);

    private static Pin Move(Pin pin, Dictionary<string, string> newKeys) =>
        pin.Kind == PinKind.Album && newKeys.TryGetValue(pin.Key, out var newKey) ? pin with { Key = newKey } : pin;
}
