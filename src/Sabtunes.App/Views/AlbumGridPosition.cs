using System.ComponentModel;
using System.Windows.Controls;
using System.Windows.Threading;
using Sabtunes.App.Controls;
using Sabtunes.App.ViewModels;

namespace Sabtunes.App.Views;

/// <summary>
/// Where the album grid is scrolled to: at an album that is selected or gone to, and at the same one while panels
/// beside the grid open and close.
/// </summary>
internal sealed class AlbumGridPosition
{
    // How long the album tiles wait for each other when a panel opens and closes; see GlidingTileListView.
    // Opening pushes the last tiles out of view, closing keeps them all in view. With less waiting it looks as quick.
    private const double OpeningWaitShare = 0.6;
    private const double ClosingWaitShare = 0.3;

    private readonly GlidingTileListView _grid;
    private readonly MainViewModel _viewModel;
    private readonly GridAnchor _anchor;

    // The next albums are those of another page.
    private bool _startsAtTheTop;

    // The album to scroll to visibly, once its panel is open.
    private AlbumTileViewModel? _arrivingAt;

    // The album last kept at its height while a panel moved, and that height.
    private (object Album, double Top)? _keptInPlace;

    /// <summary>Initializes a new instance of the <see cref="AlbumGridPosition"/> class.</summary>
    /// <param name="grid">The album grid.</param>
    /// <param name="viewModel">The window's view model, which lives as long as the grid.</param>
    public AlbumGridPosition(GlidingTileListView grid, MainViewModel viewModel)
    {
        _grid = grid;
        _viewModel = viewModel;
        _anchor = new GridAnchor(grid);

        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        viewModel.Pages.PropertyChanged += (_, e) => _startsAtTheTop |=
            e.PropertyName is nameof(LibraryPagesViewModel.ShownArtist) or nameof(LibraryPagesViewModel.IsOnListenLater);
        viewModel.AlbumDetails.PropertyChanged += OnAlbumDetailsPropertyChanged;
        viewModel.AlbumShown += OnAlbumShown;
        grid.IsVisibleChanged += (_, _) =>
        {
            // Another page was opened before the album's panel was there.
            if (!grid.IsVisible)
            {
                _arrivingAt = null;
            }
        };
    }

    /// <summary>Changes the grid's width. The album looked at stays at its height, though its row changes.</summary>
    /// <param name="change">What changes the width.</param>
    /// <param name="isGettingNarrower">Whether the grid gets less room.</param>
    public void KeepWhile(Action change, bool isGettingNarrower)
    {
        ArgumentNullException.ThrowIfNull(change);

        _grid.HurryNextGlide(isGettingNarrower ? OpeningWaitShare : ClosingWaitShare);
        var album = _grid.IsVisible ? FindAlbumInView() : null;
        var top = album is null ? null : _anchor.FindVisibleTop(album);
        change();
        if (album is null || top is not { } height)
        {
            return;
        }

        // Before the next frame is drawn, and after the panel has updated.
        _grid.Dispatcher.BeginInvoke(DispatcherPriority.Normal, () =>
        {
            _anchor.Hold(album, height);
            _keptInPlace = _anchor.FindVisibleTop(album) is { } kept ? (album, kept) : null;
        });
    }

    // The open album, or the first one in view.
    private object? FindAlbumInView()
    {
        if (_viewModel.AlbumDetails.ShownAlbum is { } shown && _anchor.FindVisibleTop(shown) is not null)
        {
            return shown;
        }

        // The same one as last time while nobody has scrolled. It need not be the first of its row any more, and
        // starting from the new first one would move the grid up a row each time the panel opens and closes.
        if (_keptInPlace is { } last && _anchor.FindVisibleTop(last.Album) is { } top && Math.Abs(top - last.Top) < 1)
        {
            return last.Album;
        }

        var header = VisualTreeSearch.FindDescendant<StickyHeader>(_grid)?.ActualHeight ?? 0;
        return VisualTreeSearch.FindFirstInView(_grid, header)?.DataContext;
    }

    // Brings the selected album fully into view. While the panel is closed this waits for it to open: scrolling now
    // and laying the tiles out again a moment later would move the grid twice.
    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.SelectedAlbum) && _viewModel.SelectedAlbum is { } album
            && _viewModel.AlbumDetails.HasAlbum && !_viewModel.IsSelectingOnly)
        {
            _anchor.Release();
            _grid.Dispatcher.BeginInvoke(() => BringIntoView(album));
        }

        if (e.PropertyName == nameof(MainViewModel.Albums))
        {
            // On its way to an album of the list before.
            _anchor.Release();
            if (_startsAtTheTop)
            {
                _startsAtTheTop = false;
                VisualTreeSearch.FindDescendant<ScrollViewer>(_grid)?.ScrollToTop();
            }
        }
    }

    private void BringIntoView(AlbumTileViewModel album)
    {
        if (_arrivingAt == album || _anchor.FindVisibleTop(album) is null)
        {
            GoTo(album);
        }
        else
        {
            _grid.ScrollIntoView(album);
        }
    }

    // "Go to album" was picked, or a pin or an album's name was clicked. ScrollIntoView cannot reach albums far away in
    // a grouped list. While the panel is closed, its opening scrolls the grid; doing it here too would move it twice.
    private void OnAlbumShown(object? sender, ShownAlbum shown)
    {
        _arrivingAt = shown.IsArriving ? shown.Album : null;
        if (_viewModel.AlbumDetails.HasAlbum)
        {
            _grid.Dispatcher.BeginInvoke(() => GoTo(shown.Album));
        }
    }

    private void GoTo(AlbumTileViewModel album)
    {
        if (_arrivingAt == album)
        {
            _anchor.ArriveAt(album);
        }
        else
        {
            _anchor.TravelTo(album);
        }

        _arrivingAt = null;
    }

    // The album panel opening or closing changes the grid's width, which moves every tile to another row. The
    // panel's album keeps its height on screen, so the eye does not lose it. Behind another page the grid stays put.
    private void OnAlbumDetailsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(AlbumDetailsViewModel.HasAlbum) || !_grid.IsVisible)
        {
            return;
        }

        _grid.HurryNextGlide(_viewModel.AlbumDetails.HasAlbum ? OpeningWaitShare : ClosingWaitShare);

        if (_viewModel.AlbumDetails.ShownAlbum is not { } album)
        {
            return;
        }

        // Closing the panel of an album that was scrolled away leaves the grid where it is.
        var top = _anchor.FindVisibleTop(album);
        if (top is null && !_viewModel.AlbumDetails.HasAlbum)
        {
            return;
        }

        // Normal priority runs before the next frame is drawn, and after the panel's bindings have updated.
        _grid.Dispatcher.BeginInvoke(DispatcherPriority.Normal, () =>
        {
            if (top is { } height && _arrivingAt != album)
            {
                _anchor.Hold(album, height);
            }
            else
            {
                GoTo(album);
            }
        });
    }
}
