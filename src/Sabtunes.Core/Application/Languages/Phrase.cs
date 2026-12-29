using Sabtunes.Plugins;

namespace Sabtunes.Core.Application.Languages;

/// <summary>
/// The app's own texts in the language it is shown in. They are written in English where they are used; the translations are
/// in <c>Languages/phrases.*.json</c>, and a test finds those that are missing.
/// </summary>
public static class Phrase
{
    /// <summary>Gets the translations.</summary>
    public static PhraseBook Book { get; } = new(typeof(Phrase).Assembly);

    /// <summary>Gets a text.</summary>
    /// <param name="english">The text in English.</param>
    /// <returns>The text to show.</returns>
    public static string Of(string english) => Book.Get(english);

    /// <summary>Gets a text with values filled in.</summary>
    /// <param name="english">The text in English, with <c>{0}</c> and so on in place of the values.</param>
    /// <param name="values">The values.</param>
    /// <returns>The text to show.</returns>
    public static string With(string english, params object?[] values) => Book.Format(english, values);

    /// <summary>Gets a text that depends on a number.</summary>
    /// <param name="one">The English text for one, with <c>{0}</c> in place of the number.</param>
    /// <param name="many">The English text for any other number.</param>
    /// <param name="count">The number.</param>
    /// <returns>The text to show.</returns>
    public static string Count(string one, string many, int count) => Book.Count(one, many, count);
}
