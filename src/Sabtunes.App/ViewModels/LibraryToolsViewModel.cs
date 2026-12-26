using System.Collections;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.App.Services;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// Opens the tag editor for any list of albums or songs, and the settings.
/// </summary>
public sealed partial class LibraryToolsViewModel : ObservableObject
{
    private readonly TrackResolver _resolver;
    private readonly IToolWindows _windows;

    public LibraryToolsViewModel(TrackResolver resolver, IToolWindows windows)
    {
        _resolver = resolver;
        _windows = windows;
    }

    /// <summary>Tells whether the app has to stay open because tags are being saved, and shows that.</summary>
    /// <returns><see langword="true"/> while files are being written.</returns>
    public bool ShowRunningSave() => _windows.ShowRunningSave();

    [RelayCommand]
    private async Task EditTagsAsync(object? selection)
    {
        if (selection is not IEnumerable items)
        {
            return;
        }

        // Copied first: the selection can change while albums are looked up.
        var tracks = await _resolver.ResolveAsync(items.Cast<object>().ToList());
        if (tracks.Count > 0)
        {
            _windows.ShowTagEditor(tracks);
        }
    }

    [RelayCommand]
    private void OpenSettings() => _windows.ShowSettings();
}
