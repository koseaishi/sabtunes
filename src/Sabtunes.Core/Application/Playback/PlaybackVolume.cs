namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// How loud Sabtunes plays.
/// </summary>
public sealed class PlaybackVolume
{
    private readonly IAudioEngine _engine;
    private double _level = 1;
    private bool _isFixed;

    /// <summary>Initializes a new instance of the <see cref="PlaybackVolume"/> class.</summary>
    /// <param name="engine">Applies the volume.</param>
    internal PlaybackVolume(IAudioEngine engine)
    {
        _engine = engine;
    }

    /// <summary>Raised when the volume applied to the music may have changed.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets or sets the volume the user picked, from 0 to 1.</summary>
    public double Level
    {
        get => _level;
        set
        {
            _level = Math.Clamp(value, 0, 1);
            Apply();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether music plays at full volume whatever <see cref="Level"/> is, except 0,
    /// which still silences it.
    /// </summary>
    public bool IsFixed
    {
        get => _isFixed;
        set
        {
            _isFixed = value;
            Apply();
        }
    }

    /// <summary>Gets the volume that is applied to the music, from 0 to 1.</summary>
    public double Applied => _engine.Volume;

    private void Apply()
    {
        _engine.Volume = _isFixed && _level > 0 ? 1 : _level;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
