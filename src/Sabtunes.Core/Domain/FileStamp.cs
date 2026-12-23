namespace Sabtunes.Core.Domain;

/// <summary>
/// The values that tell whether a file changed since the last scan.
/// </summary>
/// <param name="SizeBytes">The file size in bytes.</param>
/// <param name="ModifiedUtc">The last write time (UTC).</param>
public readonly record struct FileStamp(long SizeBytes, DateTime ModifiedUtc);
