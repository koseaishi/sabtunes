namespace Sabtunes.App.ViewModels.Settings;

/// <summary>
/// Actions under one heading.
/// </summary>
/// <param name="Title">The heading.</param>
/// <param name="Rows">The actions.</param>
public sealed record HotkeyGroup(string Title, IReadOnlyList<HotkeyRowViewModel> Rows);
