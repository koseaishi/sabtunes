namespace Sabtunes.Plugins.Converter;

/// <summary>
/// Gives every song a name of its own: <c>Song.flac</c> and <c>Song.wav</c> would both become <c>Song.mp3</c>.
/// </summary>
internal sealed class NameClaims
{
    private readonly HashSet<string> _taken = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Takes a name, or the next free one with a number behind it.</summary>
    /// <param name="name">The wanted name.</param>
    /// <returns>The name nobody else has.</returns>
    public string Claim(string name)
    {
        var free = name;
        for (var number = 2; !_taken.Add(free); number++)
        {
            free = $"{name} ({number})";
        }

        return free;
    }
}
