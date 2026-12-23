namespace Sabtunes.Core.Application.Library;

/// <summary>
/// The outcome of a library scan.
/// </summary>
/// <param name="FilesFound">Audio files found under the available folders.</param>
/// <param name="TracksUpdated">New or changed files whose tags were stored.</param>
/// <param name="TracksRemoved">Tracks removed because their files are gone.</param>
/// <param name="FilesFailed">Files skipped because their tags could not be read.</param>
/// <param name="Elapsed">How long the scan took.</param>
public sealed record ScanResult(int FilesFound, int TracksUpdated, int TracksRemoved, int FilesFailed, TimeSpan Elapsed);
