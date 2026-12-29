namespace Sabtunes.Plugins.Converter;

/// <summary>
/// The plugin's texts in the language Sabtunes is shown in; the translations are in <c>phrases.*.json</c>.
/// </summary>
internal static class ConverterPhrase
{
    public static PhraseBook Book { get; } = new(typeof(ConverterPhrase).Assembly);

    public static string Of(string english) => Book.Get(english);

    public static string With(string english, params object?[] values) => Book.Format(english, values);

    public static string Count(string one, string many, int count) => Book.Count(one, many, count);
}
