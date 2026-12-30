using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Sabtunes.App.ViewModels;
using Sabtunes.App.Views;
using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.App;

/// <summary>
/// The open playlist in the main window: selecting, rows that move, and making room for the album panel.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class PlaylistPageTests(WpfApplicationFixture wpf) : IDisposable
{
    private const int SongCount = 8;

    // Room for every panel, so the page is not at its narrowest already.
    private const double WideWindow = 1800;

    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task Press_BesideTheTextOfASelectedRow_KeepsAllSelectedUntilTheRelease() => _library.RunAsync(async (window, viewModel) =>
    {
        await OpenPlaylistAsync(window, viewModel);
        var list = window.PlaylistTrackList;
        var rows = VisualTreeSearch.FindDescendants<ListBoxItem>(list).Take(3).ToList();
        rows.ForEach(row => row.IsSelected = true);
        TestKeyboard.WaitForRelease();

        Raise(rows[1], Mouse.PreviewMouseDownEvent);
        Assert.Equal(3, list.SelectedItems.Count);

        Raise(rows[1], Mouse.PreviewMouseUpEvent);
        Assert.Same(rows[1].DataContext, Assert.Single(list.SelectedItems.Cast<object>()));
    });

    [Fact]
    public Task Press_OutsideTheList_UnselectsTheSong() => _library.RunAsync(async (window, viewModel) =>
    {
        await OpenPlaylistAsync(window, viewModel);
        window.PlaylistTrackList.SelectedIndex = 2;
        TestKeyboard.WaitForRelease();

        Raise(window.PlaylistPageHeader, Mouse.PreviewMouseDownEvent);

        Assert.Empty(window.PlaylistTrackList.SelectedItems);
    });

    [Fact]
    public Task MovedSong_GlidesToItsNewPlace() => _library.RunAsync(async (window, viewModel) =>
    {
        var playlist = await OpenPlaylistAsync(window, viewModel);
        var last = viewModel.Playlists.View.Rows[^1];

        await _library.Playlists.MoveAsync(playlist, [last.Entry], 0);
        await LibraryWindow.WaitUntilAsync(() => viewModel.Playlists.View.Rows[0].Key == last.Key);
        await LibraryWindow.WaitUntilAsync(() => ShiftOf(FirstRow(window)) != 0);

        await LibraryWindow.WaitUntilAsync(() => ShiftOf(FirstRow(window)) == 0);
    });

    [Fact]
    public Task MovedAgainDuringTheGlide_GoesOnFromWhereItIsSeen() => _library.RunAsync(async (window, viewModel) =>
    {
        await OpenPlaylistAsync(window, viewModel);
        var list = window.PlaylistTrackList;
        var rows = viewModel.Playlists.View.Rows;
        RowGlide.SetItems(list, rows.Reverse().ToList());
        await LibraryWindow.WaitUntilAsync(() => ShiftOf(FirstRow(window)) != 0);
        var seen = FirstRow(window)!.TranslatePoint(default, list).Y;

        // Back to the order before: the row that was on its way to the top is the last one again.
        RowGlide.SetItems(list, rows);
        await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Normal);

        var last = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(SongCount - 1);
        Assert.InRange(last.TranslatePoint(default, list).Y, seen - last.ActualHeight, seen + last.ActualHeight);
    });

    [Fact]
    public Task AlbumPanel_OpenedBesideAPlaylist_PushesItAside() => _library.RunAsync(async (window, viewModel) =>
    {
        window.Width = WideWindow;
        await OpenPlaylistAsync(window, viewModel);
        var page = window.PlaylistPage;
        var fullWidth = page.ActualWidth;

        viewModel.PreviewAlbumCommand.Execute(viewModel.Playlists.View.Rows[0].AlbumKey);
        await LibraryWindow.WaitUntilAsync(() => page.Margin.Left < 0);
        await LibraryWindow.WaitUntilAsync(
            () => page.Margin.Left == 0 && page.ActualWidth <= fullWidth - window.AlbumPanel.ActualWidth);

        viewModel.CloseAlbumCommand.Execute(null);
        await LibraryWindow.WaitUntilAsync(() => page.Margin.Left > 0);
        await LibraryWindow.WaitUntilAsync(() => page.Margin.Left == 0 && page.ActualWidth == fullWidth);
    });

    [Fact]
    public Task AlbumPanel_OpenedInTheSmallestWindow_LeavesTheTitlesRoom() => _library.RunAsync(async (window, viewModel) =>
    {
        window.Width = window.MinWidth;
        window.ShowLibraryPanel();
        await OpenPlaylistAsync(window, viewModel);
        var columns = window.PlaylistHeader;
        var albumWidth = columns.AlbumColumn.ActualWidth;
        Assert.True(albumWidth > 0);

        viewModel.PreviewAlbumCommand.Execute(viewModel.Playlists.View.Rows[0]);
        await LibraryWindow.WaitUntilAsync(() => viewModel.AlbumDetails.HasAlbum && window.PlaylistPage.Margin.Left == 0);
        await LibraryWindow.WaitUntilAsync(() => columns.AlbumColumn.ActualWidth == 0);
        Assert.InRange(columns.TitleColumn.ActualWidth, 90, window.PlaylistPage.ActualWidth);
        Assert.False(window.PlaylistPageHeader.Icon.IsVisible);

        viewModel.CloseAlbumCommand.Execute(null);
        await LibraryWindow.WaitUntilAsync(() => columns.AlbumColumn.ActualWidth == albumWidth);
        Assert.True(window.PlaylistPageHeader.Icon.IsVisible);
    });

    [Fact]
    public Task ReplaceButtons_ShowOnlyWhileTheRuleIsEdited_AndGetAnotherSong()
    {
        // A mix holds a song only once, and an artist's songs all have the same title here.
        _library.AlbumsByArtist = Enumerable.Range(0, 2 * SongCount).ToDictionary(number => $"Artist {number:00}", _ => 1);
        return _library.RunAsync(ReplaceSecondSongAsync);
    }

    private async Task ReplaceSecondSongAsync(MainWindow window, MainViewModel viewModel)
    {
        var playlist = await _library.Playlists.CreateAsync("Auto", new AutoPlaylistRule { Order = AutoPlaylistOrder.Mix, Limit = SongCount });
        viewModel.Playlists.SelectedItem = viewModel.Playlists.Items.Single(item => item.Playlist.Id == playlist.Id);
        var view = viewModel.Playlists.View;
        await LibraryWindow.WaitUntilAsync(() => view.Rows.Count == SongCount);
        OffScreen.Flush(window);
        var height = FirstRow(window)!.ActualHeight;
        Assert.Empty(ReplaceButtons(window));

        view.ToggleRuleEditorCommand.Execute(null);
        OffScreen.Flush(window);
        var before = view.Rows;
        var button = ReplaceButtons(window)[1];
        Assert.Equal(height, FirstRow(window)!.ActualHeight);
        button.Command.Execute(button.CommandParameter);
        await LibraryWindow.WaitUntilAsync(() => view.Rows != before);
        OffScreen.Flush(window);
        Assert.NotEqual(before[1].Key, view.Rows[1].Key);
        Assert.Equal(before.Select(row => row.Key).Where((_, index) => index != 1), view.Rows.Select(row => row.Key).Where((_, index) => index != 1));
        Assert.True(view.IsEditingRule);

        view.ToggleRuleEditorCommand.Execute(null);
        OffScreen.Flush(window);
        Assert.Empty(ReplaceButtons(window));
    }

    [Fact]
    public Task QuickReplaces_ThenAnotherRule_ShowOnlySongsOfThatRule() => RunWithMixAsync(async view =>
    {
        var replacing = view.Rows.Take(4).Select(row => view.ReplaceSongCommand.ExecuteAsync(row)).ToList();
        view.RuleEditor.Artist = "Artist 1";
        await view.ApplyRuleCommand.ExecuteAsync(null);
        await Task.WhenAll(replacing);

        await LibraryWindow.WaitUntilAsync(() => view.Rows.All(row => row.Artist.StartsWith("Artist 1", StringComparison.Ordinal)));
    });

    [Fact]
    public Task AnotherRule_ThenAReplaceBeforeItsSongsShow_ShowsOnlySongsOfThatRule() => RunWithMixAsync(async view =>
    {
        view.RuleEditor.Artist = "Artist 1";
        await view.ApplyRuleCommand.ExecuteAsync(null);
        await view.ReplaceSongCommand.ExecuteAsync(view.Rows[0]);

        await LibraryWindow.WaitUntilAsync(() => view.Rows.All(row => row.Artist.StartsWith("Artist 1", StringComparison.Ordinal)));
    });

    [Fact]
    public Task QuickReplaces_ThenLeaving_AreAllRemembered() => RunWithMixAsync(async view =>
    {
        var playlist = view.Playlist!;
        var replacing = view.Rows.Take(3).Select(row => view.ReplaceSongCommand.ExecuteAsync(row)).ToList();
        view.Close();
        await Task.WhenAll(replacing);

        Assert.Equal(3, (await _library.Playlists.GetContentsAsync(playlist)).RemovedCount);
        Assert.Empty(view.Rows);
    });

    // A playlist of songs by "Artist 00" to "Artist 09", with its rule open.
    private Task RunWithMixAsync(Func<PlaylistViewModel, Task> body)
    {
        _library.AlbumsByArtist = Enumerable.Range(0, 2 * SongCount).ToDictionary(number => $"Artist {number:00}", _ => 1);
        return _library.RunAsync(async (_, viewModel) =>
        {
            var rule = new AutoPlaylistRule { Order = AutoPlaylistOrder.Mix, Limit = SongCount, Artist = "Artist 0" };
            var playlist = await _library.Playlists.CreateAsync("Auto", rule);
            viewModel.Playlists.SelectedItem = viewModel.Playlists.Items.Single(item => item.Playlist.Id == playlist.Id);
            var view = viewModel.Playlists.View;
            await LibraryWindow.WaitUntilAsync(() => view.Rows.Count == SongCount);
            view.ToggleRuleEditorCommand.Execute(null);
            await body(view);
        });
    }

    private static List<Button> ReplaceButtons(MainWindow window) =>
        VisualTreeSearch.FindDescendants<Button>(window.PlaylistTrackList).Where(button => button.Name == "ReplaceButton" && button.IsVisible).ToList();

    private async Task<Playlist> OpenPlaylistAsync(MainWindow window, MainViewModel viewModel)
    {
        var tracks = await _library.Get<TrackResolver>().ResolveAsync(viewModel.Albums.Take(SongCount).ToList());
        var playlist = await _library.Playlists.CreateAsync("Mine");
        await _library.Playlists.AddAsync(playlist, tracks);
        viewModel.Playlists.SelectedItem = viewModel.Playlists.Items.Single(item => item.Playlist.Id == playlist.Id);
        await LibraryWindow.WaitUntilAsync(() => viewModel.Playlists.View.Rows.Count == SongCount);
        OffScreen.Flush(window);
        return playlist;
    }

    private static ListBoxItem? FirstRow(MainWindow window) =>
        window.PlaylistTrackList.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem;

    private static double ShiftOf(ListBoxItem? row) => row?.RenderTransform is TranslateTransform shift ? shift.Y : 0;

    // The general events: WPF raises those of the left button from them, on every element on the way.
    private static void Raise(UIElement target, RoutedEvent routedEvent) =>
        target.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = routedEvent });
}
