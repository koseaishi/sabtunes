namespace Sabtunes.App.ViewModels;

/// <summary>
/// One label/value line in the now-playing details.
/// </summary>
/// <param name="Label">What the value is.</param>
/// <param name="Value">The value as shown.</param>
public sealed record DetailRow(string Label, string Value);
