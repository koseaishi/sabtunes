using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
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

    public ChromeWindow()
    {
        WindowChrome.SetWindowChrome(this, _chrome);
        BorderThickness = new Thickness(1);
        SetResourceReference(BorderBrushProperty, BorderBrushResourceKey);

        CommandBindings.Add(new CommandBinding(SystemCommands.MinimizeWindowCommand, (_, _) => SystemCommands.MinimizeWindow(this)));
        CommandBindings.Add(new CommandBinding(SystemCommands.MaximizeWindowCommand, (_, _) => SystemCommands.MaximizeWindow(this)));
        CommandBindings.Add(new CommandBinding(SystemCommands.RestoreWindowCommand, (_, _) => SystemCommands.RestoreWindow(this)));
        CommandBindings.Add(new CommandBinding(SystemCommands.CloseWindowCommand, (_, _) => SystemCommands.CloseWindow(this)));

        // A window restored maximized from the last session never raises StateChanged, so fit once it exists too.
        StateChanged += (_, _) => FitToScreenWhenMaximized();
        SourceInitialized += (_, _) => FitToScreenWhenMaximized();
        DpiChanged += (_, _) => FitToScreenWhenMaximized();
    }

    /// <summary>Gets or sets the height of the draggable title bar area.</summary>
    public double CaptionHeight
    {
        get => (double)GetValue(CaptionHeightProperty);
        set => SetValue(CaptionHeightProperty, value);
    }

    private static void OnCaptionHeightChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((ChromeWindow)d)._chrome.CaptionHeight = (double)e.NewValue;

    // A maximized window is sized past the screen edges by its (invisible) resize frame. Pad the content
    // by the same amount so nothing is cut off, and drop the 1 px border that would otherwise show.
    private void FitToScreenWhenMaximized()
    {
        if (WindowState == WindowState.Maximized)
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            var padded = NativeMethods.GetSystemMetrics(NativeMethods.SmCxPaddedBorder);
            var horizontal = (NativeMethods.GetSystemMetrics(NativeMethods.SmCxSizeFrame) + padded) / dpi.DpiScaleX;
            var vertical = (NativeMethods.GetSystemMetrics(NativeMethods.SmCySizeFrame) + padded) / dpi.DpiScaleY;
            BorderThickness = new Thickness(horizontal, vertical, horizontal, vertical);
            BorderBrush = Brushes.Transparent;
        }
        else
        {
            BorderThickness = new Thickness(1);
            SetResourceReference(BorderBrushProperty, BorderBrushResourceKey);
        }
    }
}
