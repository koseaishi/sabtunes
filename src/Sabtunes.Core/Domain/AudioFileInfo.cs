namespace Sabtunes.Core.Domain;

/// <summary>
/// An audio file found on disk, before its tags are read.
/// </summary>
/// <param name="Path">The full normalized file path.</param>
/// <param name="Stamp">The size and modification time used to detect changes.</param>
public sealed record AudioFileInfo(string Path, FileStamp Stamp);
