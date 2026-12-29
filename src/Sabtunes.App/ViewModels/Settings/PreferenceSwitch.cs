using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sabtunes.App.ViewModels.Settings;

/// <summary>
/// One of the user's preferences that is on or off.
/// </summary>
public sealed partial class PreferenceSwitch : ObservableObject
{
    private readonly Func<bool> _read;
    private readonly Func<Task> _toggle;

    /// <summary>Initializes a new instance of the <see cref="PreferenceSwitch"/> class.</summary>
    /// <param name="read">Tells whether it is on.</param>
    /// <param name="toggle">Stores the opposite, if it can.</param>
    public PreferenceSwitch(Func<bool> read, Func<Task> toggle)
    {
        _read = read;
        _toggle = toggle;
    }

    public required string Title { get; init; }

    public required string Description { get; init; }

    public bool IsOn => _read();

    /// <summary>Shows the state again, after something else changed it.</summary>
    public void Refresh() => OnPropertyChanged(nameof(IsOn));

    // Concurrent: a second click counts while the first is stored.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task ToggleAsync()
    {
        await _toggle();

        // Also when nothing changed: the switch on the page has moved already and has to go back.
        OnPropertyChanged(nameof(IsOn));
    }
}
