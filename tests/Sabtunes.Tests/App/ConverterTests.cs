using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.App.Views.Plugins;
using Sabtunes.Plugins;
using Sabtunes.Plugins.Converter;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.App;

/// <summary>
/// The converter in its real window, with a made-up FFmpeg.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class ConverterTests : IDisposable
{
    private static readonly string[] FileNames = ["1.flac", "2.flac", "3.flac"];

    private readonly WpfApplicationFixture _wpf;
    private readonly TemporaryDirectory _directory = new();
    private readonly FakePluginLibrary _library;
    private readonly FakeFfmpeg _ffmpeg = new();
    private readonly FakeConverterDialogs _dialogs = new();

    public ConverterTests(WpfApplicationFixture wpf)
    {
        _wpf = wpf;
        _library = new FakePluginLibrary { MusicFolders = [Path.Join(_directory.Path, "Music")] };
    }

    private string Destination => Path.Join(_directory.Path, "out");

    public void Dispose() => _directory.Dispose();

    [Fact]
    public Task Convert_OneSongFails_ConvertsTheOthersAndShowsItFirst() => RunAsync(async (window, viewModel) =>
    {
        _ffmpeg.Broken = ["2.flac"];

        await viewModel.ConvertCommand.ExecuteAsync(null);
        OffScreen.Flush(window);

        Assert.Equal([SongState.Failed, SongState.Done, SongState.Done], viewModel.Songs.Select(row => row.State));
        Assert.Equal("2.flac", viewModel.Songs[0].FileName);
        Assert.Equal("Broken.", viewModel.Songs[0].StateText);
        Assert.Equal("2 songs done · 1 with a problem, at the top of the list", viewModel.StatusText);
        Assert.True(File.Exists(Path.Join(Destination, @"Album\1.mp3")));

        // Only the failed one is left to do.
        _ffmpeg.Broken = [];
        _ffmpeg.Requests.Clear();
        await viewModel.ConvertCommand.ExecuteAsync(null);
        Assert.Single(_ffmpeg.Requests);
        Assert.False(viewModel.ConvertCommand.CanExecute(null));
    });

    [Fact]
    public Task Stop_KeepsNoHalfFilesAndCanGoOn() => RunAsync(async (_, viewModel) =>
    {
        _ffmpeg.Gate = new TaskCompletionSource().Task;
        var converting = viewModel.ConvertCommand.ExecuteAsync(null);
        await LibraryWindow.WaitUntilAsync(() => !_ffmpeg.Requests.IsEmpty);
        Assert.False(viewModel.ClearCommand.CanExecute(null));

        viewModel.StopCommand.Execute(null);
        await converting;

        Assert.All(viewModel.Songs, row => Assert.Equal(SongState.Waiting, row.State));
        Assert.Empty(Directory.GetFiles(Destination, "*", SearchOption.AllDirectories));
        Assert.True(viewModel.ConvertCommand.CanExecute(null));
    });

    [Fact]
    public Task Convert_StoppedAfterSomeSongs_TheirCoverIsThere() => RunAsync(async (_, viewModel) =>
    {
        File.WriteAllText(Path.Join(_directory.Path, @"Album\cover.jpg"), "cover");
        _ffmpeg.Facts["1.flac"] = new SongFacts { Codec = "mp3", SampleRate = 44_100 };
        viewModel.Format = TargetFormat.All.Single(format => format.IsLossless);
        _ffmpeg.Gate = new TaskCompletionSource().Task;
        var converting = viewModel.ConvertCommand.ExecuteAsync(null);
        await LibraryWindow.WaitUntilAsync(() => viewModel.DoneCount == 1);

        viewModel.StopCommand.Execute(null);
        await converting;

        Assert.True(File.Exists(Path.Join(Destination, @"Album\cover.jpg")));
    });

    [Fact]
    public Task Dispose_WhileConverting_StopsAndLeavesNoHalfFiles() => RunAsync(async (_, viewModel) =>
    {
        _ffmpeg.Gate = new TaskCompletionSource().Task;
        var converting = viewModel.ConvertCommand.ExecuteAsync(null);
        await LibraryWindow.WaitUntilAsync(() => !_ffmpeg.Requests.IsEmpty);

        viewModel.Dispose();
        await converting;

        Assert.False(viewModel.IsRunning);
        Assert.Empty(Directory.GetFiles(Destination, "*", SearchOption.AllDirectories));
    });

    [Fact]
    public Task Convert_ShowsTheCommandOfEverySongThatWasConverted() => RunAsync(async (window, viewModel) =>
    {
        _ffmpeg.Broken = ["2.flac"];
        _ffmpeg.Facts["3.flac"] = new SongFacts { Codec = "mp3", SampleRate = 44_100 };
        viewModel.Format = TargetFormat.All.Single(format => format.IsLossless);
        Assert.False(viewModel.HasCommands);

        await viewModel.ConvertCommand.ExecuteAsync(null);
        OffScreen.Flush(window);

        Assert.Equal(["ffmpeg 2.flac Keep", "ffmpeg 1.flac Keep", ""], viewModel.Songs.Select(row => row.Command));
        Assert.Contains(OffScreen.Descendants<TextBlock>(window), text => text.Text == "ffmpeg 1.flac Keep" && text.IsVisible);
        viewModel.CopyCommandsCommand.Execute(null);
        Assert.Equal($"ffmpeg 2.flac Keep{Environment.NewLine}ffmpeg 1.flac Keep", _dialogs.CopiedText);

        viewModel.Format = TargetFormat.All[0];
        Assert.False(viewModel.HasCommands);
    });

    [Fact]
    public Task Convert_FailedSongTriedAgain_ForgetsItsOldCommand() => RunAsync(async (_, viewModel) =>
    {
        _ffmpeg.Broken = ["2.flac"];
        await viewModel.ConvertCommand.ExecuteAsync(null);
        File.Delete(viewModel.Songs[0].Song.Path);

        await viewModel.ConvertCommand.ExecuteAsync(null);

        Assert.Equal(SongState.Failed, viewModel.Songs[0].State);
        Assert.Equal("", viewModel.Songs[0].Command);
    });

    [Fact]
    public Task Escape_ClosesTheWindow_ButNotWhileConverting() => RunAsync(async (window, viewModel) =>
    {
        var isClosed = false;
        window.Closed += (_, _) => isClosed = true;
        _ffmpeg.Gate = new TaskCompletionSource().Task;
        var converting = viewModel.ConvertCommand.ExecuteAsync(null);

        PressEscape(window);
        Assert.False(isClosed);

        viewModel.StopCommand.Execute(null);
        await converting;
        PressEscape(window);
        Assert.True(isClosed);
    });

    [Fact]
    public Task Convert_FilesAreThere_SaysThatNothingWasWritten() => RunAsync(async (_, viewModel) =>
    {
        await viewModel.ConvertCommand.ExecuteAsync(null);

        viewModel.Format = TargetFormat.All.Last(format => format.Extension == ".mp3");
        await viewModel.ConvertCommand.ExecuteAsync(null);

        Assert.Equal("0 songs done · 3 were there already", viewModel.StatusText);
    });

    [Fact]
    public Task Format_ChangedAfterwards_ConvertsAgain() => RunAsync(async (window, viewModel) =>
    {
        await viewModel.ConvertCommand.ExecuteAsync(null);
        Assert.False(viewModel.ConvertCommand.CanExecute(null));

        OffScreen.Descendants<ComboBox>(window).Single().SelectedItem = TargetFormat.All.Single(format => format.IsLossless);
        await viewModel.ConvertCommand.ExecuteAsync(null);

        Assert.True(File.Exists(Path.Join(Destination, @"Album\1.flac")));
        Assert.Equal("flac-16", Settings().Load().FormatId);
    });

    [Fact]
    public Task AddFolder_AddsItsMusicOnce() => RunAsync(async (_, viewModel) =>
    {
        _dialogs.Folder = Path.Join(_directory.Path, "Album");
        File.WriteAllText(Path.Join(_dialogs.Folder, "1.wav"), "");

        await viewModel.AddFolderCommand.ExecuteAsync(null);

        // The library's songs are on the list already, and the new one needs another name than 1.flac.
        Assert.Equal(4, viewModel.Songs.Count);
        Assert.Equal(@"Album\1 (2)", viewModel.Songs[^1].Song.Name);
    });

    [Fact]
    public Task FfmpegMissing_SaysSoUntilItIsThere() => RunAsync(async (window, viewModel) =>
    {
        _ffmpeg.IsInstalled = false;
        await viewModel.FindFfmpegCommand.ExecuteAsync(null);
        OffScreen.Flush(window);
        var part = OffScreen.Descendants<ConverterView>(window).Single().FfmpegPart;
        Assert.True(part.IsVisible);
        Assert.False(viewModel.ConvertCommand.CanExecute(null));

        _ffmpeg.IsInstalled = true;
        _dialogs.FfmpegPath = @"C:\Tools\ffmpeg.exe";
        await viewModel.ChooseFfmpegCommand.ExecuteAsync(null);
        OffScreen.Flush(window);
        Assert.False(part.IsVisible);
        Assert.True(viewModel.ConvertCommand.CanExecute(null));
        Assert.Equal(@"C:\Tools\ffmpeg.exe", Settings().Load().FfmpegPath);
    });

    [Fact]
    public Task Destination_InTheLibrary_ScansAfterwards() => RunAsync(async (_, viewModel) =>
    {
        Assert.False(viewModel.IsDestinationInLibrary);
        _dialogs.Folder = Path.Join(_directory.Path, @"Music\Converted");
        viewModel.ChooseDestinationCommand.Execute(null);
        Assert.True(viewModel.IsDestinationInLibrary);

        await viewModel.ConvertCommand.ExecuteAsync(null);

        Assert.Equal(1, _library.ScanCount);
    });

    private static void PressEscape(PluginWindow window)
    {
        // Never null: the window is open.
        var source = PresentationSource.FromVisual(window)!;
        var press = new KeyEventArgs(new FakeKeyboard(), source, 0, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        window.RaiseEvent(press);
        if (!press.Handled)
        {
            window.RaiseEvent(new KeyEventArgs(new FakeKeyboard(), source, 0, Key.Escape) { RoutedEvent = Keyboard.KeyDownEvent });
        }
    }

    private ConverterSettingsFile Settings() => new(_directory.Path, NullLogger.Instance);

    private Task RunAsync(Func<PluginWindow, ConverterViewModel, Task> test) => _wpf.RunAsync(async () =>
    {
        Directory.CreateDirectory(Path.Join(_directory.Path, "Album"));
        foreach (var name in FileNames)
        {
            var path = Path.Join(_directory.Path, "Album", name);
            File.WriteAllText(path, "original");
            _library.Add(path, "Album");
        }

        Settings().Save(new ConverterSettings { Destination = Destination });
        using var bindingErrors = BindingErrorListener.Attach();
        using var viewModel = new ConverterViewModel(_ffmpeg, _dialogs, Settings(), _library, NullLogger.Instance);
        var window = new PluginWindow(new PluginWindowOptions("Converter", 760, 620), new ConverterView { DataContext = viewModel });
        OffScreen.Show(window);
        try
        {
            viewModel.Add(_library.Tracks);
            await viewModel.FindFfmpegCommand.ExecuteAsync(null);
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
