using System.Globalization;

namespace Sabtunes.Plugins.Converter;

/// <summary>
/// Says in FFmpeg's words how a song is converted.
/// </summary>
internal static class EncodeArguments
{
    private const int CdSampleRate = 44_100;

    private static readonly HashSet<string> OggExtensions = new(StringComparer.OrdinalIgnoreCase) { ".ogg", ".oga", ".opus" };

    public static IReadOnlyList<string> Create(EncodeRequest request) =>
    [
        "-hide_banner", "-nostdin", "-v", "error", "-y",
        "-i", request.Source,
        "-map", "0:a:0",
        .. ChooseCover(request),
        .. ChooseTags(request.Source),
        .. ChooseSamples(request),
        .. request.Format.EncoderArguments,
        "-f", request.Format.Muxer,
        request.Destination,
    ];

    // 0:v is every picture, 0:V only real video, which is taken out again.
    private static string[] ChooseCover(EncodeRequest request) =>
        request.Facts.HasCover && request.Covers == CoverHandling.Keep
            ? ["-map", "0:v?", "-map", "-0:V?", "-c:v", "copy", "-disposition:v", "attached_pic"]
            : [];

    // Ogg files keep their tags with the sound, all others with the file.
    private static string[] ChooseTags(string source) => OggExtensions.Contains(Path.GetExtension(source))
        ? ["-map_metadata", "0", "-map_metadata", "0:s:a:0"]
        : ["-map_metadata", "0"];

    private static string[] ChooseSamples(EncodeRequest request)
    {
        var rate = FindSampleRate(request.Facts.SampleRate);
        var options = new List<string>();
        if (rate != request.Facts.SampleRate)
        {
            options.Add(string.Create(CultureInfo.InvariantCulture, $"osr={rate}"));
        }

        if (request.Format.IsLossless)
        {
            options.Add("osf=s16");

            // Dither hides the rounding to 16 bits. Samples that have 16 already are not rounded.
            if (options.Count > 1 || request.Facts.BitDepth != TargetFormat.NormalBitDepth)
            {
                options.Add("dither_method=triangular");
            }
        }

        return options.Count > 0 ? ["-af", $"aresample={string.Join(':', options)}"] : [];
    }

    // Halving 88.2 kHz to 44.1 or 96 to 48 is cleaner than going from one family to the other.
    private static int FindSampleRate(int rate) => rate switch
    {
        <= TargetFormat.HighestSampleRate => rate,
        _ when rate % CdSampleRate == 0 => CdSampleRate,
        _ => TargetFormat.HighestSampleRate,
    };
}
