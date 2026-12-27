namespace Sabtunes.Core.Application.Appearance;

/// <summary>
/// The keys of every theme parameter, as theme files store them. <see cref="ThemeCatalog"/> describes each one.
/// </summary>
public static class ThemeKeys
{
    /// <summary>Window background.</summary>
    public const string WindowColor = "color.window";

    /// <summary>Title bar background.</summary>
    public const string TitleBarColor = "color.titleBar";

    /// <summary>Toolbar and transport bar background.</summary>
    public const string BarColor = "color.bars";

    /// <summary>Album panel and right panel background.</summary>
    public const string PanelColor = "color.panels";

    /// <summary>Divider lines and splitters.</summary>
    public const string SeparatorColor = "color.separator";

    /// <summary>Shown where an album has no cover.</summary>
    public const string TilePlaceholderColor = "color.tilePlaceholder";

    /// <summary>Main text.</summary>
    public const string TextColor = "color.text";

    /// <summary>Secondary text: artists, durations, labels.</summary>
    public const string MutedTextColor = "color.textMuted";

    /// <summary>Accent: the playing track, hovered borders.</summary>
    public const string AccentColor = "color.accent";

    /// <summary>Buttons, fields and badges.</summary>
    public const string ControlColor = "color.control";

    /// <summary>Control borders.</summary>
    public const string ControlBorderColor = "color.controlBorder";

    /// <summary>Hovered rows and tiles.</summary>
    public const string HoverColor = "color.hover";

    /// <summary>Selected rows and tiles.</summary>
    public const string SelectedColor = "color.selected";

    /// <summary>Context menu and drop-down background.</summary>
    public const string MenuColor = "color.menu";

    /// <summary>The played part of the seek and volume bars.</summary>
    public const string SliderFillColor = "color.sliderFill";

    /// <summary>The rest of the seek and volume bars.</summary>
    public const string SliderTrackColor = "color.sliderTrack";

    /// <summary>The seek and volume knob.</summary>
    public const string SliderKnobColor = "color.sliderKnob";

    /// <summary>The part of the song's wave that has not been played.</summary>
    public const string WaveRestColor = "color.waveRest";

    /// <summary>The bass in a wave drawn in layers.</summary>
    public const string WaveBassColor = "color.waveBass";

    /// <summary>Voices and most instruments in a wave drawn in layers.</summary>
    public const string WaveMiddleColor = "color.waveMiddle";

    /// <summary>High sounds in a wave drawn in layers.</summary>
    public const string WaveTrebleColor = "color.waveTreble";

    /// <summary>Scrollbar thumb.</summary>
    public const string ScrollThumbColor = "color.scrollThumb";

    /// <summary>Scrollbar thumb while hovered or dragged.</summary>
    public const string ScrollThumbHoverColor = "color.scrollThumbHover";

    /// <summary>Scrollbar track.</summary>
    public const string ScrollTrackColor = "color.scrollTrack";

    /// <summary>Hovered minimize and maximize buttons.</summary>
    public const string CaptionHoverColor = "color.captionHover";

    /// <summary>Hovered close button.</summary>
    public const string CloseHoverColor = "color.closeHover";

    /// <summary>The interface font.</summary>
    public const string UiFont = "font.ui";

    /// <summary>Base text size.</summary>
    public const string BaseFontSize = "font.size";

    /// <summary>Album tile title size.</summary>
    public const string TileTitleSize = "font.tileTitleSize";

    /// <summary>Album tile title weight.</summary>
    public const string TileTitleWeight = "font.tileTitleWeight";

    /// <summary>Album tile artist line size.</summary>
    public const string TileSubtitleSize = "font.tileSubtitleSize";

    /// <summary>Album panel title size.</summary>
    public const string AlbumTitleSize = "font.albumTitleSize";

    /// <summary>Now playing title size.</summary>
    public const string NowPlayingTitleSize = "font.nowPlayingTitleSize";

    /// <summary>Now playing artist size.</summary>
    public const string NowPlayingArtistSize = "font.nowPlayingArtistSize";

    /// <summary>Panel headers such as "Queue".</summary>
    public const string HeaderSize = "font.headerSize";

    /// <summary>Weight of titles in panels and lists.</summary>
    public const string TitleWeight = "font.titleWeight";

    /// <summary>Cover size in the album grid.</summary>
    public const string GridArtSize = "grid.artSize";

    /// <summary>Space around each album tile.</summary>
    public const string GridTilePadding = "grid.tilePadding";

    /// <summary>Space around the whole grid.</summary>
    public const string GridPadding = "grid.padding";

    /// <summary>How spare width is shared between tiles.</summary>
    public const string GridSpacing = "grid.spacing";

    /// <summary>Corner radius of the tile highlight.</summary>
    public const string GridTileCorner = "grid.tileCorner";

    /// <summary>Corner radius of the covers in the grid.</summary>
    public const string GridArtCorner = "grid.artCorner";

    /// <summary>Gap between the cover and the title.</summary>
    public const string GridTextGap = "grid.textGap";

    /// <summary>Show album titles under covers.</summary>
    public const string GridShowTitle = "grid.showTitle";

    /// <summary>Show artists under covers.</summary>
    public const string GridShowSubtitle = "grid.showSubtitle";

    /// <summary>Whether the album grid shows group headers (letters, years, dates added).</summary>
    public const string GridShowGroups = "grid.showGroups";

    /// <summary>Font size of the album grid's group headers.</summary>
    public const string GridGroupHeaderSize = "grid.groupHeaderSize";

    /// <summary>Space above each group header in the album grid.</summary>
    public const string GridGroupGap = "grid.groupGap";

    /// <summary>Colour of song titles that match the search, in the album panel.</summary>
    public const string SearchMatchColor = "color.searchMatch";

    /// <summary>The inside of the box dragged out to select rows or albums.</summary>
    public const string SelectionBoxFillColor = "color.selectionBoxFill";

    /// <summary>The dashed outline of the selection box.</summary>
    public const string SelectionBoxBorderColor = "color.selectionBoxBorder";

    /// <summary>Title bar height.</summary>
    public const string TitleBarHeight = "layout.titleBarHeight";

    /// <summary>Show the library folder chips in the toolbar.</summary>
    public const string ShowFolders = "layout.showFolders";

    /// <summary>Toolbar padding.</summary>
    public const string ToolbarPadding = "layout.toolbarPadding";

    /// <summary>Whether the playlists panel is shown. Named after the sidebar it was, as saved themes know it.</summary>
    public const string ShowLibraryPanel = "layout.showSidebar";

    /// <summary>The playlists panel's width.</summary>
    public const string LibraryPanelWidth = "layout.sidebarWidth";

    /// <summary>Whether playlists are shown as large covers instead of a list.</summary>
    public const string PlaylistGrid = "layout.playlistGrid";

    /// <summary>Album panel width.</summary>
    public const string AlbumPanelWidth = "layout.albumPanelWidth";

    /// <summary>Album panel cover size.</summary>
    public const string AlbumCoverSize = "layout.albumCoverSize";

    /// <summary>Right panel width.</summary>
    public const string RightPanelWidth = "layout.rightPanelWidth";

    /// <summary>Show the now playing and queue panel; when hidden, the player bar shows the song instead.</summary>
    public const string ShowRightPanel = "layout.showRightPanel";

    /// <summary>Share of the right panel's height the queue takes, in percent.</summary>
    public const string QueueShare = "layout.queueShare";

    /// <summary>Padding inside the side panels.</summary>
    public const string PanelPadding = "layout.panelPadding";

    /// <summary>Corner radius of the large covers.</summary>
    public const string CoverCorner = "layout.coverCorner";

    /// <summary>Show the now playing file details.</summary>
    public const string ShowDetails = "layout.showDetails";

    /// <summary>Show the quality badge.</summary>
    public const string ShowQualityBadge = "layout.showQualityBadge";

    /// <summary>Volume slider width.</summary>
    public const string VolumeWidth = "layout.volumeWidth";

    /// <summary>Transport bar padding.</summary>
    public const string TransportPadding = "layout.transportPadding";

    /// <summary>Whether the audio picture above the player bar is open.</summary>
    public const string ShowSoundPicture = "layout.showSoundPicture";

    /// <summary>The audio picture's height.</summary>
    public const string SoundPictureHeight = "layout.soundPictureHeight";

    /// <summary>What the audio picture shows; one of <see cref="Appearance.SoundPictureKind"/>.</summary>
    public const string SoundPictureKind = "layout.soundPictureKind";

    /// <summary>The audio picture's colours; one of <see cref="Appearance.SoundPictureColors"/>.</summary>
    public const string SoundPictureColors = "layout.soundPictureColors";

    /// <summary>Corner radius of buttons and fields.</summary>
    public const string ControlCorner = "layout.controlCorner";

    /// <summary>Corner radius of menus.</summary>
    public const string MenuCorner = "layout.menuCorner";

    /// <summary>Corner radius of badges and chips.</summary>
    public const string BadgeCorner = "layout.badgeCorner";

    /// <summary>Vertical padding of track and queue rows.</summary>
    public const string RowPadding = "list.rowPadding";

    /// <summary>Corner radius of row highlights.</summary>
    public const string RowCorner = "list.rowCorner";

    /// <summary>Width of the track number column.</summary>
    public const string NumberColumnWidth = "list.numberWidth";

    /// <summary>The album column's share of the width titles and albums have in a playlist, in percent.</summary>
    public const string PlaylistAlbumShare = "list.playlistAlbumShare";

    /// <summary>Width of a playlist's play count column.</summary>
    public const string PlaylistPlaysWidth = "list.playlistPlaysWidth";

    /// <summary>Width of a playlist's song length column.</summary>
    public const string PlaylistLengthWidth = "list.playlistLengthWidth";

    /// <summary>Show the artist line under track titles.</summary>
    public const string ShowTrackArtist = "list.showArtist";

    /// <summary>Opacity of already played queue rows, in percent.</summary>
    public const string PlayedOpacity = "list.playedOpacity";

    /// <summary>Scrollbar width.</summary>
    public const string ScrollBarWidth = "scroll.width";

    /// <summary>Keep scrollbars thin until hovered.</summary>
    public const string ScrollBarAutoThin = "scroll.autoThin";

    /// <summary>Seek and volume bar thickness.</summary>
    public const string SliderTrackHeight = "slider.trackHeight";

    /// <summary>Space between the left and right bars of the volume meter.</summary>
    public const string VolumeMeterGap = "volume.channelGap";

    /// <summary>How the seek bar looks; one of <see cref="Appearance.SeekStyle"/>.</summary>
    public const string SeekStyle = "seek.style";

    /// <summary>Height of the wave on the seek bar.</summary>
    public const string SeekWaveHeight = "seek.waveHeight";

    /// <summary>Width of the marker at the playing position.</summary>
    public const string SeekMarkerWidth = "seek.markerWidth";

    /// <summary>Height of the marker at the playing position.</summary>
    public const string SeekMarkerHeight = "seek.markerHeight";

    /// <summary>Corner radius of the marker at the playing position.</summary>
    public const string SeekMarkerCorner = "seek.markerCorner";

    /// <summary>Transport icon size.</summary>
    public const string IconSize = "button.iconSize";

    /// <summary>Play button size.</summary>
    public const string PlayButtonSize = "button.playSize";
}
