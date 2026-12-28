using System.Text;
using System.Text.RegularExpressions;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Tells songs of the same artist, whoever the guests are and however the name is written.
/// </summary>
internal static partial class LeadArtist
{
    /// <summary>Gets what the songs of one artist have in common.</summary>
    /// <param name="artist">The artist as tagged, such as "Ado feat. Someone".</param>
    /// <returns>The main artist's name in Latin letters where it is kana, without spaces and signs.</returns>
    public static string KeyOf(string artist)
    {
        var name = artist.Normalize(NormalizationForm.FormKC);
        var lead = Letters(Guests().Split(name, 2)[0]);
        return lead.Length > 0 ? lead : name;
    }

    private static string Letters(string name) => string.Concat(KanaText.ToLatin(name).Where(char.IsLetterOrDigit)).ToUpperInvariant();

    [GeneratedRegex(@"[;,、]|[\s(\[]+(?:feat|ft|featuring|with|vs)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Guests();
}
