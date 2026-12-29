using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Application.Ratings;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The heart and the stars of one song, the same wherever the song is shown.
/// </summary>
public sealed partial class RatedSongViewModel : ObservableObject
{
    private readonly SongRatingService _ratings;
    private readonly LikeService _likes;
    private readonly string _path;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLiked))]
    [NotifyPropertyChangedFor(nameof(LikeTip))]
    [NotifyPropertyChangedFor(nameof(HasStars))]
    [NotifyPropertyChangedFor(nameof(StarsText))]
    [NotifyPropertyChangedFor(nameof(Steps))]
    private SongRating _rating;

    public RatedSongViewModel(string path, SongRatingService ratings, LikeService likes)
    {
        _path = path;
        _ratings = ratings;
        _likes = likes;
        _rating = ratings.Get(path);
    }

    public bool IsLiked => Rating.IsLiked;

    public string LikeTip => IsLiked ? Phrase.Of("Unlike") : Phrase.Of("Like");

    public bool HasStars => Rating.Stars > 0;

    public string StarsText => Rating.Stars.ToString(CultureInfo.InvariantCulture);

    public IReadOnlyList<StarStep> Steps =>
        Enumerable.Range(1, SongRating.MostStars).Select(number => new StarStep(number, number <= Rating.Stars)).ToList();

    /// <summary>Shows the rating as it is now.</summary>
    public void Refresh() => Rating = _ratings.Get(_path);

    [RelayCommand]
    private Task ToggleLikeAsync() => _likes.ToggleAsync([_path]);

    // The star the song has already takes them all away again.
    [RelayCommand]
    private Task RateAsync(int stars) => _ratings.RateAsync([_path], stars == Rating.Stars ? 0 : stars);
}
