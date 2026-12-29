using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sabtunes.Plugins.CoverSearch;

/// <summary>
/// The search window: covers for one album after another, one of which the user picks.
/// </summary>
public sealed partial class CoverSearchViewModel : ObservableObject, IDisposable
{
    // Kind to a free service, and enough to fill the window quickly.
    private const int ParallelDownloads = 4;

    // The archive's previews are this wide; anything larger is not worth its memory.
    private const int PreviewDecodeWidth = 250;

    // Large enough to notice a picture that is damaged, without unpacking all of it.
    private const int CheckDecodeWidth = 100;

    private readonly ICoverArchive _archive;
    private readonly CoverFiles _files;
    private readonly IPluginLibrary _library;
    private readonly IReadOnlyList<AlbumToCover> _albums;
    private readonly CancellationTokenSource _closing = new();

    // Taken once: the source cannot be asked for it after the window has closed.
    private readonly CancellationToken _closed;
    private CancellationTokenSource? _search;
    private int _albumIndex;

    // Whether the status still says so.
    private bool _tellsOfSearch;

    [ObservableProperty]
    private string _artist = "";

    [ObservableProperty]
    private string _album = "";

    [ObservableProperty]
    private string _heading = "";

    [ObservableProperty]
    private string _statusText = "";

    // Does again what the archive failed at; null while the status is about anything else.
    [ObservableProperty]
    private IAsyncRelayCommand? _retryCommand;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UseCommand))]
    private CoverTileViewModel? _selectedCover;

    // While a picked cover is fetched and saved, the album it is for stays the one shown.
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UseCommand))]
    [NotifyCanExecuteChangedFor(nameof(SearchCommand))]
    [NotifyCanExecuteChangedFor(nameof(SkipCommand))]
    private bool _isSaving;

    // What the user wants; it only counts while the folder can take a cover.
    [ObservableProperty]
    private bool _addsToFolder = true;

    [ObservableProperty]
    private bool _canAddToFolder;

    [ObservableProperty]
    private string _folderNote = "";

    public CoverSearchViewModel(
        ICoverArchive archive, CoverFiles files, IPluginLibrary library, IReadOnlyList<AlbumToCover> albums)
    {
        ArgumentNullException.ThrowIfNull(albums);

        _archive = archive;
        _files = files;
        _library = library;
        _albums = albums;
        _closed = _closing.Token;
    }

    /// <summary>Raised when the last album is done.</summary>
    public event EventHandler? Finished;

    public ObservableCollection<CoverTileViewModel> Covers { get; } = [];

    public bool HasMoreAlbums => _albumIndex < _albums.Count - 1;

    /// <summary>Shows the first album and searches for its cover.</summary>
    public void Start() => ShowAlbum(0);

    /// <summary>Stops searching and downloading.</summary>
    public void Dispose()
    {
        if (_closed.IsCancellationRequested)
        {
            return;
        }

        _closing.Cancel();
        _closing.Dispose();
    }

    // The search and the look into the folder run on their own, so a cover can be used before the last one arrived.
    private void ShowAlbum(int index)
    {
        _albumIndex = index;
        OnPropertyChanged(nameof(HasMoreAlbums));
        var album = _albums[index];
        Artist = album.Artist;
        Album = album.Title;
        Heading = _albums.Count > 1 ? CoverPhrase.With("Album {0} of {1}: {2}", index + 1, _albums.Count, album.Title) : "";

        // Off until the folder has been looked at.
        CanAddToFolder = false;
        FolderNote = "";
        CheckFolderCommand.Execute(album);
        SearchCommand.Execute(null);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task CheckFolderAsync(AlbumToCover album)
    {
        try
        {
            var obstacle = await _files.FindObstacleAsync(album, _closed);
            if (album == _albums[_albumIndex])
            {
                CanAddToFolder = obstacle is null;
                FolderNote = obstacle ?? "";
            }
        }
        catch (OperationCanceledException)
        {
            // The window was closed.
        }
    }

    // Searching again replaces a search that is still running.
    [RelayCommand(AllowConcurrentExecutions = true, CanExecute = nameof(CanMoveOn))]
    private async Task SearchAsync()
    {
        _search?.Cancel();
        using var search = CancellationTokenSource.CreateLinkedTokenSource(_closed);
        _search = search;
        Covers.Clear();
        SelectedCover = null;
        StatusText = CoverPhrase.Of("Searching…");
        _tellsOfSearch = true;
        try
        {
            var found = await _archive.SearchAsync(Artist, Album, search.Token);

            // It may have been replaced just as its answer arrived; the list then belongs to the new search.
            search.Token.ThrowIfCancellationRequested();
            foreach (var cover in found)
            {
                Covers.Add(new CoverTileViewModel(cover));
            }

            await LoadPicturesAsync(Covers.ToList(), search.Token);
        }
        catch (CoverArchiveException ex)
        {
            // The window belongs to the new search once this one was replaced.
            if (!search.IsCancellationRequested)
            {
                ShowProblem(ex.Message, SearchCommand);
            }
        }
        catch (OperationCanceledException)
        {
            // Another search took over, or the window was closed.
        }
        finally
        {
            if (_search == search)
            {
                _search = null;
            }
        }
    }

    // The sizes wait in line behind the previews, so they do not hold those up.
    private async Task LoadPicturesAsync(IReadOnlyList<CoverTileViewModel> tiles, CancellationToken cancellationToken)
    {
        using var slots = new SemaphoreSlim(ParallelDownloads);
        var previews = tiles.Select(tile => LoadPreviewAsync(tile, slots, cancellationToken)).ToList();
        var sizes = tiles.Zip(previews, (tile, preview) => LoadResolutionAsync(tile, preview, slots, cancellationToken));
        await Task.WhenAll(sizes.Append(ShowOutcomeAsync(previews)));
    }

    // Returns what went wrong, or an empty text.
    private async Task<string> LoadPreviewAsync(CoverTileViewModel tile, SemaphoreSlim slots, CancellationToken cancellationToken)
    {
        var problem = "";
        await slots.WaitAsync(cancellationToken);
        try
        {
            var bytes = await _archive.DownloadAsync(tile.Cover, CoverSize.Preview, cancellationToken);
            tile.Preview = bytes is null ? null : await Task.Run(() => Pictures.Decode(bytes, PreviewDecodeWidth), cancellationToken);
        }
        catch (CoverArchiveException ex)
        {
            problem = ex.Message;
        }
        finally
        {
            slots.Release();
        }

        // Many releases have no cover: only those that do stay.
        cancellationToken.ThrowIfCancellationRequested();
        if (tile.Preview is null)
        {
            Covers.Remove(tile);
        }

        return problem;
    }

    private async Task LoadResolutionAsync(CoverTileViewModel tile, Task preview, SemaphoreSlim slots, CancellationToken cancellationToken)
    {
        await preview;
        if (tile.Preview is null)
        {
            return;
        }

        await slots.WaitAsync(cancellationToken);
        try
        {
            if (await _archive.MeasureAsync(tile.Cover, cancellationToken) is { } size)
            {
                tile.Resolution = $"{size.Width} × {size.Height}";
            }
        }
        catch (CoverArchiveException)
        {
            // Only a detail: the cover can be used without it, so it is just not shown.
        }
        finally
        {
            slots.Release();
        }
    }

    private async Task ShowOutcomeAsync(IReadOnlyList<Task<string>> previews)
    {
        var problem = (await Task.WhenAll(previews)).FirstOrDefault(text => text.Length > 0) ?? "";
        if (!_tellsOfSearch)
        {
            // It is about a cover picked in the meantime: being saved, or why that failed.
            return;
        }

        if (Covers.Count == 0 && problem.Length > 0)
        {
            ShowProblem(problem, SearchCommand);
            return;
        }

        StatusText = Covers.Count == 0 ? CoverPhrase.Of("No covers found. Try fewer words, or only the album's name.") : "";
    }

    partial void OnStatusTextChanged(string value)
    {
        RetryCommand = null;
        _tellsOfSearch = false;
    }

    private void ShowProblem(string problem, IAsyncRelayCommand retry)
    {
        // In this order: a new status takes the old retry away.
        StatusText = problem;
        RetryCommand = retry;
    }

    private bool CanUse() => SelectedCover is not null && !IsSaving;

    private bool CanMoveOn() => !IsSaving;

    [RelayCommand(CanExecute = nameof(CanUse))]
    private async Task UseAsync()
    {
        if (SelectedCover is not { } tile)
        {
            return;
        }

        StatusText = CoverPhrase.Of("Downloading the cover…");
        IsSaving = true;
        var isDone = false;
        try
        {
            isDone = await SaveAsync(_albums[_albumIndex], tile.Cover, CanAddToFolder && AddsToFolder);
        }
        catch (CoverArchiveException ex)
        {
            ShowProblem(ex.Message, UseCommand);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusText = CoverPhrase.With("The cover could not be saved: {0}", ex.Message);
        }
        catch (OperationCanceledException)
        {
            // The window was closed.
        }
        finally
        {
            IsSaving = false;
        }

        if (isDone && !_closed.IsCancellationRequested)
        {
            ShowNext();
        }
    }

    // Returns whether everything went as asked; if not, the status says what did not.
    private async Task<bool> SaveAsync(AlbumToCover album, FoundCover cover, bool addsToFolder)
    {
        var picture = await _archive.DownloadAsync(cover, CoverSize.Full, _closed);
        if (picture is null || await Task.Run(() => Pictures.Decode(picture, CheckDecodeWidth), _closed) is null)
        {
            StatusText = CoverPhrase.Of("This cover could not be downloaded. Try another one.");
            return false;
        }

        // Kept here too, so the cover stays when the one in the music folder is moved or deleted.
        var path = await _files.KeepAsync(cover, picture);
        var isMissingFromFolder = addsToFolder && !await _files.AddToAlbumFoldersAsync(album, picture);
        await _library.SetAlbumCoverAsync(album.Tracks, path);
        if (isMissingFromFolder)
        {
            StatusText = CoverPhrase.Of("Sabtunes shows the cover now, but it could not be saved in the album's folder.");
            CanAddToFolder = false;
        }

        return !isMissingFromFolder;
    }

    [RelayCommand(CanExecute = nameof(CanMoveOn))]
    private void Skip() => ShowNext();

    private void ShowNext()
    {
        if (HasMoreAlbums)
        {
            ShowAlbum(_albumIndex + 1);
        }
        else
        {
            Finished?.Invoke(this, EventArgs.Empty);
        }
    }
}
