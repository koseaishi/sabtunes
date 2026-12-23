using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The album panel: the selected album's cover, summary and full track list, to preview and play from.
/// </summary>
public sealed partial class AlbumDetailsViewModel : ObservableObject, IDisposable
{
    private readonly PlaybackService _playback;
    private readonly ILibraryRepository _repository;

    // Bumped per selection, so a slow load for an album the user already moved past is dropped.
    private int _loadVersion;

    [ObservableProperty]
    private bool _hasAlbum;

    [ObservableProperty]
    private string _title = "";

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

    public AlbumDetailsViewModel(PlaybackService playback, ILibraryRepository repository)
    {
        _playback = playback;
        _repository = repository;
        _playback.CurrentTrackChanged += OnCurrentTrackChanged;
    }

    public void Dispose() => _playback.CurrentTrackChanged -= OnCurrentTrackChanged;

    internal static string Summarize(IReadOnlyList<Track> tracks)
    {
        var parts = new List<string>();
        var year = tracks.Select(track => track.Year).FirstOrDefault(value => value > 0);
        if (year > 0)
        {
            parts.Add(year.ToString(CultureInfo.InvariantCulture));
        }

        parts.Add(string.Create(
            CultureInfo.InvariantCulture,
            $"{tracks.Count} {(tracks.Count == 1 ? "track" : "tracks")}"));
        parts.Add(TimeFormat.Format(tracks.Aggregate(TimeSpan.Zero, (sum, track) => sum + track.Duration)));

        var formats = tracks
            .Select(track => Path.GetExtension(track.Path).TrimStart('.').ToUpperInvariant())
            .Where(format => format.Length > 0)
            .Distinct(StringComparer.Ordinal);
        parts.Add(string.Join("/", formats));

        return string.Join(" · ", parts.Where(part => part.Length > 0));
    }

    // Concurrent on purpose: every new selection must start loading; stale results are dropped by version.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task ShowAsync(AlbumTileViewModel? album)
    {
        var version = ++_loadVersion;
        if (album is null)
        {
            HasAlbum = false;
            Tracks = [];
            return;
        }

        var tracks = await Task.Run(() => _repository.GetAlbumTracks(album.AlbumId));
        if (version != _loadVersion)
        {
            return;
        }

        // All text changes together once loaded, so the header never mixes two albums or shifts as it fills in.
        Title = album.Title;
        var showDisc = tracks.Select(track => track.DiscNumber).Distinct().Count() > 1;
        Tracks = tracks.Select((track, index) => new TrackRowViewModel(track, index, showDisc)).ToList();
        Artist = tracks.Count > 0 && tracks[0].AlbumArtist.Length > 0 ? tracks[0].AlbumArtist : album.Artist;
        Summary = tracks.Count > 0 ? Summarize(tracks) : "";
        CoverTrackPath = tracks.Count > 0 ? tracks[0].Path : null;
        MarkPlayingRow();
        HasAlbum = true;
    }

    [RelayCommand]
    private Task PlayAlbumAsync() => PlayFromAsync(0);

    [RelayCommand]
    private Task PlayAlbumNextAsync() => _playback.PlayNextAsync(AllTracks());

    [RelayCommand]
    private Task QueueAlbumAsync() => _playback.EnqueueAsync(AllTracks());

    [RelayCommand]
    private Task PlayTrackAsync(TrackRowViewModel? row) =>
        row is null ? Task.CompletedTask : PlayFromAsync(row.Index);

    [RelayCommand]
    private Task PlayTrackNextAsync(TrackRowViewModel? row) =>
        row is null ? Task.CompletedTask : _playback.PlayNextAsync([row.Track]);

    [RelayCommand]
    private Task QueueTrackAsync(TrackRowViewModel? row) =>
        row is null ? Task.CompletedTask : _playback.EnqueueAsync([row.Track]);

    private Task PlayFromAsync(int index)
    {
        var tracks = AllTracks();
        return index < tracks.Count ? _playback.PlayAsync(tracks, index) : Task.CompletedTask;
    }

    private List<Track> AllTracks() => Tracks.Select(row => row.Track).ToList();

    private void OnCurrentTrackChanged(object? sender, EventArgs e) => MarkPlayingRow();

    private void MarkPlayingRow()
    {
        var playingPath = _playback.CurrentTrack?.Path;
        foreach (var row in Tracks)
        {
            row.IsPlaying = string.Equals(row.Track.Path, playingPath, StringComparison.OrdinalIgnoreCase);
        }
    }
}
