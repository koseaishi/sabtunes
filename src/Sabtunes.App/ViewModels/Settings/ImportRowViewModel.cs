using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Playlists;

namespace Sabtunes.App.ViewModels.Settings;

/// <summary>
/// A playlist of another player that can be brought over.
/// </summary>
public sealed partial class ImportRowViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isPicked;

    /// <summary>Initializes a new instance of the <see cref="ImportRowViewModel"/> class.</summary>
    /// <param name="playlist">The playlist.</param>
    /// <param name="isThere">Whether Sabtunes has one with this name. It is then only brought over when asked for.</param>
    public ImportRowViewModel(ForeignPlaylist playlist, bool isThere)
    {
        ArgumentNullException.ThrowIfNull(playlist);

        Playlist = playlist;
        _isPicked = !isThere;
        var songs = Phrase.Count("{0:N0} song", "{0:N0} songs", playlist.Paths.Count);
        Details = isThere ? $"{songs} · {Phrase.Of("Sabtunes already has a playlist with this name")}" : songs;
    }

    public ForeignPlaylist Playlist { get; }

    public string Name => Playlist.Name;

    public string Details { get; }

    [RelayCommand]
    private void Toggle() => IsPicked = !IsPicked;
}
