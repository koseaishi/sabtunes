using System.Text.Json;
using Microsoft.ML.OnnxRuntime;
using Sabtunes.Core.Application.Tagging;

namespace Sabtunes.Infrastructure.Tagging;

/// <summary>
/// The loaded tag models.
/// </summary>
/// <param name="Styles">Hears the styles, and tells the other two what it found.</param>
/// <param name="Moods">Tells the moods.</param>
/// <param name="Instruments">Tells the instruments.</param>
internal sealed record TaggingSessions(
    InferenceSession Styles, InferenceSession Moods, InferenceSession Instruments) : IDisposable
{
    private const string StylesFile = "styles";
    private const string MoodsFile = "moods";
    private const string InstrumentsFile = "instruments";

    // Styles are named with the genre they belong to, such as "Rock---Shoegaze".
    private const string GenreSeparator = "---";

    // The instruments are written without spaces.
    private static readonly Dictionary<string, string> InstrumentNames = new(StringComparer.Ordinal)
    {
        ["acousticbassguitar"] = "acoustic bass guitar",
        ["acousticguitar"] = "acoustic guitar",
        ["classicalguitar"] = "classical guitar",
        ["doublebass"] = "double bass",
        ["drummachine"] = "drum machine",
        ["electricguitar"] = "electric guitar",
        ["electricpiano"] = "electric piano",
        ["pipeorgan"] = "pipe organ",
    };

    /// <summary>Tells whether a folder has the models.</summary>
    /// <param name="folder">The folder.</param>
    /// <returns><see langword="true"/> if it does.</returns>
    public static bool AreIn(string folder) => new[] { StylesFile, MoodsFile, InstrumentsFile }
        .All(name => File.Exists(Path.Join(folder, name + ".onnx")) && File.Exists(Path.Join(folder, name + ".json")));

    /// <summary>Loads the models.</summary>
    /// <param name="folder">Their folder.</param>
    /// <returns>The models.</returns>
    public static TaggingSessions Load(string folder) =>
        new(LoadModel(folder, StylesFile), LoadModel(folder, MoodsFile), LoadModel(folder, InstrumentsFile));

    /// <summary>Reads which tags the models know.</summary>
    /// <param name="folder">Their folder.</param>
    /// <returns>The tags of all three, in the order of their scores.</returns>
    public static IReadOnlyList<SongTag> ReadTags(string folder) =>
    [
        .. ReadNames(folder, StylesFile).Select(name => new SongTag(SongTagKind.Style, name.Split(GenreSeparator)[^1])),
        .. ReadNames(folder, MoodsFile).Select(name => new SongTag(SongTagKind.Mood, name)),
        .. ReadNames(folder, InstrumentsFile).Select(name => new SongTag(SongTagKind.Instrument, InstrumentNames.GetValueOrDefault(name, name))),
    ];

    public void Dispose()
    {
        Styles.Dispose();
        Moods.Dispose();
        Instruments.Dispose();
    }

    // One thread per song: several songs are heard at once, and the music and the rest of the computer come first.
    private static InferenceSession LoadModel(string folder, string name)
    {
        using var options = new SessionOptions { IntraOpNumThreads = 1, InterOpNumThreads = 1 };
        return new InferenceSession(Path.Join(folder, name + ".onnx"), options);
    }

    private static List<string> ReadNames(string folder, string name)
    {
        using var description = JsonDocument.Parse(File.ReadAllText(Path.Join(folder, name + ".json")));
        return description.RootElement.GetProperty("classes").EnumerateArray().Select(tag => tag.GetString() ?? "").ToList();
    }
}
