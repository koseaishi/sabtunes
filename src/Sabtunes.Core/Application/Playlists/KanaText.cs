using System.Text;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Writes kana in Latin letters, as artists do with their own names. Only good for comparing names.
/// </summary>
internal static class KanaText
{
    private const char FirstKatakana = 'ァ';
    private const char LastKatakana = 'ヴ';
    private const int KatakanaOffset = 'ァ' - 'ぁ';
    private const char DoublingSign = 'っ';
    private const char LongVowelSign = 'ー';

    private static readonly Dictionary<char, string> Syllables = new (string Kana, string Latin)[]
    {
        ("あいうえお", "a i u e o"),
        ("かきくけこ", "ka ki ku ke ko"),
        ("さしすせそ", "sa shi su se so"),
        ("たちつてと", "ta chi tsu te to"),
        ("なにぬねの", "na ni nu ne no"),
        ("はひふへほ", "ha hi fu he ho"),
        ("まみむめも", "ma mi mu me mo"),
        ("やゆよ", "ya yu yo"),
        ("らりるれろ", "ra ri ru re ro"),
        ("わをん", "wa o n"),
        ("がぎぐげご", "ga gi gu ge go"),
        ("ざじずぜぞ", "za ji zu ze zo"),
        ("だぢづでど", "da ji zu de do"),
        ("ばびぶべぼ", "ba bi bu be bo"),
        ("ぱぴぷぺぽ", "pa pi pu pe po"),
        ("ゔ", "vu"),
    }
    .SelectMany(row => row.Kana.Zip(row.Latin.Split(' ')))
    .ToDictionary(pair => pair.First, pair => pair.Second);

    // These melt into the syllable before: ki and a small ya are kya, shi and a small yo are sho.
    private static readonly Dictionary<char, char> SmallSyllables = new() { ['ゃ'] = 'a', ['ゅ'] = 'u', ['ょ'] = 'o' };

    // These take the place of the vowel before: fu and a small a are fa, te and a small i are ti.
    private static readonly Dictionary<char, char> SmallVowels =
        new() { ['ぁ'] = 'a', ['ぃ'] = 'i', ['ぅ'] = 'u', ['ぇ'] = 'e', ['ぉ'] = 'o' };

    /// <summary>Writes the kana of a text in Latin letters.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The text; everything but kana stays as it is.</returns>
    public static string ToLatin(string text)
    {
        var latin = new StringBuilder();
        var isDoubling = false;
        foreach (var letter in text.Select(ToHiragana))
        {
            if (SmallSyllables.TryGetValue(letter, out var vowel))
            {
                Melt(latin, vowel);
            }
            else if (SmallVowels.TryGetValue(letter, out vowel))
            {
                latin.Length -= latin.Length > 1 ? 1 : 0;
                latin.Append(vowel);
            }
            else if (letter is not (DoublingSign or LongVowelSign))
            {
                var syllable = Syllables.GetValueOrDefault(letter, letter.ToString());
                latin.Append(isDoubling ? syllable[..1] : "").Append(syllable);
            }

            isDoubling = letter == DoublingSign;
        }

        return latin.ToString();
    }

    private static char ToHiragana(char letter) =>
        letter is >= FirstKatakana and <= LastKatakana ? (char)(letter - KatakanaOffset) : letter;

    private static void Melt(StringBuilder latin, char vowel)
    {
        if (latin.Length > 0 && latin[^1] == 'i')
        {
            latin.Length--;
        }

        // Shi, chi and ji have the y in them already.
        if (latin.Length > 0 && latin[^1] is not ('h' or 'j'))
        {
            latin.Append('y');
        }

        latin.Append(vowel);
    }
}
