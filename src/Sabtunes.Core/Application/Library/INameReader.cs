namespace Sabtunes.Core.Application.Library;

/// <summary>
/// Finds out how Japanese names are read.
/// </summary>
public interface INameReader
{
    /// <summary>Gets the readings of names.</summary>
    /// <param name="names">The names, as written.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Each name's reading in kana. Names that cannot be read are left out.</returns>
    Task<IReadOnlyDictionary<string, string>> ReadAsync(IReadOnlyCollection<string> names, CancellationToken cancellationToken);
}
