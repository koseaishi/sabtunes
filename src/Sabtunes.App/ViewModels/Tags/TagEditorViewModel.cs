using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Sabtunes.App.Messages;
using Sabtunes.App.Services;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Tags;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels.Tags;

/// <summary>
/// The tag editor: the tags stored in one or more music files, their cover, and the cover Sabtunes shows.
/// </summary>
public sealed partial class TagEditorViewModel : ObservableObject
{
    // In the order shown. The first two differ per song, so they are left out when several are edited.
    private static readonly (TagField Field, string English, bool IsPerSong)[] Layout =
    [
        (TagField.Title, "Title", true),
        (TagField.Artist, "Artist", false),
        (TagField.AlbumArtist, "Album artist", false),
        (TagField.Album, "Album", false),
        (TagField.Genre, "Genre", false),
        (TagField.Year, "Year", false),
        (TagField.TrackNumber, "Track number", true),
        (TagField.DiscNumber, "Disc number", false),
    ];

    private readonly TagEditService _tags;
    private readonly ICoverFilePicker _coverPicker;
    private readonly IMessenger _messenger;
    private readonly ILogger<TagEditorViewModel> _logger;

    private IReadOnlyList<string> _paths = [];
    private byte[]? _originalCover;
    private bool _hasDifferentCovers;
    private CoverEdit? _coverEdit;

    // Bumped per load, so songs asked for later win over a slow earlier load.
    private int _loadVersion;

    [ObservableProperty]
    private string _heading = "";

    [ObservableProperty]
    private IReadOnlyList<TagFieldViewModel> _fields = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveCoverCommand))]
    private byte[]? _cover;

    [ObservableProperty]
    private string _coverCaption = "";

    [ObservableProperty]
    private string _statusText = "";

    [ObservableProperty]
    private IReadOnlyList<TagFailure> _failures = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    [NotifyCanExecuteChangedFor(nameof(ReplaceCoverCommand))]
    [NotifyCanExecuteChangedFor(nameof(RemoveCoverCommand))]
    [NotifyCanExecuteChangedFor(nameof(UndoCoverCommand))]
    private bool _isBusy;

    public TagEditorViewModel(
        TagEditService tags,
        ICoverFilePicker coverPicker,
        ShownCoverViewModel shownCover,
        SongTagsViewModel songTags,
        IMessenger messenger,
        ILogger<TagEditorViewModel> logger)
    {
        _tags = tags;
        _coverPicker = coverPicker;
        ShownCover = shownCover;
        SongTags = songTags;
        _messenger = messenger;
        _logger = logger;
    }

    /// <summary>Raised when everything was saved, so the window closes.</summary>
    public event EventHandler? Saved;

    /// <summary>Gets the choice of the cover Sabtunes shows.</summary>
    public ShownCoverViewModel ShownCover { get; }

    /// <summary>Gets the tags Sabtunes heard.</summary>
    public SongTagsViewModel SongTags { get; }

    public bool IsSaving => IsBusy && SaveCommand.IsRunning;

    public bool HasChanges => _coverEdit is not null || Fields.Any(field => field.IsChanged);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task LoadAsync(IReadOnlyList<Track>? tracks)
    {
        if (tracks is null)
        {
            return;
        }

        ShownCover.LoadCommand.Execute(tracks);
        SongTags.LoadCommand.Execute(tracks);
        var version = ++_loadVersion;
        var paths = tracks.Select(track => track.Path).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        IsBusy = true;
        StatusText = Phrase.Of("Reading tags…");
        try
        {
            var sheet = await Task.Run(() => _tags.Read(paths, CancellationToken.None));
            if (version == _loadVersion)
            {
                // Files that cannot be read cannot be edited either; they are listed, not saved.
                _paths = paths.Except(sheet.Failures.Select(failure => failure.Path)).ToList();
                Heading = _paths.Count == 1 ? Path.GetFileName(_paths[0]) : Phrase.Count("{0:N0} song", "{0:N0} songs", _paths.Count);
                Show(sheet);
            }
        }
        finally
        {
            if (version == _loadVersion)
            {
                IsBusy = false;
                StatusText = "";
            }
        }
    }

    private void Show(TagSheet sheet)
    {
        foreach (var field in Fields)
        {
            field.PropertyChanged -= OnFieldChanged;
        }

        Fields = _paths.Count == 0 ? [] : Layout
            .Where(row => _paths.Count == 1 || !row.IsPerSong)
            .Select(row => new TagFieldViewModel(row.Field, Phrase.Of(row.English), sheet.Values[row.Field]))
            .ToList();
        foreach (var field in Fields)
        {
            field.PropertyChanged += OnFieldChanged;
        }

        Failures = sheet.Failures;
        _originalCover = sheet.Cover;
        _hasDifferentCovers = sheet.HasDifferentCovers;
        ChangeCover(null);
    }

    private void OnFieldChanged(object? sender, PropertyChangedEventArgs e) => SaveCommand.NotifyCanExecuteChanged();

    private void ChangeCover(CoverEdit? edit)
    {
        _coverEdit = edit;
        Cover = edit is null ? _originalCover : edit.Image;
        CoverCaption = edit switch
        {
            { Image: not null } => Phrase.Of("New cover"),
            { Image: null } => Phrase.Of("The cover will be removed"),
            _ when _hasDifferentCovers => Phrase.Of("The songs have different covers"),
            _ when _originalCover is null => Phrase.Of("No cover in the file"),
            _ => "",
        };
        SaveCommand.NotifyCanExecuteChanged();
        UndoCoverCommand.NotifyCanExecuteChanged();
    }

    private bool CanEditCover() => !IsBusy && _paths.Count > 0;

    private bool CanRemoveCover() => CanEditCover() && Cover is not null;

    private bool CanUndoCover() => !IsBusy && _coverEdit is not null;

    private bool CanSave() => !IsBusy && _paths.Count > 0 && HasChanges && Fields.All(field => field.IsValid);

    [RelayCommand(CanExecute = nameof(CanEditCover))]
    private async Task ReplaceCoverAsync()
    {
        if (_coverPicker.PickImage(Path.GetDirectoryName(_paths[0])) is not { } path)
        {
            return;
        }

        var image = await ReadPictureAsync(path);
        if (image is not null)
        {
            ChangeCover(new CoverEdit(image));
        }
    }

    [RelayCommand(CanExecute = nameof(CanRemoveCover))]
    private void RemoveCover() => ChangeCover(_originalCover is null ? null : new CoverEdit(null));

    [RelayCommand(CanExecute = nameof(CanUndoCover))]
    private void UndoCover() => ChangeCover(null);

    private async Task<byte[]?> ReadPictureAsync(string path)
    {
        IsBusy = true;
        try
        {
            if (new FileInfo(path).Length > FileCover.MaximumBytes)
            {
                StatusText = Phrase.Of("That picture is too big. Pick one under 15 MB.");
                return null;
            }

            var image = await File.ReadAllBytesAsync(path);
            StatusText = FileCover.FindMimeType(image) is null ? Phrase.Of("Only JPEG and PNG pictures can be stored in music files.") : "";
            return StatusText.Length == 0 ? image : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogPictureUnreadable(path, ex.Message);
            StatusText = Phrase.Of("That picture could not be opened.");
            return null;
        }
        finally
        {
            IsBusy = false;
        }
    }

    // After a failure the changes stay, so saving again retries: files that already have them are skipped.
    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        var edit = new TagEdit(
            Fields.Where(field => field.IsChanged).ToDictionary(field => field.Field, field => field.GetValue()),
            _coverEdit);
        var paths = _paths;
        var progress = new Progress<ScanProgress>(report =>
        {
            if (IsBusy)
            {
                StatusText = LibraryStatus.DescribeProgress(Phrase.Of("Saving"), report);
            }
        });

        IsBusy = true;
        try
        {
            Failures = await Task.Run(() => _tags.Save(paths, edit, progress));
        }
        finally
        {
            IsBusy = false;
            StatusText = "";
        }

        if (Failures.Count < paths.Count)
        {
            _messenger.Send(new TagsChangedMessage(HasNewCover: edit.Cover is not null));
        }

        if (Failures.Count == 0)
        {
            Saved?.Invoke(this, EventArgs.Empty);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not read the picture {Path}: {Reason}")]
    private partial void LogPictureUnreadable(string path, string reason);
}
