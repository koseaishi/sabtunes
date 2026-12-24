using System.Diagnostics;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.App.Controls;

/// <summary>
/// A volume control that is also a peak meter: two bars, left above right, whose full length is the volume and which
/// fill up as loud as the music is. Drag anywhere on it to change the volume.
/// </summary>
public sealed class VolumeMeter : RangeBase
{
    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(
        nameof(IsActive),
        typeof(bool),
        typeof(VolumeMeter),
        new PropertyMetadata(false, (d, _) => ((VolumeMeter)d).UpdateMeasuring()));

    public static readonly DependencyProperty LevelSourceProperty = DependencyProperty.Register(
        nameof(LevelSource),
        typeof(Func<StereoLevel>),
        typeof(VolumeMeter));

    public static readonly DependencyProperty FillBrushProperty = RegisterLook(nameof(FillBrush), typeof(Brush), null);

    public static readonly DependencyProperty TrackBrushProperty = RegisterLook(nameof(TrackBrush), typeof(Brush), null);

    public static readonly DependencyProperty MarkerBrushProperty = RegisterLook(nameof(MarkerBrush), typeof(Brush), null);

    public static readonly DependencyProperty BarHeightProperty = RegisterLook(nameof(BarHeight), typeof(double), 4d);

    public static readonly DependencyProperty BarGapProperty = RegisterLook(nameof(BarGap), typeof(double), 0d);

    public static readonly DependencyProperty MarkerWidthProperty = RegisterLook(nameof(MarkerWidth), typeof(double), 4d);

    public static readonly DependencyProperty MarkerHeightProperty = RegisterLook(nameof(MarkerHeight), typeof(double), 10d);

    public static readonly DependencyProperty MarkerCornerRadiusProperty =
        RegisterLook(nameof(MarkerCornerRadius), typeof(CornerRadius), new CornerRadius(1));

    // How much of the fill colour shows in the part of the bars the music could reach.
    private const double ReachOpacity = 0.25;

    private const double SeparateBarCorner = 1;

    // Changed on every frame. Drawn once and then only resized, which spares the layout pass of InvalidateVisual.
    private readonly RectangleGeometry _leftFill = new();
    private readonly RectangleGeometry _rightFill = new();

    private Window? _window;
    private long _lastFrameAt;

    public VolumeMeter()
    {
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        IsVisibleChanged += (_, _) => UpdateMeasuring();
    }

    /// <summary>Gets or sets a value indicating whether music plays; the bars fall to silence once it stops.</summary>
    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    /// <summary>Gets or sets how to read the current level. Asked on every frame while active.</summary>
    public Func<StereoLevel>? LevelSource
    {
        get => (Func<StereoLevel>?)GetValue(LevelSourceProperty);
        set => SetValue(LevelSourceProperty, value);
    }

    public Brush? FillBrush
    {
        get => (Brush?)GetValue(FillBrushProperty);
        set => SetValue(FillBrushProperty, value);
    }

    public Brush? TrackBrush
    {
        get => (Brush?)GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    public Brush? MarkerBrush
    {
        get => (Brush?)GetValue(MarkerBrushProperty);
        set => SetValue(MarkerBrushProperty, value);
    }

    public double BarHeight
    {
        get => (double)GetValue(BarHeightProperty);
        set => SetValue(BarHeightProperty, value);
    }

    /// <summary>Gets or sets the space between the two bars.</summary>
    public double BarGap
    {
        get => (double)GetValue(BarGapProperty);
        set => SetValue(BarGapProperty, value);
    }

    public double MarkerWidth
    {
        get => (double)GetValue(MarkerWidthProperty);
        set => SetValue(MarkerWidthProperty, value);
    }

    public double MarkerHeight
    {
        get => (double)GetValue(MarkerHeightProperty);
        set => SetValue(MarkerHeightProperty, value);
    }

    public CornerRadius MarkerCornerRadius
    {
        get => (CornerRadius)GetValue(MarkerCornerRadiusProperty);
        set => SetValue(MarkerCornerRadiusProperty, value);
    }

    /// <summary>Gets a value indicating whether the meter asks for the level on every frame.</summary>
    internal bool IsMeasuring { get; private set; }

    /// <summary>Gets the level the bars show, before the volume is applied.</summary>
    internal StereoLevel ShownLevel { get; private set; }

    /// <summary>Gets how far the bars are filled, in pixels.</summary>
    internal (double Left, double Right) FillWidths => (_leftFill.Rect.Width, _rightFill.Rect.Width);

    // Bars that touch are square, or their rounded corners would leave notches where they meet.
    private double BarCorner => BarGap > 0 ? SeparateBarCorner : 0;

    private double MetersHeight => (BarHeight * 2) + BarGap;

    private double Travel => Math.Max(ActualWidth - MarkerWidth, 0);

    // Where the volume marker starts, and so how far the bars reach at full level.
    private double Reach => Maximum > Minimum ? Travel * (Value - Minimum) / (Maximum - Minimum) : 0;

    /// <summary>Moves the bars on by one frame: up at once, down at a steady pace so peaks can be seen.</summary>
    /// <param name="measured">The level now.</param>
    /// <param name="elapsed">The time since the last frame.</param>
    internal void Advance(StereoLevel measured, TimeSpan elapsed)
    {
        ShownLevel = PeakFall.Next(ShownLevel, measured, elapsed);
        LayOutFill();
    }

    /// <summary>Sets the volume to where the pointer is.</summary>
    /// <param name="x">The pointer, from the left edge.</param>
    internal void SetValueAt(double x)
    {
        if (Travel > 0)
        {
            var share = Math.Clamp((x - (MarkerWidth / 2)) / Travel, 0, 1);
            SetCurrentValue(ValueProperty, Minimum + (share * (Maximum - Minimum)));
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new VolumeMeterAutomationPeer(this);

    protected override Size MeasureOverride(Size constraint) =>
        new(double.IsFinite(constraint.Width) ? constraint.Width : 0, Math.Max(MetersHeight, MarkerHeight));

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);

        // Makes the whole height catch the mouse, not just the thin bars.
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));

        DrawEmptyBar(drawingContext, BarTop(0));
        DrawEmptyBar(drawingContext, BarTop(1));
        _leftFill.RadiusX = _leftFill.RadiusY = _rightFill.RadiusX = _rightFill.RadiusY = BarCorner;
        LayOutFill();
        drawingContext.DrawGeometry(FillBrush, null, _leftFill);
        drawingContext.DrawGeometry(FillBrush, null, _rightFill);

        var marker = new Rect(Reach, Math.Round((ActualHeight - MarkerHeight) / 2), MarkerWidth, MarkerHeight);
        drawingContext.DrawRoundedRectangle(MarkerBrush, null, marker, MarkerCornerRadius.TopLeft, MarkerCornerRadius.TopLeft);
    }

    protected override void OnValueChanged(double oldValue, double newValue)
    {
        base.OnValueChanged(oldValue, newValue);
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonDown(e);
        CaptureMouse();
        SetValueAt(e.GetPosition(this).X);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        if (IsMouseCaptured)
        {
            SetValueAt(e.GetPosition(this).X);
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        ReleaseMouseCapture();
    }

    private static DependencyProperty RegisterLook(string name, Type type, object? defaultValue) => DependencyProperty.Register(
        name,
        type,
        typeof(VolumeMeter),
        new FrameworkPropertyMetadata(defaultValue, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    private void DrawBar(DrawingContext drawingContext, Brush? brush, Rect bar) =>
        drawingContext.DrawRoundedRectangle(brush, null, bar, BarCorner, BarCorner);

    // The whole length, and in it the part the music can reach at this volume.
    private void DrawEmptyBar(DrawingContext drawingContext, double top)
    {
        DrawBar(drawingContext, TrackBrush, new Rect(0, top, ActualWidth, BarHeight));
        drawingContext.PushOpacity(ReachOpacity);
        DrawBar(drawingContext, FillBrush, new Rect(0, top, Reach, BarHeight));
        drawingContext.Pop();
    }

    private double BarTop(int channel) =>
        Math.Round((ActualHeight - MetersHeight) / 2) + (channel * (BarHeight + BarGap));

    private void LayOutFill()
    {
        _leftFill.Rect = new Rect(0, BarTop(0), Reach * ShownLevel.Left, BarHeight);
        _rightFill.Rect = new Rect(0, BarTop(1), Reach * ShownLevel.Right, BarHeight);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Loaded can come twice without an Unloaded between.
        WatchWindow(Window.GetWindow(this));
        UpdateMeasuring();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        WatchWindow(null);
        StopMeasuring();
    }

    // Everything in a minimized window still counts as visible, so its state has to be watched too.
    private void WatchWindow(Window? window)
    {
        if (_window is not null)
        {
            _window.StateChanged -= OnWindowStateChanged;
        }

        _window = window;
        if (_window is not null)
        {
            _window.StateChanged += OnWindowStateChanged;
        }
    }

    private void OnWindowStateChanged(object? sender, EventArgs e) => UpdateMeasuring();

    // Asking for frames keeps WPF rendering, so only while there is something to show.
    private void UpdateMeasuring()
    {
        if (!IsVisible || !IsLoaded || _window?.WindowState == WindowState.Minimized)
        {
            StopMeasuring();
        }
        else if (IsActive && !IsMeasuring)
        {
            IsMeasuring = true;
            _lastFrameAt = Stopwatch.GetTimestamp();
            CompositionTarget.Rendering += OnRendering;
        }
    }

    private void StopMeasuring()
    {
        if (IsMeasuring)
        {
            IsMeasuring = false;
            CompositionTarget.Rendering -= OnRendering;

            // Playback may be paused before the meter shows again; do not come back with the old level.
            ShownLevel = default;
            LayOutFill();
        }
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        var now = Stopwatch.GetTimestamp();
        var elapsed = Stopwatch.GetElapsedTime(_lastFrameAt, now);
        _lastFrameAt = now;
        Advance(IsActive && LevelSource is { } read ? read() : default, elapsed);
        if (!IsActive && ShownLevel == default)
        {
            StopMeasuring();
        }
    }

    // The base peer reads and sets the volume; this one says what kind of control it is.
    private sealed class VolumeMeterAutomationPeer(VolumeMeter owner) : RangeBaseAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Slider;

        protected override string GetClassNameCore() => nameof(VolumeMeter);
    }
}
