using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Library;

namespace Sabtunes.Infrastructure.Tags;

/// <summary>
/// Reads stream properties with TagLib#.
/// </summary>
internal sealed partial class TagLibAudioPropertiesReader : IAudioPropertiesReader
{
    private readonly ILogger<TagLibAudioPropertiesReader> _logger;

    public TagLibAudioPropertiesReader(ILogger<TagLibAudioPropertiesReader> logger)
    {
        _logger = logger;
    }

    public AudioProperties? TryRead(string path)
    {
        try
        {
            using var file = TagLib.File.Create(path);
            var properties = file.Properties;
            if (properties is null)
            {
                return null;
            }

            return new AudioProperties
            {
                Codec = properties.Description ?? "",
                BitrateKbps = properties.AudioBitrate,
                SampleRateHz = properties.AudioSampleRate,
                BitsPerSample = properties.BitsPerSample,
                Channels = properties.AudioChannels,
            };
        }
        catch (Exception ex) when (TagLibTagReader.IsUnreadableFile(ex))
        {
            LogUnreadable(path, ex.Message);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cannot read audio properties of {Path}: {Reason}")]
    private partial void LogUnreadable(string path, string reason);
}
