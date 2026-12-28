namespace Sabtunes.Core.Application.Hotkeys;


/// <summary>
/// A place for one hotkey: every action has one for each scope.
/// </summary>
/// <param name="Action">What the hotkey does.</param>
/// <param name="Scope">Where it works.</param>
public readonly record struct HotkeySlot(HotkeyAction Action, HotkeyScope Scope);
