using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.App.Services;
using Sabtunes.App.ViewModels.Studio;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.App.ViewModels.Settings;

/// <summary>
/// The appearance page: the themes to pick from, and the way to the Theme Studio, which edits them.
/// </summary>
public sealed partial class AppearanceViewModel : ObservableObject, IDisposable
{
    private readonly IToolWindows _windows;
    private readonly ThemeService _themes;

    [ObservableProperty]
    private IReadOnlyList<ThemeCardViewModel> _themeCards = [];

    // Whether picking another theme replaces something that is stored nowhere.
    [ObservableProperty]
    private bool _isUnsaved;

    public AppearanceViewModel(IToolWindows windows, ThemeService themes)
    {
        _windows = windows;
        _themes = themes;
        ListThemes();
        _themes.ThemeChanged += OnThemeChanged;
        _themes.SavedThemesChanged += OnSavedThemesChanged;
    }

    public void Dispose()
    {
        _themes.ThemeChanged -= OnThemeChanged;
        _themes.SavedThemesChanged -= OnSavedThemesChanged;
    }

    [RelayCommand]
    private void UseTheme(ThemeCardViewModel card)
    {
        if (!card.IsInUse)
        {
            _themes.Use(card.Theme);
        }
    }

    [RelayCommand]
    private void OpenThemeStudio() => _windows.ShowThemeStudio();

    private void OnThemeChanged(object? sender, EventArgs e) => MarkThemeInUse();

    private void OnSavedThemesChanged(object? sender, EventArgs e) => ListThemes();

    private void ListThemes()
    {
        ThemeCards =
        [
            .. BuiltInThemes.All.Select(theme => new ThemeCardViewModel(theme, isBuiltIn: true)),
            .. _themes.GetSavedThemes().Select(theme => new ThemeCardViewModel(theme, isBuiltIn: false)),
        ];
        MarkThemeInUse();
    }

    private void MarkThemeInUse()
    {
        var current = _themes.Current;
        foreach (var card in ThemeCards)
        {
            card.IsInUse = card.Name == current.Name && card.Theme.HasSameValues(current);
        }

        IsUnsaved = !ThemeCards.Any(card => card.IsInUse);
    }
}
