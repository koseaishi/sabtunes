using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Sound;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The current song as something to look at: its loudness on the seek bar and the audio picture above it. Every song
/// that starts is measured, unless that was done before, so both are there when they are wanted.
/// </summary>
/// <remarks>How they look and whether they are shown is part of the theme, like the other panels.</remarks>
public sealed partial class SoundViewModel : ObservableObject, IDisposable
{
    private const string NothingPlaying = "Nothing is playing";
    private const string NotReadable = "This song could not be read";

    private readonly PlaybackService _playback;
    private readonly SoundAnalysisService _analysis;
    private readonly ThemeService _themeService;
    private readonly ILogger<SoundViewModel> _logger;

    // Cancelled when the song changes.
    private CancellationTokenSource _songChange = new();
    private string? _path;

    [ObservableProperty]
    private Waveform? _waveform;

    [ObservableProperty]
    private AudioSpectrum? _spectrum;

    /// <summary>What to say in place of a picture; empty while there is one.</summary>
    [ObservableProperty]
    private string _pictureStatus = NothingPlaying;

    public SoundViewModel(
        PlaybackService playback,
        SoundAnalysisService analysis,
        ThemeService themeService,
        ILogger<SoundViewModel> logger)
    {
        _playback = playback;
        _analysis = analysis;
        _themeService = themeService;
        _logger = logger;

        SeekStyles = CreateOptions(ThemeKeys.SeekStyle);
        PictureKinds = CreateOptions(ThemeKeys.SoundPictureKind);
        PictureColors = CreateOptions(ThemeKeys.SoundPictureColors);
        UpdateOptions();

        _playback.CurrentTrackChanged += OnCurrentTrackChanged;
        _themeService.ThemeChanged += OnThemeChanged;
    }

    /// <summary>Gets the looks of the seek bar.</summary>
    public IReadOnlyList<PickableOption> SeekStyles { get; }

    /// <summary>Gets what the audio picture can show.</summary>
    public IReadOnlyList<PickableOption> PictureKinds { get; }

    /// <summary>Gets the colours of the audio picture.</summary>
    public IReadOnlyList<PickableOption> PictureColors { get; }

    /// <summary>Gets whether the audio picture is open.</summary>
    public bool IsPictureShown => _themeService.Current.GetToggle(ThemeKeys.ShowSoundPicture);

    public void Dispose()
    {
        _playback.CurrentTrackChanged -= OnCurrentTrackChanged;
        _themeService.ThemeChanged -= OnThemeChanged;
        _songChange.Cancel();
        _songChange.Dispose();
    }

    /// <summary>Gives the audio picture a new height.</summary>
    /// <param name="height">The height in pixels.</param>
    public void ResizePicture(double height) =>
        _themeService.Set(ThemeKeys.SoundPictureHeight, ThemeCatalog.FormatNumber(height));

    /// <summary>Stores the height once a drag ends.</summary>
    public void FinishResize() => _themeService.SaveActive();

    [RelayCommand]
    private void TogglePicture() => Store(ThemeKeys.ShowSoundPicture, ThemeCatalog.FormatToggle(!IsPictureShown));

    private List<PickableOption> CreateOptions(string key) =>
        ThemeCatalog.Get(key).Choices.Select(choice => new PickableOption(choice, value => Store(key, value))).ToList();

    private void Store(string key, string value)
    {
        _themeService.Set(key, value);
        _themeService.SaveActive();
    }

    private void UpdateOptions()
    {
        UpdateOptions(SeekStyles, ThemeKeys.SeekStyle);
        UpdateOptions(PictureKinds, ThemeKeys.SoundPictureKind);
        UpdateOptions(PictureColors, ThemeKeys.SoundPictureColors);
    }

    private void UpdateOptions(IReadOnlyList<PickableOption> options, string key)
    {
        var value = _themeService.Current.GetValue(key);
        foreach (var option in options)
        {
            option.Update(value);
        }
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        UpdateOptions();
        OnPropertyChanged(nameof(IsPictureShown));
    }

    // async void: event handler. The graph is an extra: without it the app goes on as usual.
    private async void OnCurrentTrackChanged(object? sender, EventArgs e)
    {
        try
        {
            // Also raised when the same song starts over.
            if (_playback.CurrentTrack?.Path != _path)
            {
                await ShowCurrentTrackAsync();
            }
        }
        catch (OperationCanceledException)
        {
            // Another song plays now, and is measured by its own call.
        }
        catch (Exception ex)
        {
            LogMeasuringFailed(ex);
        }
    }

    private async Task ShowCurrentTrackAsync()
    {
        _path = _playback.CurrentTrack?.Path;
        _songChange.Cancel();
        _songChange.Dispose();
        _songChange = new CancellationTokenSource();
        Waveform = null;
        Spectrum = null;
        PictureStatus = _path is null ? NothingPlaying : "Reading the song…";
        if (_path is null)
        {
            return;
        }

        var cancellationToken = _songChange.Token;
        SoundGraph? graph = null;
        try
        {
            graph = await _analysis.GetGraphAsync(_path, cancellationToken);
        }
        finally
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                Waveform = graph?.Waveform;
                Spectrum = graph?.Spectrum;
                PictureStatus = graph is null ? NotReadable : "";
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not measure the sound of the current song")]
    private partial void LogMeasuringFailed(Exception exception);
}
