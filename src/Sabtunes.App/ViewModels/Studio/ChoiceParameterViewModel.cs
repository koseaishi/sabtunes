using CommunityToolkit.Mvvm.ComponentModel;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.App.ViewModels.Studio;

/// <summary>
/// A parameter with a few named options, shown as segmented buttons.
/// </summary>
public sealed partial class ChoiceParameterViewModel : ParameterViewModel
{
    private const int MostInOneRow = 4;

    [ObservableProperty]
    private ThemeChoice? _selectedChoice;

    public ChoiceParameterViewModel(ThemeParameter parameter, IThemeEditor editor, Theme theme)
        : base(parameter, editor, theme)
    {
        _selectedChoice = Find(Value);
    }

    public IReadOnlyList<ThemeChoice> Choices => Parameter.Choices;

    /// <summary>Gets whether the choices are too many to fit side by side.</summary>
    public bool NeedsSeveralRows => Choices.Count > MostInOneRow;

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
