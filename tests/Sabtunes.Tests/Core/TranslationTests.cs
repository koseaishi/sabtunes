using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Sabtunes.App.ViewModels;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Core.Application.Hotkeys;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Plugins.Converter;
using Sabtunes.Plugins.CoverSearch;

namespace Sabtunes.Tests.Core;

/// <summary>
/// Every text has a translation in every language. A new text fails here until it has.
/// </summary>
public sealed partial class TranslationTests
{
    private const string CoverSearchFolder = "Sabtunes.Plugins.CoverSearch";
    private const string ConverterFolder = "Sabtunes.Plugins.Converter";
    private const string NowPlayingFolder = "Sabtunes.Plugins.NowPlaying";
    private const string SetupFolder = "Sabtunes.Setup";
    private const int RussianFormCount = 3;

    private static readonly string[] ShownManifestParts = ["name", "description"];

    // Names, which stay as they are.
    private static readonly HashSet<string> Untranslated =
    [
        "Sabtunes", "Aa  Sabtunes", "MusicBee",
        "FLAC", "ALAC", "WAV", "AIFF", "DSD", "APE", "WavPack", "WMA Lossless", "MP3", "AAC", "Ogg Vorbis", "Opus", "WMA",
    ];

    public static TheoryData<string> Languages => new(AppLanguage.All.Except([AppLanguage.English]).Select(language => language.Code));

    [Theory]
    [MemberData(nameof(Languages))]
    public void App_IsTranslated(string language) => AssertComplete(
        Phrase.Book.GetAll(language), FindPhrases(IsOfApp).Concat(CatalogPhrases()), language);

    [Theory]
    [MemberData(nameof(Languages))]
    public void Setup_IsTranslated(string language)
    {
        var translations = JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Join(FindSource(), SetupFolder, $"phrases.{language}.json")))!;

        AssertComplete(
            translations.ToDictionary(pair => pair.Key, pair => new[] { pair.Value }),
            FindPhrases(path => path.Contains(SetupFolder, StringComparison.Ordinal)),
            language);
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void CoverSearch_IsTranslated(string language) => AssertComplete(
        CoverPhrase.Book.GetAll(language), FindPhrases(path => path.Contains(CoverSearchFolder, StringComparison.Ordinal)), language);

    [Theory]
    [MemberData(nameof(Languages))]
    public void Converter_IsTranslated(string language) => AssertComplete(
        ConverterPhrase.Book.GetAll(language),
        FindPhrases(path => path.Contains(ConverterFolder, StringComparison.Ordinal))
            .Concat(TargetFormat.All.SelectMany(format => new[] { format.EnglishName, format.EnglishDescription })),
        language);

    [Fact]
    public void Views_HaveNoTextWithoutATranslation()
    {
        var bare = SourceFiles("*.xaml")
            .Where(path => !path.Contains("Themes", StringComparison.Ordinal))
            .SelectMany(path => BareText().Matches(File.ReadAllText(path)).Select(match => match.Groups["text"].Value))
            .Where(text => !Untranslated.Contains(text));

        Assert.Empty(bare.ToList());
    }

    private static bool IsOfApp(string path) =>
        !new[] { CoverSearchFolder, ConverterFolder, SetupFolder }.Any(folder => path.Contains(folder, StringComparison.Ordinal));

    private static void AssertComplete(IReadOnlyDictionary<string, string[]> translations, IEnumerable<string> phrases, string language)
    {
        var needed = phrases.Where(phrase => !Untranslated.Contains(phrase)).ToHashSet(StringComparer.Ordinal);
        Assert.NotEmpty(needed);
        Assert.Empty(needed.Except(translations.Keys).Order().ToList());
        Assert.Empty(translations.Keys.Except(needed).Order().ToList());
        foreach (var (english, forms) in translations)
        {
            var englishForms = english.Split('|');
            Assert.True(forms.Length == (englishForms.Length > 1 && language == "ru" ? RussianFormCount : 1), english);
            Assert.All(forms, form => Assert.False(string.IsNullOrWhiteSpace(form), english));
            Assert.All(forms, form => Assert.Equal(Placeholders(englishForms[0]), Placeholders(form)));
        }
    }

    private static List<string> Placeholders(string text) => Placeholder().Matches(text).Select(match => match.Value).Distinct().Order().ToList();

    // Texts written down where they are used.
    private static IEnumerable<string> FindPhrases(Func<string, bool> isIncluded)
    {
        foreach (var path in SourceFiles("*.cs").Where(isIncluded))
        {
            var text = File.ReadAllText(path);
            foreach (Match match in PhraseInCode().Matches(text))
            {
                yield return Regex.Unescape(match.Groups["text"].Value);
            }

            foreach (Match match in CountInCode().Matches(text))
            {
                yield return $"{match.Groups["one"].Value}|{match.Groups["many"].Value}";
            }
        }

        foreach (var match in SourceFiles("*.xaml").Where(isIncluded).SelectMany(path => PhraseInXaml().Matches(File.ReadAllText(path))))
        {
            yield return match.Groups["text"].Value.Replace("\\'", "'", StringComparison.Ordinal);
        }
    }

    // Texts of the lists that are shown one entry after another.
    private static IEnumerable<string> CatalogPhrases() =>
    [
        .. ThemeCatalog.Parameters.SelectMany(parameter => new[] { parameter.Section, parameter.Group, parameter.Label, parameter.Tip })
            .Where(text => text.Length > 0),
        .. ThemeCatalog.Parameters.SelectMany(parameter => parameter.Choices).Select(choice => choice.English),
        .. HotkeyCatalog.All.SelectMany(hotkey => new[] { hotkey.Group, hotkey.Title }),
        .. AutoPlaylistPreset.All.Select(preset => preset.English),
        .. AlbumSortOption.All.SelectMany(option => new[] { option.AlbumHint, option.ArtistHint }).OfType<string>(),
        .. FormatChoices.All.Select(choice => choice.English),
        .. AutoRuleEditorViewModel.MoodChoices.Select(choice => choice.English),
        .. AutoRuleEditorViewModel.OrderChoices.Select(choice => choice.English),
        .. AutoRuleEditorViewModel.PlayChoices.Select(choice => choice.English),
        .. AutoRuleEditorViewModel.StarChoices.Concat(SongRatingsViewModel.StarChoices).Where(choice => choice.Value == 0).Select(choice => choice.English),
        "Title", "Artist", "Album artist", "Album", "Genre", "Year", "Track number", "Disc number",
        .. DescribePlugin(CoverSearchFolder),
        .. DescribePlugin(ConverterFolder),
        .. DescribePlugin(NowPlayingFolder),
    ];

    private static List<string> DescribePlugin(string folder)
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Join(FindSource(), folder, "plugin.json")));
        return ShownManifestParts.Select(name => manifest.RootElement.GetProperty(name).GetString() ?? "").ToList();
    }

    private static IEnumerable<string> SourceFiles(string pattern) => Directory
        .EnumerateFiles(FindSource(), pattern, SearchOption.AllDirectories)
        .Where(path => !BuildOutput().IsMatch(path));

    private static string FindSource([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Join(Path.GetDirectoryName(thisFile), "..", "..", "..", "src"));

    [GeneratedRegex("""Phrase\.(Of|With)\(\s*"(?<text>([^"\\]|\\.)*)"[,)]""")]
    private static partial Regex PhraseInCode();

    [GeneratedRegex("""Phrase\.Count\(\s*"(?<one>[^"]*)", "(?<many>[^"]*)",""")]
    private static partial Regex CountInCode();

    [GeneratedRegex(@":Phrase '(?<text>([^'\\]|\\.)*)'")]
    private static partial Regex PhraseInXaml();

    [GeneratedRegex("""\s(?:Text|Content|ToolTip|Header|Title|Tag|AutomationProperties\.Name|Property="(?:Text|Content|ToolTip|Header)" Value)="(?<text>(?!\{|&#x)[^"]*[A-Za-z]{2}[^"]*)"[^>]""")]
    private static partial Regex BareText();

    [GeneratedRegex(@"\{\d")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"[\\/](bin|obj)[\\/]")]
    private static partial Regex BuildOutput();
}
