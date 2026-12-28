using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Ratings;

/// <summary>
/// The songs the user liked or gave stars.
/// </summary>
/// <remarks>
/// Use it from the UI thread: its event is raised there, and its awaits resume there (<c>ConfigureAwait(true)</c>).
/// Edits are stored one at a time.
/// </remarks>
public sealed class SongRatingService : IDisposable
{
    private readonly ISongRatingRepository _repository;
    private readonly TimeProvider _time;
    private readonly SemaphoreSlim _edits = new(1, 1);

    /// <summary>Initializes a new instance of the <see cref="SongRatingService"/> class.</summary>
    /// <param name="repository">Stores the ratings.</param>
    /// <param name="time">The clock.</param>
    public SongRatingService(ISongRatingRepository repository, TimeProvider time)
    {
        _repository = repository;
        _time = time;
    }

    /// <summary>Raised when songs were liked or rated, and once the ratings are loaded.</summary>
    public event EventHandler? RatingsChanged;

    /// <summary>Gets the ratings by file path. Never changes; an edit replaces it, so any thread may read it.</summary>
    public IReadOnlyDictionary<string, SongRating> Ratings { get; private set; } =
        new Dictionary<string, SongRating>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Loads the ratings.</summary>
    /// <returns>A task that completes once they are known.</returns>
    public async Task LoadAsync()
    {
        await _edits.WaitAsync().ConfigureAwait(true);
        try
        {
            Ratings = await Task.Run(_repository.GetRatings).ConfigureAwait(true);
        }
        finally
        {
            _edits.Release();
        }

        RatingsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Gets the rating of a song.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The rating; <see cref="SongRating.None"/> without one.</returns>
    public SongRating Get(string path) => Ratings.GetValueOrDefault(path, SongRating.None);

    /// <summary>Likes songs, or takes that back when all of them are liked already. Those liked before keep their time.</summary>
    /// <param name="paths">The files.</param>
    /// <returns><see langword="true"/> when these are the first songs that are liked.</returns>
    public async Task<bool> ToggleLikesAsync(IEnumerable<string> paths)
    {
        var isFirst = false;
        var now = _time.GetUtcNow().UtcDateTime;
        await EditAsync(paths, files =>
        {
            // Decided once it is this edit's turn, so two quick clicks undo each other.
            var isLiking = !files.All(path => Get(path).IsLiked);
            isFirst = isLiking && !Ratings.Values.Any(rating => rating.IsLiked);
            return rating => rating with { LikedUtc = isLiking ? rating.LikedUtc ?? now : null };
        }).ConfigureAwait(true);
        return isFirst;
    }

    /// <summary>Gives songs stars.</summary>
    /// <param name="paths">The files.</param>
    /// <param name="stars">The stars; 0 removes them.</param>
    /// <returns>A task that completes once that is stored.</returns>
    public Task RateAsync(IEnumerable<string> paths, int stars)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(stars);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(stars, SongRating.MostStars);
        return EditAsync(paths, _ => rating => rating with { Stars = stars });
    }

    /// <inheritdoc/>
    public void Dispose() => _edits.Dispose();

    private async Task EditAsync(IEnumerable<string> paths, Func<IReadOnlyList<string>, Func<SongRating, SongRating>> decide)
    {
        ArgumentNullException.ThrowIfNull(paths);

        var files = paths.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (files.Count == 0)
        {
            return;
        }

        await _edits.WaitAsync().ConfigureAwait(true);
        try
        {
            var change = decide(files);
            var changed = files.ToDictionary(path => path, path => change(Get(path)), StringComparer.OrdinalIgnoreCase);
            await Task.Run(() => _repository.Save(changed)).ConfigureAwait(true);
            var ratings = new Dictionary<string, SongRating>(Ratings, StringComparer.OrdinalIgnoreCase);
            foreach (var (path, rating) in changed)
            {
                ratings[path] = rating;
            }

            Ratings = ratings;
        }
        finally
        {
            _edits.Release();
        }

        RatingsChanged?.Invoke(this, EventArgs.Empty);
    }
}
