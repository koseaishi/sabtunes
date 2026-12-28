namespace Sabtunes.Core.Application.Appearance;

/// <summary>
/// One named option of a <see cref="ThemeParameterKind.Choice"/> parameter.
/// </summary>
/// <param name="Value">The value stored in theme files.</param>
/// <param name="Label">The text shown in the Theme Studio.</param>
public sealed record ThemeChoice(string Value, string Label);
