using System.Collections.Frozen;

namespace Sabtunes.Core.Application.Hotkeys;

/// <summary>
/// The keys held down together with the main key of a hotkey.
/// </summary>
[Flags]
public enum KeyModifiers
{
    /// <summary>None.</summary>
    None = 0,

    /// <summary>The Ctrl key.</summary>
    Ctrl = 1,

    /// <summary>The Alt key.</summary>
    Alt = 2,

    /// <summary>The Shift key.</summary>
    Shift = 4,

    /// <summary>The Windows key.</summary>
    Win = 8,
}

/// <summary>
/// A key combination, such as Ctrl+Alt+Right.
/// </summary>
/// <param name="Modifiers">The keys held down.</param>
/// <param name="Key">The main key, by its WPF name.</param>
public sealed record KeyChord(KeyModifiers Modifiers, string Key)
{
    private const char Separator = '+';
    private const KeyModifiers CommandModifiers = KeyModifiers.Ctrl | KeyModifiers.Alt | KeyModifiers.Win;

    private static readonly KeyModifiers[] WrittenOrder = [KeyModifiers.Win, KeyModifiers.Ctrl, KeyModifiers.Alt, KeyModifiers.Shift];

    private static readonly FrozenSet<string> CharacterKeys =
        new[] { "Space", "Multiply", "Add", "Subtract", "Decimal", "Divide" }.ToFrozenSet(StringComparer.Ordinal);

    private static readonly FrozenSet<string> TextEditingKeys =
        new[] { "Left", "Right", "Up", "Down", "Home", "End", "Back", "Delete", "Insert", "A", "C", "V", "X", "Y", "Z" }
            .ToFrozenSet(StringComparer.Ordinal);

    private static readonly FrozenSet<string> LoneKeys = new[] { "Pause", "Scroll", "PrintScreen" }.ToFrozenSet(StringComparer.Ordinal);

    private static readonly string[] MediaKeyPrefixes = ["Media", "Volume", "Browser", "Launch"];

    /// <summary>
    /// Gets a value indicating whether the keys can be taken from every other program. Letters, arrows, Ctrl+C and
    /// the like cannot: nobody could type, move around or copy any more.
    /// </summary>
    public bool IsUsableAnywhere => HasNoUseInText || (Modifiers & CommandModifiers) switch
    {
        KeyModifiers.None => false,
        KeyModifiers.Ctrl => !TextEditingKeys.Contains(Key),
        _ => true,
    };

    /// <summary>Gets a value indicating whether a text box needs the keys itself, to type or edit.</summary>
    public bool BelongsToTextBox => (Modifiers & CommandModifiers) switch
    {
        KeyModifiers.None => !HasNoUseInText,
        KeyModifiers.Ctrl => TextEditingKeys.Contains(Key),

        // AltGr, which types characters on many keyboards, arrives as Ctrl+Alt.
        KeyModifiers.Ctrl | KeyModifiers.Alt => TypesCharacter,
        _ => false,
    };

    private bool HasNoUseInText => IsFunctionKey
        || LoneKeys.Contains(Key)
        || MediaKeyPrefixes.Any(prefix => Key.StartsWith(prefix, StringComparison.Ordinal));

    private bool IsFunctionKey => Key is ['F', >= '1' and <= '9', ..];

    private bool TypesCharacter => Key.Length == 1
        || Key is ['D', >= '0' and <= '9']
        || Key.StartsWith("Oem", StringComparison.Ordinal)
        || Key.StartsWith("NumPad", StringComparison.Ordinal)
        || CharacterKeys.Contains(Key);

    /// <summary>Reads what <see cref="ToString"/> wrote.</summary>
    /// <param name="text">The text, such as <c>Ctrl+Alt+Right</c>.</param>
    /// <returns>The keys, or <see langword="null"/> when the text is not a key combination.</returns>
    public static KeyChord? Parse(string? text)
    {
        var parts = (text ?? "").Split(Separator, StringSplitOptions.TrimEntries);
        var modifiers = KeyModifiers.None;
        foreach (var part in parts[..^1])
        {
            var modifier = Array.Find(WrittenOrder, known => string.Equals(known.ToString(), part, StringComparison.OrdinalIgnoreCase));
            if (modifier == KeyModifiers.None)
            {
                return null;
            }

            modifiers |= modifier;
        }

        return parts[^1].Length > 0 ? new KeyChord(modifiers, parts[^1]) : null;
    }

    /// <summary>Writes the keys the way the settings file keeps them.</summary>
    /// <returns>The text.</returns>
    public override string ToString() => Format(Key);

    /// <summary>Writes the keys with another name for the main one.</summary>
    /// <param name="keyName">What to call the main key.</param>
    /// <returns>The text.</returns>
    public string Format(string keyName) =>
        string.Join(Separator, WrittenOrder.Where(modifier => Modifiers.HasFlag(modifier)).Select(modifier => modifier.ToString()).Append(keyName));
}
