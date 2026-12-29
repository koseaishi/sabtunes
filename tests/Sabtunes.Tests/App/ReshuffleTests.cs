using System.Windows.Controls.Primitives;
using Sabtunes.App.ViewModels;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.App;

/// <summary>
/// Getting other songs for a mix, in the real window.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class ReshuffleTests(WpfApplicationFixture wpf) : IDisposable
{
    private const int SongCount = 24;

    private readonly LibraryWindow _library = new(wpf) { AlbumsByArtist = new() { ["Alpha"] = SongCount } };

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task SameRuleApplied_KeepsTheSongs() => RunAsync(async (_, view) =>
    {
        var before = view.Rows;
        await view.ApplyRuleCommand.ExecuteAsync(null);
        await Task.Delay(200);

        Assert.False(view.IsEditingRule);
        Assert.Same(before, view.Rows);
    });

    [Fact]
    public Task Arrow_WarnsFirst_AndThenPicksOtherSongs() => RunAsync(async (window, view) =>
    {
        var before = view.Rows;
        Assert.True(window.ReshuffleButton.IsVisible);
        Assert.False(window.ReshuffleQuestion.IsVisible);

        Press(window.ReshuffleButton);
        OffScreen.Flush(window);
        Assert.True(window.ReshuffleQuestion.IsVisible);
        Assert.Same(before, view.Rows);

        Press(window.ReshuffleButton);
        Assert.False(view.RuleEditor.IsAskingToReshuffle);

        Press(window.ReshuffleButton);
        await view.ReshuffleCommand.ExecuteAsync(null);
        await LibraryWindow.WaitUntilAsync(() => view.Rows != before);
        OffScreen.Flush(window);
        Assert.NotEqual(Paths(before), Paths(view.Rows));
        Assert.False(window.ReshuffleQuestion.IsVisible);
        Assert.True(view.IsEditingRule);
    });

    [Fact]
    public Task Mix_OpenedAgainAndPlayedFromTheList_IsStillTheSame() => RunAsync(async (window, view) =>
    {
        var songs = Paths(view.Rows);
        var playlists = ((MainViewModel)window.DataContext).Playlists;
        var item = playlists.SelectedItem;

        playlists.SelectedItem = null;
        playlists.SelectedItem = item;
        await view.ApplyRuleCommand.ExecuteAsync(null);
        await Task.Delay(200);
        Assert.Equal(songs, Paths(view.Rows));

        await playlists.PlayCommand.ExecuteAsync(item);
        Assert.Equal(songs, _library.Get<PlaybackService>().Queue.Select(queued => queued.Track.Path));
    });

    [Fact]
    public Task Reshuffle_FollowsTheRuleAsItIsInTheEditor() => RunAsync(async (window, view) =>
    {
        view.RuleEditor.Limit = "5";
        await view.ReshuffleCommand.ExecuteAsync(null);
        await LibraryWindow.WaitUntilAsync(() => view.Rows.Count == 5);
        Assert.Equal(5, view.Playlist?.Rule?.Limit);

        // A sorted one would only find the same songs again.
        view.RuleEditor.Order = AutoRuleEditorViewModel.OrderChoices.Single(choice => choice.Value == AutoPlaylistOrder.Artist);
        await view.ApplyRuleCommand.ExecuteAsync(null);
        view.ToggleRuleEditorCommand.Execute(null);
        OffScreen.Flush(window);
        Assert.True(view.IsEditingRule);
        Assert.False(window.ReshuffleButton.IsVisible);
    });

    [Fact]
    public Task OpenMixWithoutSongs_FillsAfterAScanFoundSome() => _library.RunAsync(async (_, viewModel) =>
    {
        var rule = new AutoPlaylistRule { Order = AutoPlaylistOrder.Mix, Artist = "Late" };
        var playlist = await _library.Playlists.CreateAsync("Auto", rule);
        viewModel.Playlists.SelectedItem = viewModel.Playlists.Items.Single(item => item.Playlist.Id == playlist.Id);
        var view = viewModel.Playlists.View;
        await LibraryWindow.WaitUntilAsync(() => view.IsEmpty);

        _library.Get<ILibraryRepository>().UpsertTracks([TestTracks.Create(@"C:\M\late.flac") with { Artist = "Late" }]);
        await view.ReloadAfterScanAsync();

        Assert.Equal("Late", Assert.Single(view.Rows).Artist);
        Assert.False(view.IsEmpty);
    });

    // A shuffled playlist with its rule open.
    private Task RunAsync(Func<MainWindow, PlaylistViewModel, Task> body) => _library.RunAsync(async (window, viewModel) =>
    {
        var playlist = await _library.Playlists.CreateAsync("Auto", new AutoPlaylistRule { Order = AutoPlaylistOrder.Random });
        viewModel.Playlists.SelectedItem = viewModel.Playlists.Items.Single(item => item.Playlist.Id == playlist.Id);
        var view = viewModel.Playlists.View;
        await LibraryWindow.WaitUntilAsync(() => view.Rows.Count == SongCount);
        view.ToggleRuleEditorCommand.Execute(null);
        OffScreen.Flush(window);
        await body(window, view);
    });

    private static void Press(ButtonBase button) => button.Command.Execute(button.CommandParameter);

    private static List<string> Paths(IReadOnlyList<PlaylistRowViewModel> rows) => rows.Select(row => row.Track.Path).ToList();
}
