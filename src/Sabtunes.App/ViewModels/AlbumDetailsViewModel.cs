using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.App.Services;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The album panel: the selected album's cover, summary and tracks, to preview and play from. From a playlist it shows only
/// the tracks the playlist has.
/// </summary>
public sealed partial class AlbumDetailsViewModel : ObservableObject, IDisposable
{
    private readonly PlaybackService _playback;
    private readonly ILibraryRepository _repository;
    private readonly IShell _shell;

    // Bumped per selection, so a slow load for an album the user already moved past is dropped.
    private int _loadVersion;

    private TrackSearchMatch _searchMatch = new(null);
    private string _albumTitle = "";
    private string _albumArtist = "";

    [ObservableProperty]
    private bool _hasAlbum;

    [ObservableProperty]
    private string _title = "";

    // The grid's small cover, already in memory: shown at once while the full cover loads over it.
    [ObservableProperty]
    private ThumbnailReference? _thumbnail;

    [ObservableProperty]
    private string _artist = "";

    [ObservableProperty]
    private string _summary = "";

    [ObservableProperty]
    private string? _coverTrackPath;

    [ObservableProperty]
    private IReadOnlyList<TrackRowViewModel> _tracks = [];

    [ObservableProperty]
    private TrackRowViewModel? _selectedTrack;

    public AlbumDetailsViewModel(PlaybackService playback, ILibraryRepository repository, IShell shell)
    {
        _playback = playback;
        _repository = repository;
        _shell = shell;
        _playback.CurrentTrackChanged += OnCurrentTrackChanged;
    }

    public void Dispose() => _playback.CurrentTrackChanged -= OnCurrentTrackChanged;

    /// <summary>Points out the songs the album grid's search found.</summary>
    /// <param name="search">The search text.</param>
    public void SetSearch(string? search)
    {
        _searchMatch = new TrackSearchMatch(search);
        MarkSearchMatches();
    }

    internal static string Summarize(IReadOnlyList<Track> tracks)
    {
        var parts = new List<string>();
        var year = tracks.Select(track => track.Year).FirstOrDefault(value => value > 0);
        if (year > 0)
        {
            parts.Add(year.ToString(CultureInfo.InvariantCulture));
        }

        parts.Add(Phrase.Count("{0:N0} track", "{0:N0} tracks", tracks.Count));
        parts.Add(TimeFormat.Format(tracks.Aggregate(TimeSpan.Zero, (sum, track) => sum + track.Duration)));

        var formats = tracks
            .Select(track => Path.GetExtension(track.Path).TrimStart('.').ToUpperInvariant())
            .Where(format => format.Length > 0)
            .Distinct(StringComparer.Ordinal);
        parts.Add(string.Join("/", formats));

        return string.Join(" · ", parts.Where(part => part.Length > 0));
    }

    /// <summary>Gets the album shown (or loading), or <see langword="null"/> when the panel is closed.</summary>
    public AlbumTileViewModel? ShownAlbum => ShownPart?.Album;

    /// <summary>Gets which of its songs are shown (or loading), or <see langword="null"/> when the panel is closed.</summary>
    public AlbumPart? ShownPart { get; private set; }

    /// <summary>Shows the open album again after a scan, with its new songs and tags. One that no longer exists (its
    /// tags now name another album) closes the panel.</summary>
    /// <param name="albums">Every album there is now.</param>
    public void Refresh(IReadOnlyList<AlbumTileViewModel> albums)
    {
        if (ShownPart is { } shown)
        {
            var album = albums.FirstOrDefault(album => album.AlbumId == shown.Album.AlbumId);
            ShowPartCommand.Execute(album is null ? null : shown.In(album));
        }
    }

    // Concurrent on purpose: every new selection must start loading; stale results are dropped by version.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ShowAsync(AlbumTileViewModel? album) => ShowPartAsync(album is null ? null : AlbumPart.Whole(album));

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task ShowPartAsync(AlbumPart? part)
    {
        var version = ++_loadVersion;
        if (part is null)
        {
            Close();
            return;
        }

        ShownPart = part;
        var album = part.Album;
        var tracks = await Task.Run(() => _repository.GetAlbumTracks(album.AlbumId).Where(track => part.Has(track.Path)).ToList());
        if (version != _loadVersion)
        {
            return;
        }

        if (tracks.Count == 0 && !part.IsWhole)
        {
            // The playlist's songs are not in this album any more.
            Close();
            return;
        }

        // All text changes together once loaded, so the header never mixes two albums or shifts as it fills in.
        Title = album.Title;
        Thumbnail = album.Thumbnail;
        var showDisc = tracks.Select(track => track.DiscNumber).Distinct().Count() > 1;
        Tracks = tracks.Select((track, index) => new TrackRowViewModel(track, index, showDisc)).ToList();
        Artist = tracks.Count > 0 && tracks[0].AlbumArtist.Length > 0 ? tracks[0].AlbumArtist : album.Artist;
        Summary = tracks.Count > 0 ? Summarize(tracks) : "";
        CoverTrackPath = tracks.Count > 0 ? tracks[0].Path : null;
        _albumTitle = album.Album.Title;
        _albumArtist = album.Album.AlbumArtist;
        MarkPlayingRow();
        MarkSearchMatches();
        HasAlbum = true;
    }

    // A plain click opens the album even when it was already selected (by a box), which changes no selection.
    [RelayCommand]
    private void Open(AlbumTileViewModel? album) => OpenPart(album is null ? null : AlbumPart.Whole(album));

    [RelayCommand]
    private void OpenPart(AlbumPart? part)
    {
        if (part is not null && !part.IsSameAs(ShownPart))
        {
            ShowPartCommand.Execute(part);
        }
    }

    // In this order: the window asks which album is closing to keep it in view.
    private void Close()
    {
        HasAlbum = false;
        ShownPart = null;
        Tracks = [];
    }

    [RelayCommand]
    private Task PlayAlbumAsync() => _playback.PlayAllAsync(AllTracks());

    [RelayCommand]
    private Task QueueAlbumAsync() => _playback.EnqueueAsync(AllTracks());

    [RelayCommand]
    private Task ShuffleAlbumAsync()
    {
        var tracks = AllTracks().ToArray();
        Random.Shared.Shuffle(tracks);
        return tracks.Length > 0 ? _playback.PlayAsync(tracks, 0) : Task.CompletedTask;
    }

    // The track commands take one row (double-click) or the list's selected rows (menu, keys).
    [RelayCommand]
    private Task PlayTrackAsync(object? selection) =>
        Selected(selection) is [var first, ..] ? PlayFromAsync(first.Index) : Task.CompletedTask;

    [RelayCommand]
    private Task PlayTrackNextAsync(object? selection) => _playback.PlayNextAsync(SelectedTracks(selection));

    [RelayCommand]
    private Task QueueTrackAsync(object? selection) => _playback.EnqueueAsync(SelectedTracks(selection));

    [RelayCommand]
    private void OpenFolder(object? selection)
    {
        var row = Selected(selection) is [var first, ..] ? first : Tracks.Count > 0 ? Tracks[0] : null;
        if (row is not null)
        {
            _shell.ShowInFolder(row.Track.Path);
        }
    }

    private List<TrackRowViewModel> Selected(object? selection) => Selection.InOrder(selection, Tracks);

    private List<Track> SelectedTracks(object? selection) => Selected(selection).Select(row => row.Track).ToList();

    private Task PlayFromAsync(int index)
    {
        var tracks = AllTracks();
        return index < tracks.Count ? _playback.PlayAsync(tracks, index) : Task.CompletedTask;
    }

    private List<Track> AllTracks() => Tracks.Select(row => row.Track).ToList();

    private void OnCurrentTrackChanged(object? sender, EventArgs e) => MarkPlayingRow();

    private void MarkSearchMatches()
    {
        foreach (var row in Tracks)
        {
            row.IsSearchMatch = _searchMatch.IsMatch(row.Track, _albumTitle, _albumArtist);
        }
    }

    private void MarkPlayingRow()
    {
        var playingPath = _playback.CurrentTrack?.Path;
        foreach (var row in Tracks)
        {
            row.IsPlaying = string.Equals(row.Track.Path, playingPath, StringComparison.OrdinalIgnoreCase);
        }
    }
}
