using System.Windows.Controls;
using Sabtunes.App.ViewModels.Settings;
using Sabtunes.App.Views.Settings;
using Sabtunes.Core.Application.Playlists;

namespace Sabtunes.Tests.App;

/// <summary>
/// Bringing over playlists on the page in the settings.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class ImportPageTests(WpfApplicationFixture wpf) : IDisposable
{
    private const string MissingSong = @"C:\gone.mp3";

    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task Import_BringsThePickedPlaylists_AndDoesNotOfferThemTwice() => RunAsync(async (window, page) =>
    {
        var songs = _library.Tags.Tags.Keys.Take(3).ToList();
        _library.MusicBee.Playlists.Add(new ForeignPlaylist("Mine", [songs[2], songs[0], MissingSong]));
        _library.MusicBee.Playlists.Add(new ForeignPlaylist("Not this", [songs[0]]));
        _library.MusicBee.Playlists.Add(new ForeignPlaylist("Road", [songs[1]]));
        await _library.Playlists.CreateAsync("road");
        await page.OpenCommand.ExecuteAsync(null);
        OffScreen.Flush(window);
        Assert.Equal([true, true, false], OffScreen.Descendants<CheckBox>(window).Select(box => box.IsChecked == true));
        page.Rows[1].ToggleCommand.Execute(null);

        await page.ImportCommand.ExecuteAsync(null);

        Assert.Equal("1 playlist imported.", page.Result);
        Assert.Equal(["Mine", "road"], _library.Playlists.Playlists.Select(playlist => playlist.Name).Order(StringComparer.OrdinalIgnoreCase));
        var contents = await _library.Playlists.GetContentsAsync(_library.Playlists.Playlists.Single(playlist => playlist.Name == "Mine"));
        Assert.Equal([songs[2], songs[0]], contents.Entries.Select(entry => entry.Track.Path));
        Assert.Equal([MissingSong], contents.MissingPaths);
        Assert.Equal([false, true, false], page.Rows.Select(row => row.IsPicked));
    });

    [Fact]
    public Task Page_TellsWhenThereIsNothingToImport_OrSomethingUnreadable() => RunAsync(async (_, page) =>
    {
        await page.OpenCommand.ExecuteAsync(null);
        Assert.Equal("No playlists of MusicBee were found on this computer.", page.Summary);
        Assert.False(page.ImportCommand.CanExecute(null));

        _library.MusicBee.UnreadableCount = 2;
        await page.OpenCommand.ExecuteAsync(null);
        Assert.Equal("2 playlists could not be read.", page.Summary);
    });

    private Task RunAsync(Func<SettingsWindow, ImportViewModel, Task> test) => _library.RunAsync(async (_, _) =>
    {
        var settings = _library.Get<SettingsViewModel>();
        var page = _library.Get<ImportViewModel>();
        settings.SelectedSection = settings.Sections.Single(section => section.Page == page);
        var window = new SettingsWindow(settings);
        OffScreen.Show(window);
        try
        {
            OffScreen.Flush(window);
            await LibraryWindow.WaitUntilAsync(() => !page.OpenCommand.IsRunning);
            await test(window, page);
        }
        finally
        {
            window.Close();
        }
    });
}
