using System.Collections.Concurrent;
using Sabtunes.Plugins.Converter;

namespace Sabtunes.Tests.Fakes;

/// <summary>FFmpeg without the program: every file is a 24-bit FLAC unless told otherwise.</summary>
internal sealed class FakeFfmpeg : IFfmpeg, IFfmpegLocator
{
    public static readonly SongFacts HighResolution = new() { Codec = "flac", SampleRate = 96_000, BitDepth = 24 };

    public ConcurrentQueue<EncodeRequest> Requests { get; } = [];

    /// <summary>Gets what files are, by their name.</summary>
    public Dictionary<string, SongFacts> Facts { get; } = [];

    /// <summary>Gets or sets the names of files that cannot be converted.</summary>
    public IReadOnlyList<string> Broken { get; set; } = [];

    /// <summary>Gets or sets whether pictures inside songs cannot be read.</summary>
    public bool FailsOnCovers { get; set; }

    /// <summary>Gets or sets what it complains about.</summary>
    public string Problems { get; set; } = "";

    /// <summary>Gets or sets what every conversion waits for.</summary>
    public Task Gate { get; set; } = Task.CompletedTask;

    /// <summary>Gets what ends when the first converted file is written and closed.</summary>
    public TaskCompletionSource FirstWritten { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public bool IsInstalled { get; set; } = true;

    public IFfmpeg? Find(string? chosenPath) => IsInstalled ? this : null;

    public Task<SongFacts> ReadFactsAsync(string path, CancellationToken cancellationToken) =>
        Task.FromResult(Facts.GetValueOrDefault(Path.GetFileName(path), HighResolution));

    public string GetCommand(EncodeRequest request) => $"ffmpeg {Path.GetFileName(request.Source)} {request.Covers}";

    public async Task<string> EncodeAsync(EncodeRequest request, CancellationToken cancellationToken)
    {
        Requests.Enqueue(request);
        await File.WriteAllTextAsync(request.Destination, "converted", cancellationToken);
        FirstWritten.TrySetResult();
        await Gate.WaitAsync(cancellationToken);
        return Broken.Contains(Path.GetFileName(request.Source)) || (FailsOnCovers && request.Covers == CoverHandling.Keep)
            ? throw new ConversionException("Broken.")
            : Problems;
    }
}
