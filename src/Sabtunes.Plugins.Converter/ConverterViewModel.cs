using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace Sabtunes.Plugins.Converter;

/// <summary>
/// The converter window: a list of songs, what they become and where they go.
/// </summary>
internal sealed partial class ConverterViewModel : ObservableObject, IDisposable
{
    private readonly IFfmpegLocator _locator;
    private readonly IConverterDialogs _dialogs;
    private readonly ConverterSettingsFile _settingsFile;
    private readonly IPluginLibrary _library;
    private readonly ILogger _logger;
    private readonly CancellationTokenSource _closing = new();

    // Taken once: the source cannot be asked for it after the window has closed.
    private readonly CancellationToken _closed;
    private readonly HashSet<string> _listedPaths = new(StringComparer.OrdinalIgnoreCase);
    private NameClaims _names = new();
    private ConverterSettings _settings;
    private CancellationTokenSource? _run;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSongs))]
    [NotifyCanExecuteChangedFor(nameof(ConvertCommand))]
    [NotifyCanExecuteChangedFor(nameof(ClearCommand))]
    [NotifyPropertyChangedFor(nameof(HasCommands))]
    private IReadOnlyList<SongRowViewModel> _songs = [];

    [ObservableProperty]
    private TargetFormat _format;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDestinationInLibrary))]
    private string _destination;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(ConvertCommand))]
    [NotifyCanExecuteChangedFor(nameof(ClearCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    private bool _isRunning;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConvertCommand))]
    private IFfmpeg? _ffmpeg;

    // Not said before it was looked for.
    [ObservableProperty]
    private bool _isFfmpegMissing;

    [ObservableProperty]
    private string _ffmpegNote = "";

    [ObservableProperty]
    private string _statusText = "";

    [ObservableProperty]
    private int _doneCount;

    [ObservableProperty]
    private int _runCount;

    public ConverterViewModel(
        IFfmpegLocator locator, IConverterDialogs dialogs, ConverterSettingsFile settingsFile, IPluginLibrary library, ILogger logger)
    {
        _locator = locator;
        _dialogs = dialogs;
        _settingsFile = settingsFile;
        _library = library;
        _logger = logger;
        _closed = _closing.Token;
        _settings = settingsFile.Load();
        _format = TargetFormat.All.FirstOrDefault(format => format.Id == _settings.FormatId) ?? TargetFormat.All[0];
        _destination = _settings.Destination.Length > 0
            ? _settings.Destination
            : Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "Converted");
    }

    public static IReadOnlyList<TargetFormat> Formats => TargetFormat.All;

    public bool HasSongs => Songs.Count > 0;

    public bool HasCommands => Songs.Any(row => row.Command.Length > 0);

    public bool IsIdle => !IsRunning;

    public bool IsDestinationInLibrary => _library.MusicFolders.Any(folder =>
        string.Equals(Path.TrimEndingDirectorySeparator(folder), Path.TrimEndingDirectorySeparator(Destination), StringComparison.OrdinalIgnoreCase)
        || FolderPaths.IsInside(Destination, folder));

    /// <summary>Puts songs of the library on the list, also while others are being converted.</summary>
    /// <param name="tracks">The songs.</param>
    public void Add(IReadOnlyList<PluginTrack> tracks) => Add(SongSources.FromTracks(tracks, _library.MusicFolders));

    /// <summary>Stops converting.</summary>
    public void Dispose()
    {
        if (_closed.IsCancellationRequested)
        {
            return;
        }

        _closing.Cancel();
        _closing.Dispose();
    }

    private void Add(IReadOnlyList<SongToConvert> songs)
    {
        var added = songs
            .Where(song => _listedPaths.Add(song.Path))
            .Select(song => new SongRowViewModel(song with { Name = _names.Claim(song.Name) }))
            .ToList();
        Songs = [.. Songs, .. added];
        if (!IsRunning)
        {
            StatusText = ConverterPhrase.Count("{0} song on the list", "{0} songs on the list", Songs.Count);
        }
    }

    [RelayCommand]
    private async Task FindFfmpegAsync()
    {
        var chosenPath = _settings.FfmpegPath;
        Ffmpeg = await Task.Run(() => _locator.Find(chosenPath));
        IsFfmpegMissing = Ffmpeg is null;
    }

    [RelayCommand]
    private async Task ChooseFfmpegAsync()
    {
        if (_dialogs.PickFfmpeg() is { } path)
        {
            Save(_settings with { FfmpegPath = path });
            await FindFfmpegAsync();
            FfmpegNote = IsFfmpegMissing ? ConverterPhrase.Of("There has to be an ffprobe.exe in the same folder. It comes with FFmpeg.") : "";
        }
    }

    [RelayCommand]
    private void GetFfmpeg() => _dialogs.ShowDownloadPage();

    [RelayCommand]
    private async Task AddFolderAsync()
    {
        if (_dialogs.PickFolder(ConverterPhrase.Of("Folder with music to convert")) is not { } folder)
        {
            return;
        }

        var destination = Destination;
        StatusText = ConverterPhrase.Of("Looking for music…");
        try
        {
            Add(await Task.Run(() => SongSources.FromFolder(folder, destination, _closed), _closed));
        }
        catch (OperationCanceledException)
        {
            // The window was closed.
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogFolderFailed(ex, folder);
            StatusText = ex.Message;
        }
    }

    [RelayCommand(CanExecute = nameof(CanClear))]
    private void Clear()
    {
        Songs = [];
        _listedPaths.Clear();
        _names = new();
        StatusText = "";
    }

    private bool CanClear() => IsIdle && HasSongs;

    [RelayCommand]
    private void ChooseDestination()
    {
        if (_dialogs.PickFolder(ConverterPhrase.Of("Folder for the converted songs")) is { } folder)
        {
            Destination = folder;
        }
    }

    [RelayCommand]
    private void CopyCommands() => _dialogs.CopyText(
        string.Join(Environment.NewLine, Songs.Select(row => row.Command).Where(command => command.Length > 0)));

    [RelayCommand]
    private void ShowDestination() => _dialogs.ShowFolder(Destination);

    // Songs that failed or were stopped are tried again; finished ones are not.
    [RelayCommand(CanExecute = nameof(CanConvert))]
    private async Task ConvertAsync()
    {
        var rows = Songs.Where(row => !row.IsFinished).ToList();
        RunCount = rows.Count;
        DoneCount = 0;
        StatusText = "";
        using var run = CancellationTokenSource.CreateLinkedTokenSource(_closed);
        _run = run;
        IsRunning = true;
        try
        {
            // Never null: the command is off without it.
            var conversion = new ConversionRun(new SongConverter(Ffmpeg!, _logger), new FolderCovers(_logger), _logger);
            await conversion.ConvertAsync(rows, new ConversionJob(Format, Destination), new Progress<SongChange>(Show), run.Token);
        }
        catch (OperationCanceledException)
        {
            // Stopped by the user, or the window was closed.
            foreach (var row in rows.Where(row => row.State == SongState.Converting))
            {
                row.Show(SongState.Waiting, "");
            }
        }
        finally
        {
            _run = null;
            IsRunning = false;
        }

        ShowResult(rows);
    }

    private bool CanConvert() => IsIdle && Ffmpeg is not null && Songs.Any(row => !row.IsFinished);

    [RelayCommand(CanExecute = nameof(IsRunning))]
    private void Stop() => _run?.Cancel();

    private void Show(SongChange change)
    {
        change.Row.Show(change.State, change.Text);
        if (change.State == SongState.Converting)
        {
            // None yet when a song starts: the one of an earlier try does not count any more.
            change.Row.Command = change.Command ?? "";
        }
        else
        {
            DoneCount++;
            StatusText = ConverterPhrase.With("{0} of {1}", DoneCount, RunCount);
        }
    }

    private void ShowResult(List<SongRowViewModel> rows)
    {
        var parts = new List<string>
        {
            ConverterPhrase.Count("{0} song done", "{0} songs done", rows.Count(row => row.IsFinished && row.State != SongState.WasThere)),
        };
        var old = rows.Count(row => row.State == SongState.WasThere);
        if (old > 0)
        {
            parts.Add(ConverterPhrase.Count("{0} was there already", "{0} were there already", old));
        }

        var problems = rows.Count(row => row.HasProblem);
        if (problems > 0)
        {
            // Nobody finds one song among thousands.
            Songs = [.. Songs.OrderByDescending(row => row.HasProblem)];
            parts.Add(ConverterPhrase.Count("{0} with a problem, at the top of the list", "{0} with problems, at the top of the list", problems));
        }

        OnPropertyChanged(nameof(HasCommands));
        StatusText = string.Join(" · ", parts);
        if (IsDestinationInLibrary && !_closed.IsCancellationRequested)
        {
            _library.RequestScan();
        }
    }

    partial void OnFormatChanged(TargetFormat value)
    {
        Save(_settings with { FormatId = value.Id });
        StartOver();
    }

    partial void OnDestinationChanged(string value)
    {
        Save(_settings with { Destination = value });
        StartOver();
    }

    // What was finished was finished for the format and folder of before.
    private void StartOver()
    {
        foreach (var row in Songs)
        {
            row.Show(SongState.Waiting, "");
        }

        OnPropertyChanged(nameof(HasCommands));
        ConvertCommand.NotifyCanExecuteChanged();
    }

    private void Save(ConverterSettings settings)
    {
        _settings = settings;
        _settingsFile.Save(settings);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The folder {Folder} could not be read")]
    private partial void LogFolderFailed(Exception exception, string folder);
}
