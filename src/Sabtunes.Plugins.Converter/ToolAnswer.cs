namespace Sabtunes.Plugins.Converter;

/// <summary>
/// What a command-line program left behind.
/// </summary>
/// <param name="ExitCode">0 when it did what it was asked.</param>
/// <param name="Output">What it answered.</param>
/// <param name="Problems">What it complained about.</param>
internal sealed record ToolAnswer(int ExitCode, string Output, string Problems);
