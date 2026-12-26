using System.Windows;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.App.Controls;

/// <summary>
/// Keeps a peak meter moving with the music: asks for the level on every frame, but only while the meter can be seen
/// and has something to show.
/// </summary>
internal sealed class LevelFollower
{
    private readonly Func<Func<StereoLevel>?> _activeSource;
    private readonly Action _levelChanged;
    private readonly Func<StereoLevel, TimeSpan, StereoLevel>? _adjust;
    private readonly VisibleFrames _frames;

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
        _activeSource = activeSource;
        _levelChanged = levelChanged;
        _adjust = adjust;
        _frames = new VisibleFrames(meter, () => _activeSource() is not null, OnFrame, OnStopped);
    }

    /// <summary>Gets a value indicating whether the level is read on every frame.</summary>
    public bool IsMeasuring => _frames.IsRunning;

    /// <summary>Gets the level the meter shows.</summary>
    public StereoLevel ShownLevel { get; private set; }

    /// <summary>Starts or stops measuring, after music started or the meter appeared or went away.</summary>
    public void Update() => _frames.Update();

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

    private void OnFrame(TimeSpan elapsed)
    {
        var source = _activeSource();
        Advance(source?.Invoke() ?? default, elapsed);
        if (source is null && ShownLevel == default)
        {
            _frames.Stop();
        }
    }

    // Playback may be paused before the meter shows again; do not come back with the old level.
    private void OnStopped()
    {
        ShownLevel = default;
        _levelChanged();
    }
}
