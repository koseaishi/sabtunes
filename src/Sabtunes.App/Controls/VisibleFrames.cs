using System.Diagnostics;
using System.Windows;
using System.Windows.Media;

namespace Sabtunes.App.Controls;

/// <summary>
/// Calls back on every frame, but only while an element can be seen and has something to show. Asking for frames keeps
/// WPF rendering, so nothing should do it for longer than needed.
/// </summary>
internal sealed class VisibleFrames
{
    private readonly FrameworkElement _element;
    private readonly Func<bool> _isNeeded;
    private readonly Action<TimeSpan> _frame;
    private readonly Action? _stopped;

    private Window? _window;
    private long _lastFrameAt;
    private TimeSpan _lastRenderingTime;

    /// <summary>Starts watching an element, for as long as it is loaded.</summary>
    /// <param name="element">The element.</param>
    /// <param name="isNeeded">Tells whether there is something to show.</param>
    /// <param name="frame">Called on every frame, with the time since the last one.</param>
    /// <param name="stopped">Called when the frames end.</param>
    public VisibleFrames(FrameworkElement element, Func<bool> isNeeded, Action<TimeSpan> frame, Action? stopped = null)
    {
        _element = element;
        _isNeeded = isNeeded;
        _frame = frame;
        _stopped = stopped;
        _element.Loaded += OnLoaded;
        _element.Unloaded += OnUnloaded;
        _element.IsVisibleChanged += (_, _) => Update();
    }

    /// <summary>Gets a value indicating whether frames are asked for.</summary>
    public bool IsRunning { get; private set; }

    /// <summary>Starts if there is something to show, and stops if the element cannot be seen.</summary>
    public void Update()
    {
        if (!_element.IsVisible || !_element.IsLoaded || _window?.WindowState == WindowState.Minimized)
        {
            Stop();
        }
        else if (!IsRunning && _isNeeded())
        {
            IsRunning = true;
            _lastFrameAt = Stopwatch.GetTimestamp();
            CompositionTarget.Rendering += OnRendering;
        }
    }

    /// <summary>Stops until the next <see cref="Update"/>.</summary>
    public void Stop()
    {
        if (IsRunning)
        {
            IsRunning = false;
            CompositionTarget.Rendering -= OnRendering;
            _stopped?.Invoke();
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Loaded can come twice without an Unloaded between.
        WatchWindow(Window.GetWindow(_element));
        Update();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        WatchWindow(null);
        Stop();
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

    private void OnWindowStateChanged(object? sender, EventArgs e) => Update();

    private void OnRendering(object? sender, EventArgs e)
    {
        // WPF can raise this more than once for the same frame.
        var renderingTime = ((RenderingEventArgs)e).RenderingTime;
        if (renderingTime == _lastRenderingTime)
        {
            return;
        }

        _lastRenderingTime = renderingTime;
        var now = Stopwatch.GetTimestamp();
        var elapsed = Stopwatch.GetElapsedTime(_lastFrameAt, now);
        _lastFrameAt = now;
        _frame(elapsed);
    }
}
