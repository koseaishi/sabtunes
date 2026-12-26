namespace Sabtunes.App.Messages;

/// <summary>Sent after tags in music files were changed, so the library reads them again.</summary>
/// <param name="HasNewCover">Whether the covers in the files were changed too.</param>
public sealed record TagsChangedMessage(bool HasNewCover);
