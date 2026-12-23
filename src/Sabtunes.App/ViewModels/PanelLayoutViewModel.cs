using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// Dragging a panel edge in the main window: the new size goes into the theme, so the Theme Studio, undo
/// and saved themes all see it.
/// </summary>
public sealed class PanelLayoutViewModel
{
    private const double PercentScale = 100;

    private readonly ThemeService _themeService;

    public PanelLayoutViewModel(ThemeService themeService)
    {
        _themeService = themeService;
    }

    /// <summary>Widens (positive) or narrows the playlists sidebar.</summary>
    /// <param name="delta">The change in pixels.</param>
    public void ResizeSidebar(double delta) => Nudge(ThemeKeys.SidebarWidth, delta);

    /// <summary>Widens (positive) or narrows the album panel.</summary>
    /// <param name="delta">The change in pixels.</param>
    public void ResizeAlbumPanel(double delta) => Nudge(ThemeKeys.AlbumPanelWidth, delta);

    /// <summary>Widens (positive) or narrows the now playing and queue panel.</summary>
    /// <param name="delta">The change in pixels.</param>
    public void ResizeRightPanel(double delta) => Nudge(ThemeKeys.RightPanelWidth, delta);

    /// <summary>Gives the queue a new height.</summary>
    /// <remarks>
    /// Takes the height, not a change: now playing has a largest size, so the queue can be taller than its
    /// stored share, and adding changes to that share would leave a dead zone in the drag.
    /// </remarks>
    /// <param name="queueHeight">The wanted height in pixels.</param>
    /// <param name="sharedHeight">The height shared by now playing and the queue.</param>
    public void ResizeQueue(double queueHeight, double sharedHeight)
    {
        if (sharedHeight > 0)
        {
            _themeService.Set(ThemeKeys.QueueShare, ThemeCatalog.FormatNumber(queueHeight / sharedHeight * PercentScale));
        }
    }

    /// <summary>Stores the theme once a drag ends.</summary>
    public void FinishResize() => _themeService.SaveActive();

    private void Nudge(string key, double delta) =>
        _themeService.Set(key, ThemeCatalog.FormatNumber(_themeService.Current.GetNumber(key) + delta));
}
