namespace Sabtunes.Plugins.Converter;

/// <summary>
/// FFmpeg as installed on this computer: <c>ffprobe.exe</c> looks at songs, <c>ffmpeg.exe</c> converts them.
/// </summary>
/// <param name="converterPath">Where <c>ffmpeg.exe</c> is.</param>
/// <param name="readerPath">Where <c>ffprobe.exe</c> is.</param>
internal sealed class Ffmpeg(string converterPath, string readerPath) : IFfmpeg
{
    public async Task<SongFacts> ReadFactsAsync(string path, CancellationToken cancellationToken)
    {
        var answer = await ToolProcess.RunAsync(readerPath, [.. FfprobeAnswer.Question, path], cancellationToken);
        return answer.ExitCode == 0 && FfprobeAnswer.TryRead(answer.Output) is { } facts
            ? facts
            : throw new ConversionException(ConverterPhrase.Of("There is no music in this file, or it is damaged."));
    }

    public string GetCommand(EncodeRequest request) => CommandLine.Format("ffmpeg", EncodeArguments.Create(request));

    public async Task<string> EncodeAsync(EncodeRequest request, CancellationToken cancellationToken)
    {
        var answer = await ToolProcess.RunAsync(converterPath, EncodeArguments.Create(request), cancellationToken);
        var problems = answer.Problems.Trim();
        return answer.ExitCode == 0
            ? problems
            : throw new ConversionException(ConverterPhrase.With("FFmpeg could not convert it: {0}", LastLine(problems)));
    }

    // The first lines tell of details, the last one of the outcome.
    private static string LastLine(string text) => text.Split('\n')[^1].Trim();
}
