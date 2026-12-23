namespace Sabtunes.Core.Application.Library;

/// <summary>
/// Progress of a library pass (reading tags, or updating artwork).
/// </summary>
/// <param name="Processed">Items processed so far.</param>
/// <param name="Total">Items to process in this pass.</param>
public readonly record struct ScanProgress(int Processed, int Total);
