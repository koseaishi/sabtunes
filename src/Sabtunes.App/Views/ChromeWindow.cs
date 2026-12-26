using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Shell;
using Sabtunes.App.Interop;

namespace Sabtunes.App.Views;

/// <summary>
/// A window that draws its own title bar. <see cref="WindowChrome"/> keeps native dragging, snapping,
/// resizing and the system menu; the caption buttons come from <see cref="CaptionButtons"/>.
/// </summary>
public class ChromeWindow : Window
{
    /// <summary>Identifies the <see cref="CaptionHeight"/> property.</summary>
    public static readonly DependencyProperty CaptionHeightProperty = DependencyProperty.Register(
        nameof(CaptionHeight),
        typeof(double),
        typeof(ChromeWindow),
        new PropertyMetadata(DefaultCaptionHeight, OnCaptionHeightChanged));

    private const double DefaultCaptionHeight = 36;
    private const double ResizeBorder = 6;
    private const string BorderBrushResourceKey = "SeparatorBrush";

    private readonly WindowChrome _chrome = new()
    {
        CaptionHeight = DefaultCaptionHeight,
        ResizeBorderThickness = new Thickness(ResizeBorder),

        // One pixel of glass keeps the DWM shadow and snap animations.
        GlassFrameThickness = new Thickness(0, 0, 0, 1),
        CornerRadius = new CornerRadius(0),
        UseAeroCaptionButtons = false,
    };

    // Whether the frame is left out of the drawing area: while maximized, and while minimized from there.
    private bool _isFrameLeftOut;

    public ChromeWindow()
    {
        WindowChrome.SetWindowChrome(this, _chrome);
        SetResourceReference(BorderBrushProperty, BorderBrushResourceKey);

        CommandBindings.Add(new CommandBinding(SystemCommands.MinimizeWindowCommand, (_, _) => SystemCommands.MinimizeWindow(this)));
        CommandBindings.Add(new CommandBinding(SystemCommands.MaximizeWindowCommand, (_, _) => SystemCommands.MaximizeWindow(this)));
        CommandBindings.Add(new CommandBinding(SystemCommands.RestoreWindowCommand, (_, _) => SystemCommands.RestoreWindow(this)));
        CommandBindings.Add(new CommandBinding(SystemCommands.CloseWindowCommand, (_, _) => SystemCommands.CloseWindow(this)));

        // A window restored maximized from the last session never raises StateChanged, so it is also updated once it exists.
        StateChanged += (_, _) => UpdateBorder();
        SourceInitialized += OnSourceInitialized;
    }

    /// <summary>Gets or sets the height of the draggable title bar area.</summary>
    public double CaptionHeight
    {
        get => (double)GetValue(CaptionHeightProperty);
        set => SetValue(CaptionHeightProperty, value);
    }

    private static void OnCaptionHeightChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((ChromeWindow)d)._chrome.CaptionHeight = (double)e.NewValue;

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        // The hook added last runs first, so this one answers before WindowChrome's own, which was added earlier.
        HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(OnWindowMessage);
        UpdateBorder();
    }

    private IntPtr OnWindowMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        // WPF subtracts the frame from the window's size also when it lays out a minimized window. If the frame changed
        // there, the content would get another size and the album tiles would move when the window comes back.
        if (message == NativeMethods.WmNcCalcSize && !NativeMethods.IsIconic(window))
        {
            _isFrameLeftOut = NativeMethods.IsZoomed(window);
        }

        // At its normal size WindowChrome answers everything.
        if (message is not (NativeMethods.WmNcCalcSize or NativeMethods.WmNcHitTest) || !_isFrameLeftOut)
        {
            return IntPtr.Zero;
        }

        handled = true;
        return message == NativeMethods.WmNcHitTest ? HitTestMaximized(lParam) : LeaveOutFrame(window, wParam, lParam);
    }

    // A maximized window is sized past the screen edges by its resize frame. WindowChrome makes the whole window
    // drawing area, and the part past the edge then covers the top of the taskbar with a black strip. Leaving the
    // frame out of the drawing area, as in ordinary windows, makes the content end exactly where the taskbar starts.
    private static IntPtr LeaveOutFrame(IntPtr window, IntPtr wParam, IntPtr lParam)
    {
        var dpi = NativeMethods.GetDpiForWindow(window);
        var padded = NativeMethods.GetSystemMetricsForDpi(NativeMethods.SmCxPaddedBorder, dpi);
        var horizontal = NativeMethods.GetSystemMetricsForDpi(NativeMethods.SmCxSizeFrame, dpi) + padded;
        var vertical = NativeMethods.GetSystemMetricsForDpi(NativeMethods.SmCySizeFrame, dpi) + padded;

        // Both forms of the message start with the window's rectangle, to be replaced by the drawing area.
        var area = Marshal.PtrToStructure<NativeMethods.PixelRect>(lParam);
        area.Left += horizontal;
        area.Top += vertical;
        area.Right -= horizontal;
        area.Bottom -= vertical;
        Marshal.StructureToPtr(area, lParam, fDeleteOld: false);

        return wParam == IntPtr.Zero ? IntPtr.Zero : NativeMethods.WvrRedraw;
    }

    // WindowChrome measures from the window's corner, which is no longer where the content starts: its answers would be
    // off by the frame, and the close button would miss clicks in the corner of the screen.
    private IntPtr HitTestMaximized(IntPtr lParam)
    {
        // Two signed 16-bit numbers: they are negative on a monitor left of or above the main one.
        var packed = lParam.ToInt64();
        var point = PointFromScreen(new Point(unchecked((short)packed), unchecked((short)(packed >> 16))));

        var isOnControl = InputHitTest(point) is { } element && WindowChrome.GetIsHitTestVisibleInChrome(element);
        return isOnControl || point.Y >= CaptionHeight ? NativeMethods.HtClient : NativeMethods.HtCaption;
    }

    // The 1 px outline separates the window from what is behind it; a maximized one has nothing beside it. Minimizing
    // leaves it alone, so the content is not laid out at another size in the meantime.
    private void UpdateBorder()
    {
        if (WindowState != WindowState.Minimized)
        {
            BorderThickness = new Thickness(WindowState == WindowState.Maximized ? 0 : 1);
        }
    }
}
