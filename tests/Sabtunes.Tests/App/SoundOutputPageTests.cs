using System.Windows;
using Sabtunes.App.ViewModels;
using Sabtunes.App.ViewModels.Settings;
using Sabtunes.App.Views;
using Sabtunes.App.Views.Settings;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Tests.App;

/// <summary>
/// The playback page of the settings, on made-up devices.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class SoundOutputPageTests(WpfApplicationFixture wpf) : IDisposable
{
    private static readonly SignalPath CdExclusive = new()
    {
        SourceSampleRate = 44100,
        SourceBits = 16,
        SourceChannels = 2,
        Kind = OutputKind.Exclusive,
        OutputSampleRate = 44100,
        OutputBits = 24,
        GainDb = 0,
    };

    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task Device_Picked_IsUsedAndShown() => RunAsync(async (window, page, _) =>
    {
        Assert.Equal(["The one Windows uses", "Speakers", "Headphones"], page.DeviceBox.Items.Cast<SettingChoice<OutputDevice>>().Select(device => device.Title));
        Assert.Equal("", ((SettingChoice<OutputDevice>)page.DeviceBox.SelectedItem).Value.Id);

        page.DeviceBox.SelectedIndex = 2;

        await LibraryWindow.WaitUntilAsync(() => _library.Engine.Output.DeviceId == "headphones");
        OffScreen.Flush(window);
        Assert.Equal("Headphones", ((SettingChoice<OutputDevice>)page.DeviceBox.SelectedItem).Title);
    });

    [Fact]
    public Task Device_Unplugged_StaysInTheListAsNotConnected() => RunAsync(async (window, page, _) =>
    {
        page.DeviceBox.SelectedIndex = 2;
        await LibraryWindow.WaitUntilAsync(() => _library.Engine.Output.DeviceId == "headphones");

        _library.Outputs.Devices.RemoveAll(device => device.Id == "headphones");
        _library.Outputs.RaiseChanged();

        await LibraryWindow.WaitUntilAsync(() => page.DeviceBox.Items.Cast<SettingChoice<OutputDevice>>().Any(device => device.Title == "Headphones (not connected)"));
        OffScreen.Flush(window);
        Assert.Equal("headphones", ((SettingChoice<OutputDevice>)page.DeviceBox.SelectedItem).Value.Id);
        Assert.Equal("headphones", _library.Engine.Output.DeviceId);
    });

    [Fact]
    public Task Exclusive_KeepsTheDevice_AndTurnsTheVolumeDown() => RunAsync(async (window, page, player) =>
    {
        player.VolumePercent = 90;
        page.DeviceBox.SelectedIndex = 1;
        await LibraryWindow.WaitUntilAsync(() => _library.Engine.Output.DeviceId == "speakers");
        Assert.False(page.UntouchedSwitch.IsEnabled);

        page.WayBox.SelectedIndex = 1;

        await LibraryWindow.WaitUntilAsync(() => _library.Engine.Output.Kind == OutputKind.Exclusive);
        OffScreen.Flush(window);
        Assert.Equal("speakers", _library.Engine.Output.DeviceId);
        Assert.Equal(20, player.VolumePercent);
        Assert.True(page.UntouchedSwitch.IsEnabled);
    });

    [Fact]
    public Task Exclusive_WhileMuted_UnmutesQuietly() => RunAsync(async (_, page, player) =>
    {
        player.VolumePercent = 90;
        player.ToggleMute();

        page.WayBox.SelectedIndex = 1;
        await LibraryWindow.WaitUntilAsync(() => _library.Engine.Output.Kind == OutputKind.Exclusive);
        Assert.Equal(0, player.VolumePercent);
        player.ToggleMute();

        Assert.Equal(20, player.VolumePercent);
    });

    [Fact]
    public Task Asio_IsUsedOnceADriverIsPicked_ThenShowsItsChannels() => RunAsync(async (window, page, _) =>
    {
        page.WayBox.SelectedIndex = 2;
        await LibraryWindow.WaitUntilAsync(() => page.DeviceBox.Items.Count == 2);
        OffScreen.Flush(window);
        Assert.Equal(OutputKind.Shared, _library.Engine.Output.Kind);
        Assert.Equal(Visibility.Visible, page.HintText.Visibility);
        Assert.Equal(Visibility.Collapsed, page.DriverPanel.Visibility);

        page.DeviceBox.SelectedIndex = 0;
        await LibraryWindow.WaitUntilAsync(() => page.ChannelBox.Items.Count == 2);
        OffScreen.Flush(window);
        Assert.Equal("Interface", _library.Engine.Output.DeviceId);
        Assert.Equal(Visibility.Collapsed, page.HintText.Visibility);
        Assert.Equal(["1 + 2: Left, Right", "3 + 4: Third, Fourth"], page.ChannelBox.Items.Cast<SettingChoice<int>>().Select(pair => pair.Title));
        Assert.Equal(0, page.ChannelBox.SelectedIndex);

        page.ChannelBox.SelectedIndex = 1;
        await LibraryWindow.WaitUntilAsync(() => _library.Engine.Output.FirstChannel == 2);

        ((SoundOutputViewModel)page.DataContext).ShowDriverPanelCommand.Execute(null);
        await LibraryWindow.WaitUntilAsync(() => _library.Outputs.ShownPanels.Count == 1);
    });

    [Fact]
    public Task Untouched_HoldsTheVolumeAtFull_AndLeavesReplayGainOut() => RunAsync(async (window, page, player) =>
    {
        page.WayBox.SelectedIndex = 1;
        await LibraryWindow.WaitUntilAsync(() => _library.Engine.Output.Kind == OutputKind.Exclusive);
        OffScreen.Flush(window);

        page.UntouchedSwitch.Command.Execute(null);
        await LibraryWindow.WaitUntilAsync(() => page.UntouchedSwitch.IsChecked == true);
        OffScreen.Flush(window);

        Assert.Equal(1, _library.Engine.Volume);
        Assert.False(player.CanChangeVolume);
        Assert.False(page.GainBox.IsEnabled);
        player.ChangeVolume(-10);
        Assert.Equal(1, _library.Engine.Volume);
        player.ToggleMute();
        Assert.Equal(0, _library.Engine.Volume);
    });

    [Fact]
    public Task Signal_WhilePlaying_IsSpelledOut() => RunAsync(async (window, page, player) =>
    {
        Assert.Equal("Shown while a song plays.", page.ChangesLine.Text);
        _library.Engine.Signal = CdExclusive;
        player.VolumePercent = 100;

        await _library.Get<PlaybackService>().PlayAsync(TestTracks.Many(@"C:\Music\a.flac"), 0);
        OffScreen.Flush(window);
        Assert.Equal("FLAC 16/44.1 → WASAPI Exclusive 24/44.1", page.SignalLine.Text);
        Assert.Equal("Nothing changes the sound on the way.", page.ChangesLine.Text);
        Assert.Contains(_library.Get<NowPlayingViewModel>().Details, row => row is { Label: "Output", Value: "WASAPI Exclusive 24/44.1" });

        player.VolumePercent = 50;
        OffScreen.Flush(window);
        Assert.Equal("On the way: volume", page.ChangesLine.Text);
        Assert.Contains(_library.Get<NowPlayingViewModel>().Details, row => row is { Label: "Output", Value: "WASAPI Exclusive 24/44.1 (volume)" });
    });

    [Fact]
    public Task Problem_IsShownHereAndInTheMainWindow_UntilItPlaysAgain() => RunAsync(async (window, page, player) =>
    {
        var main = _library.Get<MainWindow>();
        Assert.Equal(Visibility.Collapsed, main.OutputNotice.Visibility);
        _library.Engine.OutputProblem = new OutputProblem(OutputProblemKind.Busy, "Speakers");

        await _library.Get<PlaybackService>().PlayAsync(TestTracks.Many("a"), 0);
        OffScreen.Flush(window);
        OffScreen.Flush(main);
        Assert.Equal("Another app is using Speakers.", page.ProblemText.Text);
        Assert.Equal(Visibility.Visible, page.RetryButton.Visibility);
        Assert.Equal(Visibility.Visible, main.OutputNotice.Visibility);
        Assert.False(player.IsPlaying);

        _library.Engine.OutputProblem = null;
        page.RetryButton.Command.Execute(null);
        await LibraryWindow.WaitUntilAsync(() => player.IsPlaying);
        OffScreen.Flush(window);
        OffScreen.Flush(main);
        Assert.Equal(Visibility.Collapsed, page.RetryButton.Visibility);
        Assert.Equal(Visibility.Collapsed, main.OutputNotice.Visibility);
    });

    private Task RunAsync(Func<SettingsWindow, SoundOutputPage, PlayerViewModel, Task> test) => _library.RunAsync(async (_, library) =>
    {
        var settings = _library.Get<SettingsViewModel>();
        settings.SelectedSection = settings.Sections.Single(section => section.Page is SoundOutputViewModel);
        var window = new SettingsWindow(settings);
        OffScreen.Show(window);
        try
        {
            OffScreen.Flush(window);
            var page = OffScreen.Descendants<SoundOutputPage>(window).Single();
            await LibraryWindow.WaitUntilAsync(() => page.DeviceBox.Items.Count > 0);
            OffScreen.Flush(window);
            await test(window, page, library.Player);
        }
        finally
        {
            window.Close();
        }
    });
}
