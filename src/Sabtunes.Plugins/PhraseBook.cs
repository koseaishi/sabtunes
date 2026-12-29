using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace Sabtunes.Plugins;

/// <summary>
/// The texts of an assembly in the language Sabtunes is shown in. The code has them in English; each other language is an
/// embedded file, <c>phrases.ja.json</c> for Japanese, with a translation for each English text.
/// </summary>
/// <param name="assembly">The assembly with the files.</param>
public sealed class PhraseBook(Assembly assembly)
{
    // Between the two English forms of a text with a number, in the files.
    private const char FormSeparator = '|';

    private readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, string[]>> _languages = new(StringComparer.Ordinal);

    // Of the whole process: WPF keeps the culture of its own thread, and goes back to it after changes made while it waits.
    private static string Language =>
        (CultureInfo.DefaultThreadCurrentUICulture ?? CultureInfo.CurrentUICulture).TwoLetterISOLanguageName;

    /// <summary>Gets every text with a translation.</summary>
    /// <param name="language">The language's two letters, such as <c>ja</c>.</param>
    /// <returns>The translations by English text; empty for a language without a file.</returns>
    public IReadOnlyDictionary<string, string[]> GetAll(string language) => _languages.GetOrAdd(language, Load);

    /// <summary>Gets a text.</summary>
    /// <param name="english">The text in English.</param>
    /// <returns>Its translation, or the English one when there is none.</returns>
    public string Get(string english) => Find(english) is [var text, ..] ? text : english;

    /// <summary>Gets a text with values filled in.</summary>
    /// <param name="english">The text in English, with <c>{0}</c> and so on in place of the values.</param>
    /// <param name="values">The values.</param>
    /// <returns>The text.</returns>
    public string Format(string english, params object?[] values) =>
        string.Format(CultureInfo.CurrentCulture, Get(english), values);

    /// <summary>Gets a text that depends on a number.</summary>
    /// <param name="one">The English text for one, with <c>{0}</c> in place of the number.</param>
    /// <param name="many">The English text for any other number.</param>
    /// <param name="count">The number.</param>
    /// <returns>The text in the form the language has for that number.</returns>
    public string Count(string one, string many, int count)
    {
        var form = Find(string.Concat(one, FormSeparator.ToString(), many)) is { Length: > 0 } forms
            ? forms[Math.Min(PluralForms.Find(Language, count), forms.Length - 1)]
            : count == 1 ? one : many;
        return string.Format(CultureInfo.CurrentCulture, form, count);
    }

    private string[]? Find(string english) => GetAll(Language).GetValueOrDefault(english);

    private IReadOnlyDictionary<string, string[]> Load(string language)
    {
        using var file = assembly.GetManifestResourceStream($"phrases.{language}.json");
        if (file is null)
        {
            return new Dictionary<string, string[]>();
        }

        using var json = JsonDocument.Parse(file);
        return json.RootElement.EnumerateObject().ToDictionary(
            phrase => phrase.Name,
            phrase => phrase.Value.ValueKind == JsonValueKind.Array
                ? phrase.Value.EnumerateArray().Select(form => form.GetString() ?? "").ToArray()
                : [phrase.Value.GetString() ?? ""],
            StringComparer.Ordinal);
    }
}
