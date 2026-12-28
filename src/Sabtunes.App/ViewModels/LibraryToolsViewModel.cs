using System.Collections;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.App.Services;
using Sabtunes.App.ViewModels.Plugins;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// What can be done with any list of albums or songs besides playing it (rating, the tag editor, plugins), and the settings.
/// </summary>
public sealed partial class LibraryToolsViewModel : ObservableObject
{
    private readonly TrackResolver _resolver;
    private readonly IToolWindows _windows;

    public LibraryToolsViewModel(TrackResolver resolver, IToolWindows windows, PluginMenus plugins, SongRatingsViewModel ratings, ListeningViewModel listening)
    {
        _resolver = resolver;
        _windows = windows;
        Plugins = plugins;
        Ratings = ratings;
        Listening = listening;
    }

    /// <summary>Gets the menu entries plugins added.</summary>
    public PluginMenus Plugins { get; }

    /// <summary>Gets the hearts and stars of songs.</summary>
    public SongRatingsViewModel Ratings { get; }

    /// <summary>Gets how far listening for moods is, and the question before a scan.</summary>
    public ListeningViewModel Listening { get; }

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
