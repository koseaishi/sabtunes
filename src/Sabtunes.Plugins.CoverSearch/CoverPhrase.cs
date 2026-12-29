namespace Sabtunes.Plugins.CoverSearch;

/// <summary>
/// The plugin's texts in the language Sabtunes is shown in; the translations are in <c>phrases.*.json</c>.
/// </summary>
internal static class CoverPhrase
{
    public static PhraseBook Book { get; } = new(typeof(CoverPhrase).Assembly);

    public static string Of(string english) => Book.Get(english);

    public static string With(string english, params object?[] values) => Book.Format(english, values);
}
