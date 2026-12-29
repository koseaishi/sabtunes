using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The entries of the open playlist whose files are not in the library, and the list of them.
/// </summary>
public sealed partial class MissingFilesViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAny))]
    [NotifyPropertyChangedFor(nameof(Summary))]
    private IReadOnlyList<MissingFileRow> _items = [];

    // Whether the list of them is open.
    [ObservableProperty]
    private bool _isShown;

    public bool HasAny => Items.Count > 0;

    public string Summary => string.Create(CultureInfo.CurrentCulture, $"{Items.Count} not in the library");

    /// <summary>Follows the playlist. Without missing files the list closes.</summary>
    /// <param name="paths">The files.</param>
    public void Show(IEnumerable<string> paths)
    {
        Items = paths.Select(path => new MissingFileRow(path)).ToList();
        IsShown &= HasAny;
    }

    [RelayCommand]
    private void Toggle() => IsShown = !IsShown;
}
