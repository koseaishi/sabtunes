using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Compares genre tags, which are spelled in many ways: "J-Pop", "JPop" and "j pop" are the same.
/// </summary>
public static class GenreText
{
    private static readonly char[] Separators = [',', ';', '/'];

    // Parts of simplified tags. A tag can be of several families: electropop is pop and electronic.
    private static readonly (string Part, GenreFamily Family)[] Parts =
    [
        ("rock", GenreFamily.Rock), ("ロック", GenreFamily.Rock), ("indie", GenreFamily.Rock), ("インディ", GenreFamily.Rock),
        ("alternati", GenreFamily.Rock), ("オルタナ", GenreFamily.Rock), ("newwave", GenreFamily.Rock),
        ("metal", GenreFamily.Metal), ("punk", GenreFamily.Punk), ("hardcore", GenreFamily.Punk), ("pop", GenreFamily.Pop),
        ("ポップ", GenreFamily.Pop), ("electro", GenreFamily.Electronic), ("idm", GenreFamily.Electronic), ("synth", GenreFamily.Electronic),
        ("techno", GenreFamily.Dance), ("house", GenreFamily.Dance), ("trance", GenreFamily.Dance), ("dance", GenreFamily.Dance),
        ("eurobeat", GenreFamily.Dance), ("drumbass", GenreFamily.Dance), ("acid", GenreFamily.Dance),
        ("ambient", GenreFamily.Ambient), ("shoegaze", GenreFamily.Shoegaze), ("dreampop", GenreFamily.Shoegaze),
        ("postrock", GenreFamily.Shoegaze), ("hiphop", GenreFamily.HipHop), ("rap", GenreFamily.HipHop), ("lofi", GenreFamily.LoFi),
        ("jazz", GenreFamily.Jazz), ("fusion", GenreFamily.Jazz), ("bossanova", GenreFamily.Jazz), ("folk", GenreFamily.Folk),
        ("acoustic", GenreFamily.Folk), ("classical", GenreFamily.Classical), ("soundtrack", GenreFamily.Soundtrack),
        ("game", GenreFamily.Soundtrack), ("anime", GenreFamily.Soundtrack), ("vocaloid", GenreFamily.Vocaloid),
        ("touhou", GenreFamily.Touhou), ("東方", GenreFamily.Touhou),
    ];

    /// <summary>Finds the families a genre tag belongs to.</summary>
    /// <param name="genre">The tag; it may name several genres.</param>
    /// <returns>The families; none for an empty or unknown tag.</returns>
    public static IReadOnlySet<GenreFamily> FindFamilies(string genre)
    {
        ArgumentNullException.ThrowIfNull(genre);
        return Split(genre)
            .SelectMany(name => Parts.Where(part => name.Contains(part.Part, StringComparison.Ordinal)))
            .Select(part => part.Family)
            .ToHashSet();
    }

    /// <summary>Tells whether a genre tag contains any of the genres wanted.</summary>
    /// <param name="genre">The tag.</param>
    /// <param name="wanted">What was asked for: one or more genres, separated by commas.</param>
    /// <returns><see langword="true"/> if it does, or none was asked for.</returns>
    public static bool Matches(string genre, string wanted)
    {
        ArgumentNullException.ThrowIfNull(genre);
        ArgumentNullException.ThrowIfNull(wanted);

        var names = Split(wanted);
        return names.Count == 0 || Split(genre).Any(name => names.Any(part => name.Contains(part, StringComparison.Ordinal)));
    }

    /// <summary>Splits text that names several genres or tags, and simplifies each.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The names in small letters, without spaces and signs.</returns>
    internal static IReadOnlyList<string> Split(string text) => text.Split(Separators)
        .Select(name => string.Concat(name.Where(char.IsLetterOrDigit)).ToLowerInvariant())
        .Where(name => name.Length > 0)
        .ToList();
}
