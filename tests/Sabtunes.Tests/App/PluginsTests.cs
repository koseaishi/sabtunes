using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.Messaging;
using Sabtunes.App.Messages;
using Sabtunes.App.Plugins;
using Sabtunes.App.ViewModels.Plugins;
using Sabtunes.App.ViewModels.Settings;
using Sabtunes.App.Views;
using Sabtunes.App.Views.Settings;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Plugins;
using Sabtunes.Core.Application.Settings;

namespace Sabtunes.Tests.App;

/// <summary>
/// The sample plugin, loaded from its own DLL into the real windows.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class PluginsTests(WpfApplicationFixture wpf) : IDisposable
{
    private readonly LibraryWindow _library = new(wpf) { BuiltInPluginRoot = SamplePluginFolder.Root };

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task Page_TurningAPluginOnAndOff_ShowsAndRemovesWhatItAdds() => _library.RunAsync(async (window, _) =>
    {
        await _library.Get<PluginService>().StartAsync();
        await WithPageAsync(async page =>
        {
            var row = Assert.Single(_library.Get<PluginsViewModel>().Rows);
            var toggle = OffScreen.Descendants<CheckBox>(page).Single();
            Assert.False(toggle.IsChecked);
            var ownEntries = window.AlbumGrid.ContextMenu!.Items.Count;

            await ToggleAsync(toggle, row);
            Assert.True(row.IsOn);
            Assert.Equal("", row.Problem);
            Assert.Contains(OffScreen.Descendants<Button>(page), button => button.Content is "Count library");
            Assert.IsType<Separator>(window.AlbumGrid.ContextMenu.Items[ownEntries]);
            Assert.Equal(["Count songs"], EntryTitles(window.AlbumGrid));
            Assert.All(
                new ListBox[] { window.AlbumTrackList, window.PlaylistTrackList, window.QueueList },
                list => Assert.Equal(["Fail"], EntryTitles(list)));

            await ToggleAsync(toggle, row);
            Assert.False(row.IsOn);
            Assert.DoesNotContain(OffScreen.Descendants<Button>(page), button => button.Content is "Count library");
            Assert.Equal(ownEntries, window.AlbumGrid.ContextMenu.Items.Count);
        });
    });

    [Fact]
    public Task MenuEntry_ClickedOnSelectedAlbums_GetsTheirSongs() => RunWithPluginAsync(async (window, menus) =>
    {
        foreach (var album in window.AlbumGrid.Items.Cast<object>().Take(3))
        {
            window.AlbumGrid.SelectedItems.Add(album);
        }

        var menu = window.AlbumGrid.ContextMenu!;
        menu.PlacementTarget = window.AlbumGrid;
        menu.Items.OfType<MenuItem>().Last().RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await menus.AlbumEntries.Single().RunCommand.ExecutionTask!;

        Assert.Equal("3", ReadCount());
    });

    [Fact]
    public Task MenuEntry_ClickedOnAPlaylist_GetsItsSongs() => _library.RunAsync(async (window, _) =>
    {
        using var host = _library.Get<IPluginHostFactory>().Create(Manifest);
        var got = new List<string>();
        host.AddMenuEntry(Sabtunes.Plugins.PluginMenu.Playlists, "List", tracks =>
        {
            got.AddRange(tracks.Select(track => track.Path));
            return Task.CompletedTask;
        });
        var songs = _library.Get<ILibraryRepository>().GetAllTracks().Take(3).ToList();
        await _library.Playlists.AddAsync(await _library.Playlists.CreateAsync(), songs);
        OffScreen.Flush(window);

        var list = window.LibraryPanel.PlaylistList;
        list.ContextMenu!.Tag = list.Items[0];
        list.ContextMenu.Items.OfType<MenuItem>().Last().RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await _library.Get<PluginMenus>().PlaylistEntries.Single().RunCommand.ExecutionTask!;

        Assert.Equal(songs.Select(song => song.Path), got);
        host.Dispose();
        Assert.DoesNotContain(list.ContextMenu.Items.OfType<MenuItem>(), item => item.Header is "List");
    });

    [Fact]
    public Task PageButton_GetsTheWholeLibraryFromTheHost() => RunWithPluginAsync(async (_, menus) =>
    {
        await menus.PageEntries.Single().RunCommand.ExecuteAsync(null);

        Assert.Equal("90", ReadCount());
    });

    [Fact]
    public Task MenuEntry_Fails_SaysWhichPluginItWas() => RunWithPluginAsync(async (_, menus) =>
    {
        var problem = await Assert.ThrowsAsync<InvalidOperationException>(
            () => menus.TrackEntries.Single().RunCommand.ExecuteAsync(Array.Empty<object>()));

        Assert.Contains("Sample", problem.Message, StringComparison.Ordinal);
        Assert.Contains("It broke.", problem.Message, StringComparison.Ordinal);
    });

    [Fact]
    public Task LibraryChanged_PluginFailsInItsHandler_DoesNotReachTheApp() => RunWithPluginAsync((_, _) =>
    {
        _library.Messenger.Send(new LibraryChangedMessage());
        return Task.CompletedTask;
    });

    [Fact]
    public Task RequestScan_FindsNewFiles() => _library.RunAsync(async (_, viewModel) =>
    {
        var host = _library.Get<IPluginHostFactory>().Create(Manifest);
        var changes = 0;
        host.Library.Changed += (_, _) => changes++;
        var file = _library.Files.AddFile(LibraryWindow.MusicFolder, @"New\1.flac");
        _library.Tags.Tags[file.Path] = new() { Title = "New", Artist = "New", AlbumArtist = "New", Album = "New" };

        await Task.Run(host.Library.RequestScan);
        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 91 && changes > 0 && !viewModel.IsScanning);

        var changesBefore = changes;
        host.Dispose();
        _library.Messenger.Send(new LibraryChangedMessage());
        Assert.Equal(changesBefore, changes);
        host.Library.RequestScan();
        Assert.False(viewModel.IsScanning);
        Assert.Throws<ObjectDisposedException>(
            () => host.AddMenuEntry(Sabtunes.Plugins.PluginMenu.Albums, "Late", _ => Task.CompletedTask));
    });

    [Fact]
    public Task AddMenuEntry_FromAnotherThread_IsRefusedBeforeAnythingChanges() => _library.RunAsync(async (_, _) =>
    {
        using var host = _library.Get<IPluginHostFactory>().Create(Manifest);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Task.Run(
            () => host.AddMenuEntry(Sabtunes.Plugins.PluginMenu.Albums, "Wrong", _ => Task.CompletedTask)));

        Assert.Empty(_library.Get<PluginMenus>().AlbumEntries);
    });

    [Fact]
    public Task OpenWindow_ShowsTheContentAndClosesWithThePlugin() => _library.RunAsync((_, _) =>
    {
        var host = _library.Get<IPluginHostFactory>().Create(Manifest);
        var content = new TextBlock { Text = "Hello" };
        var closed = 0;

        var window = host.OpenWindow(new Sabtunes.Plugins.PluginWindowOptions("Title", 400, 300), content);
        window.Closed += (_, _) => closed++;
        OffScreen.Flush(_library.PluginWindows.Last!);
        Assert.True(content.IsVisible);
        Assert.Equal("Title", _library.PluginWindows.Last!.Title);

        host.Dispose();
        Assert.Equal(1, closed);
        return Task.CompletedTask;
    });

    [Fact]
    public Task SetAlbumCover_IsRememberedForTheAlbumsFolder() => _library.RunAsync(async (_, _) =>
    {
        using var host = _library.Get<IPluginHostFactory>().Create(Manifest);
        var track = (await host.Library.GetTracksAsync(CancellationToken.None))[0];

        await host.Library.SetAlbumCoverAsync([track], @"C:\Covers\a.jpg");

        Assert.Equal(@"C:\Covers\a.jpg", _library.Get<ICoverOverrideStore>().Find(Path.GetDirectoryName(track.Path)!));
    });

    [Fact]
    public Task CoverChosen_DuringAnArtworkPass_IsFollowedByAnotherPass() => _library.RunAsync(async (_, viewModel) =>
    {
        var before = _library.Artwork.ReadCount;
        _library.Artwork.Gate.Reset();
        _library.Messenger.Send(new CoverChosenMessage());
        await LibraryWindow.WaitUntilAsync(() => _library.Artwork.ReadCount > before);

        _library.Messenger.Send(new CoverChosenMessage());
        _library.Artwork.Gate.Set();

        // None of the 90 albums has a cover, so every pass looks at all of them.
        await LibraryWindow.WaitUntilAsync(() => _library.Artwork.ReadCount == before + 180 && !viewModel.IsScanning);
    });

    [Fact]
    public Task Startup_LibraryLoads_StartsPluginsTurnedOn() => _library.RunAsync(async (_, viewModel) =>
    {
        _library.Get<UserSettingsService>().Update(settings => settings with { EnabledPlugins = [SamplePluginFolder.Id] });
        viewModel.IsInitialized = false;
        _library.Get<PluginStartup>().Attach();
        Assert.Empty(_library.Get<PluginService>().Plugins);

        viewModel.IsInitialized = true;

        await LibraryWindow.WaitUntilAsync(() => _library.Get<PluginService>().Plugins is [{ IsRunning: true }]);
    });

    private static PluginManifest Manifest => new()
    {
        Id = "test",
        Name = "Test",
        Description = "Test",
        Version = "1",
        Assembly = "test.dll",
        ApiVersion = 1,
    };

    private Task RunWithPluginAsync(Func<MainWindow, PluginMenus, Task> test) => _library.RunAsync(async (window, _) =>
    {
        var plugins = _library.Get<PluginService>();
        await plugins.StartAsync();
        await plugins.TurnOnAsync(SamplePluginFolder.Id);
        await test(window, _library.Get<PluginMenus>());
    });

    private async Task WithPageAsync(Func<PluginsPage, Task> test)
    {
        var settings = _library.Get<SettingsViewModel>();
        settings.SelectedSection = settings.Sections.Single(section => section.Page is PluginsViewModel);
        var window = new SettingsWindow(settings);
        OffScreen.Show(window);
        try
        {
            OffScreen.Flush(window);
            await test(OffScreen.Descendants<PluginsPage>(window).Single());
        }
        finally
        {
            window.Close();
        }
    }

    // As a click does: the switch changes first, then its command runs.
    private static async Task ToggleAsync(CheckBox toggle, PluginRowViewModel row)
    {
        toggle.IsChecked = !toggle.IsChecked;
        toggle.Command.Execute(null);
        await (row.ToggleCommand.ExecutionTask ?? Task.CompletedTask);
        OffScreen.Flush(Window.GetWindow(toggle));
    }

    private string ReadCount() =>
        File.ReadAllText(Path.Join(_library.DataRoot, "plugin-data", SamplePluginFolder.Id, SamplePluginFolder.CountFile));

    // What follows the last line of the menu.
    private static IEnumerable<object> EntryTitles(ListBox list) => list.ContextMenu!.Items.Cast<object>()
        .Reverse().TakeWhile(item => item is not Separator).Cast<MenuItem>().Select(item => item.Header).Reverse();
}
