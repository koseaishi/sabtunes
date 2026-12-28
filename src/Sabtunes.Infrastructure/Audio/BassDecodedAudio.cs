using ManagedBass;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Sound;

namespace Sabtunes.Infrastructure.Audio;

/// <summary>
/// The sound of one BASS decoding stream. Of files with more than two channels, the first two are read: front left
/// and front right.
/// </summary>
internal sealed partial class BassDecodedAudio : IDecodedAudio
{
    private const int StereoChannels = 2;

    private readonly string _path;
    private readonly ILogger _logger;
    private readonly int _handle;
    private readonly int _channels;
    private float[] _buffer = [];
    private bool _isDisposed;

    /// <summary>Takes over a stream.</summary>
    /// <param name="handle">The stream; freed on dispose.</param>
    /// <param name="info">Its format.</param>
    /// <param name="path">The file, for the log.</param>
    /// <param name="logger">The logger.</param>
    public BassDecodedAudio(int handle, ChannelInfo info, string path, ILogger logger)
    {
        _path = path;
        _logger = logger;
        _handle = handle;
        _channels = info.Channels;
        SampleRate = info.Frequency;
        var bytes = Bass.ChannelGetLength(handle);
        Length = bytes < 0 ? TimeSpan.Zero : TimeSpan.FromSeconds(Bass.ChannelBytes2Seconds(handle, bytes));
    }

    public int SampleRate { get; }

    public TimeSpan Length { get; }

    public bool HasFailed { get; private set; }

    public bool TrySeek(TimeSpan position)
    {
        if (Bass.ChannelSetPosition(_handle, Bass.ChannelSeconds2Bytes(_handle, position.TotalSeconds)))
        {
            return true;
        }

        HasFailed = true;
        LogStoppedEarly(_path, Bass.LastError);
        return false;
    }

    public int Read(Span<float> stereo)
    {
        var wanted = stereo.Length / StereoChannels * _channels;
        if (_buffer.Length < wanted)
        {
            _buffer = new float[wanted];
        }

        // What was read before an error is still worth showing, so an error ends the sound early.
        var bytes = Bass.ChannelGetData(_handle, _buffer, wanted * sizeof(float));
        if (bytes < 0 && Bass.LastError is var error and not Errors.Ended)
        {
            HasFailed = true;
            LogStoppedEarly(_path, error);
        }

        var frames = Math.Max(bytes, 0) / sizeof(float) / _channels;
        var right = _channels > 1 ? 1 : 0;
        for (var frame = 0; frame < frames; frame++)
        {
            stereo[frame * StereoChannels] = _buffer[frame * _channels];
            stereo[(frame * StereoChannels) + 1] = _buffer[(frame * _channels) + right];
        }

        return frames * StereoChannels;
    }

    public void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            Bass.StreamFree(_handle);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Stopped reading the sound of {Path} before its end (BASS error {Error})")]
    private partial void LogStoppedEarly(string path, Errors error);
}
