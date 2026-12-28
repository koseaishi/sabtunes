namespace Sabtunes.App.Messages;

/// <summary>Sent when the library should look at the music folders again: a plugin changed files there, or the user asked for it.</summary>
/// <param name="Ended">Called once that scan is over, also when it was cancelled or failed.</param>
public sealed record ScanRequestedMessage(Action? Ended = null);
