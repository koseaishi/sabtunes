using System.Globalization;

namespace Sabtunes.Core.Application.Languages;

/// <summary>
/// A language Sabtunes can be shown in.
/// </summary>
/// <param name="Code">Its two letters.</param>
/// <param name="Name">What it calls itself.</param>
public sealed record AppLanguage(string Code, string Name)
{
    // The display language of Windows. Read before Use replaces it: creating any language runs this first.
    private static readonly string WindowsCode = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

    /// <summary>Gets the language the texts are written in.</summary>
    public static AppLanguage English { get; } = new("en", "English");

    /// <summary>Gets every language.</summary>
    public static IReadOnlyList<AppLanguage> All { get; } = [English, new("ja", "日本語"), new("ru", "Русский")];

    /// <summary>Gets the language in use.</summary>
    public static AppLanguage Current =>
        FindOrEnglish((CultureInfo.DefaultThreadCurrentUICulture ?? CultureInfo.CurrentUICulture).TwoLetterISOLanguageName);

    /// <summary>Finds the language to start with.</summary>
    /// <param name="code">What the user picked, or empty for the language of Windows.</param>
    /// <returns>The language; English when Sabtunes does not know the other.</returns>
    public static AppLanguage Find(string code) =>
        FindOrEnglish(string.IsNullOrEmpty(code) ? WindowsCode : code);

    /// <summary>Shows all texts asked for from now on in this language. Numbers and dates stay as Windows has them.</summary>
    public void Use() => CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo(Code);

    private static AppLanguage FindOrEnglish(string code) => All.FirstOrDefault(language => language.Code == code) ?? English;
}
