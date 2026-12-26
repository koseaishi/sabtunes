using CommunityToolkit.Mvvm.Input;
using Sabtunes.App.Services;

namespace Sabtunes.App.ViewModels.Settings;

/// <summary>
/// The appearance page: the way to the Theme Studio, which has the settings themselves.
/// </summary>
public sealed partial class AppearanceViewModel
{
    private readonly IToolWindows _windows;

    public AppearanceViewModel(IToolWindows windows)
    {
        _windows = windows;
    }

    [RelayCommand]
    private void OpenThemeStudio() => _windows.ShowThemeStudio();
}
