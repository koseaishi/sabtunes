using CommunityToolkit.Mvvm.Input;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// Resizing and folding the main window's panels: the new layout goes into the theme, so the Theme Studio, undo
/// and saved themes all see it.
/// </summary>
public sealed partial class PanelLayoutViewModel
{
    private const double PercentScale = 100;

    // How far past its narrowest the right panel has to be dragged to fold away.
    private const double FoldDistance = 100;

    private readonly ThemeService _themeService;

    // The width to come back with when a drag ends up folding the panel.
    private string? _rightPanelWidthBeforeDrag;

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

    /// <summary>Remembers the right panel's width before its edge is dragged.</summary>
    public void BeginRightPanelResize() =>
        _rightPanelWidthBeforeDrag = _themeService.Current.GetValue(ThemeKeys.RightPanelWidth);

    /// <summary>Tells whether the right panel's edge is dragged so far past its narrowest that it should fold away.</summary>
    /// <param name="distancePastEdge">How far the pointer is to the right of the panel's edge.</param>
    /// <returns><see langword="true"/> to fold it.</returns>
    public bool IsDraggedToFold(double distancePastEdge) =>
        distancePastEdge >= FoldDistance
        && _themeService.Current.GetNumber(ThemeKeys.RightPanelWidth) <= ThemeCatalog.Get(ThemeKeys.RightPanelWidth).Minimum;

    /// <summary>Folds the now playing and queue panel into the player bar.</summary>
    public void FoldRightPanel() => SetRightPanelShown(bool.FalseString);

    /// <summary>Gets the theme as <see cref="FoldRightPanelAfterDrag"/> will leave it.</summary>
    /// <returns>The theme.</returns>
    public Theme PreviewFoldAfterDrag()
    {
        var folded = _themeService.Current.With(ThemeKeys.ShowRightPanel, bool.FalseString);
        return _rightPanelWidthBeforeDrag is { } width ? folded.With(ThemeKeys.RightPanelWidth, width) : folded;
    }

    /// <summary>Folds the panel after its edge was dragged, keeping the width from before the drag to come back with.</summary>
    public void FoldRightPanelAfterDrag()
    {
        FoldRightPanel();
        if (_rightPanelWidthBeforeDrag is { } width)
        {
            _themeService.Set(ThemeKeys.RightPanelWidth, width);
            _themeService.SaveActive();
        }
    }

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

    [RelayCommand]
    private void UnfoldRightPanel() => SetRightPanelShown(bool.TrueString);

    private void SetRightPanelShown(string value)
    {
        _themeService.Set(ThemeKeys.ShowRightPanel, value);
        _themeService.SaveActive();
    }

    private void Nudge(string key, double delta) =>
        _themeService.Set(key, ThemeCatalog.FormatNumber(_themeService.Current.GetNumber(key) + delta));
}
