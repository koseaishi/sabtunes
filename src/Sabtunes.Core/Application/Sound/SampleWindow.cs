namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// The part of a long row of samples that is still needed. Positions count from the start of the song; before it
/// there is some silence, so the first moments can be looked at like any other.
/// </summary>
internal sealed class SampleWindow
{
    private float[] _samples;
    private long _start;
    private int _count;

    /// <summary>Initializes a new instance of the <see cref="SampleWindow"/> class.</summary>
    /// <param name="silenceBefore">How much silence there is before the start.</param>
    public SampleWindow(int silenceBefore)
    {
        _samples = new float[silenceBefore * 2];
        _start = -silenceBefore;
        _count = silenceBefore;
    }

    /// <summary>Gets the position after the last sample.</summary>
    public long End => _start + _count;

    /// <summary>Adds samples at the end.</summary>
    /// <param name="samples">The samples.</param>
    public void Append(ReadOnlySpan<float> samples)
    {
        if (_count + samples.Length > _samples.Length)
        {
            Array.Resize(ref _samples, Math.Max(_samples.Length * 2, _count + samples.Length));
        }

        samples.CopyTo(_samples.AsSpan(_count));
        _count += samples.Length;
    }

    /// <summary>Gets samples that were added and not yet dropped.</summary>
    /// <param name="position">The first one.</param>
    /// <param name="count">How many.</param>
    /// <returns>The samples.</returns>
    public ReadOnlySpan<float> Slice(long position, int count) => _samples.AsSpan(0, _count).Slice((int)(position - _start), count);

    /// <summary>Forgets everything before a position.</summary>
    /// <param name="position">The first sample to keep.</param>
    public void DropBefore(long position)
    {
        var dropped = (int)Math.Clamp(position - _start, 0, _count);
        _samples.AsSpan(dropped, _count - dropped).CopyTo(_samples);
        _start += dropped;
        _count -= dropped;
    }
}
