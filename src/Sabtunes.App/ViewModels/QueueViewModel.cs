using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The play queue panel.
/// </summary>
public sealed partial class QueueViewModel : ObservableObject, IDisposable
{
    private readonly PlaybackService _playback;
    private readonly Dictionary<QueueItem, QueueRowViewModel> _rowsByItem = [];

    [ObservableProperty]
    private QueueRowViewModel? _selectedRow;

    [ObservableProperty]
    private QueueRowViewModel? _currentRow;

    [ObservableProperty]
    private string _summary = "";

    public QueueViewModel(PlaybackService playback)
    {
        _playback = playback;
        _playback.QueueChanged += OnQueueChanged;
        _playback.CurrentTrackChanged += OnCurrentTrackChanged;
    }

    public ObservableCollection<QueueRowViewModel> Rows { get; } = [];

    public void Dispose()
    {
        _playback.QueueChanged -= OnQueueChanged;
        _playback.CurrentTrackChanged -= OnCurrentTrackChanged;
    }

    [RelayCommand]
    private Task PlayRowAsync(QueueRowViewModel? row) =>
        row is null ? Task.CompletedTask : _playback.PlayItemAsync(row.Item);

    [RelayCommand]
    private Task RemoveRowAsync(QueueRowViewModel? row) =>
        row is null ? Task.CompletedTask : _playback.RemoveAsync(row.Item);

    [RelayCommand]
    private Task ClearAsync() => _playback.ClearAsync();

    private void OnQueueChanged(object? sender, EventArgs e)
    {
        var queue = _playback.Queue;
        var rows = new List<QueueRowViewModel>(queue.Count);
        foreach (var item in queue)
        {
            rows.Add(_rowsByItem.TryGetValue(item, out var row) ? row : new QueueRowViewModel(item));
        }

        _rowsByItem.Clear();
        for (var i = 0; i < rows.Count; i++)
        {
            rows[i].Position = i + 1;
            _rowsByItem[rows[i].Item] = rows[i];
        }

        SyncRows(rows);

        var total = queue.Aggregate(TimeSpan.Zero, (sum, item) => sum + item.Track.Duration);
        Summary = string.Create(
            CultureInfo.InvariantCulture,
            $"{queue.Count} {(queue.Count == 1 ? "track" : "tracks")} · {TimeFormat.Format(total)}");

        UpdateCurrent();
    }

    private void OnCurrentTrackChanged(object? sender, EventArgs e) => UpdateCurrent();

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
