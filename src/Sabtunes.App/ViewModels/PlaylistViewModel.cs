using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Sabtunes.App.Messages;
using Sabtunes.App.Services;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The open playlist in the middle of the window: its songs, playing them, and editing the list or the rule.
/// </summary>
public sealed partial class PlaylistViewModel : ObservableObject, IRecipient<ThumbnailsReplacedMessage>, IDisposable
{
    private readonly PlaylistService _playlists;
    private readonly PlaybackService _playback;
    private readonly TrackResolver _resolver;
    private readonly IShell _shell;
    private readonly IThumbnailStore _thumbnails;
    private readonly IMessenger _messenger;
    private readonly ILogger<PlaylistViewModel> _logger;

    // Bumped per load, so a slow load of a playlist the user already left never shows.
    private int _loadVersion;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    [NotifyPropertyChangedFor(nameof(IsAuto))]
    [NotifyPropertyChangedFor(nameof(EmptyHint))]
    [NotifyCanExecuteChangedFor(nameof(DropCommand))]
    [NotifyCanExecuteChangedFor(nameof(RemoveCommand))]
    private Playlist? _playlist;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    private IReadOnlyList<PlaylistRowViewModel> _rows = [];

    [ObservableProperty]
    private string _summary = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMissingFiles))]
    [NotifyPropertyChangedFor(nameof(MissingSummary))]
    private IReadOnlyList<MissingFileRow> _missingFiles = [];

    [ObservableProperty]
    private bool _isShowingMissingFiles;

    [ObservableProperty]
    private bool _isEditingRule;

    public PlaylistViewModel(
        PlaylistService playlists,
        PlaybackService playback,
        TrackResolver resolver,
        IShell shell,
        IThumbnailStore thumbnails,
        IMessenger messenger,
        ILogger<PlaylistViewModel> logger)
    {
        _playlists = playlists;
        _playback = playback;
        _resolver = resolver;
        _shell = shell;
        _thumbnails = thumbnails;
        _messenger = messenger;
        _logger = logger;
        _playlists.ContentsChanged += OnContentsChanged;
        _playback.CurrentTrackChanged += OnCurrentTrackChanged;
        _messenger.Register(this);
    }

    public string Title => Playlist?.Name ?? "";

    public bool IsAuto => Playlist?.IsAuto == true;

    public bool IsEmpty => Rows.Count == 0;

    public string EmptyHint => IsAuto
        ? "No songs match this rule yet."
        : "Drag albums or songs here, or right-click them and pick Add to playlist.";

    public bool HasMissingFiles => MissingFiles.Count > 0;

    public string MissingSummary => string.Create(CultureInfo.CurrentCulture, $"{MissingFiles.Count} not in the library");

    public AutoRuleEditorViewModel RuleEditor { get; } = new();

    /// <summary>Opens a playlist, or shows a renamed or changed one.</summary>
    /// <param name="playlist">The playlist.</param>
    /// <returns>A task that completes once its songs are shown.</returns>
    public Task OpenAsync(Playlist playlist)
    {
        ArgumentNullException.ThrowIfNull(playlist);

        var isSame = Playlist?.Id == playlist.Id;
        Playlist = playlist;
        if (!isSame)
        {
            IsEditingRule = false;
            Rows = [];
            Summary = "";
            ClearMissingFiles();
        }

        if (playlist.Rule is { } rule && !IsEditingRule)
        {
            RuleEditor.Load(rule);
        }

        return isSame ? Task.CompletedTask : LoadAsync();
    }

    /// <summary>
    /// Shows songs that a scan changed, found again or lost. An auto-playlist stays as it is, because filling it
    /// again could reorder it while the user looks at it.
    /// </summary>
    /// <returns>A task that completes once the songs are shown.</returns>
    public Task ReloadAfterScanAsync() => IsAuto ? Task.CompletedTask : LoadAsync();

    /// <summary>Closes the playlist (the library is shown again).</summary>
    public void Close()
    {
        _loadVersion++;
        Playlist = null;
        Rows = [];
        IsEditingRule = false;
        ClearMissingFiles();
    }

    public void Dispose()
    {
        _playlists.ContentsChanged -= OnContentsChanged;
        _playback.CurrentTrackChanged -= OnCurrentTrackChanged;
        _messenger.UnregisterAll(this);
    }

    public void Receive(ThumbnailsReplacedMessage message)
    {
        foreach (var row in Rows)
        {
            row.RefreshCover();
        }
    }

    [RelayCommand]
    private Task PlayAllAsync() => _playback.PlayAllAsync(Rows.Select(row => row.Track).ToList());

    [RelayCommand]
    private Task ShuffleAllAsync()
    {
        var tracks = Rows.Select(row => row.Track).ToArray();
        Random.Shared.Shuffle(tracks);
        return tracks.Length > 0 ? _playback.PlayAsync(tracks, 0) : Task.CompletedTask;
    }

    // The row commands take one row (double-click) or the list's selected rows (menu, keys).
    [RelayCommand]
    private Task PlayRowAsync(object? selection) =>
        Selected(selection) is [var first, ..] ? PlayFromAsync(IndexOf(first)) : Task.CompletedTask;

    [RelayCommand]
    private Task PlayRowsNextAsync(object? selection) => _playback.PlayNextAsync(SelectedTracks(selection));

    [RelayCommand]
    private Task QueueRowsAsync(object? selection) => _playback.EnqueueAsync(SelectedTracks(selection));

    [RelayCommand(CanExecute = nameof(CanEditEntries))]
    private Task RemoveAsync(object? selection) =>
        Playlist is { } playlist && Selected(selection) is { Count: > 0 } rows
            ? _playlists.RemoveAsync(playlist, rows.Select(row => row.Entry).ToList())
            : Task.CompletedTask;

    [RelayCommand]
    private void OpenFolder(object? selection)
    {
        if (Selected(selection) is [var first, ..])
        {
            _shell.ShowInFolder(first.Track.Path);
        }
    }

    [RelayCommand]
    private void ToggleMissingFiles() => IsShowingMissingFiles = !IsShowingMissingFiles;

    [RelayCommand]
    private void ToggleRuleEditor()
    {
        if (Playlist?.Rule is { } rule)
        {
            RuleEditor.Load(rule);
            IsEditingRule = !IsEditingRule;
        }
    }

    [RelayCommand]
    private async Task ApplyRuleAsync()
    {
        if (Playlist is { IsAuto: true } playlist)
        {
            IsEditingRule = false;
            var updated = await _playlists.SetRuleAsync(playlist, RuleEditor.ToRule());

            // The user may have opened another playlist while the rule was stored.
            if (Playlist?.Id == updated.Id)
            {
                Playlist = updated;
            }
        }
    }

    // Rows from this list move; anything else (albums, songs, queue rows) is added where it was dropped.
    [RelayCommand(CanExecute = nameof(CanDrop))]
    private async Task DropAsync(ItemsDrop? drop)
    {
        if (drop is null || Playlist is not { IsAuto: false } playlist)
        {
            return;
        }

        var position = drop.Index < Rows.Count ? Rows[drop.Index].Position : int.MaxValue;
        var moved = drop.Items.OfType<PlaylistRowViewModel>().Where(Rows.Contains).ToList();
        if (moved.Count > 0)
        {
            await _playlists.MoveAsync(playlist, moved.Select(row => row.Entry).ToList(), position);
            return;
        }

        var tracks = await _resolver.ResolveAsync(drop.Items);
        if (tracks.Count > 0)
        {
            await _playlists.AddAsync(playlist, tracks, position);
        }
    }

    private bool CanEditEntries(object? selection) => Playlist is { IsAuto: false };

    private bool CanDrop(ItemsDrop? drop) => Playlist is { IsAuto: false };

    private async Task LoadAsync()
    {
        if (Playlist is not { } playlist)
        {
            return;
        }

        var version = ++_loadVersion;
        var contents = await _playlists.GetContentsAsync(playlist);
        if (version != _loadVersion)
        {
            return;
        }

        Rows = contents.Entries
            .Select((entry, index) => new PlaylistRowViewModel(index + 1, entry, contents.Stats.GetValueOrDefault(entry.Track.Path), _thumbnails))
            .ToList();
        Summary = Describe(contents);
        MissingFiles = contents.MissingPaths.Select(path => new MissingFileRow(path)).ToList();
        IsShowingMissingFiles &= HasMissingFiles;
        MarkPlayingRow();
    }

    private void ClearMissingFiles()
    {
        MissingFiles = [];
        IsShowingMissingFiles = false;
    }

    private static string Describe(PlaylistContents contents)
    {
        var count = contents.Entries.Count;
        var length = TimeSpan.FromTicks(contents.Entries.Sum(entry => entry.Track.Duration.Ticks));
        return string.Create(CultureInfo.CurrentCulture, $"{count} {(count == 1 ? "song" : "songs")} · {TimeFormat.FormatLong(length)}");
    }

    private Task PlayFromAsync(int index)
    {
        var tracks = Rows.Select(row => row.Track).ToList();
        return index >= 0 && index < tracks.Count ? _playback.PlayAsync(tracks, index) : Task.CompletedTask;
    }

    private int IndexOf(PlaylistRowViewModel row)
    {
        for (var i = 0; i < Rows.Count; i++)
        {
            if (Rows[i] == row)
            {
                return i;
            }
        }

        return -1;
    }

    private List<PlaylistRowViewModel> Selected(object? selection) => Selection.InOrder(selection, Rows);

    private List<Track> SelectedTracks(object? selection) => Selected(selection).Select(row => row.Track).ToList();

    // async void: event handler. A failed reload (database busy, disk error) is logged; the old rows stay.
    private async void OnContentsChanged(object? sender, PlaylistChangedEventArgs e)
    {
        if (e.PlaylistId != Playlist?.Id)
        {
            return;
        }

        try
        {
            await LoadAsync();
        }
        catch (Exception ex)
        {
            LogReloadFailed(Title, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not reload the playlist {Name}")]
    private partial void LogReloadFailed(string name, Exception exception);

    private void OnCurrentTrackChanged(object? sender, EventArgs e) => MarkPlayingRow();

    private void MarkPlayingRow()
    {
        var playingPath = _playback.CurrentTrack?.Path;
        foreach (var row in Rows)
        {
            row.IsPlaying = string.Equals(row.Track.Path, playingPath, StringComparison.OrdinalIgnoreCase);
        }
    }
}
