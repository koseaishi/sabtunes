using System.Globalization;
using System.Text.Json;

namespace Sabtunes.Plugins.Converter;

/// <summary>
/// Asks ffprobe about a song and reads its answer.
/// </summary>
internal static class FfprobeAnswer
{
    /// <summary>The arguments before the file's path.</summary>
    public static readonly IReadOnlyList<string> Question =
    [
        "-v", "error",
        "-show_entries", "stream=codec_type,codec_name,sample_rate,bits_per_raw_sample,bits_per_sample:stream_disposition=attached_pic",
        "-of", "json",
    ];

    /// <summary>Reads what ffprobe wrote.</summary>
    /// <param name="json">Its answer.</param>
    /// <returns>The song; <see langword="null"/> when there is no sound in it.</returns>
    public static SongFacts? TryRead(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.TryGetProperty("streams", out var streams) ? Read(streams.EnumerateArray().ToList()) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static SongFacts? Read(List<JsonElement> streams)
    {
        var sound = streams.Find(stream => TextOf(stream, "codec_type") == "audio");
        if (sound.ValueKind == JsonValueKind.Undefined)
        {
            return null;
        }

        var pictures = streams.Where(stream => TextOf(stream, "codec_type") == "video").ToLookup(IsCover);
        var bits = NumberOf(sound, "bits_per_raw_sample");
        return new SongFacts
        {
            Codec = TextOf(sound, "codec_name"),
            SampleRate = NumberOf(sound, "sample_rate"),
            BitDepth = bits > 0 ? bits : NumberOf(sound, "bits_per_sample"),
            HasCover = pictures[true].Any(),
            HasVideo = pictures[false].Any(),
        };
    }

    private static bool IsCover(JsonElement stream) =>
        stream.TryGetProperty("disposition", out var disposition) && NumberOf(disposition, "attached_pic") == 1;

    // Some numbers come in quotes, some do not, and what is not known is left out.
    private static string TextOf(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.ToString() : "";

    private static int NumberOf(JsonElement element, string name) =>
        int.TryParse(TextOf(element, name), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : 0;
}
