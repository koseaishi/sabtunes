using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using Sabtunes.App.ViewModels;
using Sabtunes.App.Views.Settings;
using Sabtunes.Core.Application.Sound;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.App;

/// <summary>
/// The question before a scan, and what the top bar tells about listening to the songs.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class ListeningTests(WpfApplicationFixture wpf) : IDisposable
{
    private const double Seconds = 10;

    private readonly LibraryWindow _library = new(wpf) { AlbumsByArtist = new() { ["Alpha"] = 2 } };

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task ScanAndListen_HearsTheSongsAfterTheScanAndShowsIt() => _library.RunAsync(async (window, viewModel) =>
    {
        var sounds = _library.Get<SongSoundService>();
        var running = sounds.StartAsync();
        using var reading = new ManualResetEventSlim();
        AddSongs(reading);
        var scans = CountScans(viewModel);

        await AnswerAsync("Scan and listen");

        await LibraryWindow.WaitUntilAsync(() => window.ListeningStatus.IsVisible);
        OffScreen.Flush(window);
        Assert.Equal(1, scans());
        Assert.Equal("Listening · 0%", viewModel.Tools.Listening.Status);

        reading.Set();
        await LibraryWindow.WaitUntilAsync(() => !window.ListeningStatus.IsVisible);
        Assert.Equal(0, sounds.CountMissing());
        sounds.Dispose();
        await running;
    });

    [Fact]
    public Task ScanOnly_ScansAndStopsListening() => _library.RunAsync(async (window, viewModel) =>
    {
        var sounds = _library.Get<SongSoundService>();
        var running = sounds.StartAsync();
        using var reading = new ManualResetEventSlim();
        AddSongs(reading);
        sounds.ListenNow();
        await LibraryWindow.WaitUntilAsync(() => window.ListeningStatus.IsVisible);
        var scans = CountScans(viewModel);

        await AnswerAsync("Only scan");
        reading.Set();

        await LibraryWindow.WaitUntilAsync(() => scans() == 1 && !window.ListeningStatus.IsVisible);
        Assert.Equal(2, sounds.CountMissing());
        sounds.Dispose();
        await running;
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ScanAndListen_DuringAnotherScan_WaitsForItsOwn(bool isCancelled) => _library.RunAsync(async (_, viewModel) =>
    {
        var sounds = _library.Get<SongSoundService>();
        var running = sounds.StartAsync();
        using var reading = new ManualResetEventSlim(initialState: true);
        AddSongs(reading);
        _library.Artwork.Gate.Reset();
        var albums = viewModel.RescanCommand.ExecuteAsync(viewModel.Albums.ToList());
        await LibraryWindow.WaitUntilAsync(() => _library.Artwork.ReadCount > 2);

        await AnswerAsync("Scan and listen");
        Assert.Equal(2, sounds.CountMissing());
        if (isCancelled)
        {
            viewModel.RescanCancelCommand.Execute(null);
        }

        _library.Artwork.Gate.Set();
        await albums;

        await LibraryWindow.WaitUntilAsync(() => sounds.CountMissing() == 0 && !viewModel.IsScanning);
        sounds.Dispose();
        await running;
    });

    [Fact]
    public Task Scan_IsNamedInTheTopBar() => _library.RunAsync(async (_, viewModel) =>
    {
        var seen = new List<string>();
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.StatusText))
            {
                seen.Add(viewModel.StatusText);
            }
        };

        await viewModel.RescanCommand.ExecuteAsync(null);

        Assert.StartsWith("Scanning", seen[0], StringComparison.Ordinal);
    });

    [Fact]
    public Task AskToScan_TellsHowManySongsAreLeft() => _library.RunAsync(async (_, viewModel) =>
    {
        await viewModel.Tools.Listening.AskToScanCommand.ExecuteAsync(null);

        Assert.Equal("2 songs have not been heard yet.", viewModel.Tools.Listening.MissingSummary);
    });

    // Counts the scans that ended from now on.
    private static Func<int> CountScans(MainViewModel viewModel)
    {
        var count = 0;
        viewModel.PropertyChanged += (_, e) => count += e.PropertyName == nameof(MainViewModel.IsScanning) && !viewModel.IsScanning ? 1 : 0;
        return () => count;
    }

    // Clicks an answer in the real window.
    private async Task AnswerAsync(string answer)
    {
        var question = new ScanQuestionWindow(_library.Get<ListeningViewModel>());
        OffScreen.Show(question);
        OffScreen.Flush(question);
        var isClosed = false;
        question.Closed += (_, _) => isClosed = true;
        var button = OffScreen.Descendants<Button>(question).Single(item => Equals(item.Content, answer));

        ((IInvokeProvider)new ButtonAutomationPeer(button)).Invoke();

        await LibraryWindow.WaitUntilAsync(() => isClosed);
    }

    // Reading them waits until the event is set.
    private void AddSongs(ManualResetEventSlim reading)
    {
        foreach (var path in _library.Tags.Tags.Keys)
        {
            _library.Decoder.Songs[path] = new FakeAudioDecoder.FakeSong(Seconds, _ =>
            {
                reading.Wait(TimeSpan.FromSeconds(20));
                return (1, 1);
            });
        }
    }
}
