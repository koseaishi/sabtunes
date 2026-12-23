namespace Sabtunes.Core.Application.Appearance;

/// <summary>
/// The themes that ship with Sabtunes. They are starting points: editing one and saving makes a user theme.
/// </summary>
public static class BuiltInThemes
{
    /// <summary>Gets every built-in theme, the default first.</summary>
    public static IReadOnlyList<Theme> All { get; } =
    [
        Theme.Default,
        Create("Saberkratia", new()
        {
            [ThemeKeys.WindowColor] = "#171B24",
            [ThemeKeys.TitleBarColor] = "#12161E",
            [ThemeKeys.BarColor] = "#12161E",
            [ThemeKeys.PanelColor] = "#1B202B",
            [ThemeKeys.SeparatorColor] = "#2A303D",
            [ThemeKeys.TilePlaceholderColor] = "#202633",
            [ThemeKeys.TextColor] = "#E4D9D5",
            [ThemeKeys.MutedTextColor] = "#8E898B",
            [ThemeKeys.AccentColor] = "#F4D17D",
            [ThemeKeys.SearchMatchColor] = "#8FC3EC",
            [ThemeKeys.ControlColor] = "#202633",
            [ThemeKeys.ControlBorderColor] = "#343B4C",
            [ThemeKeys.HoverColor] = "#202633",
            [ThemeKeys.SelectedColor] = "#283043",
            [ThemeKeys.MenuColor] = "#283043",
            [ThemeKeys.SliderFillColor] = "#F4D17D",
            [ThemeKeys.SliderTrackColor] = "#283043",
            [ThemeKeys.SliderKnobColor] = "#FDE3BA",
            [ThemeKeys.ScrollThumbColor] = "#343B4C",
            [ThemeKeys.ScrollThumbHoverColor] = "#414A84",
            [ThemeKeys.CaptionHoverColor] = "#283043",
            [ThemeKeys.ControlCorner] = "8",
            [ThemeKeys.GridTileCorner] = "8",
            [ThemeKeys.GridArtCorner] = "6",
            [ThemeKeys.CoverCorner] = "8",
            [ThemeKeys.MenuCorner] = "12",
            [ThemeKeys.RowCorner] = "6",
        }),
        Create("Midnight", new()
        {
            [ThemeKeys.WindowColor] = "#0F1420",
            [ThemeKeys.TitleBarColor] = "#0B0F18",
            [ThemeKeys.BarColor] = "#121929",
            [ThemeKeys.PanelColor] = "#111726",
            [ThemeKeys.SeparatorColor] = "#1E2840",
            [ThemeKeys.TilePlaceholderColor] = "#1A2236",
            [ThemeKeys.TextColor] = "#DCE6F5",
            [ThemeKeys.MutedTextColor] = "#7D8BA6",
            [ThemeKeys.AccentColor] = "#4CC2FF",
            [ThemeKeys.ControlColor] = "#1A2338",
            [ThemeKeys.ControlBorderColor] = "#2A3654",
            [ThemeKeys.HoverColor] = "#172036",
            [ThemeKeys.SelectedColor] = "#1F2C4A",
            [ThemeKeys.MenuColor] = "#18203A",
            [ThemeKeys.SliderFillColor] = "#4CC2FF",
            [ThemeKeys.SliderTrackColor] = "#1F2C4A",
            [ThemeKeys.SliderKnobColor] = "#DCE6F5",
            [ThemeKeys.ScrollThumbColor] = "#26324E",
            [ThemeKeys.ScrollThumbHoverColor] = "#3A4B73",
            [ThemeKeys.CaptionHoverColor] = "#1F2C4A",
        }),
        Create("Black", new()
        {
            [ThemeKeys.WindowColor] = "#000000",
            [ThemeKeys.TitleBarColor] = "#000000",
            [ThemeKeys.BarColor] = "#0A0A0A",
            [ThemeKeys.PanelColor] = "#050505",
            [ThemeKeys.SeparatorColor] = "#1C1C1C",
            [ThemeKeys.TilePlaceholderColor] = "#141414",
            [ThemeKeys.TextColor] = "#F2F2F2",
            [ThemeKeys.MutedTextColor] = "#8A8A8A",
            [ThemeKeys.AccentColor] = "#FF5C8A",
            [ThemeKeys.ControlColor] = "#161616",
            [ThemeKeys.ControlBorderColor] = "#2A2A2A",
            [ThemeKeys.HoverColor] = "#121212",
            [ThemeKeys.SelectedColor] = "#202020",
            [ThemeKeys.MenuColor] = "#141414",
            [ThemeKeys.SliderFillColor] = "#FF5C8A",
            [ThemeKeys.SliderTrackColor] = "#222222",
            [ThemeKeys.SliderKnobColor] = "#F2F2F2",
            [ThemeKeys.ScrollThumbColor] = "#2A2A2A",
            [ThemeKeys.ScrollThumbHoverColor] = "#454545",
            [ThemeKeys.CaptionHoverColor] = "#1C1C1C",
        }),
        Create("Paper", new()
        {
            [ThemeKeys.WindowColor] = "#F4F1EC",
            [ThemeKeys.TitleBarColor] = "#E6E0D7",
            [ThemeKeys.BarColor] = "#EAE5DD",
            [ThemeKeys.PanelColor] = "#EFEBE5",
            [ThemeKeys.SeparatorColor] = "#DCD5CA",
            [ThemeKeys.TilePlaceholderColor] = "#DED7CC",
            [ThemeKeys.TextColor] = "#1F1D1A",
            [ThemeKeys.MutedTextColor] = "#6E6A64",
            [ThemeKeys.AccentColor] = "#C0562B",
            [ThemeKeys.SearchMatchColor] = "#8A5A00",
            [ThemeKeys.ControlColor] = "#FFFFFF",
            [ThemeKeys.ControlBorderColor] = "#D3CCC2",
            [ThemeKeys.HoverColor] = "#E5DFD6",
            [ThemeKeys.SelectedColor] = "#D9D1C5",
            [ThemeKeys.MenuColor] = "#FFFFFF",
            [ThemeKeys.SliderFillColor] = "#C0562B",
            [ThemeKeys.SliderTrackColor] = "#D9D1C5",
            [ThemeKeys.SliderKnobColor] = "#1F1D1A",
            [ThemeKeys.ScrollThumbColor] = "#C9C1B5",
            [ThemeKeys.ScrollThumbHoverColor] = "#A39A8C",
            [ThemeKeys.CaptionHoverColor] = "#DCD5CA",
        }),
    ];

    /// <summary>Finds a built-in theme by name.</summary>
    /// <param name="name">The theme's name, ignoring case.</param>
    /// <returns>The theme, or <see langword="null"/> when no built-in theme has that name.</returns>
    public static Theme? Find(string name) =>
        All.FirstOrDefault(theme => string.Equals(theme.Name, name, StringComparison.OrdinalIgnoreCase));

    private static Theme Create(string name, Dictionary<string, string> values) => new(name, values);
}
