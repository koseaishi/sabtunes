namespace Sabtunes.Core.Application.Hotkeys;

/// <summary>
/// Where a hotkey works.
/// </summary>
public enum HotkeyScope
{
    /// <summary>Only while the main window has the keyboard.</summary>
    InApp,

    /// <summary>In every program.</summary>
    Anywhere,
}
