using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Sabtunes.App.ViewModels;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Tests.App;

/// <summary>
/// The albums and artists tabs, and the sort button, in the real main window.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class LibraryPagesTests(WpfApplicationFixture wpf) : IDisposable
{
    private readonly LibraryWindow _library = new(wpf)
    {
        AlbumsByArtist = new() { ["Alpha"] = 2, ["Beta"] = 5, ["Gamma"] = 1 },
    };

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task Tabs_GoToTheArtistsToOneOfThemAndBack() => _library.RunAsync(async (window, viewModel) =>
    {
        AssertLit(window, window.AlbumsTab);

        await ShowArtistsAsync(window, viewModel);
        AssertLit(window, window.ArtistsTab);
        Assert.True(window.ArtistGrid.IsVisible);
        Assert.False(window.AlbumGrid.IsVisible);
        Assert.Equal(["Alpha", "Beta", "Gamma"], viewModel.Pages.Artists.Select(artist => artist.Name));
        Assert.Equal(["2 albums", "5 albums", "1 album"], viewModel.Pages.Artists.Select(artist => artist.AlbumCount));

        Click(window, "Beta");
        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 5);
        OffScreen.Flush(window);
        AssertLit(window, window.ArtistsTab);
        Assert.Equal("Beta", viewModel.Pages.ShownArtist);
        Assert.True(window.AlbumGrid.IsVisible);

        await ShowArtistsAsync(window, viewModel);
        Assert.Equal("", viewModel.Pages.ShownArtist);

        window.AlbumsTab.Command.Execute(null);
        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 8);
        OffScreen.Flush(window);
        AssertLit(window, window.AlbumsTab);
        Assert.True(window.AlbumGrid.IsVisible);
    });

    [Fact]
    public Task GoingToTheArtistsAndBack_LeavesTheAlbumsAsTheyWere() => _library.RunAsync(async (window, viewModel) =>
    {
        var albums = viewModel.Albums;
        var replacements = 0;
        viewModel.PropertyChanged += (_, e) => replacements += e.PropertyName == nameof(MainViewModel.Albums) ? 1 : 0;
        await ShowArtistsAsync(window, viewModel);

        await viewModel.ShowAlbumCommand.ExecuteAsync(albums[^1].Album.Key);
        await Task.Delay(200);
        OffScreen.Flush(window);

        Assert.True(window.AlbumGrid.IsVisible);
        Assert.Same(albums[^1], viewModel.SelectedAlbum);
        Assert.Equal(0, replacements);
    });

    [Fact]
    public Task Artist_Clicked_OpensThePageWithTheirAlbumsAlreadyInIt() => _library.RunAsync(async (window, viewModel) =>
    {
        viewModel.Pages.SwitchSortBackCommand.Execute(null);
        viewModel.SearchText = "bet";
        window.ArtistsTab.Command.Execute(null);
        await LibraryWindow.WaitUntilAsync(() => viewModel.Pages.Artists.Count == 1 && viewModel.Albums.Count == 5);
        viewModel.SearchText = "";
        await LibraryWindow.WaitUntilAsync(() => viewModel.Pages.Artists.Count == 3 && viewModel.Albums.Count == 8);
        OffScreen.Flush(window);
        var counts = new List<int>();
        window.AlbumGrid.IsVisibleChanged += (_, _) => counts.Add(viewModel.Albums.Count);
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.Albums) && window.AlbumGrid.IsVisible)
            {
                counts.Add(viewModel.Albums.Count);
            }
        };

        Click(window, "Beta");
        await LibraryWindow.WaitUntilAsync(() => window.AlbumGrid.IsVisible);
        await Task.Delay(200);

        Assert.Equal([5], counts);

        // Going back brings the artists as they were.
        var artists = viewModel.Pages.Artists;
        await ShowArtistsAsync(window, viewModel);
        Assert.Same(artists, viewModel.Pages.Artists);
    });

    [Fact]
    public Task Artist_Clicked_DoesNotOverrideWhatIsDoneNext() => _library.RunAsync(async (window, viewModel) =>
    {
        viewModel.ShowArtistCommand.Execute("Alpha");
        viewModel.ShowArtistCommand.Execute("Beta");
        Assert.Equal(5, viewModel.Albums.Count);

        viewModel.ShowArtistCommand.Execute("Alpha");
        await ShowArtistsAsync(window, viewModel);
        await Task.Delay(200);

        Assert.True(viewModel.Pages.IsArtistsShown);
        Assert.Equal("", viewModel.Pages.ShownArtist);
        Assert.Equal(8, viewModel.Albums.Count);
    });

    [Fact]
    public Task Playlist_Open_LightsItsTabAndHidesTheArtists() => _library.RunAsync(async (window, viewModel) =>
    {
        await ShowArtistsAsync(window, viewModel);

        await viewModel.Playlists.NewPlaylistCommand.ExecuteAsync(null);
        OffScreen.Flush(window);
        AssertLit(window, window.LibraryButton);
        Assert.False(window.ArtistGrid.IsVisible);

        await viewModel.ShowAlbumCommand.ExecuteAsync(viewModel.Albums[0].Album.Key);
        OffScreen.Flush(window);
        Assert.True(window.AlbumGrid.IsVisible);
    });

    [Fact]
    public Task SortButton_GoesThroughTheOrders() => _library.RunAsync(async (window, viewModel) =>
    {
        await ShowArtistsAsync(window, viewModel);
        Assert.Equal(window.SortButton.ActualHeight, window.SortButton.ActualWidth, 1);

        foreach (var (label, artists) in new[]
        {
            ("Z–A", "Gamma Beta Alpha"),
            ("0–9", "Gamma Alpha Beta"),
            ("9–0", "Beta Alpha Gamma"),
            ("A–Z", "Alpha Beta Gamma"),
        })
        {
            window.SortButton.Command.Execute(null);
            await LibraryWindow.WaitUntilAsync(() => string.Join(' ', viewModel.Pages.Artists.Select(artist => artist.Name)) == artists);
            OffScreen.Flush(window);
            Assert.Equal(label, window.SortButton.Content);
        }
    });

    [Fact]
    public Task CyclingButtons_RightClicked_GoTheOtherWay() => _library.RunAsync((window, viewModel) =>
    {
        RightClick(window.SortButton);
        Assert.Equal("9–0", viewModel.Pages.SelectedSort.Label);
        RightClick(window.SortButton);
        Assert.Equal("0–9", viewModel.Pages.SelectedSort.Label);

        foreach (var expected in new[] { RepeatMode.One, RepeatMode.All, RepeatMode.Off })
        {
            RightClick(ButtonOf(window, viewModel.Player.CycleRepeatCommand));
            Assert.Equal(expected, viewModel.Player.Repeat);
        }

        return Task.CompletedTask;
    });

    [Fact]
    public Task SortButton_RightClickedQuickly_CountsEveryClick() => _library.RunAsync((window, viewModel) =>
    {
        for (var clickCount = 1; clickCount <= 3; clickCount++)
        {
            RightClick(window.SortButton, clickCount);
        }

        Assert.Equal("Z–A", viewModel.Pages.SelectedSort.Label);
        return Task.CompletedTask;
    });

    [Fact]
    public Task ButtonsWithTwoStates_RightClicked_SwitchToo() => _library.RunAsync((window, viewModel) =>
    {
        var shuffle = ButtonOf(window, viewModel.Player.ToggleShuffleCommand);
        RightClick(shuffle);
        Assert.True(viewModel.Player.IsShuffled);
        RightClick(shuffle);
        Assert.False(viewModel.Player.IsShuffled);

        var isPictureShown = viewModel.Player.Sound.IsPictureShown;
        RightClick(window.SoundPictureButton);
        Assert.Equal(!isPictureShown, viewModel.Player.Sound.IsPictureShown);

        var panel = window.LibraryPanel.Visibility;
        RightClick(window.LibraryButton);
        Assert.NotEqual(panel, window.LibraryPanel.Visibility);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Search_OnTheArtists_StaysThere() => _library.RunAsync(async (window, viewModel) =>
    {
        await ShowArtistsAsync(window, viewModel);

        viewModel.SearchText = "gam";

        await LibraryWindow.WaitUntilAsync(() => viewModel.Pages.Artists.Count == 1);
        Assert.Equal("Gamma", viewModel.Pages.Artists[0].Name);
        Assert.True(viewModel.Pages.IsArtistsShown);
    });

    [Fact]
    public Task KanjiName_IsListedByItsReading()
    {
        _library.AlbumsByArtist = new() { ["雪国"] = 1, ["スピッツ"] = 1, ["Alpha"] = 1 };
        _library.Names.Readings["雪国"] = "ゆきぐに";
        return _library.RunAsync(async (_, viewModel) =>
        {
            await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Any(album => album.GroupName == "や"));
            Assert.DoesNotContain(viewModel.Albums, album => album.GroupName == AlbumGroups.Other);
        });
    }

    private static async Task ShowArtistsAsync(MainWindow window, MainViewModel viewModel)
    {
        window.ArtistsTab.Command.Execute(null);
        await LibraryWindow.WaitUntilAsync(() => viewModel.Pages.Artists.Count == 3);
        OffScreen.Flush(window);
    }

    private static void Click(MainWindow window, string artist)
    {
        TestKeyboard.WaitForRelease();
        var tile = VisualTreeSearch.FindDescendants<ListBoxItem>(window.ArtistGrid.Tiles)
            .Single(item => item.DataContext is ArtistTileViewModel { Name: var name } && name == artist);
        var target = VisualTreeSearch.FindDescendant<Image>(tile)!;
        foreach (var routedEvent in new[] { Mouse.MouseDownEvent, Mouse.MouseUpEvent })
        {
            target.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = routedEvent });
        }
    }

    private static Button ButtonOf(MainWindow window, ICommand command) =>
        VisualTreeSearch.FindDescendants<Button>(window).First(button => button.Command == command);

    private static void RightClick(Button button, int clickCount = 1)
    {
        var press = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Right) { RoutedEvent = Mouse.MouseDownEvent };

        // Windows counts quick clicks; WPF offers no public way to set that.
        typeof(MouseButtonEventArgs).GetProperty(nameof(MouseButtonEventArgs.ClickCount))!.SetValue(press, clickCount);
        button.RaiseEvent(press);
    }

    private static void AssertLit(MainWindow window, Button lit)
    {
        var selected = (Brush)window.FindResource("SelectedBackgroundBrush");
        Assert.All(
            new[] { window.LibraryButton, window.AlbumsTab, window.ArtistsTab },
            tab => Assert.Equal(tab == lit, tab.Background == selected));
    }
}
