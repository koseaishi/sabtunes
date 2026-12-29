using Microsoft.Extensions.Logging;

namespace Sabtunes.Plugins.Converter;

/// <summary>
/// Converts one song after another. It only ever adds files: the originals and whatever has the new name already stay.
/// </summary>
/// <param name="ffmpeg">Reads and writes the songs.</param>
/// <param name="logger">The plugin's log.</param>
internal sealed partial class SongConverter(IFfmpeg ffmpeg, ILogger logger)
{
    // Files get their real name only when they are whole.
    public const string UnfinishedExtension = ".sabtunes-part";

    private readonly ILogger _logger = logger;

    /// <summary>Converts a song, or copies it when it is fine as it is.</summary>
    /// <param name="song">The song.</param>
    /// <param name="job">What it becomes, and where.</param>
    /// <param name="showCommand">Hears each FFmpeg command before it runs. There are two when a cover makes the first one fail.</param>
    /// <param name="cancellationToken">Stops it and removes the unfinished file.</param>
    /// <returns>How it came out.</returns>
    /// <exception cref="ConversionException">It could not be converted.</exception>
    public async Task<ConversionOutcome> ConvertAsync(
        SongToConvert song, ConversionJob job, Action<string> showCommand, CancellationToken cancellationToken)
    {
        if (!File.Exists(song.Path))
        {
            throw new ConversionException(ConverterPhrase.Of("The file is missing."));
        }

        var facts = await ffmpeg.ReadFactsAsync(song.Path, cancellationToken);
        var isCopy = job.Format.IsFineAsItIs(facts, song.Path);
        var destination = Path.Join(job.Folder, song.Name + (isCopy ? Path.GetExtension(song.Path) : job.Format.Extension));
        if (File.Exists(destination))
        {
            return ConversionOutcome.AlreadyThere;
        }

        // Never null: the name is always below the chosen folder.
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var unfinished = destination + UnfinishedExtension;

        // Also within Cancel, for when Sabtunes closes. Callbacks run last one first, so FFmpeg has let go of the file by then.
        // A plain copy cannot be stopped: it runs to its end, and the file goes after that.
        await using var stopping = cancellationToken.Register(() => RemoveUnfinished(unfinished));
        try
        {
            var outcome = isCopy
                ? Copy(song.Path, unfinished)
                : await EncodeAsync(new EncodeRequest(song.Path, unfinished, job.Format, facts), showCommand, cancellationToken);
            File.Move(unfinished, destination);
            return outcome;
        }
        catch (IOException) when (cancellationToken.IsCancellationRequested)
        {
            // Stopped after the last sample but before the move, which then finds nothing: not a failure of the song.
            throw new OperationCanceledException(cancellationToken);
        }
        finally
        {
            RemoveUnfinished(unfinished);
        }
    }

    private static ConversionOutcome Copy(string source, string destination)
    {
        File.Copy(source, destination, overwrite: true);
        return ConversionOutcome.Copied;
    }

    private async Task<ConversionOutcome> EncodeAsync(EncodeRequest request, Action<string> showCommand, CancellationToken cancellationToken)
    {
        try
        {
            showCommand(ffmpeg.GetCommand(request));
            return Judge(request, await ffmpeg.EncodeAsync(request, cancellationToken), ConversionOutcome.Converted);
        }
        catch (ConversionException ex) when (request.Facts.HasCover)
        {
            // A damaged picture stops FFmpeg, though the music may be fine.
            LogTriedWithoutCover(request.Source, ex.Message);
            var withoutCover = request with { Covers = CoverHandling.LeaveOut };
            showCommand(ffmpeg.GetCommand(withoutCover));
            return Judge(request, await ffmpeg.EncodeAsync(withoutCover, cancellationToken), ConversionOutcome.ConvertedWithoutCover);
        }
    }

    private ConversionOutcome Judge(EncodeRequest request, string problems, ConversionOutcome outcome)
    {
        if (problems.Length == 0)
        {
            return outcome;
        }

        LogDamaged(request.Source, problems);
        return ConversionOutcome.ConvertedFromDamaged;
    }

    private void RemoveUnfinished(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogUnfinishedStays(path, ex.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Path} is tried again without its cover: {Reason}")]
    private partial void LogTriedWithoutCover(string path, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Path} was converted, but FFmpeg complained: {Problems}")]
    private partial void LogDamaged(string path, string problems);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The unfinished file {Path} could not be removed: {Reason}")]
    private partial void LogUnfinishedStays(string path, string reason);
}
