using System.Runtime.InteropServices;
using ManagedBass;

namespace Sabtunes.Infrastructure.Audio.Output;

/// <summary>
/// The settings of BASS's volume effect (BASS_FX_VOLUME_PARAM), which glides sample by sample. ManagedBass has no type for it.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal sealed class VolumeRamp : IEffectParameter
{
    // BASS's word for "from where it is now".
    private const float FromHere = -1;

    private readonly float _target;
    private readonly float _start = FromHere;
    private readonly float _seconds;
    private readonly int _curve;

    /// <summary>Initializes a new instance of the <see cref="VolumeRamp"/> class.</summary>
    /// <param name="target">The volume to reach.</param>
    /// <param name="time">How long it takes; nothing for at once.</param>
    public VolumeRamp(double target, TimeSpan time)
    {
        _target = (float)target;
        _seconds = (float)time.TotalSeconds;
        _curve = 0;
    }

    public EffectType FXType => EffectType.Volume;
}
