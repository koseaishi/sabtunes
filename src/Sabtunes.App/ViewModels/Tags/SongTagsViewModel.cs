using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Tagging;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels.Tags;

/// <summary>
/// The part of the tag editor with the styles, moods and instruments Sabtunes heard in the songs. It works right away and
/// leaves the music files as they are, unlike the rest of the editor.
/// </summary>
public sealed partial class SongTagsViewModel : ObservableObject
{
    private readonly SongTagService _service;

    // Empty until their tags are shown, so nothing is changed before.
    private IReadOnlyList<string> _paths = [];

    // Bumped per load, so songs asked for later win over a slow earlier load.
    private int _loadVersion;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAdd))]
    private string _newTag = "";

    [ObservableProperty]
    private string _hint = "";

    public SongTagsViewModel(SongTagService service) => _service = service;

    /// <summary>Gets the tags all of the songs have.</summary>
    public ObservableCollection<string> Tags { get; } = [];

    /// <summary>Gets whether <see cref="NewTag"/> can be added. A comma separates tags in the rules of auto-playlists.</summary>
    public bool CanAdd => _paths.Count > 0 && !string.IsNullOrWhiteSpace(NewTag) && !NewTag.Contains(',', StringComparison.Ordinal);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task LoadAsync(IReadOnlyList<Track>? tracks)
    {
        NewTag = "";
        await ShowAsync((tracks ?? []).Select(track => track.Path).Distinct(StringComparer.OrdinalIgnoreCase).ToList());
    }

    private async Task ShowAsync(IReadOnlyList<string> paths)
    {
        var version = ++_loadVersion;
        ChangePaths([]);
        Tags.Clear();
        Hint = "";

        var shared = await Task.Run(() => FindShared(_service.GetTags(), paths));
        if (version == _loadVersion)
        {
            foreach (var tag in shared)
            {
                Tags.Add(tag);
            }

            ChangePaths(paths);
            ShowHint();
        }
    }

    private void ChangePaths(IReadOnlyList<string> paths)
    {
        _paths = paths;
        OnPropertyChanged(nameof(CanAdd));
    }

    private static List<string> FindShared(SongTags tags, IReadOnlyList<string> paths) => paths.Count == 0
        ? []
        : paths.Skip(1).Aggregate(
            tags.Of(paths[0]).ToList(),
            (shared, path) => shared.Intersect(tags.Of(path), StringComparer.OrdinalIgnoreCase).ToList());

    private void ShowHint() => Hint = Tags.Count > 0
        ? ""
        : _paths.Count > 1 ? Phrase.Of("No tag that all of these songs have.") : Phrase.Of("Nothing heard yet.");

    // Can always run: the Enter key would save the music files otherwise.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task AddAsync()
    {
        if (!CanAdd)
        {
            return;
        }

        var tag = NewTag.Trim();
        NewTag = "";
        if (!Tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
        {
            Tags.Insert(0, tag);
        }

        await SaveAsync(tag, isAdded: true);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task RemoveAsync(string? tag)
    {
        if (tag is not null && _paths.Count > 0 && Tags.Remove(tag))
        {
            await SaveAsync(tag, isAdded: false);
        }
    }

    private async Task SaveAsync(string tag, bool isAdded)
    {
        ShowHint();
        var paths = _paths;
        try
        {
            await _service.EditAsync(paths.Select(path => new SongTagEdit(path, tag, isAdded)).ToList());
        }
        catch
        {
            // What is shown must be what is stored. The editor may show other songs by now.
            if (ReferenceEquals(paths, _paths))
            {
                await ShowAsync(paths);
            }

            throw;
        }
    }
}
