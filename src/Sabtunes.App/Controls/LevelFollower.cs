using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.App.Controls;

/// <summary>
/// Keeps a peak meter moving with the music: asks for the level on every frame, but only while the meter can be seen
/// and has something to show.
/// </summary>
internal sealed class LevelFollower
{
    private readonly FrameworkElement _meter;
    private readonly Func<Func<StereoLevel>?> _activeSource;
    private readonly Action _levelChanged;
    private readonly Func<StereoLevel, TimeSpan, StereoLevel>? _adjust;

    private Window? _window;
    private long _lastFrameAt;

    /// <summary>Starts following for a meter, for as long as it is loaded.</summary>
    /// <param name="meter">The meter.</param>
    /// <param name="activeSource">Gets how to read the level, or null while no music plays.</param>
    /// <param name="levelChanged">Draws <see cref="ShownLevel"/>.</param>
    /// <param name="adjust">Turns a measured level, and the time since the last one, into the one to show; null shows it as it is.</param>
    public LevelFollower(
        FrameworkElement meter,
        Func<Func<StereoLevel>?> activeSource,
        Action levelChanged,
        Func<StereoLevel, TimeSpan, StereoLevel>? adjust = null)
    {
        _meter = meter;
        _activeSource = activeSource;
        _levelChanged = levelChanged;
        _adjust = adjust;
        _meter.Loaded += OnLoaded;
        _meter.Unloaded += OnUnloaded;
        _meter.IsVisibleChanged += (_, _) => Update();
    }

    /// <summary>Gets a value indicating whether the level is read on every frame.</summary>
    public bool IsMeasuring { get; private set; }

    /// <summary>Gets the level the meter shows.</summary>
    public StereoLevel ShownLevel { get; private set; }

    /// <summary>Starts or stops measuring, after music started or the meter appeared or went away.</summary>
    public void Update()
    {
        // Asking for frames keeps WPF rendering, so only while there is something to show.
        if (!_meter.IsVisible || !_meter.IsLoaded || _window?.WindowState == WindowState.Minimized)
        {
            Stop();
        }
        else if (!IsMeasuring && _activeSource() is not null)
        {
            IsMeasuring = true;
            _lastFrameAt = Stopwatch.GetTimestamp();
            CompositionTarget.Rendering += OnRendering;
        }
    }

    /// <summary>Goes on from another level than the one shown.</summary>
    /// <param name="level">The level to show until the next frame.</param>
    public void ContinueFrom(StereoLevel level) => ShownLevel = level;

    /// <summary>Moves on by one frame: up at once, down at a steady pace so peaks can be seen.</summary>
    /// <param name="measured">The level now.</param>
    /// <param name="elapsed">The time since the last frame.</param>
    public void Advance(StereoLevel measured, TimeSpan elapsed)
    {
        ShownLevel = PeakFall.Next(ShownLevel, _adjust?.Invoke(measured, elapsed) ?? measured, elapsed);
        _levelChanged();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Loaded can come twice without an Unloaded between.
        WatchWindow(Window.GetWindow(_meter));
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

    private void Stop()
    {
        if (IsMeasuring)
        {
            IsMeasuring = false;
            CompositionTarget.Rendering -= OnRendering;

            // Playback may be paused before the meter shows again; do not come back with the old level.
            ShownLevel = default;
            _levelChanged();
        }
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        var now = Stopwatch.GetTimestamp();
        var elapsed = Stopwatch.GetElapsedTime(_lastFrameAt, now);
        _lastFrameAt = now;

        var source = _activeSource();
        Advance(source?.Invoke() ?? default, elapsed);
        if (source is null && ShownLevel == default)
        {
            Stop();
        }
    }
}
