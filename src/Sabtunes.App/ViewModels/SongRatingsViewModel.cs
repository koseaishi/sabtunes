using System.Collections;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Application.Ratings;
using Sabtunes.Core.Application.Settings;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// Liking and rating songs, from their rows, their menus and the now playing panel.
/// </summary>
public sealed partial class SongRatingsViewModel : ObservableObject, IDisposable
{
    private readonly SongRatingService _ratings;
    private readonly LikeService _likes;
    private readonly TrackResolver _resolver;
    private readonly PreferencesService _preferences;

    // One for each song that was shown, so a heart changes everywhere at once.
    private readonly Dictionary<string, RatedSongViewModel> _songs = new(StringComparer.OrdinalIgnoreCase);

    public SongRatingsViewModel(SongRatingService ratings, LikeService likes, TrackResolver resolver, PreferencesService preferences)
    {
        _ratings = ratings;
        _likes = likes;
        _resolver = resolver;
        _preferences = preferences;
        _ratings.RatingsChanged += OnRatingsChanged;
    }

    /// <summary>Gets what the rating menus offer.</summary>
    public static IReadOnlyList<Choice<int>> StarChoices { get; } = Enumerable.Range(0, SongRating.MostStars + 1)
        .Reverse()
        .Select(stars => new Choice<int>(stars == 0 ? "No rating" : new string('★', stars), stars))
        .ToList();

    /// <summary>Gets whether songs can be liked, which the user can turn off.</summary>
    public bool CanLike => _preferences.Current.ShowsLikes;

    /// <summary>Loads the ratings.</summary>
    /// <returns>A task that completes once they are shown.</returns>
    public Task LoadAsync() => _ratings.LoadAsync();

    /// <summary>Gets the heart and stars of a song.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The view model, the same one every time.</returns>
    public RatedSongViewModel For(string path)
    {
        if (!_songs.TryGetValue(path, out var song))
        {
            song = new RatedSongViewModel(path, _ratings, _likes);
            _songs.Add(path, song);
        }

        return song;
    }

    public void Dispose() => _ratings.RatingsChanged -= OnRatingsChanged;

    // Likes the selected songs, or takes that back when all of them are liked already.
    [RelayCommand]
    private async Task ToggleLikesAsync(object? selection)
    {
        if (selection is IEnumerable items)
        {
            await _likes.ToggleAsync(await FindPathsAsync(items.Cast<object>().ToList()));
        }
    }

    [RelayCommand]
    private async Task RateAsync(SongRatingPick? pick)
    {
        if (pick is not null)
        {
            await _ratings.RateAsync(await FindPathsAsync(pick.Items), pick.Stars);
        }
    }

    private async Task<List<string>> FindPathsAsync(IReadOnlyList<object> items) =>
        (await _resolver.ResolveAsync(items)).Select(track => track.Path).ToList();

    private void OnRatingsChanged(object? sender, EventArgs e)
    {
        foreach (var song in _songs.Values)
        {
            song.Refresh();
        }
    }
}
