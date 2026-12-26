using System.Windows;
using System.Windows.Controls;
using Sabtunes.App.Controls;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Tests.App;

/// <summary>
/// The small peak meter on the playing song in the queue.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class PeakBarsTests(WpfApplicationFixture wpf) : IDisposable
{
    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Fact]
    public void Bars_FollowTheMusic_AndNeverVanish() => StaThread.Run(() =>
    {
        var bars = new PeakBars { Height = 16, IsActive = true };
        bars.Measure(new Size(50, 50));
        bars.Arrange(new Rect(0, 0, 50, 50));

        bars.Advance(new StereoLevel(0.5, 0.4), TimeSpan.Zero);
        Assert.InRange(bars.BarHeights.Left, 4, 12);
        Assert.True(bars.BarHeights.Right < bars.BarHeights.Left);

        var before = bars.BarHeights.Left;
        bars.Advance(new StereoLevel(0.8, 0.4), TimeSpan.Zero);
        Assert.True(bars.BarHeights.Left > before);

        bars.Advance(default, TimeSpan.FromSeconds(1));
        Assert.Equal((3, 3), bars.BarHeights);
        return true;
    });

    [Fact]
    public void Bars_Paused_StartTheChangeFromWhereTheyWere() => StaThread.Run(() =>
    {
        var bars = new PeakBars { Height = 16, IsActive = true };
        bars.Advance(new StereoLevel(0.5, 0.4), TimeSpan.Zero);
        var stopped = bars.DrawnLevel;
        Assert.True(stopped.Left > 0);

        bars.IsActive = false;
        bars.Advance(default, TimeSpan.FromSeconds(1));
        Assert.Equal(stopped, bars.DrawnLevel);
        return true;
    });

    [Fact]
    public Task Queue_OnlyThePlayingSongShowsBars_AndTheyFollowPlayback() => _library.RunAsync(async (window, viewModel) =>
    {
        await PlayAsync(window, viewModel, songCount: 3);

        Assert.True(Bars(window, 0).IsVisible);
        Assert.True(Bars(window, 0).IsMeasuring);
        Assert.False(Bars(window, 1).IsVisible);
        Assert.False(Bars(window, 1).IsMeasuring);

        await _library.Get<PlaybackService>().NextAsync();
        OffScreen.Flush(window);
        Assert.False(Bars(window, 0).IsVisible);
        Assert.False(Bars(window, 0).IsMeasuring);
        Assert.True(Bars(window, 1).IsMeasuring);
    });

    [Fact]
    public Task Queue_Paused_BarsTurnIntoATriangle_AndBack() => _library.RunAsync(async (window, viewModel) =>
    {
        await PlayAsync(window, viewModel, songCount: 2);
        var bars = Bars(window, 0);
        Assert.Equal(0, bars.Morph);

        await _library.Get<PlaybackService>().TogglePauseAsync();
        Assert.True(bars.HasAnimatedProperties);
        Assert.True(bars.Morph < 1);
        await LibraryWindow.WaitUntilAsync(() => bars.Morph == 1 && !bars.IsMeasuring);

        await _library.Get<PlaybackService>().TogglePauseAsync();
        Assert.True(bars.IsMeasuring);
        Assert.True(bars.Morph > 0);
        await LibraryWindow.WaitUntilAsync(() => bars.Morph == 0);
    });

    [Fact]
    public Task Queue_PausedAndResumedQuickly_EndsWithTheBars() => _library.RunAsync(async (window, viewModel) =>
    {
        await PlayAsync(window, viewModel, songCount: 2);
        var bars = Bars(window, 0);

        await _library.Get<PlaybackService>().TogglePauseAsync();
        await Task.Delay(60);
        await _library.Get<PlaybackService>().TogglePauseAsync();

        await LibraryWindow.WaitUntilAsync(() => bars.Morph == 0);
        Assert.True(bars.IsMeasuring);
    });

    [Fact]
    public Task Queue_Paused_RowsOutOfSightTakeTheTriangleAtOnce() => _library.RunAsync(async (window, viewModel) =>
    {
        await PlayAsync(window, viewModel, songCount: 2);
        await _library.Get<PlaybackService>().TogglePauseAsync();
        OffScreen.Flush(window);

        // Not in view, so there is nothing to animate.
        Assert.Equal(1, Bars(window, 1).Morph);
    });

    [Fact]
    public Task Queue_CoversLineUp_WhateverTheirNumber() => _library.RunAsync(async (window, viewModel) =>
    {
        await PlayAsync(window, viewModel, songCount: 12);

        var lefts = Enumerable.Range(0, 12)
            .Select(index => Row(window, index))
            .Where(row => row is not null)
            .Select(row => VisualTreeSearch.FindDescendant<Image>(row!)!.TranslatePoint(default, window.QueueList).X)
            .ToList();
        Assert.True(lefts.Count > 2);
        Assert.Single(lefts.Distinct());
    });

    private static ListBoxItem? Row(MainWindow window, int index) =>
        (ListBoxItem?)window.QueueList.ItemContainerGenerator.ContainerFromIndex(index);

    private static PeakBars Bars(MainWindow window, int index) => VisualTreeSearch.FindDescendant<PeakBars>(Row(window, index)!)!;

    private async Task PlayAsync(MainWindow window, Sabtunes.App.ViewModels.MainViewModel viewModel, int songCount)
    {
        var tracks = _library.Get<ILibraryRepository>().GetAllTracks().Take(songCount).ToList();
        await _library.Get<PlaybackService>().PlayAsync(tracks, 0);
        await LibraryWindow.WaitUntilAsync(() => viewModel.Queue.Rows.Count == songCount);
        OffScreen.Flush(window);
    }
}
