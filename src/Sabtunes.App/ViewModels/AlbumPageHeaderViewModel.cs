using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The top of a page of albums: its name, and playing all of it like a playlist.
/// </summary>
public sealed partial class AlbumPageHeaderViewModel : ObservableObject, IDisposable
{
    private const string AlbumsTitle = "Albums";
    private const string ListenLaterTitle = "Listen later";

    private readonly ILibraryRepository _repository;
    private string _page = PageKeys.Albums;

    [ObservableProperty]
    private string _title = AlbumsTitle;

    public AlbumPageHeaderViewModel(ILibraryRepository repository, PlaybackService playback)
    {
        _repository = repository;
        Shuffle = new PageShuffle(playback);
        Shuffle.Show(_page, []);
    }

    public PageShuffle Shuffle { get; }

    /// <summary>Follows the window to a page.</summary>
    /// <param name="page">The page, one of <see cref="PageKeys"/>.</param>
    /// <param name="artist">Whose albums it has, or empty.</param>
    public void Show(string page, string artist)
    {
        Title = page switch
        {
            PageKeys.ListenLater => ListenLaterTitle,
            PageKeys.Albums => AlbumsTitle,
            _ => artist,
        };
        _page = page;

        // Without its songs, which would have to be read for every page opened. A queue from the last session is then not
        // taken for this page, so the button counts for the next time it is played.
        Shuffle.Show(page, []);
    }

    public void Dispose() => Shuffle.Dispose();

    [RelayCommand]
    private async Task PlayAsync(object? albums)
    {
        // Another page may be open once the songs are read.
        var page = _page;
        var ids = Selection.AlbumIds(albums);
        await Shuffle.PlayAllAsync(page, await Task.Run(() => ids.SelectMany(_repository.GetAlbumTracks).ToList()));
    }
}
