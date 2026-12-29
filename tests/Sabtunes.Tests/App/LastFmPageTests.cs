using System.Windows;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Sabtunes.App.ViewModels.Scrobbling;
using Sabtunes.App.Views.Settings;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Scrobbling;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.App;

/// <summary>
/// Goes through connecting a profile on the real settings page, off screen, against a made-up Last.fm.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class LastFmPageTests(WpfApplicationFixture wpf)
{
    [Fact]
    public Task Page_ConnectingPausingAndDisconnecting_Works() => wpf.RunAsync(async () =>
    {
        using var bindingErrors = BindingErrorListener.Attach();
        using var engine = new FakeAudioEngine();
        using var playback = new PlaybackService(engine, Options.Create(new PlaybackOptions()), NullLogger<PlaybackService>.Instance);
        var lastFm = new FakeLastFm();
        using var service = new ScrobbleService(
            playback, new InMemoryPendingScrobbles(), lastFm, lastFm, TimeProvider.System, NullLogger<ScrobbleService>.Instance);
        service.Start();
        var shell = new RecordingShell();
        using var viewModel = new LastFmViewModel(service, lastFm, shell);
        var window = new Window { Content = new LastFmPage { DataContext = viewModel } };
        OffScreen.Show(window);

        Assert.False(viewModel.ConnectCommand.CanExecute(null));
        viewModel.ApiKey = " key ";
        viewModel.Secret = "secret";
        await viewModel.ConnectCommand.ExecuteAsync(null);
        OffScreen.Flush(window);
        Assert.True(viewModel.IsAwaitingApproval);
        Assert.Equal("https://example.invalid/key/token", Assert.Single(shell.Pages).AbsoluteUri);

        lastFm.Failure = new LastFmException(LastFmProblem.NotApproved, "Not yet");
        await viewModel.FinishCommand.ExecuteAsync(null);
        Assert.Equal("Not yet", viewModel.StatusText);
        Assert.True(viewModel.IsAwaitingApproval);

        lastFm.Failure = null;
        await viewModel.FinishCommand.ExecuteAsync(null);
        OffScreen.Flush(window);
        Assert.Equal("listener", viewModel.UserName);
        Assert.True(viewModel.IsScrobbling);
        Assert.False(viewModel.IsAwaitingApproval);
        Assert.Equal(("", ""), (viewModel.ApiKey, viewModel.Secret));

        viewModel.IsScrobbling = false;
        await viewModel.ToggleScrobblingCommand.ExecuteAsync(null);
        Assert.False(lastFm.Saved?.IsEnabled);

        await viewModel.DisconnectCommand.ExecuteAsync(null);
        OffScreen.Flush(window);
        Assert.False(viewModel.IsConnected);
        Assert.Null(lastFm.Saved);

        window.Close();
        bindingErrors.AssertNone();
    });

    [Fact]
    public Task PickMode_WhileARequestHangs_FollowsTheLastPick() => wpf.RunAsync(() =>
    {
        using var engine = new FakeAudioEngine();
        using var playback = new PlaybackService(engine, Options.Create(new PlaybackOptions()), NullLogger<PlaybackService>.Instance);
        var lastFm = new FakeLastFm { Saved = FakeLastFm.Account, IsHanging = true };
        var pending = new InMemoryPendingScrobbles();
        pending.Add(new Scrobble("Artist", "Song", "", "", 0, TimeSpan.FromMinutes(3), DateTime.UnixEpoch));
        using var service = new ScrobbleService(playback, pending, lastFm, lastFm, TimeProvider.System, NullLogger<ScrobbleService>.Instance);
        service.Start();
        using var viewModel = new LastFmViewModel(service, lastFm, new RecordingShell());

        viewModel.PickModeCommand.Execute(viewModel.Modes[1]);
        Assert.Same(viewModel.Modes[1], viewModel.Mode);
        viewModel.PickModeCommand.Execute(viewModel.Modes[0]);
        Assert.Same(viewModel.Modes[0], viewModel.Mode);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Page_BuiltInKey_ConnectsWithoutOneAndOffersTheModes() => wpf.RunAsync(async () =>
    {
        using var bindingErrors = BindingErrorListener.Attach();
        using var engine = new FakeAudioEngine();
        using var playback = new PlaybackService(engine, Options.Create(new PlaybackOptions()), NullLogger<PlaybackService>.Instance);
        var lastFm = new FakeLastFm { BuiltInApp = new LastFmApp("built-in", "secret") };
        using var service = new ScrobbleService(
            playback, new InMemoryPendingScrobbles(), lastFm, lastFm, TimeProvider.System, NullLogger<ScrobbleService>.Instance);
        service.Start();
        using var viewModel = new LastFmViewModel(service, lastFm, new RecordingShell());
        var page = new LastFmPage { DataContext = viewModel };
        var window = new Window { Content = page };
        OffScreen.Show(window);

        await viewModel.ConnectCommand.ExecuteAsync(null);
        await viewModel.FinishCommand.ExecuteAsync(null);
        OffScreen.Flush(window);
        Assert.Equal("built-in", lastFm.Saved?.App.ApiKey);
        Assert.False(viewModel.Mode.Value);

        page.ModeBox.SelectedItem = viewModel.Modes.Single(mode => mode.Value);
        await (viewModel.PickModeCommand.ExecutionTask ?? Task.CompletedTask);
        OffScreen.Flush(window);
        Assert.True(lastFm.Saved?.IsLive);
        Assert.True(viewModel.Mode.Value);

        window.Close();
        bindingErrors.AssertNone();
    });
}
