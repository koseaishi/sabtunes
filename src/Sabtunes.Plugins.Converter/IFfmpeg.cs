namespace Sabtunes.Plugins.Converter;

/// <summary>
/// The program that reads and writes the songs.
/// </summary>
internal interface IFfmpeg
{
    /// <summary>Looks at a song.</summary>
    /// <param name="path">The file.</param>
    /// <param name="cancellationToken">Stops looking.</param>
    /// <returns>What it is.</returns>
    /// <exception cref="ConversionException">It is not a song, or is damaged.</exception>
    Task<SongFacts> ReadFactsAsync(string path, CancellationToken cancellationToken);

    /// <summary>Gets the command that writes a song in another format, to show it.</summary>
    /// <param name="request">What to write.</param>
    /// <returns>The command with all its arguments.</returns>
    string GetCommand(EncodeRequest request);

    /// <summary>Writes a song in another format.</summary>
    /// <param name="request">What to write.</param>
    /// <param name="cancellationToken">Stops writing; the unfinished file stays.</param>
    /// <returns>What was wrong with the source although a file was written; empty when nothing was.</returns>
    /// <exception cref="ConversionException">It could not be written.</exception>
    Task<string> EncodeAsync(EncodeRequest request, CancellationToken cancellationToken);
}
