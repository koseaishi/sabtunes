using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// One version of an audio file.
/// </summary>
/// <param name="Path">The file.</param>
/// <param name="Stamp">Which version of it.</param>
public sealed record SongFile(string Path, FileStamp Stamp);
