using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// One of a few looks to pick from, in a menu or a row of buttons.
/// </summary>
public sealed partial class PickableOption : ObservableObject
{
    private readonly string _value;

    [ObservableProperty]
    private bool _isSelected;

    /// <summary>Creates an option for a value of a theme setting.</summary>
    /// <param name="choice">The value.</param>
    /// <param name="pick">Called with the value when it is picked.</param>
    public PickableOption(ThemeChoice choice, Action<string> pick)
    {
        ArgumentNullException.ThrowIfNull(choice);

        _value = choice.Value;
        Label = choice.Label;
        PickCommand = new RelayCommand(() => pick(_value));
    }

    public string Label { get; }

    public ICommand PickCommand { get; }

    /// <summary>Selects the option if it is the one in use.</summary>
    /// <param name="value">The value in use.</param>
    public void Update(string value) => IsSelected = string.Equals(value, _value, StringComparison.Ordinal);
}
