using CommunityToolkit.Mvvm.ComponentModel;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.App.ViewModels.Studio;

/// <summary>
/// A parameter with a few named options, shown as segmented buttons.
/// </summary>
public sealed partial class ChoiceParameterViewModel : ParameterViewModel
{
    [ObservableProperty]
    private ThemeChoice? _selectedChoice;

    public ChoiceParameterViewModel(ThemeParameter parameter, IThemeEditor editor, Theme theme)
        : base(parameter, editor, theme)
    {
        _selectedChoice = Find(Value);
    }

    public IReadOnlyList<ThemeChoice> Choices => Parameter.Choices;

    protected override void OnValueRefreshed() => SelectedChoice = Find(Value);

    partial void OnSelectedChoiceChanged(ThemeChoice? value)
    {
        if (value is not null)
        {
            Commit(value.Value);
        }
    }

    private ThemeChoice? Find(string value) => Parameter.Choices.FirstOrDefault(choice => choice.Value == value);
}
