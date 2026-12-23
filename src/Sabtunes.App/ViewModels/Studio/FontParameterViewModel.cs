using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.App.ViewModels.Studio;

/// <summary>
/// A font parameter: a list of the installed fonts, each shown in its own typeface.
/// </summary>
public sealed partial class FontParameterViewModel : ParameterViewModel
{
    private static readonly Lazy<IReadOnlyList<string>> FontNames = new(() =>
        Fonts.SystemFontFamilies
            .Select(family => family.Source)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.CurrentCultureIgnoreCase)
            .ToList());

    [ObservableProperty]
    private string _fontName;

    public FontParameterViewModel(ThemeParameter parameter, IThemeEditor editor, Theme theme)
        : base(parameter, editor, theme)
    {
        _fontName = Value;
    }

    /// <summary>Gets the installed font families, sorted (loaded once, on first use).</summary>
    public static IReadOnlyList<string> InstalledFonts => FontNames.Value;

    protected override void OnValueRefreshed() => FontName = Value;

    partial void OnFontNameChanged(string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            Commit(value);
        }
    }
}
