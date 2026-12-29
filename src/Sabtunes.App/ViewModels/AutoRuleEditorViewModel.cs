using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The fields of an auto-playlist's rule. Numbers are text so a half-typed value never fights the user;
/// blank or invalid numbers mean "any".
/// </summary>
public sealed partial class AutoRuleEditorViewModel : ObservableObject
{
    // The songs there are now would be lost, so the button to pick others asks first.
    [ObservableProperty]
    private bool _isAskingToReshuffle;

    // How many songs the user took out of the playlist.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RemovedSummary))]
    [NotifyPropertyChangedFor(nameof(HasRemovedSongs))]
    private int _removedCount;

    [ObservableProperty]
    private string _addedWithinDays = "";

    [ObservableProperty]
    private string _yearFrom = "";

    [ObservableProperty]
    private string _yearTo = "";

    [ObservableProperty]
    private string _artist = "";

    [ObservableProperty]
    private string _genre = "";

    [ObservableProperty]
    private string _tags = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsNotPlayedFor))]
    private Choice<PlayHistoryFilter> _plays = PlayChoices[0];

    [ObservableProperty]
    private string _notPlayedForDays = "30";

    [ObservableProperty]
    private Choice<AutoPlaylistOrder> _order = OrderChoices[0];

    [ObservableProperty]
    private string _limit = "";

    [ObservableProperty]
    private Choice<SongMood> _mood = MoodChoices[0];

    [ObservableProperty]
    private Choice<AudioFormats> _formats = FormatChoices.All[0];

    [ObservableProperty]
    private Choice<int> _leastStars = StarChoices[0];

    [ObservableProperty]
    private bool _isLikedOnly;

    public static IReadOnlyList<Choice<SongMood>> MoodChoices { get; } =
    [
        new("Any mood", SongMood.Any),
        new("Energetic", SongMood.Energetic),
        new("Happy", SongMood.Happy),
        new("Chill", SongMood.Chill),
        new("Melancholic", SongMood.Melancholic),
        new("Dreamy", SongMood.Dreamy),
        new("Dark", SongMood.Dark),
    ];

    public static IReadOnlyList<Choice<int>> StarChoices { get; } = Enumerable.Range(0, SongRating.MostStars + 1)
        .Select(stars => new Choice<int>(stars == 0 ? "Any rating" : new string('★', stars), stars))
        .ToList();

    public static IReadOnlyList<Choice<PlayHistoryFilter>> PlayChoices { get; } =
    [
        new("Any song", PlayHistoryFilter.Any),
        new("Never played", PlayHistoryFilter.NeverPlayed),
        new("Played before", PlayHistoryFilter.Played),
        new("Not played lately", PlayHistoryFilter.NotRecently),
    ];

    public static IReadOnlyList<Choice<AutoPlaylistOrder>> OrderChoices { get; } =
    [
        new("Recently added", AutoPlaylistOrder.RecentlyAdded),
        new("Most played", AutoPlaylistOrder.MostPlayed),
        new("Recently played", AutoPlaylistOrder.RecentlyPlayed),
        new("Artist", AutoPlaylistOrder.Artist),
        new("Random", AutoPlaylistOrder.Random),
        new("Varied mix", AutoPlaylistOrder.Mix),
        new("Top rated", AutoPlaylistOrder.TopRated),
        new("Recently liked", AutoPlaylistOrder.RecentlyLiked),
        new("Format", AutoPlaylistOrder.Format),
    ];

    /// <summary>Gets whether the "not played for" days apply.</summary>
    public bool ShowsNotPlayedFor => Plays.Value == PlayHistoryFilter.NotRecently;

    public bool HasRemovedSongs => RemovedCount > 0;

    public string RemovedSummary =>
        Phrase.Count("{0:N0} song taken out", "{0:N0} songs taken out", RemovedCount);

    /// <summary>Fills the fields from a rule.</summary>
    /// <param name="rule">The rule.</param>
    public void Load(AutoPlaylistRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        IsAskingToReshuffle = false;
        AddedWithinDays = Text(rule.AddedWithinDays);
        YearFrom = Text(rule.YearFrom);
        YearTo = Text(rule.YearTo);
        Artist = rule.Artist;
        Genre = rule.Genre;
        Tags = rule.Tags;
        Plays = PlayChoices.FirstOrDefault(choice => choice.Value == rule.Plays) ?? PlayChoices[0];
        NotPlayedForDays = rule.NotPlayedForDays.ToString(CultureInfo.InvariantCulture);
        // Before the order, which picking a mood may change.
        Mood = MoodChoices.FirstOrDefault(choice => choice.Value == rule.Mood) ?? MoodChoices[0];
        Order = OrderChoices.FirstOrDefault(choice => choice.Value == rule.Order) ?? OrderChoices[0];
        Formats = FormatChoices.All.FirstOrDefault(choice => choice.Value == rule.Formats) ?? FormatChoices.All[0];
        LeastStars = StarChoices.FirstOrDefault(choice => choice.Value == rule.LeastStars) ?? StarChoices[0];
        IsLikedOnly = rule.IsLikedOnly;
        Limit = rule.Limit > 0 ? rule.Limit.ToString(CultureInfo.InvariantCulture) : "";
    }

    /// <summary>Makes a rule from the fields.</summary>
    /// <returns>The rule.</returns>
    public AutoPlaylistRule ToRule() => new()
    {
        AddedWithinDays = Number(AddedWithinDays),
        YearFrom = Number(YearFrom),
        YearTo = Number(YearTo),
        Artist = Artist.Trim(),
        Genre = Genre.Trim(),
        Tags = Tags.Trim(),
        Plays = Plays.Value,
        NotPlayedForDays = Number(NotPlayedForDays) ?? new AutoPlaylistRule().NotPlayedForDays,
        Order = Order.Value,
        Mood = Mood.Value,
        Formats = Formats.Value,
        LeastStars = LeastStars.Value,
        IsLikedOnly = IsLikedOnly,
        Limit = Number(Limit) ?? 0,
    };

    [RelayCommand]
    private void ToggleReshuffleQuestion() => IsAskingToReshuffle = !IsAskingToReshuffle;

    // A mood asks for a mix. In the order songs were added, a library added at once would be sorted by artist.
    partial void OnMoodChanged(Choice<SongMood> value)
    {
        if (value.Value != SongMood.Any && Order.Value == AutoPlaylistOrder.RecentlyAdded)
        {
            Order = OrderChoices.First(choice => choice.Value == AutoPlaylistOrder.Mix);
        }
    }

    private static string Text(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "";

    private static int? Number(string text) =>
        int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : null;
}
