using ManagedBass;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Sound;

namespace Sabtunes.Infrastructure.Audio;

/// <summary>
/// Reads music files through BASS, apart from what is playing.
/// </summary>
internal sealed partial class BassAudioDecoder : IAudioDecoder
{
    // Prescan finds the true length of MP3s with a varying bitrate.
    private const BassFlags StreamFlags = BassFlags.Decode | BassFlags.Float | BassFlags.Prescan;

    private readonly ILogger<BassAudioDecoder> _logger;

    /// <summary>Initializes a new instance of the <see cref="BassAudioDecoder"/> class.</summary>
    /// <param name="runtime">Has BASS running, which everything here depends on.</param>
    /// <param name="logger">The logger.</param>
    public BassAudioDecoder(BassRuntime runtime, ILogger<BassAudioDecoder> logger)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        _logger = logger;
    }

    public IDecodedAudio? TryOpen(string path)
    {
        BassRuntime.UseForDecoding();
        var handle = Bass.CreateStream(path, 0, 0, StreamFlags);
        if (handle == 0)
        {
            LogNotReadable(path, Bass.LastError);
            return null;
        }

        if (Bass.ChannelGetInfo(handle, out var info) && info is { Channels: > 0, Frequency: > 0 })
        {
            return new BassDecodedAudio(handle, info, path, _logger);
        }

        LogNotReadable(path, Bass.LastError);
        Bass.StreamFree(handle);
        return null;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not read the sound of {Path} (BASS error {Error})")]
    private partial void LogNotReadable(string path, Errors error);
}
