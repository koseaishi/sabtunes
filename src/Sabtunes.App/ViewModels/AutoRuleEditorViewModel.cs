using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The fields of an auto-playlist's rule. Numbers are text so a half-typed value never fights the user;
/// blank or invalid numbers mean "any".
/// </summary>
public sealed partial class AutoRuleEditorViewModel : ObservableObject
{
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
    [NotifyPropertyChangedFor(nameof(ShowsNotPlayedFor))]
    private Choice<PlayHistoryFilter> _plays = PlayChoices[0];

    [ObservableProperty]
    private string _notPlayedForDays = "30";

    [ObservableProperty]
    private Choice<AutoPlaylistOrder> _order = OrderChoices[0];

    [ObservableProperty]
    private string _limit = "";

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
    ];

    /// <summary>Gets whether the "not played for" days apply.</summary>
    public bool ShowsNotPlayedFor => Plays.Value == PlayHistoryFilter.NotRecently;

    /// <summary>Fills the fields from a rule.</summary>
    /// <param name="rule">The rule.</param>
    public void Load(AutoPlaylistRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        AddedWithinDays = Text(rule.AddedWithinDays);
        YearFrom = Text(rule.YearFrom);
        YearTo = Text(rule.YearTo);
        Artist = rule.Artist;
        Genre = rule.Genre;
        Plays = PlayChoices.FirstOrDefault(choice => choice.Value == rule.Plays) ?? PlayChoices[0];
        NotPlayedForDays = rule.NotPlayedForDays.ToString(CultureInfo.InvariantCulture);
        Order = OrderChoices.FirstOrDefault(choice => choice.Value == rule.Order) ?? OrderChoices[0];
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
        Plays = Plays.Value,
        NotPlayedForDays = Number(NotPlayedForDays) ?? new AutoPlaylistRule().NotPlayedForDays,
        Order = Order.Value,
        Limit = Number(Limit) ?? 0,
    };

    private static string Text(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "";

    private static int? Number(string text) =>
        int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : null;
}

/// <summary>
/// One option of a drop-down.
/// </summary>
/// <typeparam name="T">The option's value.</typeparam>
/// <param name="Label">The text shown.</param>
/// <param name="Value">The value.</param>
public sealed record Choice<T>(string Label, T Value);
