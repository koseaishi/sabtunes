namespace Sabtunes.App.Messages;

/// <summary>Sent when a plugin changed files in the music folders, so the library looks at them again.</summary>
public sealed record ScanRequestedMessage;
