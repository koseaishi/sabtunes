using System.Windows.Controls;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.App.Messages;
using Sabtunes.App.Services;
using Sabtunes.App.ViewModels.Tags;
using Sabtunes.App.Views.Tags;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Tags;
using Sabtunes.Core.Domain;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.App;

[Collection(WpfApplicationTests.Name)]
public sealed class TagEditorTests : IDisposable
{
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    private readonly WpfApplicationFixture _wpf;
    private readonly TemporaryDirectory _directory = new();
    private readonly InMemoryTagStore _store = new();
    private readonly CoverPicker _picker = new();
    private readonly InMemoryLibraryRepository _library = new();
    private readonly InMemoryCoverOverrides _choices = new();
    private int _coversChosen;
    private readonly List<TagsChangedMessage> _messages = [];
    private readonly TagEditorViewModel _editor;

    public TagEditorTests(WpfApplicationFixture wpf)
    {
        _wpf = wpf;
        var messenger = new WeakReferenceMessenger();
        messenger.Register<TagEditorTests, TagsChangedMessage>(this, static (self, message) => self._messages.Add(message));
        messenger.Register<TagEditorTests, CoverChosenMessage>(this, static (self, _) => self._coversChosen++);
        _editor = new TagEditorViewModel(
            new TagEditService(_store, NullLogger<TagEditService>.Instance),
            _picker,
            new ShownCoverViewModel(new CoverChoiceService(_library, _choices), _picker, messenger),
            new SongTagsViewModel(InMemorySongTagEdits.CreateService()),
            messenger,
            NullLogger<TagEditorViewModel>.Instance);
        _store.Add("a", Png, (TagField.Title, "One"), (TagField.Artist, "Artist"), (TagField.Album, "Album"));
        _store.Add("b", null, (TagField.Title, "Two"), (TagField.Artist, "Other"), (TagField.Album, "Album"));
    }

    public void Dispose()
    {
        _store.Dispose();
        _directory.Dispose();
    }

    [Fact]
    public async Task Save_OneSong_WritesOnlyWhatWasChanged()
    {
        await LoadAsync("a");
        Assert.False(_editor.SaveCommand.CanExecute(null));

        Field(TagField.Title).Text = " Corrected ";
        await _editor.SaveCommand.ExecuteAsync(null);

        var (path, edit) = Assert.Single(_store.Writes);
        Assert.Equal("a", path);
        Assert.Equal(new Dictionary<TagField, string> { [TagField.Title] = "Corrected" }, edit.Values);
        Assert.Null(edit.Cover);
        Assert.Equal([new TagsChangedMessage(HasNewCover: false)], _messages);
    }

    [Fact]
    public async Task Load_SeveralSongs_HidesTitlesAndKeepsDifferingValuesUnlessCleared()
    {
        await LoadAsync("a", "b");
        Assert.DoesNotContain(_editor.Fields, field => field.Field is TagField.Title or TagField.TrackNumber);
        var artist = Field(TagField.Artist);
        Assert.Equal("", artist.Text);
        Assert.False(artist.IsChanged);

        artist.ClearCommand.Execute(null);
        Assert.True(artist.IsChanged);
        artist.UndoCommand.Execute(null);
        Assert.False(artist.IsChanged);

        artist.ClearCommand.Execute(null);
        await _editor.SaveCommand.ExecuteAsync(null);

        Assert.All(_store.Files.Values, file => Assert.Equal("", file.Values[TagField.Artist]));
        Assert.Equal(["One", "Two"], _store.Files.Values.Select(file => file.Values[TagField.Title]));
    }

    [Theory]
    [InlineData(TagField.Artist, " ")]
    [InlineData(TagField.Artist, " ; ")]
    [InlineData(TagField.Year, "0")]
    public async Task Load_BlankTypedOverDifferentValues_ChangesNothing(TagField field, string text)
    {
        _store.Add("c", null, (TagField.Year, "2024"));
        await LoadAsync("a", "c");

        Field(field).Text = text;

        Assert.False(_editor.HasChanges);
        Assert.False(_editor.SaveCommand.CanExecute(null));
    }

    [Fact]
    public async Task Save_OddNumberAlreadyInTheFile_DoesNotStopOtherChanges()
    {
        _store.Add("c", null, (TagField.TrackNumber, "70000"));
        await LoadAsync("c");

        Field(TagField.Title).Text = "Corrected";

        Assert.True(_editor.SaveCommand.CanExecute(null));
    }

    [Fact]
    public async Task Save_InvalidYear_IsNotPossible()
    {
        await LoadAsync("a");

        Field(TagField.Year).Text = "last year";

        Assert.False(_editor.SaveCommand.CanExecute(null));
    }

    [Fact]
    public async Task Save_LockedFile_ListsItAndCanBeRepeated()
    {
        await LoadAsync("a", "b");
        _store.LockedPaths.Add("b");
        var savedCount = 0;
        _editor.Saved += (_, _) => savedCount++;
        Field(TagField.Genre).Text = "Rock";

        await _editor.SaveCommand.ExecuteAsync(null);
        Assert.Equal("b", Assert.Single(_editor.Failures).Path);
        Assert.Equal(0, savedCount);

        _store.LockedPaths.Clear();
        await _editor.SaveCommand.ExecuteAsync(null);

        Assert.Empty(_editor.Failures);
        Assert.Equal(1, savedCount);
        Assert.Equal(["a", "b"], _store.Writes.Select(write => write.Path));
    }

    [Fact]
    public async Task ReplaceCover_AcceptsOnlyPicturesMusicFilesCanHold()
    {
        await LoadAsync("b");
        _picker.Path = Path.Join(_directory.Path, "cover.png");
        await File.WriteAllTextAsync(_picker.Path, "not a picture");
        await _editor.ReplaceCoverCommand.ExecuteAsync(null);
        Assert.False(_editor.HasChanges);
        Assert.NotEqual("", _editor.StatusText);

        await File.WriteAllBytesAsync(_picker.Path, Png);
        await _editor.ReplaceCoverCommand.ExecuteAsync(null);
        await _editor.SaveCommand.ExecuteAsync(null);

        Assert.Equal(Png, _store.Files["b"].Cover);
        Assert.Equal([new TagsChangedMessage(HasNewCover: true)], _messages);
    }

    [Fact]
    public Task Window_OneOrSeveralSongs_BindsWithoutErrorsAndClosesOnceSaved() => _wpf.RunAsync(async () =>
    {
        using var bindingErrors = BindingErrorListener.Attach();
        var window = new TagEditorWindow(_editor);
        var isClosed = false;
        window.Closed += (_, _) => isClosed = true;
        OffScreen.Show(window);

        await LoadAsync("a", "b");
        OffScreen.Flush(window);
        // One box more, for a tag of the user's own.
        Assert.Equal(_editor.Fields.Count + 1, OffScreen.Descendants<TextBox>(window).Count());
        Assert.NotNull(OffScreen.Descendants<Image>(window).Single().Source);

        await LoadAsync("a");
        _store.LockedPaths.Add("a");
        Field(TagField.Title).Text = "Corrected";
        await _editor.SaveCommand.ExecuteAsync(null);
        OffScreen.Flush(window);
        Assert.False(isClosed);

        _store.LockedPaths.Clear();
        await _editor.SaveCommand.ExecuteAsync(null);

        Assert.True(isClosed);
        bindingErrors.AssertNone();
    });

    [Fact]
    public async Task IsSaving_WhileFilesAreWritten_HoldsTheApp()
    {
        await LoadAsync("a");
        _store.Gate.Reset();
        Field(TagField.Title).Text = "Corrected";

        var saving = _editor.SaveCommand.ExecuteAsync(null);
        var wasSaving = _editor.IsSaving;
        _store.Gate.Set();
        await saving;

        Assert.True(wasSaving);
        Assert.False(_editor.IsSaving);
    }

    [Fact]
    public async Task ShownCover_ChosenAndUndone_WorksWithoutTouchingTheFiles()
    {
        var track = TestTracks.Create(@"C:\m\Album\1.flac");
        _store.Add(track.Path);
        _library.Albums.Add(new AlbumSummary(7, track.AlbumKey, track.AlbumArtist, track.Album, 2020, 1));
        _library.AlbumTracks[7] = [track];
        await _editor.LoadCommand.ExecuteAsync(new[] { track });
        var shown = _editor.ShownCover;
        await (shown.LoadCommand.ExecutionTask ?? Task.CompletedTask);
        Assert.False(shown.UseAutomaticCommand.CanExecute(null));

        _picker.Path = @"C:\pics\front.png";
        await shown.ChooseCommand.ExecuteAsync(null);
        Assert.Equal(@"C:\pics\front.png", _choices.Find(@"C:\m\Album"));
        Assert.True(shown.UseAutomaticCommand.CanExecute(null));

        await shown.UseAutomaticCommand.ExecuteAsync(null);
        Assert.Null(_choices.Find(@"C:\m\Album"));
        Assert.False(shown.UseAutomaticCommand.CanExecute(null));

        Assert.Equal(2, _coversChosen);
        Assert.Empty(_store.Writes);
        Assert.False(_editor.HasChanges);
    }

    [Fact]
    public async Task ShownCover_ChosenEarlier_CanBeUndone()
    {
        var track = TestTracks.Create(@"C:\m\Album\1.flac");
        _library.Albums.Add(new AlbumSummary(7, track.AlbumKey, track.AlbumArtist, track.Album, 2020, 1));
        _library.AlbumTracks[7] = [track];
        _choices.Set([@"C:\m\Album"], "a.png");

        await _editor.ShownCover.LoadCommand.ExecuteAsync(new[] { track });

        Assert.True(_editor.ShownCover.UseAutomaticCommand.CanExecute(null));
    }

    [Fact]
    public async Task ShownCover_SongsOfSeveralAlbums_SaysHowManyChange()
    {
        var first = TestTracks.Create(@"C:\m\One\1.flac") with { Album = "One" };
        var second = TestTracks.Create(@"C:\m\Two\1.flac") with { Album = "Two" };
        _library.Albums.Add(new AlbumSummary(1, first.AlbumKey, first.AlbumArtist, first.Album, 2020, 1));
        _library.Albums.Add(new AlbumSummary(2, second.AlbumKey, second.AlbumArtist, second.Album, 2020, 1));

        await _editor.ShownCover.LoadCommand.ExecuteAsync(new[] { first, second });
        Assert.Contains("all 2 albums", _editor.ShownCover.ScopeText, StringComparison.Ordinal);

        await _editor.ShownCover.LoadCommand.ExecuteAsync(new[] { first });
        Assert.Contains("the whole album", _editor.ShownCover.ScopeText, StringComparison.Ordinal);
    }

    private Task LoadAsync(params string[] paths) => _editor.LoadCommand.ExecuteAsync(paths.Select(path => TestTracks.Create(path)).ToList());

    private TagFieldViewModel Field(TagField field) => _editor.Fields.Single(row => row.Field == field);

    private sealed class CoverPicker : ICoverFilePicker
    {
        public string? Path { get; set; }

        public string? PickImage(string? startFolder) => Path;
    }
}
