using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.App.Views.Plugins;
using Sabtunes.Plugins;
using Sabtunes.Plugins.CoverSearch;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.App;

/// <summary>
/// The cover search in its real window, with a made-up archive.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class CoverSearchTests(WpfApplicationFixture wpf) : IDisposable
{
    private static readonly byte[] Picture = TestImages.CreatePng(Colors.Red);

    private readonly TemporaryDirectory _directory = new();
    private readonly FakePluginLibrary _library = new();
    private readonly FakeCoverArchive _archive = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public Task Search_ShowsOnlyReleasesWithACover() => RunAsync(["One"], async (window, viewModel) =>
    {
        await LibraryWindow.WaitUntilAsync(() => viewModel.StatusText.Length == 0);
        OffScreen.Flush(window);

        Assert.Equal(["Artist/One"], _archive.Searches);
        Assert.Equal(["With"], viewModel.Covers.Select(cover => cover.Title));
        Assert.NotNull(OffScreen.Descendants<Image>(window).Single().Source);
        Assert.False(viewModel.UseCommand.CanExecute(null));
    });

    [Fact]
    public Task Use_SavesInBothPlacesAndGoesThroughTheAlbums() => RunAsync(["One", "Two"], async (_, viewModel) =>
    {
        var finished = 0;
        viewModel.Finished += (_, _) => finished++;

        await UseFirstAsync(viewModel);
        Assert.True(File.Exists(Path.Join(_directory.Path, @"One\cover.png")));
        Assert.Equal("Two", viewModel.Album);
        Assert.Equal(0, finished);

        viewModel.AddsToFolder = false;
        await UseFirstAsync(viewModel);
        Assert.False(File.Exists(Path.Join(_directory.Path, @"Two\cover.png")));
        Assert.Equal(1, finished);

        Assert.Equal(["One", "Two"], _library.ChosenCovers.Select(chosen => chosen.Album));
        Assert.All(_library.ChosenCovers, chosen => Assert.Equal(Picture, File.ReadAllBytes(chosen.ImagePath)));
    });

    [Fact]
    public Task Search_ArchiveBusy_SaysSoAndCanBeRepeated() => RunAsync(["One"], async (window, viewModel) =>
    {
        await LibraryWindow.WaitUntilAsync(() => viewModel.StatusText.Length == 0);
        Assert.False(RetryPart(window).IsVisible);

        _archive.IsUnreachable = true;
        await viewModel.SearchCommand.ExecuteAsync(null);
        OffScreen.Flush(window);
        Assert.Equal("Busy.", viewModel.StatusText);
        Assert.True(RetryPart(window).IsVisible);

        _archive.IsUnreachable = false;
        await viewModel.RetryCommand!.ExecuteAsync(null);
        OffScreen.Flush(window);
        Assert.Single(viewModel.Covers);
        Assert.False(RetryPart(window).IsVisible);
    });

    [Fact]
    public Task Use_ArchiveBusy_RetryUsesTheSameCover() => RunAsync(["One"], async (_, viewModel) =>
    {
        await LibraryWindow.WaitUntilAsync(() => viewModel.StatusText.Length == 0);
        _archive.IsUnreachable = true;
        await UseFirstAsync(viewModel);
        Assert.Empty(_library.ChosenCovers);

        _archive.IsUnreachable = false;
        await viewModel.RetryCommand!.ExecuteAsync(null);

        Assert.Single(_library.ChosenCovers);
    });

    [Fact]
    public Task Use_WhileDownloading_TheAlbumStaysTheOneShown() => RunAsync(["One", "Two"], async (_, viewModel) =>
    {
        var gate = new TaskCompletionSource();
        _archive.FullGate = gate.Task;
        var usage = UseFirstAsync(viewModel);
        await LibraryWindow.WaitUntilAsync(() => viewModel.IsSaving);

        Assert.False(viewModel.SkipCommand.CanExecute(null));
        Assert.False(viewModel.SearchCommand.CanExecute(null));
        Assert.False(viewModel.UseCommand.CanExecute(null));
        Assert.Equal("One", viewModel.Album);

        gate.SetResult();
        await usage;
        Assert.Equal("Two", viewModel.Album);
        Assert.True(viewModel.SkipCommand.CanExecute(null));
    });

    [Fact]
    public Task Close_WhileDownloading_SavesNothing() => RunAsync(["One"], async (window, viewModel) =>
    {
        _archive.FullGate = new TaskCompletionSource().Task;
        var usage = UseFirstAsync(viewModel);
        await LibraryWindow.WaitUntilAsync(() => viewModel.IsSaving);

        window.Close();
        viewModel.Dispose();
        await usage;

        Assert.Empty(_library.ChosenCovers);
        Assert.False(File.Exists(Path.Join(_directory.Path, @"One\cover.png")));
    });

    [Fact]
    public Task Search_ReplacedJustAsItsAnswerArrives_AddsNothing() => RunAsync(["One"], async (_, viewModel) =>
    {
        await LibraryWindow.WaitUntilAsync(() => viewModel.StatusText.Length == 0);
        var gate = new TaskCompletionSource();
        _archive.SearchGate = gate.Task;
        var first = viewModel.SearchCommand.ExecuteAsync(null);
        _archive.SearchGate = Task.CompletedTask;
        await viewModel.SearchCommand.ExecuteAsync(null);

        gate.SetResult();
        await first;

        Assert.Single(viewModel.Covers);
    });

    [Fact]
    public Task Search_ReplacedJustAsItFails_ShowsNoProblem() => RunAsync(["One"], async (_, viewModel) =>
    {
        await LibraryWindow.WaitUntilAsync(() => viewModel.StatusText.Length == 0);
        var gate = new TaskCompletionSource();
        _archive.SearchGate = gate.Task;
        var first = viewModel.SearchCommand.ExecuteAsync(null);
        _archive.SearchGate = Task.CompletedTask;
        await viewModel.SearchCommand.ExecuteAsync(null);

        _archive.IsUnreachable = true;
        gate.SetResult();
        await first;

        Assert.Single(viewModel.Covers);
        Assert.Equal("", viewModel.StatusText);
        Assert.Null(viewModel.RetryCommand);
    });

    [Fact]
    public Task Search_ShowsHowLargeEachCoverIs() => RunAsync(["One"], async (_, viewModel) =>
    {
        await viewModel.SearchCommand.ExecuteAsync(null);

        Assert.Equal("1200 × 1190", Assert.Single(viewModel.Covers).Resolution);
    });

    [Fact]
    public Task Search_SizeCannotBeRead_StillShowsTheCover() => RunAsync(["One"], async (_, viewModel) =>
    {
        _archive.Size = null;
        await viewModel.SearchCommand.ExecuteAsync(null);

        Assert.Equal("", Assert.Single(viewModel.Covers).Resolution);
        Assert.Equal("", viewModel.StatusText);
    });

    private static StackPanel RetryPart(PluginWindow window) =>
        OffScreen.Descendants<CoverSearchView>(window).Single().RetryPart;

    private static async Task UseFirstAsync(CoverSearchViewModel viewModel)
    {
        await LibraryWindow.WaitUntilAsync(() => viewModel.StatusText.Length == 0 && viewModel.CanAddToFolder);
        viewModel.SelectedCover = viewModel.Covers[0];
        await viewModel.UseCommand.ExecuteAsync(null);
    }

    private Task RunAsync(string[] albums, Func<PluginWindow, CoverSearchViewModel, Task> test) => wpf.RunAsync(async () =>
    {
        foreach (var album in albums)
        {
            Directory.CreateDirectory(Path.Join(_directory.Path, album));
            _library.Add(Path.Join(_directory.Path, album, "1.flac"), album);
        }

        _archive.Add("With", Picture);
        _archive.Add("Without", picture: null);
        _archive.Add("Damaged", [1, 2, 3]);
        using var bindingErrors = BindingErrorListener.Attach();
        using var viewModel = new CoverSearchViewModel(
            _archive,
            new CoverFiles(Path.Join(_directory.Path, "data"), _library, NullLogger.Instance),
            _library,
            AlbumToCover.From(_library.Tracks));
        var window = new PluginWindow(new PluginWindowOptions("Search", 760, 620), new CoverSearchView { DataContext = viewModel });
        OffScreen.Show(window);
        try
        {
            viewModel.Start();
            await test(window, viewModel);
            OffScreen.Flush(window);
        }
        finally
        {
            window.Close();
        }

        bindingErrors.AssertNone();
    });
}
