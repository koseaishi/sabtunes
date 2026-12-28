namespace Sabtunes.App.ViewModels;

/// <summary>
/// One option of a drop-down.
/// </summary>
/// <typeparam name="T">The option's value.</typeparam>
/// <param name="Label">The text shown.</param>
/// <param name="Value">The value.</param>
public sealed record Choice<T>(string Label, T Value);
