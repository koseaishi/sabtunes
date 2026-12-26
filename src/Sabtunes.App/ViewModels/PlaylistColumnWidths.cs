namespace Sabtunes.App.ViewModels;

/// <summary>
/// The widths of the columns of an open playlist that can be resized, in pixels.
/// </summary>
/// <param name="Title">The title column.</param>
/// <param name="Album">The album column.</param>
/// <param name="Plays">The play count column.</param>
/// <param name="Length">The song length column.</param>
public sealed record PlaylistColumnWidths(double Title, double Album, double Plays, double Length);
