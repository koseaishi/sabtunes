using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.App.ViewModels.Studio;

/// <summary>
/// A number parameter: a slider and a number you can drag or type.
/// </summary>
public sealed partial class NumberParameterViewModel : ParameterViewModel
{
    [ObservableProperty]
    private double _number;

    public NumberParameterViewModel(ThemeParameter parameter, IThemeEditor editor, Theme theme)
        : base(parameter, editor, theme)
    {
        _number = theme.GetNumber(parameter.Key);
    }

    public double Minimum => Parameter.Minimum;

    public double Maximum => Parameter.Maximum;

    public double Step => Parameter.Step;

    public string Unit => Parameter.Unit;

    protected override void OnValueRefreshed() =>
        Number = double.Parse(Value, NumberStyles.Float, CultureInfo.InvariantCulture);

    partial void OnNumberChanged(double value) => Commit(ThemeCatalog.FormatNumber(value));
}
