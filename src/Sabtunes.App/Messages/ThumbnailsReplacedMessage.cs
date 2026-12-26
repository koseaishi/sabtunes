namespace Sabtunes.App.Messages;

/// <summary>
/// Sent when thumbnails changed on disk and the old ones are out of memory, so loading them again shows the new ones.
/// </summary>
public sealed record ThumbnailsReplacedMessage;
