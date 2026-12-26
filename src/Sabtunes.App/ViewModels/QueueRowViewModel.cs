using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// One entry in the queue list. Reused across queue changes so selection and scroll position survive.
/// </summary>
public sealed partial class QueueRowViewModel : ObservableObject
{
    private readonly IThumbnailStore _thumbnails;

    [ObservableProperty]
    private int _position;

    [ObservableProperty]
    private bool _isCurrent;

    [ObservableProperty]
    private bool _isPlayed;

    public QueueRowViewModel(QueueItem item, IThumbnailStore thumbnails)
    {
        ArgumentNullException.ThrowIfNull(item);

        _thumbnails = thumbnails;
        Item = item;
        Duration = TimeFormat.Format(item.Track.Duration);
    }

    public QueueItem Item { get; }

    public string Title => Item.Track.Title;

    public string Subtitle => Item.Track.Album.Length > 0
        ? string.Create(CultureInfo.InvariantCulture, $"{Item.Track.Artist} · {Item.Track.Album}")
        : Item.Track.Artist;

    public string Duration { get; }

    /// <summary>Gets the album's cover. A new reference each time, so a refreshed row loads its image again.</summary>
    public ThumbnailReference Thumbnail => new(_thumbnails.GetThumbnailPath(Item.Track.AlbumKey));

    /// <summary>Shows the entry's tags again after they were edited.</summary>
    public void RefreshTags()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Subtitle));
        RefreshCover();
    }

    /// <summary>Shows the cover again after thumbnails changed.</summary>
    public void RefreshCover() => OnPropertyChanged(nameof(Thumbnail));
}
