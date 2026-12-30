using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.App.Theming;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// Resizing and folding the main window's panels: the new layout goes into the theme, so the Theme Studio, undo
/// and saved themes all see it.
/// </summary>
public sealed partial class PanelLayoutViewModel : ObservableObject, IDisposable
{
    private const double PercentScale = 100;

    // How far past its narrowest the right panel has to be dragged to fold away, or past its widest to fill the window.
    private const double PastEndDistance = 100;

    // What dragging leaves of a playlist's title and album.
    private const double MinPlaylistTextWidth = 60;

    private readonly ThemeService _themeService;
    private readonly NowPlayingPageViewModel _nowPlaying;

    // The width to come back with when a drag ends up folding the panel or opening the page.
    private string? _rightPanelWidthBeforeDrag;

    public PanelLayoutViewModel(ThemeService themeService, NowPlayingPageViewModel nowPlaying)
    {
        _nowPlaying = nowPlaying;
        _themeService = themeService;
        _themeService.ThemeChanged += OnThemeChanged;
    }

    /// <summary>Gets whether playlists are shown as large covers. In a narrow panel they are a list either way.</summary>
    public bool IsPlaylistGrid => ThemeResources.IsPlaylistGrid(_themeService.Current);

    public void Dispose() => _themeService.ThemeChanged -= OnThemeChanged;

    /// <summary>Widens (positive) or narrows the playlists panel.</summary>
    /// <param name="distance">How far the pointer is to the right of the panel's edge.</param>
    /// <param name="shownWidth">The panel's width as last laid out.</param>
    /// <param name="widest">The widest it can be in the window as it is.</param>
    public void ResizeLibraryPanel(double distance, double shownWidth, double widest) =>
        Resize(ThemeKeys.LibraryPanelWidth, distance, shownWidth, widest);

    /// <summary>Opens or closes the playlists panel.</summary>
    public void ToggleLibraryPanel() => Toggle(ThemeKeys.ShowLibraryPanel);

    /// <summary>Widens (positive) or narrows the album panel.</summary>
    /// <param name="distance">How far the pointer is to the right of the panel's edge.</param>
    /// <param name="shownWidth">The panel's width as last laid out.</param>
    /// <param name="widest">The widest it can be in the window as it is.</param>
    public void ResizeAlbumPanel(double distance, double shownWidth, double widest) =>
        Resize(ThemeKeys.AlbumPanelWidth, distance, shownWidth, widest);

    /// <summary>Remembers the right panel's width before its edge is dragged.</summary>
    public void BeginRightPanelResize() =>
        _rightPanelWidthBeforeDrag = _themeService.Current.GetValue(ThemeKeys.RightPanelWidth);

    /// <summary>Tells whether the right panel's edge is dragged so far past its narrowest that it should fold away.</summary>
    /// <param name="distancePastEdge">How far the pointer is to the right of the panel's edge.</param>
    /// <returns><see langword="true"/> to fold it.</returns>
    public bool IsDraggedToFold(double distancePastEdge) =>
        distancePastEdge >= PastEndDistance
        && _themeService.Current.GetNumber(ThemeKeys.RightPanelWidth) <= ThemeCatalog.Get(ThemeKeys.RightPanelWidth).Minimum;

    /// <summary>Widens (positive) or narrows the right panel, up to where its cover stops growing.</summary>
    /// <param name="distance">How far the pointer is to the left of the panel's edge.</param>
    /// <param name="roomForCover">How much wider the cover can still get.</param>
    /// <param name="shownWidth">The panel's width as last laid out.</param>
    /// <returns><see langword="true"/> when the pointer is so far past the widest panel that the page opened instead.</returns>
    public bool WidenRightPanel(double distance, double roomForCover, double shownWidth)
    {
        var room = Math.Min(roomForCover, ThemeCatalog.Get(ThemeKeys.RightPanelWidth).Maximum - shownWidth);
        if (distance - Math.Max(0, room) >= PastEndDistance)
        {
            RestoreRightPanelWidth();
            _nowPlaying.Open();
            return true;
        }

        Resize(ThemeKeys.RightPanelWidth, distance, shownWidth, shownWidth + roomForCover);
        return false;
    }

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
        RestoreRightPanelWidth();
    }

    private void RestoreRightPanelWidth()
    {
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

    /// <summary>Moves the line between a playlist's title and album columns.</summary>
    /// <param name="widths">The columns before the move.</param>
    /// <param name="distance">How far to the right.</param>
    public void MovePlaylistAlbumEdge(PlaylistColumnWidths widths, double distance)
    {
        ArgumentNullException.ThrowIfNull(widths);

        var shared = widths.Title + widths.Album;
        if (shared <= 0)
        {
            return;
        }

        var album = Limit(widths.Album - distance, SmallestText(widths.Album), shared - SmallestText(widths.Title));
        _themeService.SetTogether(AlbumShare(album, shared));
    }

    /// <summary>Moves the line between a playlist's album and play count columns. The title keeps its width.</summary>
    /// <param name="widths">The columns before the move.</param>
    /// <param name="distance">How far to the right.</param>
    public void MovePlaylistPlaysEdge(PlaylistColumnWidths widths, double distance)
    {
        ArgumentNullException.ThrowIfNull(widths);

        if (widths.Title + widths.Album <= 0)
        {
            return;
        }

        // The album's share has limits of its own; past them the title would have to give way.
        var share = ThemeCatalog.Get(ThemeKeys.PlaylistAlbumShare);
        var narrowest = Math.Max(SmallestText(widths.Album), widths.Title * share.Minimum / (PercentScale - share.Minimum));
        var widest = widths.Title * share.Maximum / (PercentScale - share.Maximum);

        var limits = ThemeCatalog.Get(ThemeKeys.PlaylistPlaysWidth);
        var both = widths.Album + widths.Plays;
        var plays = Math.Round(Limit(
            widths.Plays - distance, Math.Max(limits.Minimum, both - widest), Math.Min(limits.Maximum, both - narrowest)));
        _themeService.SetTogether(
            AlbumShare(both - plays, widths.Title + both - plays), (ThemeKeys.PlaylistPlaysWidth, ThemeCatalog.FormatNumber(plays)));
    }

    /// <summary>Moves the line between a playlist's play count and song length columns. The others stay.</summary>
    /// <param name="widths">The columns before the move.</param>
    /// <param name="distance">How far to the right.</param>
    public void MovePlaylistLengthEdge(PlaylistColumnWidths widths, double distance)
    {
        ArgumentNullException.ThrowIfNull(widths);

        var playsLimits = ThemeCatalog.Get(ThemeKeys.PlaylistPlaysWidth);
        var limits = ThemeCatalog.Get(ThemeKeys.PlaylistLengthWidth);
        var both = widths.Plays + widths.Length;
        var length = Math.Round(Limit(
            widths.Length - distance,
            Math.Max(limits.Minimum, both - playsLimits.Maximum),
            Math.Min(limits.Maximum, both - playsLimits.Minimum)));
        _themeService.SetTogether(
            (ThemeKeys.PlaylistPlaysWidth, ThemeCatalog.FormatNumber(both - length)),
            (ThemeKeys.PlaylistLengthWidth, ThemeCatalog.FormatNumber(length)));
    }

    /// <summary>Stores the theme once a drag ends.</summary>
    public void FinishResize() => _themeService.SaveActive();

    // It would come up behind the page.
    [RelayCommand]
    private void UnfoldRightPanel()
    {
        _nowPlaying.Close();
        SetRightPanelShown(bool.TrueString);
    }

    private void SetRightPanelShown(string value)
    {
        _themeService.Set(ThemeKeys.ShowRightPanel, value);
        _themeService.SaveActive();
    }

    [RelayCommand]
    private void TogglePlaylistGrid()
    {
        var theme = _themeService.Current;
        if (IsPlaylistGrid)
        {
            _themeService.Set(ThemeKeys.PlaylistGrid, bool.FalseString);
        }
        else
        {
            // A panel too narrow for a grid is widened, or asking for one would change nothing.
            var width = Math.Max(theme.GetNumber(ThemeKeys.LibraryPanelWidth), ThemeResources.PlaylistGridWidth(theme));
            _themeService.SetTogether(
                (ThemeKeys.PlaylistGrid, bool.TrueString), (ThemeKeys.LibraryPanelWidth, ThemeCatalog.FormatNumber(width)));
        }

        _themeService.SaveActive();
    }

    private void Toggle(string key)
    {
        _themeService.Set(key, (!_themeService.Current.GetToggle(key)).ToString());
        _themeService.SaveActive();
    }

    private void OnThemeChanged(object? sender, EventArgs e) => OnPropertyChanged(nameof(IsPlaylistGrid));

    private static (string Key, string Value) AlbumShare(double album, double shared) =>
        (ThemeKeys.PlaylistAlbumShare, ThemeCatalog.FormatNumber(album / shared * PercentScale));

    // A column that is narrower already, in a small window, stays as it is instead of jumping to the minimum.
    private static double SmallestText(double width) => Math.Min(MinPlaylistTextWidth, width);

    // Unlike Math.Clamp, for limits that can cross when there is hardly any room.
    private static double Limit(double value, double minimum, double maximum) => Math.Max(minimum, Math.Min(maximum, value));

    // From what is shown, not from the width it was given: in a narrow window a panel can be narrower than that, and gets
    // its width back when there is room again.
    private void Resize(string key, double distance, double shownWidth, double widest)
    {
        if (distance < 0 || shownWidth < widest)
        {
            _themeService.Set(key, ThemeCatalog.FormatNumber(Math.Min(shownWidth + distance, Math.Max(shownWidth, widest))));
        }
    }
}
