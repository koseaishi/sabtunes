using System.Collections.Specialized;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Sabtunes.App.Messages;
using Sabtunes.Core.Application.Playlists;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// Keeps the covers in the playlist list up to date, one playlist at a time in the background.
/// </summary>
/// <remarks>Use it from the UI thread, where the events it listens to are raised.</remarks>
public sealed partial class PlaylistCoverUpdater : IRecipient<ArtworkUpdatedMessage>, IRecipient<LibraryChangedMessage>, IDisposable
{
    private readonly PlaylistsViewModel _list;
    private readonly PlaylistService _playlists;
    private readonly PlaylistCoverService _covers;
    private readonly PlayStatsRecorder _plays;
    private readonly IMessenger _messenger;
    private readonly ILogger<PlaylistCoverUpdater> _logger;

    // By id, so a playlist that changes again while it waits is still drawn once.
    private readonly HashSet<long> _waiting = [];

    public PlaylistCoverUpdater(
        PlaylistsViewModel list,
        PlaylistService playlists,
        PlaylistCoverService covers,
        PlayStatsRecorder plays,
        IMessenger messenger,
        ILogger<PlaylistCoverUpdater> logger)
    {
        _list = list;
        _playlists = playlists;
        _covers = covers;
        _plays = plays;
        _messenger = messenger;
        _logger = logger;
        _list.Items.CollectionChanged += OnItemsChanged;
        _playlists.ContentsChanged += OnContentsChanged;
        _playlists.PlaylistsChanged += OnPlaylistsChanged;
        _plays.PlayRecorded += OnPlayRecorded;
        _messenger.Register<ArtworkUpdatedMessage>(this);
        _messenger.Register<LibraryChangedMessage>(this);
        UpdateAll();
    }

    /// <summary>Gets the running update; completed when every cover is up to date.</summary>
    public Task Updating { get; private set; } = Task.CompletedTask;

    public void Receive(ArtworkUpdatedMessage message) => UpdateAll();

    public void Receive(LibraryChangedMessage message) => UpdateAll();

    public void Dispose()
    {
        _waiting.Clear();
        _list.Items.CollectionChanged -= OnItemsChanged;
        _playlists.ContentsChanged -= OnContentsChanged;
        _playlists.PlaylistsChanged -= OnPlaylistsChanged;
        _plays.PlayRecorded -= OnPlayRecorded;
        _messenger.UnregisterAll(this);
    }

    private void OnContentsChanged(object? sender, PlaylistChangedEventArgs e) => Update([e.PlaylistId]);

    private void OnPlaylistsChanged(object? sender, EventArgs e) =>
        Update(_list.Items.Where(item => item.Playlist.PicturePath != item.DrawnPicture).Select(item => item.Playlist.Id));

    // The most played album comes first, and an auto-playlist may choose its songs by their plays.
    private void OnPlayRecorded(object? sender, EventArgs e) =>
        Update(_list.Items.Select(item => item.Playlist).Where(PlaylistCoverService.FollowsPlays).Select(playlist => playlist.Id));

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action is NotifyCollectionChangedAction.Add or NotifyCollectionChangedAction.Remove)
        {
            var changed = e.NewItems ?? e.OldItems;
            Update(changed?.OfType<PlaylistItemViewModel>().Select(item => item.Playlist.Id) ?? []);
        }
    }

    private void UpdateAll() => Update(_list.Items.Select(item => item.Playlist.Id));

    private void Update(IEnumerable<long> playlistIds)
    {
        _waiting.UnionWith(playlistIds);
        if (Updating.IsCompleted)
        {
            Updating = UpdateWaitingAsync();
        }
    }

    private async Task UpdateWaitingAsync()
    {
        while (_waiting.Count > 0)
        {
            var id = _waiting.First();
            _waiting.Remove(id);
            try
            {
                await UpdateCoverAsync(id);
            }
            catch (Exception ex)
            {
                // Boundary of a background loop: one broken playlist must not stop the others.
                LogUpdateFailed(id, ex);
            }
        }
    }

    private async Task UpdateCoverAsync(long id)
    {
        if (_list.Items.FirstOrDefault(item => item.Playlist.Id == id) is not { } item)
        {
            await _covers.DeleteCoverAsync(id);
            return;
        }

        // Before drawing, so a picture chosen or removed meanwhile is noticed as another change.
        item.DrawnPicture = item.Playlist.PicturePath;

        // A changed cover has another path, so the same path is the same picture.
        var path = await _covers.GetCoverAsync(item.Playlist);
        if (path != item.Cover?.Path)
        {
            item.Cover = path is null ? null : new ThumbnailReference(path);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not update the cover of playlist {PlaylistId}")]
    private partial void LogUpdateFailed(long playlistId, Exception exception);
}
