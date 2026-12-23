using CommunityToolkit.Mvvm.ComponentModel;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// One playlist in the sidebar, with its inline rename and delete confirmation.
/// </summary>
public sealed partial class PlaylistItemViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Name))]
    [NotifyPropertyChangedFor(nameof(IsAuto))]
    private Playlist _playlist;

    [ObservableProperty]
    private bool _isRenaming;

    [ObservableProperty]
    private string _editName = "";

    [ObservableProperty]
    private bool _isConfirmingDelete;

    public PlaylistItemViewModel(Playlist playlist)
    {
        _playlist = playlist;
    }

    public string Name => Playlist.Name;

    public bool IsAuto => Playlist.IsAuto;
}
