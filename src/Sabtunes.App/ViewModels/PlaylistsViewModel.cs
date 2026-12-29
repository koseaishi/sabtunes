using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Sabtunes.App.Services;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The playlists panel: the list, making, renaming, deleting, ordering, importing and exporting playlists,
/// and which playlist (if any) is open in the middle of the window.
/// </summary>
public sealed partial class PlaylistsViewModel : ObservableObject, IDisposable
{
    private readonly PlaylistService _playlists;
    private readonly PlaybackService _playback;
    private readonly TrackResolver _resolver;
    private readonly IPlaylistFiles _files;
    private readonly ICoverFilePicker _pictures;
    private readonly ILogger<PlaylistsViewModel> _logger;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLibraryShown))]
    [NotifyPropertyChangedFor(nameof(IsPlaylistShown))]
    private PlaylistItemViewModel? _selectedItem;

    // The playlists songs can be added to (not auto-playlists), for "Add to playlist" menus.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasManualItems))]
    private IReadOnlyList<PlaylistItemViewModel> _manualItems = [];

    [ObservableProperty]
    private string _notice = "";

    public PlaylistsViewModel(
        PlaylistService playlists,
        PlaybackService playback,
        TrackResolver resolver,
        IPlaylistFiles files,
        ICoverFilePicker pictures,
        PlaylistViewModel view,
        ILogger<PlaylistsViewModel> logger)
    {
        _playlists = playlists;
        _playback = playback;
        _resolver = resolver;
        _files = files;
        _pictures = pictures;
        _logger = logger;
        View = view;
        _playlists.PlaylistsChanged += OnPlaylistsChanged;
    }

    /// <summary>Raised when the list has something to show: a playlist that waits for its name, or a problem.</summary>
    public event EventHandler? AttentionNeeded;

    /// <summary>Raised when the user asks for the whole library.</summary>
    public event EventHandler? LibraryRequested;

    public ObservableCollection<PlaylistItemViewModel> Items { get; } = [];

    /// <summary>Gets the open playlist's view.</summary>
    public PlaylistViewModel View { get; }

    /// <summary>Gets whether the library is shown, its albums or its artists (no playlist open).</summary>
    public bool IsLibraryShown => SelectedItem is null;

    /// <summary>Gets whether a playlist is open instead of the library.</summary>
    public bool IsPlaylistShown => SelectedItem is not null;

    public bool HasManualItems => ManualItems.Count > 0;

    /// <summary>Loads the playlists.</summary>
    /// <returns>A task that completes once they are listed.</returns>
    public Task LoadAsync() => _playlists.LoadAsync();

    public void Dispose() => _playlists.PlaylistsChanged -= OnPlaylistsChanged;

    [RelayCommand]
    private void ShowLibrary()
    {
        SelectedItem = null;
        LibraryRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private async Task PlayAsync(PlaylistItemViewModel? item)
    {
        if (item is not null)
        {
            var tracks = await _resolver.ResolveToPlayAsync([item]);
            await View.Shuffle.PlayAllAsync(item.Playlist.Id, tracks);
        }
    }

    [RelayCommand]
    private async Task PlayNextAsync(PlaylistItemViewModel? item)
    {
        if (item is not null)
        {
            await _playback.PlayNextAsync(await _resolver.ResolveToPlayAsync([item]));
        }
    }

    [RelayCommand]
    private async Task QueueAsync(PlaylistItemViewModel? item)
    {
        if (item is not null)
        {
            await _playback.EnqueueAsync(await _resolver.ResolveToPlayAsync([item]));
        }
    }

    [RelayCommand]
    private async Task NewPlaylistAsync()
    {
        var playlist = await _playlists.CreateAsync();
        var item = Find(playlist);
        SelectedItem = item;
        BeginRename(item);
    }

    [RelayCommand]
    private async Task NewAutoPlaylistAsync()
    {
        var playlist = await _playlists.CreateAsync(rule: AutoPlaylistPreset.SurpriseMix.Rule);
        SelectedItem = Find(playlist);
        View.ToggleRuleEditorCommand.Execute(null);
    }

    [RelayCommand]
    private async Task NewFromPresetAsync(AutoPlaylistPreset? preset)
    {
        if (preset is not null)
        {
            SelectedItem = Find(await _playlists.CreateAsync(preset.Name, preset.Rule));
        }
    }

    [RelayCommand]
    private async Task ChoosePictureAsync(PlaylistItemViewModel? item)
    {
        if (item is not null && _pictures.PickImage(Path.GetDirectoryName(item.Playlist.PicturePath)) is { } picture)
        {
            await _playlists.SetPictureAsync(item.Playlist, picture);
        }
    }

    [RelayCommand]
    private async Task UseSongCoversAsync(PlaylistItemViewModel? item)
    {
        if (item is not null)
        {
            await _playlists.SetPictureAsync(item.Playlist, path: null);
        }
    }

    [RelayCommand]
    private async Task ImportAsync()
    {
        Notice = "";
        Playlist? last = null;
        foreach (var path in _files.PickFilesToImport())
        {
            try
            {
                var content = await _files.ReadAsync(path);
                var paths = M3uFormat.Parse(content, Path.GetDirectoryName(path) ?? "");
                last = await _playlists.ImportAsync(Path.GetFileNameWithoutExtension(path), paths);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                LogImportFailed(path, ex);
                Report(Phrase.With("Could not import {0}", Path.GetFileName(path)));
            }
        }

        if (last is not null)
        {
            SelectedItem = Find(last);
        }
    }

    [RelayCommand]
    private async Task ExportAsync(PlaylistItemViewModel? item)
    {
        Notice = "";
        if (item is null || _files.PickExportPath(item.Name) is not { } path)
        {
            return;
        }

        try
        {
            var contents = await _playlists.GetContentsAsync(item.Playlist);
            await _files.WriteAsync(path, M3uFormat.Write(contents.Entries.Select(entry => entry.Track)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogExportFailed(path, ex);
            Report(Phrase.With("Could not export {0}", item.Name));
        }
    }

    [RelayCommand]
    private void BeginRename(PlaylistItemViewModel? item)
    {
        // F2 while already renaming must not throw away what was typed.
        if (item is null || item.IsRenaming)
        {
            return;
        }

        item.EditName = item.Name;
        item.IsRenaming = true;

        // The name is typed in the list, also for a playlist made from the album grid.
        AttentionNeeded?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private async Task CommitRenameAsync(PlaylistItemViewModel? item)
    {
        // Enter and the focus loss that follows both commit; only the first counts.
        if (item is not { IsRenaming: true })
        {
            return;
        }

        item.IsRenaming = false;
        await _playlists.RenameAsync(item.Playlist, item.EditName);
    }

    [RelayCommand]
    private static void CancelRename(PlaylistItemViewModel? item)
    {
        if (item is not null)
        {
            item.IsRenaming = false;
        }
    }

    [RelayCommand]
    private static void AskDelete(PlaylistItemViewModel? item)
    {
        if (item is not null)
        {
            item.IsConfirmingDelete = true;
        }
    }

    // One playlist's button, or Escape for whichever is asking: that need not be the open one.
    [RelayCommand]
    private void CancelDelete(PlaylistItemViewModel? item)
    {
        foreach (var asking in Items.Where(other => item is null || other == item))
        {
            asking.IsConfirmingDelete = false;
        }
    }

    [RelayCommand]
    private async Task ConfirmDeleteAsync(PlaylistItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        item.IsConfirmingDelete = false;
        if (SelectedItem == item)
        {
            SelectedItem = null;
        }

        await _playlists.DeleteAsync(item.Playlist);

        // A later playlist can get the same id.
        await View.ViewMenu.ForgetAsync(PageKeys.Playlist(item.Playlist.Id));
    }

    [RelayCommand]
    private void EditRule(PlaylistItemViewModel? item)
    {
        if (item is { IsAuto: true })
        {
            SelectedItem = item;
            if (!View.IsEditingRule)
            {
                View.ToggleRuleEditorCommand.Execute(null);
            }
        }
    }

    // Adds picked songs to a playlist, or to a new one that then waits for its name.
    [RelayCommand]
    private async Task AddToPlaylistAsync(PlaylistAddition? addition)
    {
        if (addition is null || addition.Playlist is { IsAuto: true })
        {
            return;
        }

        var tracks = await _resolver.ResolveAsync(addition.Items);
        if (tracks.Count == 0)
        {
            return;
        }

        if (addition.Playlist is { } item)
        {
            await _playlists.AddAsync(item.Playlist, tracks);
            return;
        }

        var playlist = await _playlists.CreateAsync();
        await _playlists.AddAsync(playlist, tracks);
        BeginRename(Find(playlist));
    }

    // Playlists dropped in the list move; songs and albums dropped onto a playlist are added to it.
    [RelayCommand(CanExecute = nameof(CanDrop))]
    private async Task DropAsync(ItemsDrop? drop)
    {
        if (drop is null)
        {
            return;
        }

        var moving = drop.Items.OfType<PlaylistItemViewModel>().ToList();
        if (moving.Count > 0)
        {
            await _playlists.MoveAsync(moving.Select(item => item.Playlist).ToList(), drop.Index);
            return;
        }

        if (drop.Target is PlaylistItemViewModel target)
        {
            await AddToPlaylistAsync(new PlaylistAddition(target, drop.Items));
        }
    }

    private static bool CanDrop(ItemsDrop? drop) =>
        drop is not null
        && (drop.Items.All(item => item is PlaylistItemViewModel) || drop.Target is PlaylistItemViewModel { IsAuto: false });

    private void Report(string problem)
    {
        Notice = problem;
        AttentionNeeded?.Invoke(this, EventArgs.Empty);
    }

    partial void OnSelectedItemChanged(PlaylistItemViewModel? oldValue, PlaylistItemViewModel? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.IsOpen = false;
        }

        if (newValue is null)
        {
            View.Close();
        }
        else
        {
            newValue.IsOpen = true;
            OpenInView(newValue.Playlist);
        }
    }

    // async void: called from property and event handlers; a failed load is logged and the list stays empty.
    private async void OpenInView(Playlist playlist)
    {
        try
        {
            await View.OpenAsync(playlist);
        }
        catch (Exception ex)
        {
            LogOpenFailed(playlist.Name, ex);
            Report(Phrase.With("Could not open {0}", playlist.Name));
        }
    }

    // Keeps one view model per playlist, so selection and an open rename survive changes elsewhere.
    private void OnPlaylistsChanged(object? sender, EventArgs e)
    {
        var existing = Items.ToDictionary(item => item.Playlist.Id);
        var wanted = _playlists.Playlists
            .Select(playlist => existing.TryGetValue(playlist.Id, out var item) ? Update(item, playlist) : new PlaylistItemViewModel(playlist))
            .ToList();

        for (var i = Items.Count - 1; i >= 0; i--)
        {
            if (!wanted.Contains(Items[i]))
            {
                Items.RemoveAt(i);
            }
        }

        for (var i = 0; i < wanted.Count; i++)
        {
            var at = Items.IndexOf(wanted[i]);
            if (at < 0)
            {
                Items.Insert(i, wanted[i]);
            }
            else if (at != i)
            {
                Items.Move(at, i);
            }
        }

        ManualItems = Items.Where(item => !item.IsAuto).ToList();
        if (SelectedItem is { } selected)
        {
            OpenInView(selected.Playlist);
        }
    }

    private static PlaylistItemViewModel Update(PlaylistItemViewModel item, Playlist playlist)
    {
        item.Playlist = playlist;
        return item;
    }

    private PlaylistItemViewModel? Find(Playlist playlist) => Items.FirstOrDefault(item => item.Playlist.Id == playlist.Id);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not open the playlist {Name}")]
    private partial void LogOpenFailed(string name, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not import the playlist {Path}")]
    private partial void LogImportFailed(string path, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not export the playlist to {Path}")]
    private partial void LogExportFailed(string path, Exception exception);
}
