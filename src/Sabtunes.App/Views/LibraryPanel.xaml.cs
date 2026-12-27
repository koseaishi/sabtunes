using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Sabtunes.App.ViewModels;

namespace Sabtunes.App.Views;

/// <summary>
/// The panel on the left with the library and the playlists.
/// </summary>
public partial class LibraryPanel : UserControl
{
    /// <summary>Identifies the <see cref="IsGrid"/> property.</summary>
    public static readonly DependencyProperty IsGridProperty = DependencyProperty.Register(
        nameof(IsGrid), typeof(bool), typeof(LibraryPanel), new PropertyMetadata(false, OnIsGridChanged));

    private readonly PlaylistMorph _morph;

    public LibraryPanel()
    {
        InitializeComponent();
        _morph = new PlaylistMorph(PlaylistList, "NameView");
    }

    /// <summary>Gets or sets whether the playlists are shown as large covers instead of a list.</summary>
    public bool IsGrid
    {
        get => (bool)GetValue(IsGridProperty);
        set => SetValue(IsGridProperty, value);
    }

    // Comes before the triggers that are bound to the property, so the old rows are still there.
    private static void OnIsGridChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((LibraryPanel)d)._morph?.Begin();

    /// <summary>Scrolls to the playlist that waits for its name. Its text box only exists while it is near the view.</summary>
    internal void ShowRenaming()
    {
        if (PlaylistList.Items.OfType<PlaylistItemViewModel>().FirstOrDefault(item => item.IsRenaming) is { } renaming)
        {
            PlaylistList.ScrollIntoView(renaming);
        }
    }

    // A playlist just made is at the end of the list.
    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PlaylistList.SelectedItem is { } item)
        {
            PlaylistList.ScrollIntoView(item);
        }
    }

    /// <summary>Gets the playlist a context menu is for.</summary>
    /// <param name="source">Where the menu was asked for.</param>
    /// <returns>The playlist, or <see langword="null"/> beside the playlists.</returns>
    internal PlaylistItemViewModel? FindPlaylist(DependencyObject? source) =>
        source is not null && ItemsControl.ContainerFromElement(PlaylistList, source) is ListBoxItem { DataContext: PlaylistItemViewModel item }
            ? item
            : null;

    // Selecting a playlist opens it, which a right click must not do.
    private void OnPlaylistRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && !IsInRenameBox(source))
        {
            // The row cannot take the keyboard now, but Escape in the list has to cancel a delete.
            PlaylistList.Focus();
            e.Handled = true;
        }
    }

    private void OnPlaylistMenuOpening(object sender, ContextMenuEventArgs e)
    {
        var source = e.OriginalSource as DependencyObject;
        if (source is not null && IsInRenameBox(source))
        {
            return;
        }

        // The menu key asks from the focused row, or from the list itself.
        var playlist = FindPlaylist(source) ?? (e.CursorLeft < 0 ? PlaylistList.SelectedItem as PlaylistItemViewModel : null);
        PlaylistList.ContextMenu!.Tag = playlist;
        e.Handled = playlist is null;
    }

    private static bool IsInRenameBox(DependencyObject source) => VisualTreeSearch.FindAncestor<TextBox>(source) is not null;

    private void OnMoreClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { ContextMenu: { } menu } button)
        {
            menu.DataContext = button.DataContext;
            menu.PlacementTarget = button;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
        }
    }

    // The inline rename box takes the keyboard as soon as it appears, with the old name selected.
    private void OnRenameBoxVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is TextBox { IsVisible: true } box)
        {
            Dispatcher.BeginInvoke(() =>
            {
                box.BringIntoView();
                box.Focus();
                box.SelectAll();
            });
        }
    }

    // Clicking elsewhere keeps the typed name, as in Explorer.
    private void OnRenameBoxLostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is TextBox { DataContext: PlaylistItemViewModel item })
        {
            (DataContext as PlaylistsViewModel)?.CommitRenameCommand.Execute(item);
        }
    }
}
