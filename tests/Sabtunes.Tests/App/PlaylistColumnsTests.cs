using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Sabtunes.App.ViewModels;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Core.Application.Library;

namespace Sabtunes.Tests.App;

/// <summary>
/// The columns of an open playlist, resized by the lines between their names.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class PlaylistColumnsTests(WpfApplicationFixture wpf) : IDisposable
{
    private const int AlbumTextColumn = 3;

    private static readonly string[] Keys =
        [ThemeKeys.PlaylistAlbumShare, ThemeKeys.PlaylistPlaysWidth, ThemeKeys.PlaylistLengthWidth];

    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Theory]
    [InlineData(3)]
    [InlineData(60)]
    public Task Edge_Dragged_FollowsThePointer_AndNoOtherMoves(int songCount) => RunAsync(songCount, (window, _) =>
    {
        // Room on both sides of every line first.
        Drag(window.PlaylistHeader.PlaysEdge, -90);
        OffScreen.Flush(window);
        Drag(window.PlaylistHeader.LengthEdge, -40);
        OffScreen.Flush(window);

        var edges = Edges(window);
        foreach (var edge in edges)
        {
            foreach (var distance in new[] { -7, -23, 11, 19 })
            {
                var expected = edges.Select(other => Left(other, window) + (other == edge ? distance : 0)).ToList();
                Drag(edge, distance);
                OffScreen.Flush(window);

                Assert.All(edges.Zip(expected), pair => Assert.Equal(pair.Second, Left(pair.First, window), tolerance: 0.6));
                AssertRowsLineUp(window);
            }
        }

        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Edge_DraggedFar_StopsWithoutPushingTheOthers(bool isNarrow) => RunAsync(songCount: 3, (window, _) =>
    {
        if (isNarrow)
        {
            window.Width = window.MinWidth;
            OffScreen.Flush(window);
        }

        var edges = Edges(window);
        foreach (var distance in new[] { 5000, -5000, 5000 })
        {
            foreach (var edge in edges)
            {
                var others = edges.Where(other => other != edge).ToList();
                var before = others.Select(other => Left(other, window)).ToList();
                Drag(edge, distance);
                OffScreen.Flush(window);

                Assert.All(others.Zip(before), pair => Assert.Equal(pair.Second, Left(pair.First, window), tolerance: 0.6));
                Assert.True(window.PlaylistHeader.TitleColumn.ActualWidth > 50);
                Assert.True(window.PlaylistHeader.AlbumColumn.ActualWidth > 30);
            }
        }

        return Task.CompletedTask;
    });

    [Fact]
    public Task Edge_DraggedInManySmallSteps_DoesNotLetTheOthersCreep() => RunAsync(songCount: 3, (window, _) =>
    {
        var edge = window.PlaylistHeader.PlaysEdge;
        var album = Left(window.PlaylistHeader.AlbumEdge, window);
        edge.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
        for (var step = 0; step < 80; step++)
        {
            edge.RaiseEvent(new DragDeltaEventArgs(step < 50 ? -1 : 1, 0) { RoutedEvent = Thumb.DragDeltaEvent });
            OffScreen.Flush(window);
            Assert.Equal(album, Left(window.PlaylistHeader.AlbumEdge, window), tolerance: 0.6);
        }

        return Task.CompletedTask;
    });

    [Fact]
    public Task Edge_MovedTwiceBeforeTheNextLayout_IsNotCountedTwice() => RunAsync(songCount: 3, (window, _) =>
    {
        var edge = window.PlaylistHeader.PlaysEdge;
        var before = Left(edge, window);

        Drag(edge, -20);
        Drag(edge, -30);
        OffScreen.Flush(window);

        Assert.Equal(before - 30, Left(edge, window), tolerance: 1);
        return Task.CompletedTask;
    });

    private static Thumb[] Edges(MainWindow window) =>
        [window.PlaylistHeader.AlbumEdge, window.PlaylistHeader.PlaysEdge, window.PlaylistHeader.LengthEdge];

    private static void Drag(Thumb edge, double distance)
    {
        edge.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
        edge.RaiseEvent(new DragDeltaEventArgs(distance, 0) { RoutedEvent = Thumb.DragDeltaEvent });
        edge.RaiseEvent(new DragCompletedEventArgs(distance, 0, canceled: false) { RoutedEvent = Thumb.DragCompletedEvent });
    }

    private static double Left(UIElement element, MainWindow window) => element.TranslatePoint(default, window).X;

    private static void AssertRowsLineUp(MainWindow window)
    {
        var row = (ListBoxItem)window.PlaylistTrackList.ItemContainerGenerator.ContainerFromIndex(0);
        var album = VisualTreeSearch.FindDescendants<TextBlock>(row).Single(text => Grid.GetColumn(text) == AlbumTextColumn);
        var name = VisualTreeSearch.FindDescendants<TextBlock>(window.PlaylistHeader).Single(text => text.Text == "Album");
        Assert.Equal(Left(name, window), Left(album, window), tolerance: 1);
    }

    private Task RunAsync(int songCount, Func<MainWindow, MainViewModel, Task> test) => _library.RunAsync(async (window, viewModel) =>
    {
        var tracks = _library.Get<ILibraryRepository>().GetAllTracks().Take(songCount).ToList();
        var playlist = await _library.Playlists.CreateAsync();
        await _library.Playlists.AddAsync(playlist, tracks);
        viewModel.Playlists.SelectedItem = viewModel.Playlists.Items[0];
        await LibraryWindow.WaitUntilAsync(() => viewModel.Playlists.View.Rows.Count == songCount);
        OffScreen.Flush(window);
        try
        {
            AssertRowsLineUp(window);
            await test(window, viewModel);
        }
        finally
        {
            // The theme is shared with the other tests.
            foreach (var key in Keys)
            {
                wpf.Themes.Reset(key);
            }
        }
    });
}
