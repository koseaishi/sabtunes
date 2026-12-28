namespace Sabtunes.Core.Application.Hotkeys;

/// <summary>
/// One action in the list of hotkeys.
/// </summary>
/// <param name="Action">The action.</param>
/// <param name="Group">The heading it is listed under.</param>
/// <param name="Title">What it does.</param>
/// <param name="InApp">The keys it starts out with inside Sabtunes, or <see langword="null"/> for none.</param>
/// <param name="Anywhere">The keys it starts out with in every program, or <see langword="null"/> for none.</param>
public sealed record HotkeyDefinition(HotkeyAction Action, string Group, string Title, KeyChord? InApp, KeyChord? Anywhere)
{
    /// <summary>Gets a value indicating whether holding the keys down keeps going.</summary>
    public bool Repeats { get; init; }

    /// <summary>Gets the keys the action starts out with.</summary>
    /// <param name="scope">Where they work.</param>
    /// <returns>The keys, or <see langword="null"/> for none.</returns>
    public KeyChord? DefaultFor(HotkeyScope scope) => scope == HotkeyScope.InApp ? InApp : Anywhere;
}
