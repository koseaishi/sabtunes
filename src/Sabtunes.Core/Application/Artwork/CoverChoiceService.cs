using Sabtunes.Core.Application.Library;

namespace Sabtunes.Core.Application.Artwork;

/// <summary>
/// Lets the user choose an album's cover by hand when it is not found automatically, or undo that.
/// </summary>
public sealed class CoverChoiceService
{
    private readonly ILibraryRepository _repository;
    private readonly ICoverOverrideStore _overrides;

    /// <summary>Initializes a new instance of the <see cref="CoverChoiceService"/> class.</summary>
    /// <param name="repository">Stores albums and their tracks.</param>
    /// <param name="overrides">Remembers chosen covers.</param>
    public CoverChoiceService(ILibraryRepository repository, ICoverOverrideStore overrides)
    {
        _repository = repository;
        _overrides = overrides;
    }

    /// <summary>Finds albums by their keys (see <see cref="Domain.AlbumKeys"/>).</summary>
    /// <param name="albumKeys">The keys.</param>
    /// <returns>The ids of the albums that exist.</returns>
    public Task<IReadOnlyList<long>> FindAlbumsAsync(IReadOnlySet<string> albumKeys) =>
        Task.Run<IReadOnlyList<long>>(() =>
            _repository.GetAlbums().Where(album => albumKeys.Contains(album.Key)).Select(album => album.Id).ToList());

    /// <summary>Tells whether the user chose a cover for any of the albums.</summary>
    /// <param name="albumIds">The albums.</param>
    /// <returns>Whether there is a choice to undo.</returns>
    public Task<bool> HasChoiceAsync(IReadOnlyCollection<long> albumIds) =>
        Task.Run(() => albumIds.SelectMany(FindFolders).Any(folder => _overrides.Find(folder) is not null));

    /// <summary>
    /// Uses an image as the cover of albums. Their thumbnails are redone by the next artwork pass.
    /// </summary>
    /// <param name="albumIds">The albums.</param>
    /// <param name="imagePath">The chosen image.</param>
    /// <returns>A task that completes once stored.</returns>
    public Task ChooseAsync(IReadOnlyCollection<long> albumIds, string imagePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(imagePath);
        return Task.Run(() => Change(albumIds, folders => _overrides.Set(folders, imagePath)));
    }

    /// <summary>Goes back to finding the covers of albums automatically.</summary>
    /// <param name="albumIds">The albums.</param>
    /// <returns>A task that completes once stored.</returns>
    public Task UseAutomaticAsync(IReadOnlyCollection<long> albumIds) =>
        Task.Run(() => Change(albumIds, _overrides.Clear));

    private void Change(IReadOnlyCollection<long> albumIds, Action<IReadOnlyCollection<string>> change)
    {
        ArgumentNullException.ThrowIfNull(albumIds);
        foreach (var albumId in albumIds)
        {
            var folders = FindFolders(albumId);
            if (folders.Count > 0)
            {
                change(folders);
            }
        }

        _repository.ResetArtworkChecked(albumIds);
    }

    private List<string> FindFolders(long albumId) => _repository.GetAlbumTracks(albumId)
        .Select(track => Path.GetDirectoryName(track.Path))
        .OfType<string>()
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();
}
