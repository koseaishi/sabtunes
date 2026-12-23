using CommunityToolkit.Mvvm.ComponentModel;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.App.ViewModels.Studio;

/// <summary>
/// An on/off parameter.
/// </summary>
public sealed partial class ToggleParameterViewModel : ParameterViewModel
{
    [ObservableProperty]
    private bool _isOn;

    public ToggleParameterViewModel(ThemeParameter parameter, IThemeEditor editor, Theme theme)
        : base(parameter, editor, theme)
    {
        _isOn = theme.GetToggle(parameter.Key);
    }

    protected override void OnValueRefreshed() => IsOn = bool.Parse(Value);

    partial void OnIsOnChanged(bool value) => Commit(ThemeCatalog.FormatToggle(value));
}
