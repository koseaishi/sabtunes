using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// Reads whole songs to draw their sound, and keeps the result until the file changes.
/// </summary>
public sealed partial class SoundAnalysisService
{
    // About three seconds of a CD: enough work for several threads at a time.
    private const int BufferLength = 1 << 18;

    private readonly IAudioDecoder _decoder;
    private readonly ISoundGraphStore _store;
    private readonly ILogger<SoundAnalysisService> _logger;

    /// <summary>Initializes a new instance of the <see cref="SoundAnalysisService"/> class.</summary>
    /// <param name="decoder">Reads the files.</param>
    /// <param name="store">Keeps the results.</param>
    /// <param name="logger">The logger.</param>
    public SoundAnalysisService(IAudioDecoder decoder, ISoundGraphStore store, ILogger<SoundAnalysisService> logger)
    {
        _decoder = decoder;
        _store = store;
        _logger = logger;
    }

    /// <summary>Gets the graph of a song: the stored one, or a new one if there is none or the file has changed.</summary>
    /// <param name="path">The audio file.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The graph, or <see langword="null"/> when the file cannot be read.</returns>
    public Task<FoundSoundGraph?> GetGraphAsync(string path, CancellationToken cancellationToken) =>
        Task.Run(() => GetGraph(path, cancellationToken), cancellationToken);

    /// <summary>Measures a song ahead of time, unless its graph is stored already.</summary>
    /// <param name="path">The audio file.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>A task that completes once the graph is stored, or cannot be.</returns>
    public Task PrepareAsync(string path, CancellationToken cancellationToken) => Task.Run(
        () =>
        {
            if (_store.FindStamp(path) is { } stamp && !_store.Contains(path, stamp))
            {
                Measure(path, stamp, cancellationToken);
            }
        },
        cancellationToken);

    private FoundSoundGraph? GetGraph(string path, CancellationToken cancellationToken)
    {
        // Before the file is read: if it changes meanwhile, the graph is out of date from the start.
        var stamp = _store.FindStamp(path);
        if (stamp is { } known && _store.Load(path, known) is { } stored)
        {
            return new FoundSoundGraph(stored, IsNew: false);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return Measure(path, stamp, cancellationToken) is { } graph ? new FoundSoundGraph(graph, IsNew: true) : null;
    }

    private SoundGraph? Measure(string path, FileStamp? stamp, CancellationToken cancellationToken)
    {
        var startedAt = Stopwatch.GetTimestamp();
        using var audio = _decoder.TryOpen(path);
        if (audio is null)
        {
            return null;
        }

        var waveform = new WaveformBuilder(audio.SampleRate);
        var spectrum = new SpectrumBuilder(audio.SampleRate, audio.Length);
        var buffer = new float[BufferLength];
        int count;
        while ((count = audio.Read(buffer)) > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            waveform.Append(buffer.AsSpan(0, count));
            spectrum.Append(buffer.AsSpan(0, count));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var graph = new SoundGraph(waveform.Build(), spectrum.Build(cancellationToken));
        LogMeasured(audio.Length.TotalSeconds, Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);

        // Half a song is better than nothing now, but not for good. A drive that was unplugged can look like the end of
        // the song, so the file has to be there still, and unchanged.
        if (stamp is { } measured && !audio.HasFailed && _store.FindStamp(path) == measured)
        {
            _store.Save(path, measured, graph);
        }

        return graph;
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Measured the sound of {Seconds:F0} s of music in {ElapsedMs:F0} ms")]
    private partial void LogMeasured(double seconds, double elapsedMs);
}
