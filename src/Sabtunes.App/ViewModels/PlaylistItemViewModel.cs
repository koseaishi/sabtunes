using CommunityToolkit.Mvvm.ComponentModel;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// One playlist in the playlists panel, with its inline rename and delete confirmation.
/// </summary>
public sealed partial class PlaylistItemViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Name))]
    [NotifyPropertyChangedFor(nameof(IsAuto))]
    [NotifyPropertyChangedFor(nameof(HasOwnPicture))]
    private Playlist _playlist;

    // The user's own picture, or drawn from its songs' covers; null while there is neither.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCover))]
    private ThumbnailReference? _cover;

    [ObservableProperty]
    private bool _isRenaming;

    [ObservableProperty]
    private string _editName = "";

    [ObservableProperty]
    private bool _isConfirmingDelete;

    // Whether it is the one in the middle of the window.
    [ObservableProperty]
    private bool _isOpen;

    public PlaylistItemViewModel(Playlist playlist)
    {
        _playlist = playlist;
    }

    public string Name => Playlist.Name;

    /// <summary>Gets or sets the picture the user chose that <see cref="Cover"/> was drawn for.</summary>
    public string? DrawnPicture { get; set; }

    public bool HasOwnPicture => Playlist.PicturePath is not null;

    public bool HasCover => Cover is not null;

    public bool IsAuto => Playlist.IsAuto;
}
