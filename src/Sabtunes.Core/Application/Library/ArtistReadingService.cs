using Microsoft.Extensions.Logging;
using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Library;

/// <summary>
/// Finds the readings of artists whose names start with a kanji, so they are listed by sound among the other names.
/// </summary>
public sealed partial class ArtistReadingService
{
    // Reading a name takes about a tenth of a second. Stored in parts, little is lost when the app closes meanwhile.
    private const int NamesPerSave = 20;

    private readonly INameReader _reader;
    private readonly IArtistReadingRepository _repository;
    private readonly ILogger<ArtistReadingService> _logger;

    /// <summary>Creates the service.</summary>
    /// <param name="reader">Reads the names.</param>
    /// <param name="repository">Stores the readings.</param>
    /// <param name="logger">The logger.</param>
    public ArtistReadingService(INameReader reader, IArtistReadingRepository repository, ILogger<ArtistReadingService> logger)
    {
        _reader = reader;
        _repository = repository;
        _logger = logger;
    }

    /// <summary>Finds and stores the readings that are missing. Without them the artists are only listed elsewhere, so a
    /// failure is logged and ends the work, and so does cancelling.</summary>
    /// <param name="albums">The albums whose artists are looked at.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Whether there are new readings, also when the work ended early.</returns>
    public async Task<bool> ReadNewAsync(IEnumerable<AlbumSummary> albums, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(albums);

        var names = albums
            .Where(album => album.ArtistReading is null && StartsWithKanji(album.AlbumArtist))
            .Select(album => album.AlbumArtist)
            .Distinct(StringComparer.Ordinal);
        var hasNew = false;
        try
        {
            foreach (var part in names.Chunk(NamesPerSave))
            {
                var readings = await _reader.ReadAsync(part, cancellationToken).ConfigureAwait(false);
                if (readings.Count > 0)
                {
                    _repository.Save(readings);
                    hasNew = true;
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            LogCancelled();
        }
        catch (Exception ex)
        {
            LogFailed(ex);
        }

        return hasNew;
    }

    // The unified ideographs with their first extension, the compatibility ideographs, and the rare ones after them.
    private static bool StartsWithKanji(string name) =>
        name.TrimStart().EnumerateRunes().FirstOrDefault().Value is (>= 0x3400 and <= 0x9FFF) or (>= 0xF900 and <= 0xFAFF) or (>= 0x20000 and <= 0x3FFFF);

    [LoggerMessage(Level = LogLevel.Information, Message = "Reading artist names was cancelled")]
    private partial void LogCancelled();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not read artist names")]
    private partial void LogFailed(Exception exception);
}
