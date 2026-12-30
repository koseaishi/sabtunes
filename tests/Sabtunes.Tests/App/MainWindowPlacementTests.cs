using System.Windows;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Settings;
using Sabtunes.Infrastructure;

namespace Sabtunes.Tests.App;

/// <summary>
/// Where the window is, small and whole.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class MainWindowPlacementTests(WpfApplicationFixture wpf) : IDisposable
{
    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task Placement_Compact_IsStillThatOfTheWholeWindow() => _library.RunAsync((_, _) =>
    {
        var window = new Window { Width = 1300, Height = 800, MinWidth = 1160, MinHeight = 560 };
        var saved = new WindowPlacement(40, 30, 1300, 800, IsMaximized: true);
        var placement = new MainWindowPlacement(window, saved, savedSmall: null);

        // As when a file starts the app: small before it was ever shown.
        placement.Shrink();
        Assert.Equal(WindowState.Normal, window.WindowState);
        Assert.Equal(saved, placement.Capture());

        placement.Grow();
        Assert.Equal(WindowState.Maximized, window.WindowState);
        Assert.Equal((1160, 1300), (window.MinWidth, window.Width));
        return Task.CompletedTask;
    });

    [Fact]
    public Task Small_MovedAndWidened_IsThereAgain_AlsoAfterARestart() => _library.RunAsync((window, viewModel) =>
    {
        var page = viewModel.Pages.NowPlaying;
        page.OpenCompact();
        OffScreen.Flush(window);
        (window.Left, window.Top, window.Width) = (70, 50, 400);
        OffScreen.Flush(window);
        var before = Bounds(window);

        page.LeaveCompactCommand.Execute(null);
        OffScreen.Flush(window);
        page.OpenCompact();
        OffScreen.Flush(window);
        Assert.Equal(before, Bounds(window));

        window.Close();
        var saved = _library.Get<UserSettingsService>().Current;
        var next = new Window { MinWidth = 1160, MinHeight = 560 };
        new MainWindowPlacement(next, saved.Window, saved.SmallWindow).Shrink();
        Assert.Equal(before, new Rect(next.Left, next.Top, next.Width, next.Height));
        return Task.CompletedTask;
    });

    [Fact]
    public Task Closing_SettingsCannotBeWritten_StillCloses() => _library.RunAsync((window, viewModel) =>
    {
        viewModel.Pages.NowPlaying.OpenCompact();
        OffScreen.Flush(window);
        using var locked = new FileStream(new StoragePaths(_library.DataRoot).SettingsPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

        var isClosed = false;
        window.Closed += (_, _) => isClosed = true;
        window.Close();

        Assert.True(isClosed);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Shrink_WhereItWasInFrontOfTheTaskbar_GoesBackThere() => wpf.RunAsync(() =>
    {
        var window = new Window { MinWidth = 1160, MinHeight = 560 };
        var small = new WindowPlacement(100, SystemParameters.PrimaryScreenHeight - 96, 400, 96, IsMaximized: false);

        new MainWindowPlacement(window, saved: null, small).Shrink();

        Assert.Equal((small.Left, small.Top), (window.Left, window.Top));
        return Task.CompletedTask;
    });

    // Far away, or with only its uppermost edge left on a screen that is lower now.
    [Theory]
    [InlineData(100000, 0)]
    [InlineData(100, 10)]
    public Task Shrink_WhereItWasIsOutOfReach_ComesBackOntoAScreen(double left, double fromTheBottom) => wpf.RunAsync(() =>
    {
        var window = new Window { MinWidth = 1160, MinHeight = 560 };
        var gone = new WindowPlacement(left, SystemParameters.PrimaryScreenHeight - fromTheBottom, 400, 96, IsMaximized: false);

        new MainWindowPlacement(window, saved: null, gone).Shrink();

        Assert.InRange(window.Left, SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth);
        Assert.True(window.Top + window.Height <= SystemParameters.WorkArea.Bottom);
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(-1300, 0, 1500, 880)]
    [InlineData(0, 0, 1160, 560)]
    [InlineData(0, 0, 1500, 2000)]
    [InlineData(100000, 0, 1500, 880)]
    public Task Shrink_NearAnEdge_IsWhollyOnTheScreen(double left, double top, double width, double height) => wpf.RunAsync(() =>
    {
        var window = new Window { MinWidth = 1160, MinHeight = 560 };
        var placement = new MainWindowPlacement(window, new WindowPlacement(left, top, width, height, IsMaximized: false), savedSmall: null);

        placement.Shrink();

        var screen = new Rect(
            SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        Assert.InRange(window.Left, screen.Left, screen.Right - window.Width);
        Assert.InRange(window.Top, screen.Top, Math.Max(screen.Top, screen.Bottom - window.Height));
        return Task.CompletedTask;
    });

    private static Rect Bounds(Window window) => new(window.Left, window.Top, window.ActualWidth, window.ActualHeight);
}
