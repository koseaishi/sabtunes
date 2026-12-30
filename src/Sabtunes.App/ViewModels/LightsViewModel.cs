using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The lights behind the cover on the page with the playing song: whether they are on, and the mood they move in.
/// </summary>
public sealed partial class LightsViewModel : ObservableObject, IDisposable
{
    // While songs are skipped faster than this, nothing is looked up.
    private static readonly TimeSpan Patience = TimeSpan.FromMilliseconds(300);

    private readonly PlaybackService _playback;
    private readonly SongMoodService _moods;
    private readonly ThemeService _themeService;
    private readonly NowPlayingPageViewModel _page;
    private readonly ILogger<LightsViewModel> _logger;

    // Cancelled when the song changes.
    private CancellationTokenSource _songChange = new();

    // The song the mood belongs to, or is being looked up for.
    private string? _path;

    [ObservableProperty]
    private SongMood _mood;

    public LightsViewModel(
        PlaybackService playback,
        SongMoodService moods,
        ThemeService themeService,
        NowPlayingPageViewModel page,
        ILogger<LightsViewModel> logger)
    {
        _playback = playback;
        _moods = moods;
        _themeService = themeService;
        _page = page;
        _logger = logger;

        _playback.CurrentTrackChanged += OnSomethingChanged;
        _themeService.ThemeChanged += OnSomethingChanged;
        _page.PropertyChanged += OnSomethingChanged;
    }

    /// <summary>Gets whether the lights are on.</summary>
    public bool IsOn => _themeService.Current.GetToggle(ThemeKeys.ShowLights);

    public void Dispose()
    {
        _playback.CurrentTrackChanged -= OnSomethingChanged;
        _themeService.ThemeChanged -= OnSomethingChanged;
        _page.PropertyChanged -= OnSomethingChanged;
        _songChange.Cancel();
        _songChange.Dispose();
    }

    [RelayCommand]
    private void Toggle()
    {
        _themeService.Set(ThemeKeys.ShowLights, ThemeCatalog.FormatToggle(!IsOn));
        _themeService.SaveActive();
    }

    // async void: event handler. Without a mood the lights move in their usual way.
    private async void OnSomethingChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(IsOn));
        try
        {
            // Nobody sees it otherwise, and it means reading what is known about the whole library.
            if (_page.IsOpen && IsOn && _playback.CurrentTrack is { } track && track.Path != _path)
            {
                await FindMoodAsync(track);
            }
        }
        catch (OperationCanceledException)
        {
            // Another song plays now, and has a call of its own.
        }
        catch (Exception ex)
        {
            LogMoodNotFound(ex);
        }
    }

    private async Task FindMoodAsync(Track track)
    {
        _path = track.Path;
        _songChange.Cancel();
        _songChange.Dispose();
        _songChange = new CancellationTokenSource();
        var cancellationToken = _songChange.Token;
        await Task.Delay(Patience, cancellationToken);
        var mood = await _moods.FindAsync(track, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        Mood = mood;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not find the mood of the playing song")]
    private partial void LogMoodNotFound(Exception exception);
}
