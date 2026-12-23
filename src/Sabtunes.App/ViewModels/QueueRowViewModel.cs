using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// One entry in the queue list. Reused across queue changes so selection and scroll position survive.
/// </summary>
public sealed partial class QueueRowViewModel : ObservableObject
{
    [ObservableProperty]
    private int _position;

    [ObservableProperty]
    private bool _isCurrent;

    [ObservableProperty]
    private bool _isPlayed;

    public QueueRowViewModel(QueueItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        Item = item;
        var track = item.Track;
        Title = track.Title;
        Subtitle = track.Album.Length > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{track.Artist} · {track.Album}")
            : track.Artist;
        Duration = TimeFormat.Format(track.Duration);
    }

    public QueueItem Item { get; }

    public string Title { get; }

    public string Subtitle { get; }

    public string Duration { get; }
}
