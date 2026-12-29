using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace Sabtunes.Tests.App;

/// <summary>The album grid while the real main window is minimized and brought back.</summary>
[Collection(WpfApplicationTests.Name)]
public sealed class MinimizedWindowTests(WpfApplicationFixture wpf) : IDisposable
{
    private const double ScrolledDown = 700;
    private const int CloakAttribute = 13;

    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Theory]
    [InlineData(WindowState.Maximized)]
    [InlineData(WindowState.Normal)]
    public Task MinimizedAndBack_AlbumsStayWhereTheyWere(WindowState state) => _library.RunAsync(async (window, _) =>
    {
        var grid = window.AlbumGrid;
        Cloak(window);
        if (state == WindowState.Maximized)
        {
            QuietWindow.Maximize(window);
        }

        OffScreen.Flush(window);
        Assert.Equal(state, window.WindowState);
        await LibraryWindow.WaitUntilAsync(() => DrawnTiles.LargestShift(grid) == 0);
        var scroller = OffScreen.Descendants<ScrollViewer>(grid).First();
        scroller.ScrollToVerticalOffset(ScrolledDown);
        await LibraryWindow.WaitUntilAsync(() => scroller.VerticalOffset == ScrolledDown);
        OffScreen.Flush(window);

        (Size Size, double Offset, double Shift) Look() => (grid.RenderSize, scroller.VerticalOffset, DrawnTiles.LargestShift(grid));
        var before = Look();
        var seen = new List<(Size Size, double Offset, double Shift)>();
        void OnLayoutUpdated(object? sender, EventArgs e) => seen.Add(Look());
        grid.LayoutUpdated += OnLayoutUpdated;
        try
        {
            QuietWindow.Minimize(window);
            OffScreen.Flush(window);
            Assert.Equal(WindowState.Minimized, window.WindowState);

            // As when the song changes meanwhile: the window is laid out although nobody sees it.
            window.InvalidateMeasure();
            OffScreen.Flush(window);
            QuietWindow.Restore(window);
            OffScreen.Flush(window);
            Assert.Equal(state, window.WindowState);
        }
        finally
        {
            grid.LayoutUpdated -= OnLayoutUpdated;
        }

        Assert.NotEmpty(seen);
        Assert.All(seen, look => Assert.Equal(before, look));

        // The keyboard stays with whoever is at the computer.
        Assert.False(window.IsActive);
    });

    // Maximizing brings the window onto the screen. Cloaked, Windows treats it as open but does not show it.
    private static void Cloak(Window window)
    {
        var isCloaked = 1;
        Assert.Equal(0, DwmSetWindowAttribute(new WindowInteropHelper(window).Handle, CloakAttribute, ref isCloaked, sizeof(int)));
    }

    [DllImport("dwmapi.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
