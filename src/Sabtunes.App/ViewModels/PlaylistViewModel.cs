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

    private readonly PlaylistBannerLoader _bannerLoader;

    // Playlists that were open before, by id.
    private readonly Dictionary<long, RememberedPlaylist> _remembered = [];

    // What the rows show, or null while the playlist is read for the first time.
    private PlaylistContents? _shown;

    // One song is replaced at a time, so that quick clicks each start from what the one before left.
    private readonly SemaphoreSlim _replacing = new(1, 1);

    // Bumped per load, so a slow load of a playlist the user already left never shows.
    private int _loadVersion;

    // The load whose songs are shown. While it is behind, others are on their way.
    private int _shownVersion;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    [NotifyPropertyChangedFor(nameof(IsAuto))]
    [NotifyPropertyChangedFor(nameof(EmptyHint))]
    [NotifyCanExecuteChangedFor(nameof(DropCommand))]
    [NotifyCanExecuteChangedFor(nameof(RemoveCommand))]
    private Playlist? _playlist;

    [ObservableProperty]
    private IReadOnlyList<PlaylistRowViewModel> _rows = [];

    // Known only once the songs were read; before that the list is not empty but unknown.
    [ObservableProperty]
    private bool _isEmpty;

    [ObservableProperty]
    private IReadOnlyList<BannerCover> _bannerCovers = [];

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

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RemovedSummary))]
    [NotifyPropertyChangedFor(nameof(HasRemovedSongs))]
    private int _removedCount;

    public PlaylistViewModel(
        PlaylistService playlists,
        PlaybackService playback,
        TrackResolver resolver,
        IShell shell,
        IThumbnailStore thumbnails,
        IMessenger messenger,
        PlaylistShuffle shuffle,
        PlaylistBannerLoader bannerLoader,
        ILogger<PlaylistViewModel> logger)
    {
        _playlists = playlists;
        _playback = playback;
        _resolver = resolver;
        _shell = shell;
        _thumbnails = thumbnails;
        _messenger = messenger;
        Shuffle = shuffle;
        _bannerLoader = bannerLoader;
        _logger = logger;
        _playlists.ContentsChanged += OnContentsChanged;
        _playlists.PlaylistsChanged += OnPlaylistsChanged;
        _playback.CurrentTrackChanged += OnCurrentTrackChanged;
        _messenger.Register(this);
    }

    public string Title => Playlist?.Name ?? "";

    public bool IsAuto => Playlist?.IsAuto == true;

    public string EmptyHint => Playlist?.Rule is { } rule
        ? rule.Mood == SongMood.Any
            ? "No songs match this rule yet."
            : "No songs match this rule yet. Sabtunes is still finding out what your music sounds like, which takes a while the first time."
        : "Drag albums or songs here, or right-click them and pick Add to playlist.";

    public bool HasMissingFiles => MissingFiles.Count > 0;

    public string MissingSummary => string.Create(CultureInfo.CurrentCulture, $"{MissingFiles.Count} not in the library");

    public bool HasRemovedSongs => RemovedCount > 0;

    public string RemovedSummary =>
        string.Create(CultureInfo.CurrentCulture, $"{RemovedCount:N0} {(RemovedCount == 1 ? "song" : "songs")} taken out");

    public AutoRuleEditorViewModel RuleEditor { get; } = new();

    public PlaylistShuffle Shuffle { get; }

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
            Clear();
            if (_remembered.TryGetValue(playlist.Id, out var before))
            {
                Show(playlist.Id, before.Contents);
                BannerCovers = before.BannerCovers;
            }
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
        IsEditingRule = false;
        Clear();
    }

    public void Dispose()
    {
        _playlists.ContentsChanged -= OnContentsChanged;
        _playlists.PlaylistsChanged -= OnPlaylistsChanged;
        _playback.CurrentTrackChanged -= OnCurrentTrackChanged;
        _messenger.UnregisterAll(this);
        _replacing.Dispose();
    }

    public void Receive(ThumbnailsReplacedMessage message)
    {
        foreach (var row in Rows)
        {
            row.RefreshCover();
        }

        // New references, so the images load again.
        BannerCovers = BannerCovers
            .Select(cover => cover with { Thumbnail = new ThumbnailReference(cover.Thumbnail.Path) })
            .ToList();
    }

    [RelayCommand]
    private Task PlayAllAsync() => Playlist is { } playlist
        ? Shuffle.PlayAllAsync(playlist.Id, Rows.Select(row => row.Track).ToList())
        : Task.CompletedTask;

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

    // Takes a song out of an auto-playlist and gets another one for it.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task ReplaceSongAsync(PlaylistRowViewModel? row)
    {
        if (row is null || Playlist is not { IsAuto: true } playlist)
        {
            return;
        }

        // Stored before waiting for a turn, so it counts even when the user leaves the playlist meanwhile.
        var path = row.Track.Path;
        if (!await _playlists.TakeOutAsync(playlist, path))
        {
            return;
        }

        await _replacing.WaitAsync();
        try
        {
            await FillPlaceAsync(playlist.Id, path);
        }
        finally
        {
            _replacing.Release();
        }

        await LoadBannerAsync(_loadVersion);
    }

    private async Task FillPlaceAsync(long playlistId, string path)
    {
        // Meanwhile another playlist may be open, or the song gone after a second click on it.
        if (Playlist is not { } playlist || playlist.Id != playlistId
            || _shown is not { } shown || shown.Entries.All(entry => entry.Track.Path != path))
        {
            return;
        }

        // The songs shown are about to be replaced, for example after the rule changed: read them again, without this one.
        if (_shownVersion != _loadVersion)
        {
            await LoadAsync();
            return;
        }

        var version = ++_loadVersion;
        ShowLoaded(playlistId, await _playlists.FillPlaceAsync(playlist, shown, path), version);
    }

    [RelayCommand]
    private Task RestoreRemovedAsync() =>
        Playlist is { IsAuto: true } playlist ? _playlists.RestoreRemovedAsync(playlist) : Task.CompletedTask;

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
        ShowLoaded(playlist.Id, await _playlists.GetContentsAsync(playlist), version);
        await LoadBannerAsync(version);
    }

    private void ShowLoaded(long playlistId, PlaylistContents contents, int version)
    {
        if (version == _loadVersion)
        {
            Show(playlistId, contents);
            _shownVersion = version;
            _remembered[playlistId] = new RememberedPlaylist(contents, BannerCovers);
        }
    }

    private async Task LoadBannerAsync(int version)
    {
        if (Playlist is not { } playlist || _shown is not { } contents || version != _shownVersion)
        {
            return;
        }

        var covers = await _bannerLoader.LoadAsync(contents);
        if (version != _loadVersion)
        {
            return;
        }

        // The same covers stay as they are instead of loading again.
        if (!covers.Select(cover => cover.TrackPath).SequenceEqual(BannerCovers.Select(cover => cover.TrackPath)))
        {
            BannerCovers = covers;
        }

        _remembered[playlist.Id] = new RememberedPlaylist(contents, BannerCovers);
    }

    // Unchanged rows stay, and with them the selection.
    private void Show(long playlistId, PlaylistContents contents)
    {
        if (_shown?.HasSameContents(contents) == true)
        {
            return;
        }

        _shown = contents;
        Rows = CreateRows(playlistId, contents);
        IsEmpty = Rows.Count == 0;
        Summary = TimeFormat.DescribeSongs(contents.Entries.Select(entry => entry.Track).ToList());
        RemovedCount = contents.RemovedCount;
        MissingFiles = contents.MissingPaths.Select(path => new MissingFileRow(path)).ToList();
        IsShowingMissingFiles &= HasMissingFiles;
        MarkPlayingRow();
        Shuffle.Show(playlistId, contents.Entries.Select(entry => entry.Track));
    }

    private List<PlaylistRowViewModel> CreateRows(long playlistId, PlaylistContents contents)
    {
        var occurrences = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        return contents.Entries
            .Select((entry, index) =>
            {
                var path = entry.Track.Path;
                var occurrence = occurrences.GetValueOrDefault(path);
                occurrences[path] = occurrence + 1;
                return new PlaylistRowViewModel(index + 1, entry, contents.Stats.GetValueOrDefault(path), _thumbnails)
                {
                    Key = new PlaylistRowKey(playlistId, path, occurrence),
                };
            })
            .ToList();
    }

    private void Clear()
    {
        _shown = null;
        Rows = [];
        IsEmpty = false;
        Summary = "";
        RemovedCount = 0;
        BannerCovers = [];
        MissingFiles = [];
        IsShowingMissingFiles = false;
        Shuffle.Show(Playlist?.Id, []);
    }

    private Task PlayFromAsync(int index)
    {
        var tracks = Rows.Select(row => row.Track).ToList();
        return Playlist is { } playlist && index >= 0 && index < tracks.Count
            ? Shuffle.PlayFromAsync(playlist.Id, tracks, index)
            : Task.CompletedTask;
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

    // A later playlist can get the id of a deleted one.
    private void OnPlaylistsChanged(object? sender, EventArgs e)
    {
        foreach (var id in _remembered.Keys.Except(_playlists.Playlists.Select(playlist => playlist.Id)).ToList())
        {
            _remembered.Remove(id);
        }
    }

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
