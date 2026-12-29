using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Playlists;

namespace Sabtunes.App.ViewModels.Settings;

/// <summary>
/// Brings over the playlists of other music players.
/// </summary>
public sealed partial class ImportViewModel : ObservableObject
{
    private readonly IMusicBeePlaylists _musicBee;
    private readonly PlaylistService _playlists;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ImportCommand))]
    private IReadOnlyList<ImportRowViewModel> _rows = [];

    // What was found, and what came of the last import.
    [ObservableProperty]
    private string _summary = "";

    [ObservableProperty]
    private string _result = "";

    /// <summary>Initializes a new instance of the <see cref="ImportViewModel"/> class.</summary>
    /// <param name="musicBee">Finds MusicBee's playlists.</param>
    /// <param name="playlists">Takes them in.</param>
    /// <param name="library">Imports playlist files.</param>
    public ImportViewModel(IMusicBeePlaylists musicBee, PlaylistService playlists, PlaylistsViewModel library)
    {
        _musicBee = musicBee;
        _playlists = playlists;
        Library = library;
    }

    public PlaylistsViewModel Library { get; }

    /// <summary>Looks for the playlists again, as they may have changed since the page was open.</summary>
    [RelayCommand]
    private async Task OpenAsync()
    {
        Result = "";
        await FindAsync();
    }

    private bool CanImport() => Rows.Any(row => row.IsPicked);

    [RelayCommand(CanExecute = nameof(CanImport))]
    private async Task ImportAsync()
    {
        var picked = Rows.Where(row => row.IsPicked).ToList();
        try
        {
            foreach (var row in picked)
            {
                await _playlists.ImportAsync(row.Name, row.Playlist.Paths);
            }

            Result = Phrase.Count("{0:N0} playlist imported.", "{0:N0} playlists imported.", picked.Count);
        }
        finally
        {
            // Also when one failed: those before it are there now and must not be picked any more.
            await FindAsync();
        }
    }

    private async Task FindAsync()
    {
        var found = await Task.Run(_musicBee.Find);
        var names = _playlists.Playlists.Select(playlist => playlist.Name).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        var rows = found.Playlists.Select(playlist => new ImportRowViewModel(playlist, names.Contains(playlist.Name))).ToList();
        foreach (var row in rows)
        {
            row.PropertyChanged += OnRowChanged;
        }

        Rows = rows;
        Summary = found switch
        {
            { UnreadableCount: > 0 } =>
                Phrase.Count("{0:N0} playlist could not be read.", "{0:N0} playlists could not be read.", found.UnreadableCount),
            { Playlists.Count: 0 } => Phrase.Of("No playlists of MusicBee were found on this computer."),
            _ => "",
        };
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e) => ImportCommand.NotifyCanExecuteChanged();
}
