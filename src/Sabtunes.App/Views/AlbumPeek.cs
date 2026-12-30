using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Sabtunes.App.Services;
using Sabtunes.App.ViewModels;

namespace Sabtunes.App.Views;

/// <summary>
/// Looking into albums without clicking: while Shift is held, the album panel shows the album under the pointer.
/// Letting go puts the panel back as it was. The selection never changes.
/// </summary>
internal sealed class AlbumPeek
{
    // Opening the panel moves the albums, which puts another one under a pointer that did not move. Only a pointer
    // that travels this far means a different album.
    private const double DeliberateDistance = 48;

    private readonly Window _window;
    private readonly ListBox _grid;
    private readonly AlbumDetailsViewModel _panel;
    private AlbumPart? _before;
    private AlbumTileViewModel? _shown;
    private Point _pointer;
    private Point? _openedAt;
    private Point _lastMove;

    /// <summary>Initializes a new instance of the <see cref="AlbumPeek"/> class.</summary>
    /// <param name="window">The window whose keys count.</param>
    /// <param name="grid">The album grid.</param>
    /// <param name="panel">The album panel.</param>
    public AlbumPeek(Window window, ListBox grid, AlbumDetailsViewModel panel)
    {
        _window = window;
        _grid = grid;
        _panel = panel;
        _panel.PropertyChanged += OnPanelPropertyChanged;
        window.PreviewKeyDown += OnPreviewKeyDown;
        window.PreviewKeyUp += OnPreviewKeyUp;
        window.Deactivated += (_, _) => End();
        window.PreviewMouseMove += OnMouseMove;
        grid.PreviewMouseDown += OnGridMouseDown;
    }

    private bool IsPeeking => _shown is not null;

    /// <summary>Shows the album under the pointer.</summary>
    /// <param name="album">The album.</param>
    /// <param name="pointer">Where the pointer is in the window. Not on the grid, which itself moves when the panel opens.</param>
    internal void PointAt(AlbumTileViewModel album, Point pointer)
    {
        _pointer = pointer;
        if (_openedAt is { } start && (pointer - start).Length < DeliberateDistance)
        {
            return;
        }

        _openedAt = null;
        if (IsSame(album, _shown))
        {
            return;
        }

        if (!IsPeeking)
        {
            _before = _panel.ShownPart;
        }

        _shown = album;
        _panel.OpenCommand.Execute(album);
    }

    /// <summary>Puts the panel back as it was before.</summary>
    internal void End()
    {
        // Something else, such as "Go to album" in the queue, may have opened another album meanwhile.
        if (IsPeeking && IsSame(_panel.ShownAlbum, _shown))
        {
            var before = _before is { } part && FindCurrent(part.Album) is { } album ? part.In(album) : null;
            if (before is null || !before.IsSameAs(_panel.ShownPart))
            {
                _panel.ShowPartCommand.Execute(before);
            }
        }

        Keep();
    }

    /// <summary>Ends the look with the panel as it is now.</summary>
    internal void Keep()
    {
        _before = null;
        _shown = null;
        _openedAt = null;
    }

    // By id: a scan that ends meanwhile replaces every tile.
    private static bool IsSame(AlbumTileViewModel? album, AlbumTileViewModel? other) => album?.AlbumId == other?.AlbumId;

    private static bool IsShift(KeyEventArgs e) => KeyChords.MainKeyOf(e) is Key.LeftShift or Key.RightShift;

    private AlbumTileViewModel? FindCurrent(AlbumTileViewModel album) =>
        _grid.Items.OfType<AlbumTileViewModel>().FirstOrDefault(tile => IsSame(tile, album));

    private AlbumTileViewModel? FindTile(object source) =>
        source is DependencyObject element && ItemsControl.ContainerFromElement(_grid, element) is ListBoxItem { DataContext: AlbumTileViewModel album }
            ? album
            : null;

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        // While typing, Shift is for capitals; moving the pointer over an album still shows it.
        if (IsShift(e) && !e.IsRepeat && e.OriginalSource is not TextBox && Mouse.DirectlyOver is { } source)
        {
            PointAtSource(source, Mouse.GetPosition(_window));
        }
    }

    private void OnPreviewKeyUp(object sender, KeyEventArgs e)
    {
        if (IsShift(e))
        {
            End();
        }
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        // WPF also reports a move when something else slides under a still pointer.
        var pointer = e.GetPosition(_window);
        if (pointer == _lastMove)
        {
            return;
        }

        _lastMove = pointer;
        if (IsPeeking && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            // Shift was let go where this window did not see it, such as in an open menu.
            End();
            return;
        }

        PointAtSource(e.OriginalSource, pointer);
    }

    // A left click on an album keeps the panel open; a right click only opens the menu.
    private void OnGridMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!IsPeeking || e.ChangedButton != MouseButton.Left || FindTile(e.OriginalSource) is not { } album)
        {
            return;
        }

        Keep();
        if (_grid.SelectedItem is null)
        {
            // Shift+click with nothing selected would select everything from the first album to this one.
            _grid.SelectedItem = album;
            e.Handled = true;
        }
    }

    private void PointAtSource(object source, Point pointer)
    {
        // With other keys it is a hotkey, and with a button down a drag.
        var isLooking = Keyboard.Modifiers == ModifierKeys.Shift
            && Mouse.LeftButton == MouseButtonState.Released
            && Mouse.RightButton == MouseButtonState.Released;
        if (isLooking && FindTile(source) is { } album)
        {
            PointAt(album, pointer);
        }
    }

    private void OnPanelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!IsPeeking || e.PropertyName != nameof(AlbumDetailsViewModel.HasAlbum))
        {
            return;
        }

        if (_panel.HasAlbum)
        {
            _openedAt = _pointer;
        }
        else
        {
            // Closed with its button: there is nothing to put back.
            Keep();
        }
    }
}
