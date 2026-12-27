using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Sabtunes.App.Messages;
using Sabtunes.App.Services;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels.Tags;

/// <summary>
/// The part of the tag editor that picks the cover Sabtunes shows for the songs' albums. It works right away and
/// leaves the music files as they are, unlike the rest of the editor.
/// </summary>
public sealed partial class ShownCoverViewModel : ObservableObject
{
    private readonly CoverChoiceService _covers;
    private readonly ICoverFilePicker _picker;
    private readonly IMessenger _messenger;

    private IReadOnlyList<long> _albumIds = [];
    private string? _folder;

    // Bumped per load, so songs asked for later win over a slow earlier load.
    private int _loadVersion;

    // Whether a cover was picked by hand, so there is something to undo.
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UseAutomaticCommand))]
    private bool _hasChoice;

    // Says how many albums change, which is easy to miss when the editor was opened on songs.
    [ObservableProperty]
    private string _scopeText = "";

    public ShownCoverViewModel(CoverChoiceService covers, ICoverFilePicker picker, IMessenger messenger)
    {
        _covers = covers;
        _picker = picker;
        _messenger = messenger;
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task LoadAsync(IReadOnlyList<Track>? tracks)
    {
        var version = ++_loadVersion;
        Show([], folder: null, hasChoice: false);
        if (tracks is null or [])
        {
            return;
        }

        var keys = tracks.Select(track => track.AlbumKey).ToHashSet(StringComparer.Ordinal);
        var albumIds = await _covers.FindAlbumsAsync(keys);
        var hasChoice = await _covers.HasChoiceAsync(albumIds);
        if (version == _loadVersion)
        {
            Show(albumIds, Path.GetDirectoryName(tracks[0].Path), hasChoice);
        }
    }

    private void Show(IReadOnlyList<long> albumIds, string? folder, bool hasChoice)
    {
        _albumIds = albumIds;
        _folder = folder;
        HasChoice = hasChoice;
        ScopeText = albumIds.Count > 1
            ? string.Create(CultureInfo.CurrentCulture, $"Works right away, for all {albumIds.Count:N0} albums.")
            : "Works right away, for the whole album.";
        ChooseCommand.NotifyCanExecuteChanged();
    }

    private bool CanChoose() => _albumIds.Count > 0;

    [RelayCommand(CanExecute = nameof(CanChoose))]
    private async Task ChooseAsync()
    {
        var albumIds = _albumIds;
        if (_picker.PickImage(_folder) is { } image)
        {
            await _covers.ChooseAsync(albumIds, image);
            ShowChoice(albumIds, hasChoice: true);
        }
    }

    [RelayCommand(CanExecute = nameof(HasChoice))]
    private async Task UseAutomaticAsync()
    {
        var albumIds = _albumIds;
        await _covers.UseAutomaticAsync(albumIds);
        ShowChoice(albumIds, hasChoice: false);
    }

    private void ShowChoice(IReadOnlyList<long> albumIds, bool hasChoice)
    {
        // The editor may show other songs by now.
        if (ReferenceEquals(albumIds, _albumIds))
        {
            HasChoice = hasChoice;
        }

        _messenger.Send(new CoverChosenMessage());
    }
}
