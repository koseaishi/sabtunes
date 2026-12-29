namespace Sabtunes.Plugins.Converter;

/// <summary>
/// What all songs of one run have in common.
/// </summary>
/// <param name="Format">What they become.</param>
/// <param name="Folder">Where the new files go.</param>
internal sealed record ConversionJob(TargetFormat Format, string Folder);
