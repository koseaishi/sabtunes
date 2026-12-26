using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using Sabtunes.App.Interop;
using Sabtunes.App.Views;

namespace Sabtunes.Tests.App;

/// <summary>The custom window frame, on a real window off screen.</summary>
[Collection(WpfApplicationTests.Name)]
public sealed class ChromeWindowTests(WpfApplicationFixture wpf)
{
    private const int StyleIndex = -16;
    private const double ButtonWidth = 46;
    private const double ButtonHeight = 36;
    private const int MaximizedStyle = 0x01000000;

    // Keep size, position and order, do not activate, and work the frame out again.
    private const uint RefreshFrameOnly = 0x0001 | 0x0002 | 0x0004 | 0x0010 | 0x0020;

    [Fact]
    public Task Maximized_DoesNotDrawOnTheFramePastTheScreenEdge_UntilRestored() => RunAsync((_, handle) =>
    {
        Assert.Equal((0, 0), FrameSize(handle));

        ToggleMaximizedStyle(handle);
        var dpi = NativeMethods.GetDpiForWindow(handle);
        var padded = NativeMethods.GetSystemMetricsForDpi(NativeMethods.SmCxPaddedBorder, dpi);
        var horizontal = NativeMethods.GetSystemMetricsForDpi(NativeMethods.SmCxSizeFrame, dpi) + padded;
        var vertical = NativeMethods.GetSystemMetricsForDpi(NativeMethods.SmCySizeFrame, dpi) + padded;
        Assert.Equal((2 * horizontal, 2 * vertical), FrameSize(handle));

        ToggleMaximizedStyle(handle);
        Assert.Equal((0, 0), FrameSize(handle));
    });

    [Fact]
    public Task Maximized_TitleBarButtonTakesClicksUpToItsEdges() => RunAsync((window, handle) =>
    {
        ToggleMaximizedStyle(handle);
        window.BorderThickness = default;
        OffScreen.Flush(window);
        var button = (FrameworkElement)((Panel)window.Content).Children[0];

        Assert.Equal(NativeMethods.HtClient, HitTest(handle, button, new Point(ButtonWidth - 1, 0)));
        Assert.Equal(NativeMethods.HtClient, HitTest(handle, button, new Point(0, ButtonHeight - 1)));
        Assert.Equal(NativeMethods.HtCaption, HitTest(handle, button, new Point(-2, 0)));
        Assert.Equal(NativeMethods.HtClient, HitTest(handle, button, new Point(-2, window.CaptionHeight + 1)));
    });

    private Task RunAsync(Action<ChromeWindow, IntPtr> test) => wpf.RunAsync(() =>
    {
        var button = new Border
        {
            Width = ButtonWidth,
            Height = ButtonHeight,
            Background = Brushes.Red,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
        };
        WindowChrome.SetIsHitTestVisibleInChrome(button, true);
        var window = new ChromeWindow { Width = 600, Height = 400, Content = new Grid { Children = { button } } };
        OffScreen.Show(window);
        try
        {
            OffScreen.Flush(window);
            test(window, new WindowInteropHelper(window).Handle);
        }
        finally
        {
            window.Close();
        }

        return Task.CompletedTask;
    });

    // Only marks the window as maximized or not: really maximizing would show it on the screen.
    private static void ToggleMaximizedStyle(IntPtr window)
    {
        SetWindowLongPtr(window, StyleIndex, GetWindowLongPtr(window, StyleIndex) ^ MaximizedStyle);
        Assert.True(SetWindowPos(window, IntPtr.Zero, 0, 0, 0, 0, RefreshFrameOnly));
    }

    private static int HitTest(IntPtr window, FrameworkElement element, Point point)
    {
        var onScreen = element.PointToScreen(point);
        var packed = ((int)onScreen.Y << 16) | ((int)onScreen.X & 0xFFFF);
        return (int)SendMessage(window, NativeMethods.WmNcHitTest, IntPtr.Zero, packed);
    }

    // How much of the window is not drawing area, across and down.
    private static (int Horizontal, int Vertical) FrameSize(IntPtr window)
    {
        Assert.True(GetWindowRect(window, out var outer));
        Assert.True(GetClientRect(window, out var inner));
        return (outer.Right - outer.Left - inner.Right, outer.Bottom - outer.Top - inner.Bottom);
    }

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr window, out NativeMethods.PixelRect rect);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetClientRect(IntPtr window, out NativeMethods.PixelRect rect);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
}
