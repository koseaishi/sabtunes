using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Sabtunes.App.Services;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Settings;

namespace Sabtunes.App.ViewModels.Settings;

/// <summary>
/// The language and the other choices of the first start, which are also the first page of the settings.
/// </summary>
public sealed partial class GeneralViewModel : ObservableObject
{
    private readonly PreferencesService _preferences;
    private readonly IDefaultPlayer _defaultPlayer;
    private readonly ILogger<GeneralViewModel> _logger;

    // What the texts are in, which only changes with a restart once the main window is open.
    private AppLanguage _shownLanguage = AppLanguage.Current;

    // Why the last choice could not be kept; empty while all is well.
    [ObservableProperty]
    private string _notice = "";

    /// <summary>Initializes a new instance of the <see cref="GeneralViewModel"/> class.</summary>
    /// <param name="preferences">Keeps the choices.</param>
    /// <param name="defaultPlayer">Whether music files open with Sabtunes.</param>
    /// <param name="logger">The logger.</param>
    public GeneralViewModel(PreferencesService preferences, IDefaultPlayer defaultPlayer, ILogger<GeneralViewModel> logger)
    {
        _preferences = preferences;
        _defaultPlayer = defaultPlayer;
        _logger = logger;
        Switches = CreateSwitches();
    }

    /// <summary>Raised when another language was picked.</summary>
    public event EventHandler? LanguagePicked;

    public static IReadOnlyList<AppLanguage> Languages => AppLanguage.All;

    public AppLanguage Language => AppLanguage.Find(_preferences.Current.Language);

    public bool NeedsRestart => Language != _shownLanguage;

    /// <summary>Gets a value indicating whether to offer <see cref="ChooseDefaultPlayerCommand"/>.</summary>
    public bool CanBecomeDefaultPlayer => _defaultPlayer.CanBecome;

    public IReadOnlyList<PreferenceSwitch> Switches { get; private set; }

    /// <summary>Has all texts in the language that was picked. Only possible before the main window exists.</summary>
    public void UseLanguage()
    {
        Language.Use();
        _shownLanguage = Language;
        Switches = CreateSwitches();
        OnPropertyChanged(string.Empty);
    }

    /// <summary>Stores the choices as they are, so that the user is not asked again.</summary>
    /// <returns>A task that completes once they are stored.</returns>
    public Task ConfirmAsync() =>
        _preferences.ChangeAsync(preferences => preferences with { Language = AppLanguage.Find(preferences.Language).Code });

    [RelayCommand]
    private void ChooseDefaultPlayer() => _defaultPlayer.OpenWindowsSettings();

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task PickLanguageAsync(AppLanguage? language)
    {
        if (language is null || language == Language)
        {
            return;
        }

        await ChangeAsync(preferences => preferences with { Language = language.Code });
        OnPropertyChanged(nameof(Language));
        OnPropertyChanged(nameof(NeedsRestart));
        if (Language != language)
        {
            return;
        }

        LanguagePicked?.Invoke(this, EventArgs.Empty);
    }

    private List<PreferenceSwitch> CreateSwitches() =>
    [
        CreateSwitch(
            preferences => preferences.ShowsLikes,
            (preferences, isOn) => preferences with { ShowsLikes = isOn },
            Phrase.Of("Liked songs"),
            Phrase.Of("A heart beside each song. The songs you like get a playlist of their own.")),
        CreateSwitch(
            preferences => preferences.ShowsStars,
            (preferences, isOn) => preferences with { ShowsStars = isOn },
            Phrase.Of("Star ratings"),
            Phrase.Of("Rate songs with one to five stars.")),
        CreateSwitch(
            preferences => preferences.ReducesMotion,
            (preferences, isOn) => preferences with { ReducesMotion = isOn },
            Phrase.Of("Less motion"),
            Phrase.Of("Lists, covers and panels change place at once instead of gliding.")),
        CreateSwitch(
            preferences => preferences.SavesStorage,
            (preferences, isOn) => preferences with { SavesStorage = isOn },
            Phrase.Of("Low storage"),
            Phrase.Of("Deletes a song's audio picture after you listened to it. Only those of the current and the next song are kept.")),
        CreateSwitch(
            preferences => preferences.FindsMoods,
            (preferences, isOn) => preferences with { FindsMoods = isOn },
            Phrase.Of("Find moods when scanning"),
            Phrase.Of("Listens to new songs in the background, for playlists by mood. The first time takes a while.")),
    ];

    private PreferenceSwitch CreateSwitch(
        Func<Preferences, bool> read, Func<Preferences, bool, Preferences> write, string title, string description) =>
        new(() => read(_preferences.Current), () => ChangeAsync(preferences => write(preferences, !read(preferences))))
        {
            Title = title,
            Description = description,
        };

    private async Task ChangeAsync(Func<Preferences, Preferences> change)
    {
        try
        {
            await _preferences.ChangeAsync(change);
            Notice = "";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Notice = Phrase.With("The settings could not be saved: {0}", ex.Message);
            LogNotSaved(ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not save the preferences")]
    private partial void LogNotSaved(Exception exception);
}
