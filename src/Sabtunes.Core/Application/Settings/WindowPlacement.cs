namespace Sabtunes.Core.Application.Settings;

/// <summary>
/// Where the main window was.
/// </summary>
/// <param name="Left">Left edge, in device-independent pixels.</param>
/// <param name="Top">Top edge, in device-independent pixels.</param>
/// <param name="Width">Width when not maximized.</param>
/// <param name="Height">Height when not maximized.</param>
/// <param name="IsMaximized">Whether the window was maximized.</param>
public sealed record WindowPlacement(double Left, double Top, double Width, double Height, bool IsMaximized);
