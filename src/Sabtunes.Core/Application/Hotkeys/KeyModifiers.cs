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
