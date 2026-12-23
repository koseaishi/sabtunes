using CommunityToolkit.Mvvm.ComponentModel;

namespace Sabtunes.App.ViewModels.Studio;

/// <summary>
/// A collapsible group of parameters in the Theme Studio drawer.
/// </summary>
public sealed partial class ParameterGroupViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isExpanded = true;

    public ParameterGroupViewModel(string title, IReadOnlyList<ParameterViewModel> parameters)
    {
        Title = title;
        Parameters = parameters;
    }

    public string Title { get; }

    public IReadOnlyList<ParameterViewModel> Parameters { get; }
}
