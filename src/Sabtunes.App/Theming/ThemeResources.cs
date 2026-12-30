using System.Windows;
using System.Windows.Media;
using Sabtunes.App.Controls;
using Sabtunes.Core.Application.Appearance;
using WpfToolkit.Controls;

namespace Sabtunes.App.Theming;

/// <summary>
/// Turns theme values into the WPF resources the views use through <c>DynamicResource</c>.
/// One theme value can feed several resources (a tile's size depends on its cover, padding and text).
/// </summary>
internal static class ThemeResources
{
    // Rows and chips keep fixed side padding; the theme sets the vertical part.
    private const double RowSidePadding = 8;

    // Beside the lists in the playlists panel, as in LibraryPanel.xaml.
    private const double LibraryPanelSidePadding = 8;

    // Of the album covers.
    private const double PlaylistCoverScale = 0.75;

    private const double BarSidePadding = 12;
    private const double BarFoldButtonWidth = 36;

    // A wider panel than this would leave no room for the timeline in the narrowest window, at the default sizes of
    // the volume meter and play button. Whatever those are larger is taken off.
    private const double WidestBarSongPart = 560;

    private const double SliderHitHeight = 20;

    // On a wave the marker is a line from top to bottom, and a wide one would hide the music under it.
    private const double WidestWaveMarker = 2;

    private const double VolumeMeterClearance = 2;
    private const double PlayIconScale = 0.55;

    // The width IconButtonStyle gives a button, and where PlayAlbumIcon begins as a share of the icon's width.
    private const double IconButtonWidth = 36;
    private const double PlayAlbumIconStart = 7.2 / 24;

    // How much of the text colour softens the accent colour of an icon under the pointer.
    private const float AccentHoverSoftness = 0.35f;

    private const double AlbumButtonsGap = 4;
    private const double ThinScrollBarScale = 0.4;
    private const double MinimumThinScrollBar = 3;
    private const double PercentScale = 100;

    // Fits two lines but not three, for fonts with a line spacing between 1.07 and 1.6.
    private const double TwoLinesPerFontSize = 3.2;

    // Beside a cover that fills the window, the title would look lost at the size it has in the panel.
    private const double PageTitleScale = 1.4;

    // The scrollbar template keeps this much space between the thumb and the edge.
    private const double ScrollBarInset = 2;

    /// <summary>Gets every resource the theme drives, with how to build it from a theme.</summary>
    public static IReadOnlyList<(string Key, Func<Theme, object> Create)> All { get; } =
    [
        // Colours
        ("WindowBackgroundBrush", theme => Brush(theme, ThemeKeys.WindowColor)),
        ("TitleBarBrush", theme => Brush(theme, ThemeKeys.TitleBarColor)),
        ("ToolbarBackgroundBrush", theme => Brush(theme, ThemeKeys.BarColor)),
        ("PanelBackgroundBrush", theme => Brush(theme, ThemeKeys.PanelColor)),
        ("SeparatorBrush", theme => Brush(theme, ThemeKeys.SeparatorColor)),
        ("TilePlaceholderBrush", theme => Brush(theme, ThemeKeys.TilePlaceholderColor)),
        ("PrimaryTextBrush", theme => Brush(theme, ThemeKeys.TextColor)),
        ("SecondaryTextBrush", theme => Brush(theme, ThemeKeys.MutedTextColor)),
        ("AccentBrush", theme => Brush(theme, ThemeKeys.AccentColor)),
        ("AccentHoverBrush", AccentHoverBrush),
        ("SearchMatchBrush", theme => Brush(theme, ThemeKeys.SearchMatchColor)),
        ("SelectionBoxFillBrush", theme => Brush(theme, ThemeKeys.SelectionBoxFillColor)),
        ("SelectionBoxBorderBrush", theme => Brush(theme, ThemeKeys.SelectionBoxBorderColor)),
        ("ControlBackgroundBrush", theme => Brush(theme, ThemeKeys.ControlColor)),
        ("ControlBorderBrush", theme => Brush(theme, ThemeKeys.ControlBorderColor)),
        ("HoverBackgroundBrush", theme => Brush(theme, ThemeKeys.HoverColor)),
        ("SelectedBackgroundBrush", theme => Brush(theme, ThemeKeys.SelectedColor)),
        ("MenuBackgroundBrush", theme => Brush(theme, ThemeKeys.MenuColor)),
        ("SliderFillBrush", theme => Brush(theme, ThemeKeys.SliderFillColor)),
        ("SliderTrackBrush", theme => Brush(theme, ThemeKeys.SliderTrackColor)),
        ("SliderKnobBrush", theme => Brush(theme, ThemeKeys.SliderKnobColor)),
        ("WaveRestBrush", theme => Brush(theme, ThemeKeys.WaveRestColor)),
        ("WaveBassBrush", theme => Brush(theme, ThemeKeys.WaveBassColor)),
        ("WaveMiddleBrush", theme => Brush(theme, ThemeKeys.WaveMiddleColor)),
        ("WaveTrebleBrush", theme => Brush(theme, ThemeKeys.WaveTrebleColor)),
        ("ScrollThumbBrush", theme => Brush(theme, ThemeKeys.ScrollThumbColor)),
        ("ScrollThumbHoverBrush", theme => Brush(theme, ThemeKeys.ScrollThumbHoverColor)),
        ("ScrollTrackBrush", theme => Brush(theme, ThemeKeys.ScrollTrackColor)),
        ("CaptionHoverBrush", theme => Brush(theme, ThemeKeys.CaptionHoverColor)),
        ("CloseHoverBrush", theme => Brush(theme, ThemeKeys.CloseHoverColor)),

        // Text
        ("UiFontFamily", theme => new FontFamily(theme.GetValue(ThemeKeys.UiFont))),
        ("BaseFontSize", theme => theme.GetNumber(ThemeKeys.BaseFontSize)),
        ("TitleFontWeight", theme => Weight(theme, ThemeKeys.TitleWeight)),
        ("TileTitleFontSize", theme => theme.GetNumber(ThemeKeys.TileTitleSize)),
        ("TileTitleFontWeight", theme => Weight(theme, ThemeKeys.TileTitleWeight)),
        ("TileSubtitleFontSize", theme => theme.GetNumber(ThemeKeys.TileSubtitleSize)),
        ("AlbumTitleFontSize", theme => theme.GetNumber(ThemeKeys.AlbumTitleSize)),
        ("NowPlayingTitleFontSize", theme => theme.GetNumber(ThemeKeys.NowPlayingTitleSize)),
        ("NowPlayingTitleMaxHeight", theme => theme.GetNumber(ThemeKeys.NowPlayingTitleSize) * TwoLinesPerFontSize),
        ("NowPlayingPageTitleFontSize", theme => PageTitleSize(theme)),
        ("NowPlayingPageTitleMaxHeight", theme => PageTitleSize(theme) * TwoLinesPerFontSize),
        ("NowPlayingArtistFontSize", theme => theme.GetNumber(ThemeKeys.NowPlayingArtistSize)),
        ("HeaderFontSize", theme => theme.GetNumber(ThemeKeys.HeaderSize)),

        // Album grid
        ("TileArtSize", theme => theme.GetNumber(ThemeKeys.GridArtSize)),
        ("AlbumTileSize", AlbumTileSize),
        ("ArtistTileSize", ArtistTileSize),
        ("TilePadding", theme => new Thickness(theme.GetNumber(ThemeKeys.GridTilePadding))),
        ("AlbumGridPadding", theme => new Thickness(theme.GetNumber(ThemeKeys.GridPadding))),
        ("AlbumGridSpacingMode", theme => Enum.Parse<SpacingMode>(theme.GetValue(ThemeKeys.GridSpacing))),
        ("TileCornerRadius", theme => Corner(theme, ThemeKeys.GridTileCorner)),
        ("TileArtCornerRadius", theme => Corner(theme, ThemeKeys.GridArtCorner)),
        ("TileTextMargin", theme => new Thickness(0, theme.GetNumber(ThemeKeys.GridTextGap), 0, 0)),
        ("TileTitleVisibility", theme => Visible(theme, ThemeKeys.GridShowTitle)),
        ("TileSubtitleVisibility", theme => Visible(theme, ThemeKeys.GridShowSubtitle)),
        ("GroupHeaderFontSize", theme => theme.GetNumber(ThemeKeys.GridGroupHeaderSize)),
        ("GroupHeaderMargin", theme => new Thickness(
            theme.GetNumber(ThemeKeys.GridTilePadding), theme.GetNumber(ThemeKeys.GridGroupGap), 0, 2)),

        // Layout
        ("TitleBarHeight", theme => theme.GetNumber(ThemeKeys.TitleBarHeight)),
        ("ToolbarPadding", theme => BarPadding(theme, ThemeKeys.ToolbarPadding)),
        ("FoldersVisibility", theme => Visible(theme, ThemeKeys.ShowFolders)),
        ("LibraryPanelVisibility", theme => Visible(theme, ThemeKeys.ShowLibraryPanel)),
        ("LibraryPanelWidth", theme => theme.GetNumber(ThemeKeys.LibraryPanelWidth)),
        ("PlaylistCoverSize", theme => PlaylistCoverSize(theme)),
        ("AlbumPanelWidth", theme => theme.GetNumber(ThemeKeys.AlbumPanelWidth)),
        ("AlbumButtonsMargin", AlbumButtonsMargin),
        ("AlbumCoverSize", theme => theme.GetNumber(ThemeKeys.AlbumCoverSize)),
        ("RightPanelWidth", theme => new GridLength(theme.GetToggle(ThemeKeys.ShowRightPanel) ? theme.GetNumber(ThemeKeys.RightPanelWidth) : 0)),
        ("PageQueueWidth", theme => theme.GetNumber(ThemeKeys.RightPanelWidth)),
        ("RightPanelVisibility", theme => Visible(theme, ThemeKeys.ShowRightPanel)),
        ("BarSongWidth", theme => BarSongWidth(theme)),
        ("BarSongSlotWidth", theme => theme.GetToggle(ThemeKeys.ShowRightPanel) ? 0d : BarSongWidth(theme)),
        ("BarFoldButtonWidth", _ => BarFoldButtonWidth),
        ("BarSongVisibility", theme => theme.GetToggle(ThemeKeys.ShowRightPanel) ? Visibility.Collapsed : Visibility.Visible),
        ("RightPanelMinWidth", _ => ThemeCatalog.Get(ThemeKeys.RightPanelWidth).Minimum),
        ("RightPanelMaxWidth", _ => ThemeCatalog.Get(ThemeKeys.RightPanelWidth).Maximum),
        ("NowPlayingRowHeight", theme => new GridLength(PercentScale - theme.GetNumber(ThemeKeys.QueueShare), GridUnitType.Star)),
        ("QueueRowHeight", theme => new GridLength(theme.GetNumber(ThemeKeys.QueueShare), GridUnitType.Star)),
        ("PanelPadding", theme => new Thickness(theme.GetNumber(ThemeKeys.PanelPadding))),
        ("CoverCornerRadius", theme => Corner(theme, ThemeKeys.CoverCorner)),
        ("QualityBadgeVisibility", theme => Visible(theme, ThemeKeys.ShowQualityBadge)),
        ("DetailsVisibility", theme => Visible(theme, ThemeKeys.ShowDetails)),
        ("VolumeWidth", theme => new GridLength(theme.GetNumber(ThemeKeys.VolumeWidth))),
        ("TransportPadding", theme => BarPadding(theme, ThemeKeys.TransportPadding)),
        ("SoundPictureHeight", theme => theme.GetNumber(ThemeKeys.SoundPictureHeight)),
        ("SoundPictureKind", theme => Enum.Parse<SoundPictureKind>(theme.GetValue(ThemeKeys.SoundPictureKind))),
        ("SoundPictureColors", theme => Enum.Parse<SoundPictureColors>(theme.GetValue(ThemeKeys.SoundPictureColors))),
        ("ControlCornerRadius", theme => Corner(theme, ThemeKeys.ControlCorner)),
        ("MenuCornerRadius", theme => Corner(theme, ThemeKeys.MenuCorner)),
        ("BadgeCornerRadius", theme => Corner(theme, ThemeKeys.BadgeCorner)),

        // Lists
        ("RowPadding", theme => new Thickness(RowSidePadding, theme.GetNumber(ThemeKeys.RowPadding), RowSidePadding, theme.GetNumber(ThemeKeys.RowPadding))),
        ("RowCornerRadius", theme => Corner(theme, ThemeKeys.RowCorner)),
        ("NumberColumnWidth", theme => new GridLength(theme.GetNumber(ThemeKeys.NumberColumnWidth))),
        ("PlaylistTitleColumnWidth", theme => new GridLength(PercentScale - theme.GetNumber(ThemeKeys.PlaylistAlbumShare), GridUnitType.Star)),
        ("PlaylistAlbumColumnWidth", theme => new GridLength(theme.GetNumber(ThemeKeys.PlaylistAlbumShare), GridUnitType.Star)),
        ("PlaylistPlaysColumnWidth", theme => new GridLength(theme.GetNumber(ThemeKeys.PlaylistPlaysWidth))),
        ("PlaylistLengthColumnWidth", theme => new GridLength(theme.GetNumber(ThemeKeys.PlaylistLengthWidth))),

        // NarrowPlaylist replaces it on a narrow page.
        ("WholePlaylistVisibility", _ => Visibility.Visible),
        ("TrackArtistVisibility", theme => Visible(theme, ThemeKeys.ShowTrackArtist)),
        ("PlayedOpacity", theme => theme.GetNumber(ThemeKeys.PlayedOpacity) / PercentScale),

        // Controls
        ("ScrollBarWidth", theme => theme.GetNumber(ThemeKeys.ScrollBarWidth)),
        ("ScrollBarRestingWidth", theme => ScrollBarRestingWidth(theme)),
        ("ScrollBarTotalWidth", theme => theme.GetNumber(ThemeKeys.ScrollBarWidth) + ScrollBarInset),
        ("QuietScrollBarMargin", theme => new Thickness(-(theme.GetNumber(ThemeKeys.ScrollBarWidth) + ScrollBarInset), 0, 0, 0)),
        ("SliderTrackHeight", theme => theme.GetNumber(ThemeKeys.SliderTrackHeight)),
        ("SliderTrackCornerRadius", theme => new CornerRadius(theme.GetNumber(ThemeKeys.SliderTrackHeight) / 2)),
        ("SeekTrackHeight", theme => VolumeBarsHeight(theme)),
        ("SeekTrackCornerRadius", theme => new CornerRadius(VolumeMeter.CornerFor(theme.GetNumber(ThemeKeys.VolumeMeterGap)))),
        ("SeekMarkerWidth", theme => theme.GetNumber(ThemeKeys.SeekMarkerWidth)),
        ("SeekMarkerHeight", theme => theme.GetNumber(ThemeKeys.SeekMarkerHeight)),
        ("SeekMarkerCornerRadius", theme => Corner(theme, ThemeKeys.SeekMarkerCorner)),
        ("SeekStyle", theme => SeekStyleOf(theme)),
        ("SeekLineVisibility", theme => SeekStyleOf(theme) == SeekStyle.Line ? Visibility.Visible : Visibility.Collapsed),
        ("SeekWaveVisibility", theme => SeekStyleOf(theme) == SeekStyle.Line ? Visibility.Collapsed : Visibility.Visible),
        ("SeekThumbWidth", SeekThumbWidth),
        ("SeekThumbHeight", theme => theme.GetNumber(SeekStyleOf(theme) == SeekStyle.Line ? ThemeKeys.SeekMarkerHeight : ThemeKeys.SeekWaveHeight)),
        ("SeekBarHeight", SeekBarHeight),
        ("VolumeMeterGap", theme => theme.GetNumber(ThemeKeys.VolumeMeterGap)),
        ("VolumeMeterHeight", VolumeMeterHeight),
        ("IconFontSize", theme => theme.GetNumber(ThemeKeys.IconSize)),
        ("PlayButtonSize", theme => theme.GetNumber(ThemeKeys.PlayButtonSize)),
        ("PlayIconFontSize", theme => Math.Round(theme.GetNumber(ThemeKeys.PlayButtonSize) * PlayIconScale)),
    ];

    /// <summary>Builds a frozen brush from a colour value.</summary>
    /// <param name="color">The colour.</param>
    /// <returns>The brush.</returns>
    public static SolidColorBrush ToBrush(ThemeColor color)
    {
        var brush = new SolidColorBrush(ToColor(color));
        brush.Freeze();
        return brush;
    }

    /// <summary>Converts a theme colour to a WPF colour.</summary>
    /// <param name="color">The colour.</param>
    /// <returns>The WPF colour.</returns>
    public static Color ToColor(ThemeColor color) => Color.FromArgb(color.A, color.R, color.G, color.B);

    private static SolidColorBrush Brush(Theme theme, string key) => ToBrush(theme.GetColor(key));

    private static SolidColorBrush AccentHoverBrush(Theme theme)
    {
        var accent = theme.GetColor(ThemeKeys.AccentColor);
        var text = theme.GetColor(ThemeKeys.TextColor);
        return ToBrush(new ThemeColor(
            Soften(accent.A, text.A), Soften(accent.R, text.R), Soften(accent.G, text.G), Soften(accent.B, text.B)));

        static byte Soften(byte accent, byte text) => (byte)Math.Round(float.Lerp(accent, text, AccentHoverSoftness));
    }

    /// <summary>Tells whether the playlists show as a grid: when wanted, and two covers fit next to each other.</summary>
    /// <param name="theme">The theme.</param>
    /// <returns><see langword="true"/> for a grid, <see langword="false"/> for a list.</returns>
    public static bool IsPlaylistGrid(Theme theme) =>
        theme.GetToggle(ThemeKeys.PlaylistGrid) && theme.GetNumber(ThemeKeys.LibraryPanelWidth) >= PlaylistGridWidth(theme);

    /// <summary>Gets how wide the playlists panel has to be for two playlist covers next to each other.</summary>
    /// <param name="theme">The theme.</param>
    /// <returns>The width in pixels, with room for the scrollbar.</returns>
    public static double PlaylistGridWidth(Theme theme) =>
        (2 * PlaylistCoverSize(theme)) + BesidePlaylistCovers(theme);

    /// <summary>
    /// Gets how wide the song in the player bar is. With the arrow it takes exactly the place of the folded panel, so
    /// the timeline ends where the panel began and does not depend on the song's name.
    /// </summary>
    /// <param name="theme">The theme.</param>
    /// <returns>The width.</returns>
    public static double BarSongWidth(Theme theme)
    {
        var widest = WidestBarSongPart - AboveDefault(theme, ThemeKeys.VolumeWidth) - AboveDefault(theme, ThemeKeys.PlayButtonSize);
        return Math.Min(theme.GetNumber(ThemeKeys.RightPanelWidth), widest) - BarFoldButtonWidth - BarSidePadding;
    }

    // Never so large that two would not fit next to each other in the widest panel.
    private static double PlaylistCoverSize(Theme theme)
    {
        var widestPair = ThemeCatalog.Get(ThemeKeys.LibraryPanelWidth).Maximum - BesidePlaylistCovers(theme);
        return Math.Min(Math.Round(theme.GetNumber(ThemeKeys.GridArtSize) * PlaylistCoverScale), Math.Floor(widestPair / 2));
    }

    // The width of the playlists panel that two covers next to each other do not get.
    private static double BesidePlaylistCovers(Theme theme) =>
        (4 * RowSidePadding) + (2 * LibraryPanelSidePadding) + theme.GetNumber(ThemeKeys.ScrollBarWidth) + ScrollBarInset;

    private static double PageTitleSize(Theme theme) => theme.GetNumber(ThemeKeys.NowPlayingTitleSize) * PageTitleScale;

    private static double AboveDefault(Theme theme, string key) =>
        Math.Max(theme.GetNumber(key) - Theme.Default.GetNumber(key), 0);

    // The play icon starts where the track numbers below it start. The button is wider than its icon, but stays inside
    // the panel: beyond the edge it would take the clicks meant for it.
    private static object AlbumButtonsMargin(Theme theme)
    {
        var iconSize = theme.GetNumber(ThemeKeys.IconSize);
        var emptySpace = ((IconButtonWidth - iconSize) / 2) + (iconSize * PlayAlbumIconStart);
        var left = Math.Max(Math.Round(RowSidePadding - emptySpace), -theme.GetNumber(ThemeKeys.PanelPadding));
        return new Thickness(left, AlbumButtonsGap, 0, AlbumButtonsGap);
    }

    private static SeekStyle SeekStyleOf(Theme theme) => Enum.Parse<SeekStyle>(theme.GetValue(ThemeKeys.SeekStyle));

    private static object SeekThumbWidth(Theme theme)
    {
        var width = theme.GetNumber(ThemeKeys.SeekMarkerWidth);
        return SeekStyleOf(theme) == SeekStyle.Line ? width : Math.Min(width, WidestWaveMarker);
    }

    private static object SeekBarHeight(Theme theme) => SeekStyleOf(theme) == SeekStyle.Line
        ? Math.Max(SliderHitHeight, Math.Max(VolumeBarsHeight(theme), theme.GetNumber(ThemeKeys.SeekMarkerHeight)))
        : theme.GetNumber(ThemeKeys.SeekWaveHeight);

    // The left and right bars of the volume together; the seek bar is as thick.
    private static double VolumeBarsHeight(Theme theme) =>
        (theme.GetNumber(ThemeKeys.SliderTrackHeight) * 2) + theme.GetNumber(ThemeKeys.VolumeMeterGap);

    // Room for the two bars, the gap between them and the marker, whichever is tallest.
    private static object VolumeMeterHeight(Theme theme)
    {
        var bars = VolumeBarsHeight(theme) + VolumeMeterClearance;
        return Math.Max(SliderHitHeight, Math.Max(bars, theme.GetNumber(ThemeKeys.SeekMarkerHeight)));
    }

    private static CornerRadius Corner(Theme theme, string key) => new(theme.GetNumber(key));

    private static Visibility Visible(Theme theme, string key) => theme.GetToggle(key) ? Visibility.Visible : Visibility.Collapsed;

    private static Thickness BarPadding(Theme theme, string key) =>
        new(BarSidePadding, theme.GetNumber(key), BarSidePadding, theme.GetNumber(key));

    private static FontWeight Weight(Theme theme, string key) =>
        new FontWeightConverter().ConvertFromInvariantString(theme.GetValue(key)) is FontWeight weight ? weight : FontWeights.Normal;

    private static double ScrollBarRestingWidth(Theme theme)
    {
        var width = theme.GetNumber(ThemeKeys.ScrollBarWidth);
        return theme.GetToggle(ThemeKeys.ScrollBarAutoThin)
            ? Math.Max(MinimumThinScrollBar, Math.Round(width * ThinScrollBarScale))
            : width;
    }

    private static object AlbumTileSize(Theme theme)
    {
        var lines = new List<double>();
        if (theme.GetToggle(ThemeKeys.GridShowTitle))
        {
            lines.Add(theme.GetNumber(ThemeKeys.TileTitleSize));
        }

        if (theme.GetToggle(ThemeKeys.GridShowSubtitle))
        {
            lines.Add(theme.GetNumber(ThemeKeys.TileSubtitleSize));
        }

        return TileSize(theme, lines);
    }

    // Artists always have both lines: a cover alone does not say whose it is.
    private static object ArtistTileSize(Theme theme) =>
        TileSize(theme, [theme.GetNumber(ThemeKeys.TileTitleSize), theme.GetNumber(ThemeKeys.TileSubtitleSize)]);

    // Tile = padding + cover + gap + the text lines shown, measured with the theme's font.
    private static Size TileSize(Theme theme, List<double> fontSizes)
    {
        var width = theme.GetNumber(ThemeKeys.GridArtSize) + (2 * theme.GetNumber(ThemeKeys.GridTilePadding));
        var lineSpacing = new FontFamily(theme.GetValue(ThemeKeys.UiFont)).LineSpacing;
        var gap = fontSizes.Count > 0 ? theme.GetNumber(ThemeKeys.GridTextGap) : 0;
        return new Size(width, Math.Ceiling(width + (fontSizes.Sum() * lineSpacing) + gap) + 1);
    }
}
