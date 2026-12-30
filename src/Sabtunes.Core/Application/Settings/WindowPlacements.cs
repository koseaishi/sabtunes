namespace Sabtunes.Core.Application.Settings;

/// <summary>
/// Where the main window is in both of its sizes.
/// </summary>
/// <param name="Whole">Where the whole window is, also while it is small.</param>
/// <param name="Small">Where the small window is or last was, or <see langword="null"/> when it never was small.</param>
public sealed record WindowPlacements(WindowPlacement Whole, WindowPlacement? Small);
