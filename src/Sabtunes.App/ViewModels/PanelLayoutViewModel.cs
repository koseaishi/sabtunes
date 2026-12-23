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

    /// <summary>Makes the queue taller (positive) or shorter.</summary>
    /// <param name="delta">The change in pixels.</param>
    /// <param name="panelHeight">The height shared by now playing and the queue.</param>
    public void ResizeQueue(double delta, double panelHeight)
    {
        if (panelHeight > 0)
        {
            Nudge(ThemeKeys.QueueShare, delta / panelHeight * PercentScale);
        }
    }

    /// <summary>Stores the theme once a drag ends.</summary>
    public void FinishResize() => _themeService.SaveActive();

    private void Nudge(string key, double delta) =>
        _themeService.Set(key, ThemeCatalog.FormatNumber(_themeService.Current.GetNumber(key) + delta));
}
