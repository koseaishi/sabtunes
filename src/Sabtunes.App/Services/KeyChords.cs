using System.Globalization;
using System.Windows.Input;
using Sabtunes.App.Interop;
using Sabtunes.Core.Application.Hotkeys;

namespace Sabtunes.App.Services;

/// <summary>
/// Turns pressed keys into <see cref="KeyChord"/>s, and those into text for the user.
/// </summary>
internal static class KeyChords
{
    // The high bit marks a dead key, such as an accent waiting for its letter.
    private const uint CharacterMask = 0x7FFFFFFF;

    // Keys with two names in WPF, of which it gives the obscure one.
    private static readonly Dictionary<Key, string> ClearNames = new()
    {
        [Key.Enter] = "Enter",
        [Key.PageUp] = "PageUp",
        [Key.PageDown] = "PageDown",
        [Key.CapsLock] = "CapsLock",
        [Key.PrintScreen] = "PrintScreen",
    };

    private static readonly Dictionary<Key, string> Labels = new()
    {
        [Key.Back] = "Backspace",
        [Key.PageUp] = "Page Up",
        [Key.PageDown] = "Page Down",
        [Key.MediaPlayPause] = "Media Play",
        [Key.MediaNextTrack] = "Media Next",
        [Key.MediaPreviousTrack] = "Media Previous",
        [Key.MediaStop] = "Media Stop",
        [Key.Scroll] = "Scroll Lock",
        [Key.PrintScreen] = "Print Screen",
    };

    /// <summary>Gets the keys that are down.</summary>
    /// <param name="e">The key press.</param>
    /// <returns>The keys, or <see langword="null"/> while only Ctrl, Alt, Shift or Windows is held.</returns>
    public static KeyChord? FromPress(KeyEventArgs e)
    {
        var key = MainKeyOf(e);
        if (key is Key.None or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin
            || IsInputModeKey(key))
        {
            return null;
        }

        return new KeyChord(ModifiersOf(e.KeyboardDevice), ClearNames.GetValueOrDefault(key, key.ToString()));
    }

    /// <summary>Gets the key itself, also when Alt or an input method changed what WPF calls it.</summary>
    /// <param name="e">The key press or release.</param>
    /// <returns>The key.</returns>
    public static Key MainKeyOf(KeyEventArgs e) => e.Key switch
    {
        Key.System => e.SystemKey,
        Key.ImeProcessed => e.ImeProcessedKey,
        Key.DeadCharProcessed => e.DeadCharProcessedKey,
        _ => e.Key,
    };

    /// <summary>Gets the main key.</summary>
    /// <param name="chord">The keys.</param>
    /// <returns>The key, or <see langword="null"/> when there is none with that name.</returns>
    public static Key? KeyOf(KeyChord chord) => Enum.TryParse<Key>(chord.Key, out var key) && Enum.IsDefined(key) ? key : null;

    /// <summary>Writes the keys the way they are printed on the keyboard.</summary>
    /// <param name="chord">The keys.</param>
    /// <returns>The text, such as <c>Ctrl+,</c>.</returns>
    public static string Describe(KeyChord chord) => chord.Format(KeyOf(chord) is { } key ? LabelOf(key) : chord.Key);

    // Half/full width and kana keys on Japanese keyboards: they send another code on every second press.
    private static bool IsInputModeKey(Key key) => key is >= Key.OemAttn and <= Key.OemBackTab;

    private static string LabelOf(Key key)
    {
        if (Labels.TryGetValue(key, out var label))
        {
            return label;
        }

        // Which character these type depends on the keyboard layout.
        var name = ClearNames.GetValueOrDefault(key, key.ToString());
        if (key is >= Key.D0 and <= Key.D9 || name.StartsWith("Oem", StringComparison.Ordinal))
        {
            var character = (char)(NativeMethods.MapVirtualKey((uint)KeyInterop.VirtualKeyFromKey(key), NativeMethods.VirtualKeyToCharacter) & CharacterMask);
            return character > ' ' ? character.ToString(CultureInfo.InvariantCulture) : name;
        }

        return name;
    }

    private static KeyModifiers ModifiersOf(KeyboardDevice keyboard)
    {
        var held = keyboard.Modifiers;
        return (held.HasFlag(ModifierKeys.Control) ? KeyModifiers.Ctrl : 0)
            | (held.HasFlag(ModifierKeys.Alt) ? KeyModifiers.Alt : 0)
            | (held.HasFlag(ModifierKeys.Shift) ? KeyModifiers.Shift : 0)
            | (keyboard.IsKeyDown(Key.LWin) || keyboard.IsKeyDown(Key.RWin) ? KeyModifiers.Win : 0);
    }
}
