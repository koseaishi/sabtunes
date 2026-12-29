using System.Windows.Controls;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.App.Services;
using Sabtunes.App.ViewModels;
using Sabtunes.App.ViewModels.Settings;
using Sabtunes.App.Views.Settings;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Core.Domain;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.App;

/// <summary>
/// Opens the settings from their real XAML on a small made-up library.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class SettingsWindowTests(WpfApplicationFixture wpf) : IDisposable
{
    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task Pages_EachOpensAndBindsWithoutErrors() => RunAsync((window, settings, _) =>
    {
        foreach (var section in settings.Sections)
        {
            window.SectionList.SelectedItem = section;
            OffScreen.Flush(window);

            Assert.Same(section, settings.SelectedSection);
            Assert.Single(OffScreen.Descendants<UserControl>(window), page => page.DataContext == section.Page);
        }

        return Task.CompletedTask;
    });

    [Fact]
    public Task Library_RemovingAFolder_TakesItsAlbumsOut() => RunAsync(async (window, settings, library) =>
    {
        settings.SelectedSection = settings.Sections.Single(section => section.Page == library);
        OffScreen.Flush(window);
        var page = OffScreen.Descendants<LibraryPage>(window).Single();
        Assert.Equal([LibraryWindow.MusicFolder], page.FolderList.Items.Cast<string>());
        var buttons = OffScreen.Descendants<Button>(page).ToDictionary(button => (string)button.Content);
        Assert.True(buttons["Add folder…"].Command.CanExecute(null));
        Assert.True(buttons["Rescan library"].Command.CanExecute(null));
        Assert.Null(buttons["Rescan library"].CommandParameter);

        buttons["Remove"].Command.Execute(buttons["Remove"].CommandParameter);

        await LibraryWindow.WaitUntilAsync(() => library.Albums.Count == 0 && !library.IsScanning);
        OffScreen.Flush(window);
        Assert.Empty(page.FolderList.Items);
    });

    [Fact]
    public void Appearance_OpensTheThemeStudio()
    {
        var windows = new RecordingWindows();

        using var appearance = new AppearanceViewModel(windows, CreateThemes());
        appearance.OpenThemeStudioCommand.Execute(null);

        Assert.Equal(1, windows.ThemeStudioCount);
    }

    [Fact]
    public void Appearance_PickedTheme_IsUsedAndMarked()
    {
        var themes = CreateThemes();
        using var appearance = new AppearanceViewModel(new RecordingWindows(), themes);
        Assert.Equal(Theme.Default.Name, appearance.ThemeCards.Single(card => card.IsInUse).Name);

        appearance.UseThemeCommand.Execute(appearance.ThemeCards[1]);

        Assert.Same(BuiltInThemes.All[1], themes.Current);
        Assert.Same(appearance.ThemeCards[1], appearance.ThemeCards.Single(card => card.IsInUse));
        Assert.False(appearance.IsUnsaved);
    }

    [Fact]
    public void Appearance_EditedTheme_IsUnsavedUntilItIsInTheList()
    {
        var themes = CreateThemes();
        using var appearance = new AppearanceViewModel(new RecordingWindows(), themes);

        themes.Set(ThemeKeys.AccentColor, "#112233");
        Assert.True(appearance.IsUnsaved);

        themes.SaveAs("Mine");
        Assert.False(appearance.IsUnsaved);
        Assert.Equal("Mine", appearance.ThemeCards.Single(card => card.IsInUse).Name);

        themes.Set(ThemeKeys.AccentColor, "#445566");
        themes.SaveAs("Mine");
        Assert.False(appearance.IsUnsaved);

        themes.DeleteSaved("Mine");
        Assert.True(appearance.IsUnsaved);
        Assert.Equal(BuiltInThemes.All.Count, appearance.ThemeCards.Count);
    }

    [Fact]
    public Task SectionList_SelectionTakenAway_KeepsThePageOpen() => RunAsync((window, settings, _) =>
    {
        window.SectionList.SelectedItem = settings.Sections[1];

        window.SectionList.SelectedItem = null;
        OffScreen.Flush(window);

        Assert.Same(settings.Sections[1], window.SectionList.SelectedItem);
        Assert.Same(settings.Sections[1], settings.SelectedSection);
        return Task.CompletedTask;
    });

    private static ThemeService CreateThemes() =>
        new(new InMemoryThemeStore(), TimeProvider.System, NullLogger<ThemeService>.Instance);

    private Task RunAsync(Func<SettingsWindow, SettingsViewModel, MainViewModel, Task> test) => _library.RunAsync(async (_, library) =>
    {
        var settings = _library.Get<SettingsViewModel>();
        var window = new SettingsWindow(settings);
        OffScreen.Show(window);
        try
        {
            OffScreen.Flush(window);
            await test(window, settings, library);
        }
        finally
        {
            window.Close();
        }
    });

    private sealed class RecordingWindows : IToolWindows
    {
        public int ThemeStudioCount { get; private set; }

        public void ShowTagEditor(IReadOnlyList<Track> tracks)
        {
        }

        public bool ShowRunningSave() => false;

        public void ShowScanQuestion()
        {
        }

        public void ShowSettings()
        {
        }

        public void ShowThemeStudio() => ThemeStudioCount++;
    }
}
