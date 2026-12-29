using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The shuffle button of a page that can be played, such as a playlist or the albums of an artist. While that page plays it
/// is the player's own shuffle; otherwise it is kept for the next time the page is played, and what plays now is left alone.
/// </summary>
public partial class PageShuffle : ObservableObject, IDisposable
{
    private readonly PlaybackService _playback;

    // By page: what was picked for those that have not been played since.
    private readonly Dictionary<string, bool> _next = new(StringComparer.Ordinal);

    // The page started last, and what it put into the queue.
    private string? _startedPage;
    private HashSet<QueueItem> _started = [];

    private string? _shownPage;
    private HashSet<string> _shownPaths = [];

    [ObservableProperty]
    private bool _isOn;

    public PageShuffle(PlaybackService playback)
    {
        _playback = playback;
        _playback.QueueChanged += OnQueueChanged;
        Refresh();
    }

    // Songs may be added to the queue or removed from it meanwhile. For a queue from the last session it is not known where
    // it came from: the same songs, in any order, are taken for this page.
    private bool IsShownPlaying => _playback.Queue.Any(_started.Contains)
        ? _shownPage == _startedPage
        : _shownPaths.Count > 0 && _shownPaths.SetEquals(_playback.Queue.Select(item => item.Track.Path));

    /// <summary>Follows another page, or other songs on it.</summary>
    /// <param name="page">What tells the open page from others, or <see langword="null"/> for none.</param>
    /// <param name="tracks">Its songs.</param>
    public void Show(string? page, IEnumerable<Track> tracks)
    {
        _shownPage = page;
        _shownPaths = tracks.Select(track => track.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Refresh();
    }

    /// <summary>Plays a page from the start, or from a random song when shuffled.</summary>
    /// <param name="page">The page.</param>
    /// <param name="tracks">Its songs.</param>
    /// <returns>A task that completes once it plays; at once when there are no songs.</returns>
    public Task PlayAllAsync(string page, IReadOnlyList<Track> tracks) =>
        tracks.Count == 0 ? Task.CompletedTask : StartAsync(page, () => _playback.PlayAllAsync(tracks));

    /// <summary>Plays a page from one of its songs.</summary>
    /// <param name="page">The page.</param>
    /// <param name="tracks">Its songs.</param>
    /// <param name="startIndex">The song to start with.</param>
    /// <returns>A task that completes once it plays.</returns>
    public Task PlayFromAsync(string page, IReadOnlyList<Track> tracks, int startIndex) =>
        StartAsync(page, () => _playback.PlayAsync(tracks, startIndex));

    public void Dispose()
    {
        Dispose(isDisposing: true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Forgets what was picked for pages that are gone.</summary>
    /// <param name="existing">The pages there still are.</param>
    protected void ForgetOthers(IEnumerable<string> existing)
    {
        foreach (var page in _next.Keys.Except(existing).ToList())
        {
            _next.Remove(page);
        }
    }

    protected virtual void Dispose(bool isDisposing)
    {
        if (isDisposing)
        {
            _playback.QueueChanged -= OnQueueChanged;
        }
    }

    // Concurrent: the next file may take a while to open, and the button must not go dead meanwhile.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ToggleAsync()
    {
        if (_shownPage is not { } page)
        {
            return Task.CompletedTask;
        }

        if (IsShownPlaying)
        {
            return SetPlayerAsync(!IsOn);
        }

        _next[page] = !IsOn;
        Refresh();
        return Task.CompletedTask;
    }

    // Both calls take effect before their first wait. Waiting for the first one would open the next file of the old queue for
    // nothing, and anything the user starts meanwhile would be replaced by this.
    private Task StartAsync(string page, Func<Task> play)
    {
        var shuffling = _next.Remove(page, out var isOn) ? SetPlayerAsync(isOn) : Task.CompletedTask;
        var playing = play();
        _startedPage = page;
        _started = _playback.Queue.ToHashSet();
        Refresh();
        return Task.WhenAll(shuffling, playing);
    }

    private Task SetPlayerAsync(bool isOn) => isOn ? _playback.ShuffleAsync() : _playback.UnshuffleAsync();

    private void Refresh() =>
        IsOn = _shownPage is { } page && _next.TryGetValue(page, out var picked) && !IsShownPlaying ? picked : _playback.IsShuffled;

    private void OnQueueChanged(object? sender, EventArgs e) => Refresh();
}
