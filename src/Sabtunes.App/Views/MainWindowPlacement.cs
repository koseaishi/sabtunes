using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Sabtunes.App.Interop;
using Sabtunes.Core.Application.Settings;

namespace Sabtunes.App.Views;

/// <summary>
/// Where the main window is: puts it where it was last time, and makes it small and whole again.
/// </summary>
internal sealed class MainWindowPlacement
{
    // At least this much of the title bar must be on a screen for a saved position to be used.
    private const double MinimumVisibleTitleBar = 120;

    private const double SmallestCompactWidth = 260;

    // A small cover with the song, the band and the seek bar beside it. It can only be made wider.
    private static readonly Size CompactSize = new(320, 96);

    private readonly Window _window;
    private readonly Size _smallestSize;

    // What to use until the window is on screen, and what the small window goes back to.
    private WindowPlacement _whole;

    // Where the user last had the small window, or null when it never was small.
    private WindowPlacement? _small;
    private bool _isCompact;

    public MainWindowPlacement(Window window, WindowPlacement? saved, WindowPlacement? savedSmall)
    {
        _window = window;
        _small = savedSmall;
        _smallestSize = new Size(window.MinWidth, window.MinHeight);
        _whole = saved is null || !IsOnScreen(saved) ? CreateCentred(saved) : saved;
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.StateChanged += OnStateChanged;
        PutWhole();
    }

    /// <summary>Gets where the whole window is, also while it is small.</summary>
    /// <returns>The placement.</returns>
    public WindowPlacement Capture() => _isCompact || !_window.IsLoaded ? _whole : Read();

    /// <summary>Gets where the small window is, or was when the window is whole.</summary>
    /// <returns>The placement, or null when the window never was small.</returns>
    public WindowPlacement? CaptureSmall() => _isCompact && _window.IsLoaded ? Read() : _small;

    /// <summary>Makes the window small, where it last was small. The first time in the middle of where it is seen.</summary>
    public void Shrink()
    {
        // Before the size changes: a maximized window fills its screen, and is not where it would be at its normal size.
        var desk = FindWorkArea();
        var isMaximized = _window.WindowState == WindowState.Maximized;
        _whole = Capture();
        _isCompact = true;
        _window.WindowState = WindowState.Normal;
        _window.MinWidth = SmallestCompactWidth;
        _window.MinHeight = CompactSize.Height;
        _window.MaxHeight = CompactSize.Height;
        _window.Height = CompactSize.Height;
        if (_small is not null && IsInReach(_small))
        {
            _window.Width = Math.Max(SmallestCompactWidth, _small.Width);
            _window.Left = _small.Left;
            _window.Top = _small.Top;
            return;
        }

        _window.Width = CompactSize.Width;
        var shown = new Rect(_whole.Left, _whole.Top, _whole.Width, _whole.Height);
        var place = desk is { } area ? PlaceIn(area, isMaximized ? area : Rect.Intersect(area, shown)) : MiddleOf(shown);
        _window.Left = place.X;
        _window.Top = place.Y;
    }

    /// <summary>Puts the whole window back where it was.</summary>
    public void Grow()
    {
        _small = CaptureSmall();
        _isCompact = false;
        _window.WindowState = WindowState.Normal;
        PutWhole();
    }

    private WindowPlacement Read()
    {
        var isNormal = _window.WindowState == WindowState.Normal;
        var bounds = isNormal ? new Rect(_window.Left, _window.Top, _window.ActualWidth, _window.ActualHeight) : _window.RestoreBounds;
        return new WindowPlacement(bounds.Left, bounds.Top, bounds.Width, bounds.Height, _window.WindowState == WindowState.Maximized);
    }

    // Dragged to the top of the screen, Windows would make the small window a strip across it that cannot be dragged away again.
    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (_isCompact && _window.WindowState == WindowState.Maximized)
        {
            _window.WindowState = WindowState.Normal;
        }
    }

    private static Point MiddleOf(Rect bounds) => new(
        bounds.Left + ((bounds.Width - CompactSize.Width) / 2), bounds.Top + ((bounds.Height - CompactSize.Height) / 2));

    // Whole on the screen, and with its title bar in reach where the screen is too low for it.
    private static Point PlaceIn(Rect desk, Rect around)
    {
        var middle = MiddleOf(around.IsEmpty ? desk : around);
        return new Point(
            Math.Max(desk.Left, Math.Min(middle.X, desk.Right - CompactSize.Width)),
            Math.Max(desk.Top, Math.Min(middle.Y, desk.Bottom - CompactSize.Height)));
    }

    private static bool IsOnScreen(WindowPlacement placement)
    {
        var screen = new Rect(
            SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth,
            SystemParameters.VirtualScreenHeight);
        var titleBar = new Rect(placement.Left, placement.Top, placement.Width, MinimumVisibleTitleBar);
        titleBar.Intersect(screen);

        // A monitor that was unplugged leaves the saved position off screen.
        return !titleBar.IsEmpty && titleBar.Width >= MinimumVisibleTitleBar;
    }

    // What the taskbar leaves free of the window's screen, or null when it is on none.
    private Rect? FindWorkArea()
    {
        var handle = new WindowInteropHelper(_window).Handle;
        if (handle == IntPtr.Zero)
        {
            // Not shown yet, so Windows does not know its screen. The main one, or anywhere on the others.
            var middle = new Point(_whole.Left + (_whole.Width / 2), _whole.Top + (_whole.Height / 2));
            return SystemParameters.WorkArea.Contains(middle)
                ? SystemParameters.WorkArea
                : new Rect(
                    SystemParameters.VirtualScreenLeft,
                    SystemParameters.VirtualScreenTop,
                    SystemParameters.VirtualScreenWidth,
                    SystemParameters.VirtualScreenHeight);
        }

        return ReadScreen(NativeMethods.MonitorFromWindow(handle, NativeMethods.MonitorOrNone)) is { } screen ? FromPixels(screen.WorkArea) : null;
    }

    // Whether enough of the small window can be seen to drag it. It has no title bar, and often sits in a corner,
    // or pinned in front of the taskbar.
    private bool IsInReach(WindowPlacement small)
    {
        var scale = VisualTreeHelper.GetDpi(_window);
        var pixels = new NativeMethods.PixelRect
        {
            Left = (int)(small.Left * scale.DpiScaleX),
            Top = (int)(small.Top * scale.DpiScaleY),
            Right = (int)((small.Left + small.Width) * scale.DpiScaleX),
            Bottom = (int)((small.Top + small.Height) * scale.DpiScaleY),
        };
        if (ReadScreen(NativeMethods.MonitorFromRect(ref pixels, NativeMethods.MonitorOrNone)) is not { } screen)
        {
            return false;
        }

        var visible = Rect.Intersect(FromPixels(screen.Screen), new Rect(small.Left, small.Top, small.Width, small.Height));
        return !visible.IsEmpty && visible.Width >= MinimumVisibleTitleBar && visible.Height >= CompactSize.Height / 2;
    }

    // Null when there is no such screen.
    private static NativeMethods.MonitorInfo? ReadScreen(IntPtr monitor)
    {
        var info = new NativeMethods.MonitorInfo { Size = Marshal.SizeOf<NativeMethods.MonitorInfo>() };
        return NativeMethods.GetMonitorInfo(monitor, ref info) ? info : null;
    }

    private Rect FromPixels(NativeMethods.PixelRect area)
    {
        var scale = VisualTreeHelper.GetDpi(_window);
        return new Rect(
            new Point(area.Left / scale.DpiScaleX, area.Top / scale.DpiScaleY),
            new Point(area.Right / scale.DpiScaleX, area.Bottom / scale.DpiScaleY));
    }

    private WindowPlacement CreateCentred(WindowPlacement? saved)
    {
        var width = saved?.Width ?? _window.Width;
        var height = saved?.Height ?? _window.Height;
        var desk = SystemParameters.WorkArea;
        return new WindowPlacement(
            desk.Left + Math.Max(0, (desk.Width - width) / 2),
            desk.Top + Math.Max(0, (desk.Height - height) / 2),
            width,
            height,
            saved?.IsMaximized ?? false);
    }

    private void PutWhole()
    {
        _window.MinWidth = _smallestSize.Width;
        _window.MaxHeight = double.PositiveInfinity;
        _window.MinHeight = _smallestSize.Height;
        _window.Left = _whole.Left;
        _window.Top = _whole.Top;
        _window.Width = Math.Max(_smallestSize.Width, _whole.Width);
        _window.Height = Math.Max(_smallestSize.Height, _whole.Height);
        if (_whole.IsMaximized)
        {
            _window.WindowState = WindowState.Maximized;
        }
    }
}
