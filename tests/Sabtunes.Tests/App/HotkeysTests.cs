using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Sabtunes.App.ViewModels.Settings;
using Sabtunes.App.Views;
using Sabtunes.App.Views.Settings;
using Sabtunes.Core.Application.Hotkeys;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Settings;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.App;

/// <summary>
/// Hotkeys in the real windows, with a stand-in for the keys Windows would send.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class HotkeysTests(WpfApplicationFixture wpf) : IDisposable
{
    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task Anywhere_VolumeKeys_ChangeTheVolumeAndMute() => _library.RunAsync((_, viewModel) =>
    {
        viewModel.Player.VolumePercent = 50;

        _library.Hotkeys.Press("Ctrl+Alt+PageUp");
        Assert.Equal(55, viewModel.Player.VolumePercent);

        _library.Hotkeys.Press("Ctrl+Alt+End");
        Assert.Equal(0, viewModel.Player.VolumePercent);
        Assert.Equal(0.55, viewModel.Player.Capture(new UserSettings()).Volume, 3);

        _library.Hotkeys.Press("Ctrl+Alt+End");
        Assert.Equal(55, viewModel.Player.VolumePercent);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Anywhere_SongKeys_ControlPlayback() => _library.RunAsync(async (_, viewModel) =>
    {
        var player = viewModel.Player;
        await player.PlayAlbumCommand.ExecuteAsync(viewModel.Albums[0]);
        await LibraryWindow.WaitUntilAsync(() => player.IsPlaying);

        _library.Hotkeys.Press("Ctrl+Alt+Space");
        await LibraryWindow.WaitUntilAsync(() => !player.IsPlaying);

        _library.Hotkeys.Press("Ctrl+Alt+Shift+PageUp");
        Assert.True(player.IsShuffled);
    });

    [Fact]
    public Task EveryAction_Pressed_DoesNotFail() => _library.RunAsync(async (window, _) =>
    {
        var hotkeys = _library.Get<HotkeyService>();
        foreach (var definition in HotkeyCatalog.All.Where(definition => definition.Action != HotkeyAction.OpenSettings))
        {
            var chord = KeyChord.Parse("Ctrl+Alt+Shift+F1")!;
            await hotkeys.AssignAsync(new HotkeySlot(definition.Action, HotkeyScope.Anywhere), chord);
            _library.Hotkeys.Press(chord.ToString());
            OffScreen.Flush(window);
        }
    });

    [Fact]
    public Task InApp_Space_Pauses() => _library.RunAsync(async (window, viewModel) =>
    {
        await viewModel.Player.PlayAlbumCommand.ExecuteAsync(viewModel.Albums[0]);
        await LibraryWindow.WaitUntilAsync(() => viewModel.Player.IsPlaying);

        Assert.True(Press(window, Key.Space));

        await LibraryWindow.WaitUntilAsync(() => !viewModel.Player.IsPlaying);
    });

    [Fact]
    public Task InApp_TypingInTheSearchBox_IsLeftToTheText() => _library.RunAsync((window, _) =>
    {
        Assert.False(Press(window.SearchBox, Key.Space));
        Assert.False(Press(window.SearchBox, Key.A));
        Assert.False(Press(window.SearchBox, Key.Left, Key.LeftCtrl));
        Assert.True(Press(window.SearchBox, Key.M, Key.LeftCtrl));
        return Task.CompletedTask;
    });

    [Fact]
    public Task InApp_LetterInAnOpenDropDown_PicksAnEntry() => _library.RunAsync(async (window, viewModel) =>
    {
        await viewModel.Playlists.NewAutoPlaylistCommand.ExecuteAsync(null);
        OffScreen.Flush(window);
        var field = VisualTreeSearch.FindDescendants<ComboBox>(window).First(box => box.IsVisible);
        Assert.True(Press(field, Key.F, Key.LeftCtrl));

        field.IsDropDownOpen = true;
        OffScreen.Flush(window);
        Assert.False(Press(field, Key.A));
        field.IsDropDownOpen = false;
    });

    [Fact]
    public Task InApp_Letters_GoHomeAndToggleThePanels() => _library.RunAsync(async (window, viewModel) =>
    {
        await viewModel.Playlists.NewPlaylistCommand.ExecuteAsync(null);
        await viewModel.Playlists.CommitRenameCommand.ExecuteAsync(viewModel.Playlists.Items[0]);
        Assert.False(viewModel.Playlists.IsLibraryShown);

        Assert.True(Press(window, Key.A));
        Assert.True(viewModel.Playlists.IsLibraryShown);

        await AssertTogglesAsync(window, Key.S, window.LibraryPanel);
        await AssertTogglesAsync(window, Key.D, window.RightPanel);
    });

    [Fact]
    public Task SeekBy_StaysWithinTheSong() => _library.RunAsync(async (_, viewModel) =>
    {
        var player = viewModel.Player;
        await player.PlayAlbumCommand.ExecuteAsync(viewModel.Albums[0]);
        await LibraryWindow.WaitUntilAsync(() => player.DurationSeconds > 0);

        var engine = (FakeAudioEngine)_library.Get<IAudioEngine>();

        player.SeekBy(TimeSpan.FromHours(1));
        Assert.Equal(TimeSpan.FromSeconds(player.DurationSeconds - 1), engine.LastSeek);

        player.SeekBy(-TimeSpan.FromHours(1));
        Assert.Equal(TimeSpan.Zero, engine.LastSeek);
    });

    [Fact]
    public Task Page_ResetWhileWaiting_EndsTheWaiting() => RunPageAsync(async (_, viewModel) =>
    {
        viewModel.ChangeCommand.Execute(Row(viewModel, HotkeyAction.NextTrack).InApp);

        await viewModel.ResetAllCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsWaiting);
        Assert.NotEmpty(_library.Hotkeys.Registered);
    });

    [Fact]
    public Task Page_MediaKey_IsRefused() => RunPageAsync((page, viewModel) =>
    {
        var next = Row(viewModel, HotkeyAction.NextTrack);
        viewModel.ChangeCommand.Execute(next.InApp);

        Press(page, Key.MediaNextTrack);

        Assert.True(viewModel.IsWaiting);
        Assert.NotNull(next.Notice);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Page_NewKeys_TakeEffect_AndShowWhoLostThem() => RunPageAsync(async (page, viewModel) =>
    {
        var next = Row(viewModel, HotkeyAction.NextTrack);
        viewModel.ChangeCommand.Execute(next.InApp);
        Assert.Empty(_library.Hotkeys.Registered);

        Assert.True(Press(page, Key.F5));
        await LibraryWindow.WaitUntilAsync(() => next.InApp.Keys == "F5");

        Assert.Null(Row(viewModel, HotkeyAction.RescanLibrary).InApp.Keys);
        Assert.Contains("Rescan library", next.Notice, StringComparison.Ordinal);
        Assert.True(next.IsChanged);
        Assert.NotEmpty(_library.Hotkeys.Registered);
    });

    [Fact]
    public Task Page_LetterForAnywhere_IsRefusedAndKeepsWaiting() => RunPageAsync((page, viewModel) =>
    {
        var next = Row(viewModel, HotkeyAction.NextTrack);
        viewModel.ChangeCommand.Execute(next.Anywhere);

        Press(page, Key.N);

        Assert.True(viewModel.IsWaiting);
        Assert.NotNull(next.Notice);
        Press(page, Key.Escape);
        Assert.False(viewModel.IsWaiting);
        Assert.Equal("Ctrl+Alt+Right", next.Anywhere.Keys);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Page_KeysTakenByAnotherProgram_SaysSo()
    {
        _library.Hotkeys.TakenByOthers.Add(KeyChord.Parse("Ctrl+Alt+Right")!);
        return RunPageAsync((_, viewModel) =>
        {
            Assert.True(Row(viewModel, HotkeyAction.NextTrack).IsTaken);
            Assert.False(Row(viewModel, HotkeyAction.PreviousTrack).IsTaken);
            return Task.CompletedTask;
        });
    }

    // Pressed twice, which also leaves the shared theme as it was. The right panel slides, so it takes a moment.
    private static async Task AssertTogglesAsync(MainWindow window, Key key, UIElement panel)
    {
        var wasVisible = panel.IsVisible;
        Assert.True(Press(window, key));
        await LibraryWindow.WaitUntilAsync(() => panel.IsVisible != wasVisible);

        Assert.True(Press(window, key));
        await LibraryWindow.WaitUntilAsync(() => panel.IsVisible == wasVisible);
    }

    private static HotkeyRowViewModel Row(HotkeysViewModel viewModel, HotkeyAction action) =>
        viewModel.Groups.SelectMany(group => group.Rows).Single(row => row.Action == action);

    private static bool Press(UIElement element, Key key, params Key[] held)
    {
        var keyboard = new FakeKeyboard { Held = [.. held] };
        var source = PresentationSource.FromVisual(element)!;
        var press = new KeyEventArgs(keyboard, source, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        element.RaiseEvent(press);
        element.RaiseEvent(new KeyEventArgs(keyboard, source, 0, key) { RoutedEvent = Keyboard.PreviewKeyUpEvent });
        return press.Handled;
    }

    private Task RunPageAsync(Func<HotkeysPage, HotkeysViewModel, Task> test) => _library.RunAsync(async (_, _) =>
    {
        var viewModel = _library.Get<HotkeysViewModel>();
        var page = new HotkeysPage { DataContext = viewModel };
        var window = new Window { Content = page };
        OffScreen.Show(window);
        try
        {
            OffScreen.Flush(window);
            await test(page, viewModel);
        }
        finally
        {
            window.Close();
        }
    });
}
