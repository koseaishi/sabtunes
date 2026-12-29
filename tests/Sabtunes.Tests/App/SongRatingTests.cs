using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.App.Theming;
using Sabtunes.App.ViewModels;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Application.Ratings;
using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.App;

/// <summary>
/// Hearts and stars in the main window.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class SongRatingTests(WpfApplicationFixture wpf) : IDisposable
{
    private const int SongCount = 3;

    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task FirstLike_BringsThePlaylistOfLikedSongs_WhichFollowsLikes() => _library.RunAsync(async (_, viewModel) =>
    {
        var songs = await ResolveSongsAsync(viewModel);
        var ratings = viewModel.Tools.Ratings;

        await ratings.For(songs[0].Path).ToggleLikeCommand.ExecuteAsync(null);
        var item = viewModel.Playlists.Items.Single();
        viewModel.Playlists.SelectedItem = item;
        await LibraryWindow.WaitUntilAsync(() => viewModel.Playlists.View.Rows.Count == 1);

        await ratings.For(songs[1].Path).ToggleLikeCommand.ExecuteAsync(null);
        await LibraryWindow.WaitUntilAsync(() => viewModel.Playlists.View.Rows.Count == 2);
        Assert.Single(viewModel.Playlists.Items);

        await ratings.For(songs[0].Path).ToggleLikeCommand.ExecuteAsync(null);
        await LibraryWindow.WaitUntilAsync(() => viewModel.Playlists.View.Rows is [var row] && row.Track.Path == songs[1].Path);
    });

    [Fact]
    public Task Heart_ShowsInTheRowAndInNowPlaying_AndStars() => _library.RunAsync(async (window, viewModel) =>
    {
        window.Resources[PreferenceApplier.StarsVisibilityKey] = Visibility.Visible;
        var songs = await ResolveSongsAsync(viewModel);
        var playlist = await _library.Playlists.CreateAsync("Mine");
        await _library.Playlists.AddAsync(playlist, songs);
        viewModel.Playlists.SelectedItem = viewModel.Playlists.Items.Single();
        await LibraryWindow.WaitUntilAsync(() => viewModel.Playlists.View.Rows.Count == SongCount);
        await _library.Get<PlaybackService>().EnqueueAsync(songs);
        window.NowPlayingRating.Path = songs[0].Path;
        OffScreen.Flush(window);
        var row = (ListBoxItem)window.PlaylistTrackList.ItemContainerGenerator.ContainerFromIndex(0);
        var heart = VisualTreeSearch.FindDescendants<Button>(row).Single(button => button.Name != "ReplaceButton");
        Assert.Equal(0, heart.Opacity);

        await ((IAsyncRelayCommand)heart.Command).ExecuteAsync(null);
        await _library.Get<SongRatingService>().RateAsync([songs[0].Path], 4);
        OffScreen.Flush(window);

        Assert.Equal(1, heart.Opacity);
        Assert.Contains(VisualTreeSearch.FindDescendants<TextBlock>(row), text => text is { Text: "4", IsVisible: true });
        var buttons = VisualTreeSearch.FindDescendants<Button>(window.NowPlayingRating).ToList();
        Assert.Equal(1 + SongRating.MostStars, buttons.Count);
        Assert.Equal(5, buttons.Count(button => button.Foreground == (Brush)window.FindResource("AccentBrush")));
    });

    [Fact]
    public Task AlbumRow_UnfoldedStars_RateTheSong_AndKeepTheRowAsItIs() => _library.RunAsync(async (window, viewModel) =>
    {
        window.Resources[PreferenceApplier.StarsVisibilityKey] = Visibility.Visible;
        viewModel.SelectedAlbum = viewModel.Albums[0];
        await LibraryWindow.WaitUntilAsync(() => window.AlbumTrackList.Items.Count == 1);
        OffScreen.Flush(window);
        var row = (ListBoxItem)window.AlbumTrackList.ItemContainerGenerator.ContainerFromIndex(0);
        var height = row.ActualHeight;
        var picker = OffScreen.Descendants<Border>(row).Single(border => border.Name == "StarPicker");
        Assert.False(picker.IsVisible);

        picker.Visibility = Visibility.Visible;
        OffScreen.Flush(window);
        var stars = VisualTreeSearch.FindDescendants<Button>(picker).ToList();
        Assert.All(stars, star => Assert.Contains(star, FindAncestors(window.InputHitTest(star.TranslatePoint(new Point(12, 15), window)))));
        await ((IAsyncRelayCommand)stars[3].Command).ExecuteAsync(stars[3].CommandParameter);
        OffScreen.Flush(window);

        Assert.Equal(SongRating.MostStars, stars.Count);
        Assert.Equal(height, row.ActualHeight);
        Assert.Equal(4, viewModel.Tools.Ratings.For(((TrackRowViewModel)row.DataContext).Track.Path).Rating.Stars);
        Assert.Contains(VisualTreeSearch.FindDescendants<TextBlock>(row), text => text is { Text: "4", IsVisible: true });
    });

    [Fact]
    public Task NarrowTitle_GetsTheRoomOfTheHeart() => wpf.RunAsync(() =>
    {
        var mark = new RatedSong { LeastRoom = 150, Content = "4", HorizontalAlignment = HorizontalAlignment.Left };

        mark.Measure(new Size(149, 40));
        Assert.Equal(0, mark.DesiredSize.Width);

        mark.Measure(new Size(150, 40));
        Assert.True(mark.DesiredSize.Width > 0);
        return Task.CompletedTask;
    });

    [Fact]
    public Task SameStarAgain_RemovesTheRating() => _library.RunAsync(async (_, viewModel) =>
    {
        var song = viewModel.Tools.Ratings.For((await ResolveSongsAsync(viewModel))[0].Path);

        await song.RateCommand.ExecuteAsync(3);
        Assert.Equal(3, song.Rating.Stars);
        await song.RateCommand.ExecuteAsync(3);

        Assert.False(song.HasStars);
    });

    [Fact]
    public Task Menu_LikesTheSelectedSongs_AndUnlikesThemWhenAllAre() => _library.RunAsync(async (_, viewModel) =>
    {
        var songs = await ResolveSongsAsync(viewModel);
        var ratings = viewModel.Tools.Ratings;
        var rows = songs.Select(object (song, index) => new TrackRowViewModel(song, index, showDisc: false)).ToList();
        await ratings.For(songs[0].Path).ToggleLikeCommand.ExecuteAsync(null);

        await ratings.ToggleLikesCommand.ExecuteAsync(rows);
        Assert.All(songs, song => Assert.True(ratings.For(song.Path).IsLiked));

        await ratings.ToggleLikesCommand.ExecuteAsync(rows);
        await ratings.RateCommand.ExecuteAsync(new SongRatingPick(rows, 2));
        Assert.All(songs, song => Assert.Equal(new SongRating(null, 2), ratings.For(song.Path).Rating));
    });

    [Fact]
    public Task ReadyMadePlaylists_AllOpen() => _library.RunAsync(async (_, viewModel) =>
    {
        foreach (var preset in AutoPlaylistPreset.All)
        {
            await viewModel.Playlists.NewFromPresetCommand.ExecuteAsync(preset);
            Assert.Equal(preset.Name, viewModel.Playlists.View.Title);
            viewModel.Playlists.View.ToggleRuleEditorCommand.Execute(null);
            Assert.Equal(preset.Rule, viewModel.Playlists.View.RuleEditor.ToRule());
        }
    });

    private static IEnumerable<DependencyObject> FindAncestors(IInputElement? element)
    {
        for (var current = element as DependencyObject; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            yield return current;
        }
    }

    private async Task<IReadOnlyList<Track>> ResolveSongsAsync(MainViewModel viewModel) =>
        await _library.Get<TrackResolver>().ResolveAsync(viewModel.Albums.Take(SongCount).ToList());
}
