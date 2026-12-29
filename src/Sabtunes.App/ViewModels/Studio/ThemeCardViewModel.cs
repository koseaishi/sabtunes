using CommunityToolkit.Mvvm.ComponentModel;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.App.ViewModels.Studio;

/// <summary>
/// A preset or saved theme to pick, with a strip of its main colours.
/// </summary>
public sealed partial class ThemeCardViewModel : ObservableObject
{
    private static readonly string[] PreviewKeys =
    [
        ThemeKeys.WindowColor,
        ThemeKeys.PanelColor,
        ThemeKeys.SelectedColor,
        ThemeKeys.TextColor,
        ThemeKeys.MutedTextColor,
        ThemeKeys.AccentColor,
    ];

    // Deleting takes two clicks: the first arms the button.
    [ObservableProperty]
    private bool _isConfirmingDelete;

    [ObservableProperty]
    private bool _isInUse;

    public ThemeCardViewModel(Theme theme, bool isBuiltIn)
    {
        ArgumentNullException.ThrowIfNull(theme);

        Theme = theme;
        IsBuiltIn = isBuiltIn;
        Swatches = PreviewKeys.Select(theme.GetColor).ToList();
    }

    public Theme Theme { get; }

    public string Name => Theme.Name;

    public bool IsBuiltIn { get; }

    public IReadOnlyList<ThemeColor> Swatches { get; }

    public ThemeColor Background => Swatches[0];

    public ThemeColor Foreground => Swatches[3];

    public ThemeColor Accent => Swatches[5];
}
