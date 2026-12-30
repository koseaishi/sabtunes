using System.Collections;
using System.Collections.Specialized;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Sabtunes.App.Messages;
using Sabtunes.Core.Application.Settings;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The albums and playlists pinned to the top bar.
/// </summary>
/// <remarks>
/// Commands take what menus and buttons have: one album or playlist, or a list's selected albums.
/// </remarks>
public sealed partial class PinsViewModel : ObservableObject
{
    private readonly AlbumCatalog _catalog;
    private readonly PlaylistsViewModel _playlists;
    private readonly NowPlayingPageViewModel _nowPlaying;
    private readonly UserSettingsService _settings;
    private readonly PinnedAlbumFollower _follower;
    private readonly IMessenger _messenger;
    private readonly ILogger<PinsViewModel> _logger;

    // Album tiles and playlists, in the order they were pinned. An album that is not in the library now, as when its
    // drive is not connected, is left out but stays pinned.
    [ObservableProperty]
    private IReadOnlyList<object> _items = [];

    public PinsViewModel(
        AlbumCatalog catalog,
        PlaylistsViewModel playlists,
        NowPlayingPageViewModel nowPlaying,
        UserSettingsService settings,
        PinnedAlbumFollower follower,
        IMessenger messenger,
        ILogger<PinsViewModel> logger)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(playlists);

        _catalog = catalog;
        _playlists = playlists;
        _nowPlaying = nowPlaying;
        _settings = settings;
        _follower = follower;
        _messenger = messenger;
        _logger = logger;

        // All live as long as the app, so the subscriptions are never removed.
        _catalog.Loaded += OnLibraryLoaded;
        _playlists.Items.CollectionChanged += OnPlaylistsChanged;
    }

    /// <summary>Raised when something was pinned.</summary>
    public event EventHandler? Pinned;

    /// <summary>Looks again at what can be pinned or unpinned; for a menu that is about to open.</summary>
    public void RefreshCommands()
    {
        PinCommand.NotifyCanExecuteChanged();
        UnpinCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanPin))]
    private async Task PinAsync(object? items)
    {
        var added = PinsOf(items);
        await ChangeAsync(pins => pins.Union(added));
        Pinned?.Invoke(this, EventArgs.Empty);
    }

    private bool CanPin(object? items) => PinsOf(items).Except(_settings.Current.Pins).Any();

    [RelayCommand(CanExecute = nameof(CanUnpin))]
    private Task UnpinAsync(object? items)
    {
        var removed = PinsOf(items);
        return ChangeAsync(pins => pins.Except(removed));
    }

    // Among several albums the menu offers to pin the rest first.
    private bool CanUnpin(object? items) => PinsOf(items) is { Count: > 0 } pins && !pins.Except(_settings.Current.Pins).Any();

    [RelayCommand]
    private void Open(object? item)
    {
        if (item is PlaylistItemViewModel playlist)
        {
            _playlists.SelectedItem = playlist;

            // It may have been open already, behind the page.
            _nowPlaying.Close();
        }
        else if (item is AlbumTileViewModel album)
        {
            _messenger.Send(new ShowAlbumMessage(album.Album.Key));
        }
    }

    private async Task ChangeAsync(Func<IEnumerable<Pin>, IEnumerable<Pin>> change)
    {
        await Task.Run(() => _settings.Update(settings => settings with { Pins = change(settings.Pins).ToList() }));
        await FollowAsync();
        Refresh();
    }

    // Albums renamed since stay in the bar. Then all are shown anew, with the covers and names they have now.
    // async void: event handler. Errors are logged; the bar then keeps showing what it did.
    private async void OnLibraryLoaded(object? sender, EventArgs e)
    {
        try
        {
            await FollowAsync();
            Refresh();
        }
        catch (Exception ex)
        {
            LogNotRefreshed(ex);
        }
    }

    // Never fails: the pins themselves are fine without it.
    private async Task FollowAsync()
    {
        var albums = _catalog.All;
        try
        {
            await Task.Run(() => _follower.Follow(albums.Select(tile => tile.Album)));
        }
        catch (Exception ex)
        {
            LogNotFollowed(ex);
        }
    }

    private void Refresh()
    {
        var items = _settings.Current.Pins.Select(Find).OfType<object>().ToList();
        if (!items.SequenceEqual(Items))
        {
            Items = items;
        }

        RefreshCommands();
    }

    private void OnPlaylistsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Refresh();

        // A later playlist can get the id of a deleted one, and would be pinned without anyone asking.
        if (e.Action == NotifyCollectionChangedAction.Remove && CanUnpin(e.OldItems))
        {
            UnpinCommand.Execute(e.OldItems);
        }
    }

    private object? Find(Pin pin) => pin.Kind == PinKind.Album
        ? _catalog.Find(pin.Key)
        : _playlists.Items.FirstOrDefault(playlist => PinOf(playlist) == pin);

    private static List<Pin> PinsOf(object? items) => items switch
    {
        PlaylistItemViewModel or AlbumTileViewModel => [PinOf(items)!],
        IEnumerable several => several.Cast<object>().Select(PinOf).OfType<Pin>().ToList(),
        _ => [],
    };

    private static Pin? PinOf(object item) => item switch
    {
        AlbumTileViewModel album => new Pin(PinKind.Album, album.Album.Key),
        PlaylistItemViewModel playlist => new Pin(PinKind.Playlist, playlist.Playlist.Id.ToString(CultureInfo.InvariantCulture)),
        _ => null,
    };

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not check the pins for renamed albums")]
    private partial void LogNotFollowed(Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not show the pins again after the library was loaded")]
    private partial void LogNotRefreshed(Exception exception);
}
