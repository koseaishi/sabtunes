using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Tests.Fakes;

internal sealed class FakeAudioTrack : IAudioTrack
{
    public FakeAudioTrack(string path, double gainDb)
    {
        Path = path;
        GainDb = gainDb;
    }

    public string Path { get; }

    public double GainDb { get; }

    public bool IsDisposed { get; private set; }

    public TimeSpan Duration => TimeSpan.FromMinutes(3);

    public void Dispose() => IsDisposed = true;
}
