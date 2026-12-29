using ManagedBass;
using Sabtunes.Infrastructure.Audio.Output;

namespace Sabtunes.Tests.Fakes;

/// <summary>
/// Stands in for an exclusive device: it takes samples from the mixer when a test tells it to.
/// </summary>
internal sealed class CapturingDevice : IPullDevice
{
    private const int ChannelCount = 2;

    private readonly int _mixer;

    public CapturingDevice(int mixer, int sampleRate)
    {
        _mixer = mixer;
        SampleRate = sampleRate;
    }

    public event Action? ReopenNeeded;

    public string Name => "Capture";

    public string EndpointId => "capture";

    public int SampleRate { get; }

    public int BitsPerSample => 24;

    public TimeSpan Latency => TimeSpan.Zero;

    public bool IsRunning { get; private set; }

    public bool IsDisposed { get; private set; }

    /// <summary>Takes samples as a device would.</summary>
    /// <param name="frames">How many moments of sound.</param>
    /// <param name="blockSize">How many of them at a time.</param>
    /// <returns>The left channel.</returns>
    public float[] Capture(int frames, int blockSize)
    {
        var block = new float[blockSize * ChannelCount];
        var left = new List<float>(frames);
        while (left.Count < frames)
        {
            var wanted = Math.Min(blockSize, frames - left.Count) * ChannelCount * sizeof(float);
            var bytes = Bass.ChannelGetData(_mixer, block, wanted | (int)DataFlags.Float);
            Assert.True(bytes > 0, $"The mixer gave nothing: {Bass.LastError}");
            for (var i = 0; i < bytes / sizeof(float); i += ChannelCount)
            {
                left.Add(block[i]);
            }
        }

        return [.. left];
    }

    public void AskToReopen() => ReopenNeeded?.Invoke();

    /// <summary>Gets or sets a value indicating whether the device refuses to go on, as after the computer slept.</summary>
    public bool IsInvalidated { get; set; }

    public bool Start()
    {
        IsRunning = !IsInvalidated;
        return IsRunning;
    }

    public void Stop() => IsRunning = false;

    public bool Flush() => IsRunning;

    public void Dispose() => IsDisposed = true;
}
