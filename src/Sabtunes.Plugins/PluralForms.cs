namespace Sabtunes.Plugins;

/// <summary>
/// Which form of a text goes with a number, in each language.
/// </summary>
internal static class PluralForms
{
    private const int Ten = 10;
    private const int Hundred = 100;

    /// <summary>Finds the form.</summary>
    /// <param name="language">The language's two letters.</param>
    /// <param name="count">The number.</param>
    /// <returns>Its place in the list of forms.</returns>
    public static int Find(string language, int count) => language switch
    {
        "ja" => 0,
        "ru" => FindRussian(Math.Abs(count)),
        _ => count == 1 ? 0 : 1,
    };

    // 1, 21, 101 песня; 2-4, 22 песни; 5-20, 25, 111 песен.
    private static int FindRussian(int count) => (count % Ten, count % Hundred) switch
    {
        (_, >= 11 and <= 14) => 2,
        (1, _) => 0,
        (2 or 3 or 4, _) => 1,
        _ => 2,
    };
}
