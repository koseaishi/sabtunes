using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Sabtunes.App.Messages;
using Sabtunes.App.Services;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The play queue panel: what was played, what plays now and what comes next. Entries playback jumped past are left
/// out; they are not part of what was played, and "previous" still reaches them.
/// </summary>
public sealed partial class QueueViewModel : ObservableObject, IRecipient<ThumbnailsReplacedMessage>, IDisposable
{
    // Room for two digits from the start, so that covers do not move when a short queue grows.
    private const int MinPositionDigits = 2;

    private readonly PlaybackService _playback;
    private readonly IMessenger _messenger;
    private readonly IShell _shell;
    private readonly TrackResolver _resolver;
    private readonly IThumbnailStore _thumbnails;
    private readonly Dictionary<QueueItem, QueueRowViewModel> _rowsByItem = [];

    [ObservableProperty]
    private QueueRowViewModel? _selectedRow;

    [ObservableProperty]
    private QueueRowViewModel? _currentRow;

    [ObservableProperty]
    private string _summary = "";

    // As wide as the highest position; gives the position column the same width in every row.
    [ObservableProperty]
    private string _widestPosition = new('0', MinPositionDigits);

    public QueueViewModel(
        PlaybackService playback, IMessenger messenger, IShell shell, TrackResolver resolver, IThumbnailStore thumbnails)
    {
        _playback = playback;
        _messenger = messenger;
        _resolver = resolver;
        _shell = shell;
        _thumbnails = thumbnails;
        _playback.QueueChanged += OnQueueChanged;
        _playback.CurrentTrackChanged += OnCurrentTrackChanged;
        _playback.TrackDetailsChanged += OnTrackDetailsChanged;
        _messenger.Register(this);
    }

    public ObservableCollection<QueueRowViewModel> Rows { get; } = [];

    public void Dispose()
    {
        _playback.QueueChanged -= OnQueueChanged;
        _playback.CurrentTrackChanged -= OnCurrentTrackChanged;
        _playback.TrackDetailsChanged -= OnTrackDetailsChanged;
        _messenger.UnregisterAll(this);
    }

    public void Receive(ThumbnailsReplacedMessage message)
    {
        foreach (var row in Rows)
        {
            row.RefreshCover();
        }
    }

    /// <summary>Moves rows to a place in the queue (dragging rows within it).</summary>
    /// <param name="rows">The rows.</param>
    /// <param name="index">The drop position, counted in rows before the move.</param>
    /// <returns>A task that completes once the following track is ready again.</returns>
    public Task MoveRowsAsync(IEnumerable<QueueRowViewModel> rows, int index) =>
        _playback.MoveAsync(rows.Select(row => row.Item).ToList(), ToQueueIndex(index));

    // Queue rows dropped on the queue move; albums, songs and playlists are inserted where they were dropped.
    [RelayCommand]
    private async Task DropAsync(ItemsDrop? drop)
    {
        if (drop is null)
        {
            return;
        }

        var rows = drop.Items.OfType<QueueRowViewModel>().ToList();
        if (rows.Count > 0)
        {
            await MoveRowsAsync(rows, drop.Index);
            return;
        }

        var tracks = await _resolver.ResolveToPlayAsync(drop.Items);
        if (tracks.Count > 0)
        {
            await _playback.InsertAsync(tracks, ToQueueIndex(drop.Index));
        }
    }

    // The row commands take one row (double-click) or the list's selected rows (menu, keys).
    [RelayCommand]
    private Task PlayRowAsync(object? selection) =>
        Selected(selection) is [var first, ..] ? _playback.PlayItemAsync(first.Item) : Task.CompletedTask;

    [RelayCommand]
    private Task PlayRowsNextAsync(object? selection) => _playback.MoveToNextAsync(SelectedItems(selection));

    [RelayCommand]
    private Task RemoveRowAsync(object? selection) => _playback.RemoveAsync(SelectedItems(selection));

    [RelayCommand]
    private void ShowAlbum(object? selection)
    {
        if (Selected(selection) is [var first, ..])
        {
            _messenger.Send(new ShowAlbumMessage(first.Item.Track.AlbumKey));
        }
    }

    [RelayCommand]
    private void OpenFolder(object? selection)
    {
        if (Selected(selection) is [var first, ..])
        {
            _shell.ShowInFolder(first.Item.Track.Path);
        }
    }

    [RelayCommand]
    private Task ClearPlayedAsync() => _playback.ClearPlayedAsync();

    [RelayCommand]
    private Task ClearAsync() => _playback.ClearAsync();

    private List<QueueRowViewModel> Selected(object? selection) => Selection.InOrder(selection, Rows);

    private List<QueueItem> SelectedItems(object? selection) => Selected(selection).Select(row => row.Item).ToList();

    // The queue also holds entries without a row.
    private int ToQueueIndex(int rowIndex)
    {
        if (rowIndex >= Rows.Count)
        {
            return _playback.Queue.Count;
        }

        var item = Rows[Math.Max(rowIndex, 0)].Item;
        return _playback.Queue.TakeWhile(other => other != item).Count();
    }

    private void OnQueueChanged(object? sender, EventArgs e) => Refresh();

    // Going to another track can also bring back an entry that was passed over, or pass over others.
    private void OnCurrentTrackChanged(object? sender, EventArgs e) => Refresh();

    private void OnTrackDetailsChanged(object? sender, EventArgs e)
    {
        foreach (var row in Rows)
        {
            row.RefreshTags();
        }
    }

    private void Refresh()
    {
        var queue = _playback.Queue.Where(item => !item.IsPassedOver).ToList();
        var rows = new List<QueueRowViewModel>(queue.Count);
        foreach (var item in queue)
        {
            rows.Add(_rowsByItem.TryGetValue(item, out var row) ? row : new QueueRowViewModel(item, _thumbnails));
        }

        _rowsByItem.Clear();
        for (var i = 0; i < rows.Count; i++)
        {
            rows[i].Position = i + 1;
            _rowsByItem[rows[i].Item] = rows[i];
        }

        SyncRows(rows);

        var digits = rows.Count.ToString(CultureInfo.InvariantCulture).Length;
        WidestPosition = new string('0', Math.Max(digits, MinPositionDigits));

        var total = queue.Aggregate(TimeSpan.Zero, (sum, item) => sum + item.Track.Duration);
        Summary = string.Create(
            CultureInfo.InvariantCulture,
            $"{queue.Count} {(queue.Count == 1 ? "track" : "tracks")} · {TimeFormat.Format(total)}");

        UpdateCurrent();
    }

    // Applies only the differences (remove, move, insert), never a reset: a reset would make the ListBox drop
    // its selection and scroll position on every queue edit.
    private void SyncRows(List<QueueRowViewModel> wanted)
    {
        // A whole new queue (playing another album): nothing to preserve, and one reset beats many removes.
        if (!Rows.Any(row => _rowsByItem.ContainsKey(row.Item)))
        {
            Rows.Clear();
        }

        for (var i = Rows.Count - 1; i >= 0; i--)
        {
            if (!_rowsByItem.ContainsKey(Rows[i].Item))
            {
                Rows.RemoveAt(i);
            }
        }

        for (var i = 0; i < wanted.Count; i++)
        {
            if (i < Rows.Count && Rows[i] == wanted[i])
            {
                continue;
            }

            var existing = Rows.IndexOf(wanted[i]);
            if (existing >= 0)
            {
                Rows.Move(existing, i);
            }
            else
            {
                Rows.Insert(i, wanted[i]);
            }
        }
    }

    private void UpdateCurrent()
    {
        var current = _playback.CurrentItem;
        var currentIndex = current is not null && _rowsByItem.TryGetValue(current, out var currentRow)
            ? currentRow.Position - 1
            : -1;
        for (var i = 0; i < Rows.Count; i++)
        {
            Rows[i].IsCurrent = i == currentIndex;
            Rows[i].IsPlayed = i < currentIndex;
        }

        CurrentRow = currentIndex >= 0 ? Rows[currentIndex] : null;
    }
}
