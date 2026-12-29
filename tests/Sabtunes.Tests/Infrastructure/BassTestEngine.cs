using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Infrastructure.Audio;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Infrastructure;

/// <summary>
/// A real engine on real BASS, with outputs nobody hears.
/// </summary>
internal sealed class BassTestEngine : IDisposable
{
    /// <summary>Initializes a new instance of the <see cref="BassTestEngine"/> class.</summary>
    /// <param name="eventContext">Where the engine raises its events, or <see langword="null"/> for BASS's own threads.</param>
    public BassTestEngine(SynchronizationContext? eventContext = null)
    {
        Runtime = new BassRuntime(NullLogger<BassRuntime>.Instance);
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(eventContext);
        Engine = new BassAudioEngine(Runtime, Outputs, Watcher, NullLogger<BassAudioEngine>.Instance);
        SynchronizationContext.SetSynchronizationContext(previous);
    }

    public BassRuntime Runtime { get; }

    public BassAudioEngine Engine { get; }

    public TestOutputFactory Outputs { get; } = new();

    public FakeDeviceWatcher Watcher { get; } = new();

    public void Dispose()
    {
        Engine.Dispose();
        Runtime.Dispose();
    }
}
