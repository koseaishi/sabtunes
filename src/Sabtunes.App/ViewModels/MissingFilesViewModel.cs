using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.Core.Application.Languages;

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

    public string Summary => Phrase.With("{0:N0} not in the library", Items.Count);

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
