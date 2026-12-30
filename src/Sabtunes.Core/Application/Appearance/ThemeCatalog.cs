using System.Globalization;

namespace Sabtunes.Core.Application.Appearance;

/// <summary>
/// Every parameter a theme can change, in the order the Theme Studio shows them, and the rules for valid values.
/// </summary>
public static class ThemeCatalog
{
    /// <summary>Theme Studio section: colours.</summary>
    public const string ColorsSection = "Colours";

    /// <summary>Theme Studio section: fonts and text sizes.</summary>
    public const string TextSection = "Text";

    /// <summary>Theme Studio section: the album grid.</summary>
    public const string GridSection = "Album grid";

    /// <summary>Theme Studio section: panels and bars.</summary>
    public const string LayoutSection = "Layout";

    /// <summary>Theme Studio section: track lists and the queue.</summary>
    public const string ListsSection = "Lists";

    /// <summary>Theme Studio section: scrollbars, sliders and buttons.</summary>
    public const string ControlsSection = "Controls";

    private const string Pixels = "px";
    private const string Percent = "%";
    private const string TrueText = "true";
    private const string FalseText = "false";

    // Fine enough that a share never puts a column edge a pixel off.
    private const double SharePrecision = 0.01;

    private static readonly ThemeChoice[] Weights =
    [
        new("Normal", "Normal"),
        new("Medium", "Medium"),
        new("SemiBold", "Semibold"),
        new("Bold", "Bold"),
    ];

    private static readonly ThemeChoice[] SpacingModes =
    [
        new("Uniform", "Even"),
        new("BetweenItemsOnly", "Between"),
        new("StartAndEndOnly", "Edges"),
        new("None", "Packed"),
    ];

    private static readonly ThemeChoice[] SeekStyles =
    [
        new(nameof(SeekStyle.Line), "Line"),
        new(nameof(SeekStyle.Bars), "Bars"),
        new(nameof(SeekStyle.Solid), "Solid wave"),
        new(nameof(SeekStyle.Rising), "Rising bars"),
        new(nameof(SeekStyle.LeftRight), "Left and right"),
        new(nameof(SeekStyle.Layers), "Three layers"),
    ];

    private static readonly ThemeChoice[] SoundPictureKinds =
    [
        new(nameof(SoundPictureKind.Musical), "Musical"),
        new(nameof(SoundPictureKind.Technical), "Technical"),
    ];

    private static readonly ThemeChoice[] SoundPictureColorSets =
    [
        new(nameof(SoundPictureColors.Heat), "Heat"),
        new(nameof(SoundPictureColors.Blue), "Blue"),
    ];

    // Static initializers run in text order: the choice arrays above must come before this list.
    private static readonly List<ThemeParameter> AllParameters = BuildParameters();

    private static readonly Dictionary<string, ThemeParameter> ByKey =
        AllParameters.ToDictionary(parameter => parameter.Key, StringComparer.Ordinal);

    /// <summary>Gets every parameter, grouped by section and group in display order.</summary>
    public static IReadOnlyList<ThemeParameter> Parameters => AllParameters;

    /// <summary>Gets the section names in display order.</summary>
    public static IReadOnlyList<string> Sections { get; } =
        AllParameters.Select(parameter => parameter.Section).Distinct().ToList();

    /// <summary>Finds a parameter by key.</summary>
    /// <param name="key">The parameter key.</param>
    /// <param name="parameter">The parameter, when the key is known.</param>
    /// <returns><see langword="true"/> when the key is known.</returns>
    public static bool TryGet(string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out ThemeParameter? parameter) =>
        ByKey.TryGetValue(key, out parameter);

    /// <summary>Gets a parameter by key.</summary>
    /// <param name="key">The parameter key.</param>
    /// <returns>The parameter.</returns>
    /// <exception cref="KeyNotFoundException">The key is not a theme parameter.</exception>
    public static ThemeParameter Get(string key) =>
        ByKey.TryGetValue(key, out var parameter)
            ? parameter
            : throw new KeyNotFoundException($"'{key}' is not a theme parameter.");

    /// <summary>
    /// Turns a value into the canonical form for its parameter: colours as hex, numbers clamped and snapped
    /// to the step, toggles as true/false, choices matched case-insensitively. Anything unusable becomes the default.
    /// </summary>
    /// <param name="parameter">The parameter.</param>
    /// <param name="value">The value to check.</param>
    /// <returns>The canonical value.</returns>
    public static string Normalize(ThemeParameter parameter, string? value)
    {
        ArgumentNullException.ThrowIfNull(parameter);

        return parameter.Kind switch
        {
            ThemeParameterKind.Color => ThemeColor.TryParse(value, out var color) ? color.ToString() : parameter.DefaultValue,
            ThemeParameterKind.Number => NormalizeNumber(parameter, value),
            ThemeParameterKind.Toggle => bool.TryParse(value, out var on) ? FormatToggle(on) : parameter.DefaultValue,
            ThemeParameterKind.Choice => parameter.Choices
                .FirstOrDefault(choice => string.Equals(choice.Value, value?.Trim(), StringComparison.OrdinalIgnoreCase))?.Value
                ?? parameter.DefaultValue,
            ThemeParameterKind.Font => string.IsNullOrWhiteSpace(value) ? parameter.DefaultValue : value.Trim(),
            _ => parameter.DefaultValue,
        };
    }

    /// <summary>Formats a number the way theme files store it.</summary>
    /// <param name="value">The number.</param>
    /// <returns>The text.</returns>
    public static string FormatNumber(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>Formats a toggle the way theme files store it.</summary>
    /// <param name="value">The toggle state.</param>
    /// <returns>The text.</returns>
    public static string FormatToggle(bool value) => value ? TrueText : FalseText;

    private static string NormalizeNumber(ThemeParameter parameter, string? value)
    {
        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) || !double.IsFinite(number))
        {
            return parameter.DefaultValue;
        }

        var unit = parameter.Precision ?? parameter.Step;
        var snapped = unit > 0 ? Math.Round(number / unit) * unit : number;
        return FormatNumber(Math.Clamp(snapped, parameter.Minimum, parameter.Maximum));
    }

    private static List<ThemeParameter> BuildParameters() =>
    [.. BuildColors(), .. BuildText(), .. BuildGrid(), .. BuildLayout(), .. BuildLists(), .. BuildControls()];

    private static List<ThemeParameter> BuildColors() =>
    [
        Color(ThemeKeys.WindowColor, "Backgrounds", "Window", "#1B1B1D", "Behind the album grid."),
        Color(ThemeKeys.TitleBarColor, "Backgrounds", "Title bar", "#1A1A1D"),
        Color(ThemeKeys.BarColor, "Backgrounds", "Toolbar and player bar", "#232326"),
        Color(ThemeKeys.PanelColor, "Backgrounds", "Side panels", "#202023", "The album panel and the now playing / queue panel."),
        Color(ThemeKeys.SeparatorColor, "Backgrounds", "Dividers", "#2E2E33", "Lines between areas, and the panel resize handles."),
        Color(ThemeKeys.TilePlaceholderColor, "Backgrounds", "Missing cover", "#2C2C30", "Shown while a cover loads, or when an album has none."),
        Color(ThemeKeys.TextColor, "Text", "Text", "#EDEDED"),
        Color(ThemeKeys.MutedTextColor, "Text", "Quiet text", "#9A9AA0", "Artists, durations, labels and the status line."),
        Color(ThemeKeys.AccentColor, "Text", "Accent", "#45A7DC", "The playing track, hovered buttons and resize handles."),
        Color(ThemeKeys.SearchMatchColor, "Text", "Search match", "#F4D17D", "Songs that match the search, in the album panel."),
        Color(ThemeKeys.ControlColor, "Controls", "Buttons and fields", "#333338"),
        Color(ThemeKeys.ControlBorderColor, "Controls", "Borders", "#45454B"),
        Color(ThemeKeys.HoverColor, "Controls", "Hover", "#2A2A2E", "Rows and tiles under the mouse."),
        Color(ThemeKeys.SelectedColor, "Controls", "Selected", "#3A3A40"),
        Color(ThemeKeys.MenuColor, "Controls", "Menus", "#2A2A2E", "Right-click menus and drop-downs."),
        Color(ThemeKeys.SelectionBoxFillColor, "Controls", "Selection box", "#26B4B4B4",
            "The inside of the box you drag over rows or albums to select them. Keep it see-through."),
        Color(ThemeKeys.SelectionBoxBorderColor, "Controls", "Selection box outline", "#B4B4B4", "Its dashed outline."),
        Color(ThemeKeys.SliderFillColor, "Seek and volume", "Played part", "#E07B3C"),
        Color(ThemeKeys.SliderTrackColor, "Seek and volume", "Rest of the bar", "#333338"),
        Color(ThemeKeys.SliderKnobColor, "Seek and volume", "Position and volume markers", "#EDEDED"),
        Color(ThemeKeys.WaveRestColor, "Seek and volume", "Rest of the wave", "#66666F", "The part of the song that has not been played."),
        Color(ThemeKeys.WaveBassColor, "Seek and volume", "Wave layers: bass", "#2F7FAE"),
        Color(ThemeKeys.WaveMiddleColor, "Seek and volume", "Wave layers: middle", "#F4D17D", "Voices and most instruments."),
        Color(ThemeKeys.WaveTrebleColor, "Seek and volume", "Wave layers: treble", "#F2F2F2"),
        Color(ThemeKeys.ScrollThumbColor, "Scrollbars", "Thumb", "#48484F"),
        Color(ThemeKeys.ScrollThumbHoverColor, "Scrollbars", "Thumb, while scrolling", "#6C6C75"),
        Color(ThemeKeys.ScrollTrackColor, "Scrollbars", "Background", "#00000000", "Fully clear by default, so only the thumb shows."),
        Color(ThemeKeys.CaptionHoverColor, "Title bar buttons", "Hover", "#2E2E33", "Minimize and maximize under the mouse."),
        Color(ThemeKeys.CloseHoverColor, "Title bar buttons", "Close, hovered", "#C42B1C"),
    ];

    private static List<ThemeParameter> BuildText() =>
    [
        Font(ThemeKeys.UiFont, "Fonts", "Font", "Yu Gothic UI"),
        Number(TextSection, ThemeKeys.BaseFontSize, "Fonts", "Base size", "13", 10, 20, 0.5, tip: "Every text that has no size of its own."),
        Choice(TextSection, ThemeKeys.TitleWeight, "Fonts", "Title weight", "SemiBold", Weights, "Titles in panels, lists and the player bar."),
        Number(TextSection, ThemeKeys.TileTitleSize, "Album grid", "Title size", "13", 9, 24, 0.5),
        Choice(TextSection, ThemeKeys.TileTitleWeight, "Album grid", "Title weight", "SemiBold", Weights),
        Number(TextSection, ThemeKeys.TileSubtitleSize, "Album grid", "Artist size", "12", 8, 22, 0.5),
        Number(TextSection, ThemeKeys.AlbumTitleSize, "Panels", "Album title", "19", 11, 32, 0.5),
        Number(TextSection, ThemeKeys.NowPlayingTitleSize, "Panels", "Now playing title", "19.5", 11, 36, 0.5),
        Number(TextSection, ThemeKeys.NowPlayingArtistSize, "Panels", "Now playing artist", "17.5", 10, 28, 0.5),
        Number(TextSection, ThemeKeys.HeaderSize, "Panels", "Headers", "17", 10, 28, 0.5, tip: "\"Queue\" and other panel headers."),
    ];

    private static List<ThemeParameter> BuildGrid() =>
    [
        Number(GridSection, ThemeKeys.GridArtSize, "Tiles", "Cover size", "139", 80, 400, tip: "Covers are cached at 256 px, so very large tiles look softer."),
        Number(GridSection, ThemeKeys.GridTilePadding, "Tiles", "Tile padding", "6.4", 0, 32, 0.2, tip: "Half the smallest gap between albums, and between rows."),
        Number(GridSection, ThemeKeys.GridPadding, "Tiles", "Grid padding", "0", 0, 64, tip: "Space between the grid and its edges."),
        Choice(GridSection, ThemeKeys.GridSpacing, "Tiles", "Spare space", "Uniform", SpacingModes,
            "Where the width left over in each row goes: evenly around tiles (they stay on the left when the gaps would get large), only between them, only at the edges, or nowhere."),
        Number(GridSection, ThemeKeys.GridTileCorner, "Tiles", "Highlight corners", "4", 0, 24),
        Number(GridSection, ThemeKeys.GridArtCorner, "Tiles", "Cover corners", "0", 0, 40),
        Toggle(GridSection, ThemeKeys.GridShowTitle, "Text", "Show titles", true),
        Toggle(GridSection, ThemeKeys.GridShowSubtitle, "Text", "Show artists", true),
        Number(GridSection, ThemeKeys.GridTextGap, "Text", "Gap under cover", "6", 0, 24),
        Number(GridSection, ThemeKeys.GridGroupHeaderSize, "Group headers", "Text size", "20", 10, 48, step: 0.5),
        Number(GridSection, ThemeKeys.GridGroupGap, "Group headers", "Space above", "14", 0, 64),
    ];

    private static List<ThemeParameter> BuildLayout() =>
    [
        Number(LayoutSection, ThemeKeys.TitleBarHeight, "Window", "Title bar height", "34", 28, 60),
        Number(LayoutSection, ThemeKeys.ToolbarPadding, "Window", "Toolbar padding", "4", 2, 24),
        Toggle(LayoutSection, ThemeKeys.ShowFolders, "Window", "Show library folders", false, "The folder chips in the toolbar."),
        Toggle(LayoutSection, ThemeKeys.ShowLibraryPanel, "Playlists panel", "Show panel", true,
            "On the left. The Playlists button above it does the same."),
        Number(LayoutSection, ThemeKeys.LibraryPanelWidth, "Playlists panel", "Width", "190", 120, 500,
            tip: "You can also drag the panel's right edge in the main window."),
        Toggle(LayoutSection, ThemeKeys.PlaylistGrid, "Playlists panel", "Playlists as a grid", true,
            "Large covers instead of a list, while the panel is wide enough for two next to each other."),
        Number(LayoutSection, ThemeKeys.AlbumPanelWidth, "Album panel", "Width", "521", 260, 760,
            tip: "You can also drag the panel's right edge in the main window."),
        Number(LayoutSection, ThemeKeys.AlbumCoverSize, "Album panel", "Cover size", "177", 64, 320),
        Toggle(LayoutSection, ThemeKeys.ShowRightPanel, "Now playing and queue", "Show panel", true,
            "When hidden, the player bar shows the song. The arrow at the right end of the bar does the same."),
        Number(LayoutSection, ThemeKeys.RightPanelWidth, "Now playing and queue", "Width", "429", 280, 820,
            tip: "You can also drag the panel's left edge in the main window."),
        Number(LayoutSection, ThemeKeys.QueueShare, "Now playing and queue", "Queue height", "49", 15, 85, unit: Percent,
            tip: "You can also drag the line above the queue."),
        Toggle(LayoutSection, ThemeKeys.ShowQualityBadge, "Now playing and queue", "Quality badge", true),
        Toggle(LayoutSection, ThemeKeys.ShowDetails, "Now playing and queue", "File details", true),
        Toggle(LayoutSection, ThemeKeys.ShowLights, "Now playing page", "Lights", true,
            "Behind the cover, in its colours. They move with the music and the mood of the song."),
        Number(LayoutSection, ThemeKeys.PanelPadding, "Now playing and queue", "Panel padding", "16", 4, 40),
        Number(LayoutSection, ThemeKeys.VolumeWidth, "Player bar", "Volume width", "130", 60, 400),
        Number(LayoutSection, ThemeKeys.TransportPadding, "Player bar", "Padding", "5", 2, 24),
        Toggle(LayoutSection, ThemeKeys.ShowSoundPicture, "Audio picture", "Show panel", false,
            "How strong every sound of the song is, above the player bar. The button beside repeat does the same."),
        Number(LayoutSection, ThemeKeys.SoundPictureHeight, "Audio picture", "Height", "220", 120, 480,
            tip: "You can also drag the panel's top edge in the main window."),
        Choice(LayoutSection, ThemeKeys.SoundPictureKind, "Audio picture", "Shows", nameof(SoundPictureKind.Musical), SoundPictureKinds,
            "Musical gives every octave the same height, technical every frequency. The mouse wheel zooms in."),
        Choice(LayoutSection, ThemeKeys.SoundPictureColors, "Audio picture", "Colours", nameof(SoundPictureColors.Heat), SoundPictureColorSets),
        Number(LayoutSection, ThemeKeys.ControlCorner, "Corners", "Buttons and fields", "4", 0, 20),
        Number(LayoutSection, ThemeKeys.CoverCorner, "Corners", "Large covers", "1", 0, 40),
        Number(LayoutSection, ThemeKeys.MenuCorner, "Corners", "Menus", "7", 0, 20),
        Number(LayoutSection, ThemeKeys.BadgeCorner, "Corners", "Badges and chips", "6", 0, 20),
    ];

    private static List<ThemeParameter> BuildLists() =>
    [
        Number(ListsSection, ThemeKeys.RowPadding, "Rows", "Row padding", "2", 0, 16, tip: "Height added above and below each track."),
        Number(ListsSection, ThemeKeys.RowCorner, "Rows", "Highlight corners", "2", 0, 16),
        Number(ListsSection, ThemeKeys.NumberColumnWidth, "Rows", "Number column", "36", 20, 72,
            tip: "In the album panel and in playlists. The queue makes room for its own numbers."),
        Toggle(ListsSection, ThemeKeys.ShowTrackArtist, "Rows", "Artist under titles", true,
            "In the album panel, for tracks whose artist differs from the album artist."),
        Number(ListsSection, ThemeKeys.PlaylistAlbumShare, "Playlist columns", "Album", "40", 10, 90, 0.1, Percent,
            "How much of the width it shares with the title. You can also drag the lines above a playlist's songs.")
            with { Precision = SharePrecision },
        Number(ListsSection, ThemeKeys.PlaylistPlaysWidth, "Playlist columns", "Plays", "56", 46, 200),
        Number(ListsSection, ThemeKeys.PlaylistLengthWidth, "Playlist columns", "Length", "56", 46, 200),
        Number(ListsSection, ThemeKeys.PlayedOpacity, "Queue", "Played tracks", "50", 10, 100, unit: Percent,
            tip: "How strongly tracks already played still show."),
    ];

    private static List<ThemeParameter> BuildControls() =>
    [
        Number(ControlsSection, ThemeKeys.ScrollBarWidth, "Scrollbars", "Width", "10", 4, 20),
        Toggle(ControlsSection, ThemeKeys.ScrollBarAutoThin, "Scrollbars", "Thin until hovered", true),
        Choice(ControlsSection, ThemeKeys.SeekStyle, "Seek and volume", "Seek bar", nameof(SeekStyle.Bars), SeekStyles,
            "A plain line, or the song's loudness. You can also right-click the seek bar."),
        Number(ControlsSection, ThemeKeys.SeekWaveHeight, "Seek and volume", "Wave height", "44", 20, 120),
        Number(ControlsSection, ThemeKeys.SliderTrackHeight, "Seek and volume", "Bar thickness", "4", 2, 12, tip: "One volume bar. The seek bar is as thick as both together."),
        Number(ControlsSection, ThemeKeys.VolumeMeterGap, "Seek and volume", "Volume channel gap", "0", 0, 8, tip: "Space between the left and right bars. Also makes the seek bar thicker."),
        Number(ControlsSection, ThemeKeys.SeekMarkerWidth, "Seek and volume", "Marker width", "4", 0, 24, tip: "0 hides the marker."),
        Number(ControlsSection, ThemeKeys.SeekMarkerHeight, "Seek and volume", "Marker height", "10", 4, 40),
        Number(ControlsSection, ThemeKeys.SeekMarkerCorner, "Seek and volume", "Marker corners", "1", 0, 12),
        Number(ControlsSection, ThemeKeys.IconSize, "Player buttons", "Icon size", "20", 10, 28),
        Number(ControlsSection, ThemeKeys.PlayButtonSize, "Player buttons", "Play button", "44", 28, 72),
    ];

    private static ThemeParameter Color(string key, string group, string label, string value, string tip = "") => new()
    {
        Key = key,
        Section = ColorsSection,
        Group = group,
        Label = label,
        Kind = ThemeParameterKind.Color,
        DefaultValue = value,
        Tip = tip,
    };

    private static ThemeParameter Number(
        string section,
        string key,
        string group,
        string label,
        string value,
        double minimum,
        double maximum,
        double step = 1,
        string unit = Pixels,
        string tip = "") => new()
        {
            Key = key,
            Section = section,
            Group = group,
            Label = label,
            Kind = ThemeParameterKind.Number,
            DefaultValue = value,
            Minimum = minimum,
            Maximum = maximum,
            Step = step,
            Unit = unit,
            Tip = tip,
        };

    private static ThemeParameter Toggle(string section, string key, string group, string label, bool value, string tip = "") => new()
    {
        Key = key,
        Section = section,
        Group = group,
        Label = label,
        Kind = ThemeParameterKind.Toggle,
        DefaultValue = FormatToggle(value),
        Tip = tip,
    };

    private static ThemeParameter Choice(
        string section, string key, string group, string label, string value, IReadOnlyList<ThemeChoice> choices, string tip = "") => new()
        {
            Key = key,
            Section = section,
            Group = group,
            Label = label,
            Kind = ThemeParameterKind.Choice,
            DefaultValue = value,
            Choices = choices,
            Tip = tip,
        };

    private static ThemeParameter Font(string key, string group, string label, string value) => new()
    {
        Key = key,
        Section = TextSection,
        Group = group,
        Label = label,
        Kind = ThemeParameterKind.Font,
        DefaultValue = value,
    };
}
