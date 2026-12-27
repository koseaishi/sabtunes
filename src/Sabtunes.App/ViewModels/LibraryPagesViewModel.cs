using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// What the library shows while no playlist is open: all albums, all artists or the albums of one artist, and in
/// which order.
/// </summary>
public sealed partial class LibraryPagesViewModel : ObservableObject
{
    private readonly AlbumCatalog _catalog;
    private readonly PlaylistsViewModel _playlists;
    private readonly ThemeService _themes;

    // What was last looked for. Kept while the artists are not shown, to find them when they are.
    private AlbumFilter _filter = new("", "", AlbumSortOption.All[0].Order, ShowGroups: true);

    // Stays while a playlist is open in front of the page.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsArtistsShown))]
    [NotifyPropertyChangedFor(nameof(IsAlbumsShown))]
    [NotifyPropertyChangedFor(nameof(IsAllAlbumsShown))]
    [NotifyPropertyChangedFor(nameof(IsArtistsTabLit))]
    private bool _isOnArtists;

    // Whose albums the grid shows, or empty for everyone's.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAllAlbumsShown))]
    [NotifyPropertyChangedFor(nameof(IsArtistsTabLit))]
    private string _shownArtist = "";

    [ObservableProperty]
    private AlbumSortOption _selectedSort = AlbumSortOption.All[0];

    [ObservableProperty]
    private IReadOnlyList<ArtistTileViewModel> _artists = [];

    public LibraryPagesViewModel(AlbumCatalog catalog, PlaylistsViewModel playlists, ThemeService themes)
    {
        ArgumentNullException.ThrowIfNull(playlists);
        ArgumentNullException.ThrowIfNull(themes);

        _catalog = catalog;
        _playlists = playlists;
        _themes = themes;
        ShowGroups = themes.Current.GetToggle(ThemeKeys.GridShowGroups);

        // All live as long as the app, so the subscriptions are never removed.
        _themes.ThemeChanged += OnThemeChanged;
        _playlists.PropertyChanged += OnPlaylistsPropertyChanged;
        _playlists.LibraryRequested += (_, _) =>
        {
            IsOnArtists = false;
            ShownArtist = "";
        };
    }

    /// <summary>
    /// Raised when another artist or order is picked, or group headers come or go, so the albums and artists have to be
    /// found again.
    /// </summary>
    public event EventHandler? FilterChanged;

    /// <summary>Gets whether there are group headers. Without them every tile is in one group, so rows stay full.</summary>
    public bool ShowGroups { get; private set; }

    public bool IsArtistsShown => IsOnArtists && _playlists.IsLibraryShown;

    /// <summary>Gets whether the album grid is shown, with everyone's albums or one artist's.</summary>
    public bool IsAlbumsShown => !IsOnArtists && _playlists.IsLibraryShown;

    public bool IsAllAlbumsShown => IsAlbumsShown && ShownArtist.Length == 0;

    /// <summary>Gets whether all artists or the albums of one are shown.</summary>
    public bool IsArtistsTabLit => _playlists.IsLibraryShown && !IsAllAlbumsShown;

    /// <summary>Finds the artists again. While their page is not the one open, they wait until it is.</summary>
    /// <param name="filter">Which albums they have, and the order.</param>
    /// <returns>A task that completes once they are shown.</returns>
    public async Task RefreshArtistsAsync(AlbumFilter filter)
    {
        var isOther = filter.Search != _filter.Search || filter.Order != _filter.Order;
        _filter = filter;
        if (!IsOnArtists && isOther)
        {
            // Or their page would open with the ones from another search.
            Artists = [];
        }

        // The same artists are not shown anew: the grid would lose its place and draw every tile again. Nor are those
        // of a filter that changed meanwhile.
        if (IsOnArtists && await _catalog.FindArtistsAsync(filter) is { } artists
            && filter == _filter && !artists.SequenceEqual(Artists))
        {
            Artists = artists;
        }
    }

    // The albums stay as they are, so their grid keeps its place. Concurrent: the tab must not go dead meanwhile.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ShowArtistsAsync()
    {
        _playlists.SelectedItem = null;
        IsOnArtists = true;
        ShownArtist = "";
        return RefreshArtistsAsync(_filter);
    }

    [RelayCommand]
    private void SwitchSort() => SelectedSort = SelectedSort.Next;

    [RelayCommand]
    private void SwitchSortBack() => SelectedSort = SelectedSort.Previous;

    partial void OnShownArtistChanged(string value) => FilterChanged?.Invoke(this, EventArgs.Empty);

    partial void OnSelectedSortChanged(AlbumSortOption value) => FilterChanged?.Invoke(this, EventArgs.Empty);

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        var showGroups = _themes.Current.GetToggle(ThemeKeys.GridShowGroups);
        if (showGroups != ShowGroups)
        {
            ShowGroups = showGroups;
            FilterChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnPlaylistsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlaylistsViewModel.IsLibraryShown))
        {
            OnPropertyChanged(nameof(IsArtistsShown));
            OnPropertyChanged(nameof(IsAlbumsShown));
            OnPropertyChanged(nameof(IsAllAlbumsShown));
            OnPropertyChanged(nameof(IsArtistsTabLit));
        }
    }
}
