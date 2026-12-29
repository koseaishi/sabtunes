using System.Globalization;
using System.Reflection;
using System.Runtime.Serialization.Json;

namespace Sabtunes.Setup;

/// <summary>
/// The texts of the setup in the display language of Windows, as the app's at its first start.
/// </summary>
internal static class Phrase
{
    private static readonly Dictionary<string, string> Translations = Load();

    /// <summary>Gets a text.</summary>
    /// <param name="english">The text in English.</param>
    /// <returns>The translation, or the English text when Sabtunes does not know the language.</returns>
    public static string Of(string english) => Translations.TryGetValue(english, out var translated) ? translated : english;

    private static Dictionary<string, string> Load()
    {
        var name = $"phrases.{CultureInfo.CurrentUICulture.TwoLetterISOLanguageName}.json";
        using var file = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        if (file is null)
        {
            return [];
        }

        var settings = new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true };
        return (Dictionary<string, string>)new DataContractJsonSerializer(typeof(Dictionary<string, string>), settings).ReadObject(file);
    }
}
