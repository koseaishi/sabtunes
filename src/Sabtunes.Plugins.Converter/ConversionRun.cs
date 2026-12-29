using Microsoft.Extensions.Logging;

namespace Sabtunes.Plugins.Converter;

/// <summary>
/// Converts a list of songs, several at once.
/// </summary>
/// <param name="converter">Converts one song.</param>
/// <param name="covers">Brings the folders' covers along.</param>
/// <param name="logger">The plugin's log.</param>
internal sealed partial class ConversionRun(SongConverter converter, FolderCovers covers, ILogger logger)
{
    // FFmpeg uses one core for a song. Half of them leaves the computer usable.
    private static readonly int SongsAtOnce = Math.Max(1, Environment.ProcessorCount / 2);

    private readonly ILogger _logger = logger;

    /// <summary>Converts the songs. One that fails does not keep the others from being converted.</summary>
    /// <param name="rows">The songs.</param>
    /// <param name="job">What they become, and where.</param>
    /// <param name="progress">Hears how far each song is.</param>
    /// <param name="cancellationToken">Stops all of them.</param>
    /// <returns>A task that ends when all are done.</returns>
    public async Task ConvertAsync(
        IReadOnlyList<SongRowViewModel> rows, ConversionJob job, IProgress<SongChange> progress, CancellationToken cancellationToken)
    {
        LogStarted(rows.Count, job.Format.Id);
        var options = new ParallelOptions { MaxDegreeOfParallelism = SongsAtOnce, CancellationToken = cancellationToken };
        await Parallel.ForEachAsync(rows, options, async (row, stopping) =>
        {
            progress.Report(DescribeStart(row));
            progress.Report(await ConvertAsync(row, job, progress, stopping));
        });
    }

    private static SongChange DescribeStart(SongRowViewModel row, string? command = null) =>
        new(row, SongState.Converting, ConverterPhrase.Of("Converting…"), command);

    private static SongChange Describe(SongRowViewModel row, ConversionOutcome outcome) => outcome switch
    {
        ConversionOutcome.Converted => new(row, SongState.Done, ConverterPhrase.Of("Converted")),
        ConversionOutcome.Copied => new(row, SongState.Done, ConverterPhrase.Of("Copied as it is")),
        ConversionOutcome.AlreadyThere =>
            new(row, SongState.WasThere, ConverterPhrase.Of("A file with this name was there already and was left alone")),
        ConversionOutcome.ConvertedWithoutCover =>
            new(row, SongState.DoneWithProblem, ConverterPhrase.Of("Converted, but its cover could not be read")),
        ConversionOutcome.ConvertedFromDamaged =>
            new(row, SongState.DoneWithProblem, ConverterPhrase.Of("Converted, but the original may be damaged. Listen to it before you delete anything.")),
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "There is no such outcome."),
    };

    private async Task<SongChange> ConvertAsync(
        SongRowViewModel row, ConversionJob job, IProgress<SongChange> progress, CancellationToken cancellationToken)
    {
        try
        {
            var outcome = await converter.ConvertAsync(
                row.Song, job, command => progress.Report(DescribeStart(row, command)), cancellationToken);

            // Not after the last song: a run that is stopped would leave its albums without covers.
            covers.Copy(row.Song, job.Folder);
            return Describe(row, outcome);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The boundary of one file: a full disk or a damaged song is told beside it.
            LogFailed(ex, row.Song.Path);
            return new(row, SongState.Failed, ex.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Converting {Count} songs to {Format}")]
    private partial void LogStarted(int count, string format);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Path} could not be converted")]
    private partial void LogFailed(Exception exception, string path);
}
