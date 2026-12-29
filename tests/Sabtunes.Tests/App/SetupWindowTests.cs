using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.App.Theming;
using Sabtunes.App.ViewModels.Settings;
using Sabtunes.App.Views;
using Sabtunes.App.Views.Settings;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Settings;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.App;

/// <summary>
/// What a new user is asked, and what the answers change.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class SetupWindowTests(WpfApplicationFixture wpf)
{
    [Fact]
    public Task Choices_StartAsIntended_AndAreKept() => RunAsync(async (window, viewModel, preferences) =>
    {
        Assert.False(preferences.AreChosen);
        Assert.Equal([true, false, false, false, false], viewModel.Switches.Select(choice => choice.IsOn));

        foreach (var box in OffScreen.Descendants<CheckBox>(window))
        {
            box.Command.Execute(null);
        }

        await LibraryWindow.WaitUntilAsync(() => preferences.Current.FindsMoods);
        await LibraryWindow.WaitUntilAsync(() => preferences.Current
            == new Preferences { ShowsLikes = false, ShowsStars = true, ReducesMotion = true, SavesStorage = true, FindsMoods = true });
        OffScreen.Flush(window);
        Assert.Equal([false, true, true, true, true], OffScreen.Descendants<CheckBox>(window).Select(box => box.IsChecked == true));
    });

    [Fact]
    public Task Language_IsUsedAtOnce_AndTheChoicesStay() => RunAsync(async (window, viewModel, preferences) =>
    {
        try
        {
            await viewModel.Switches[1].ToggleCommand.ExecuteAsync(null);
            await viewModel.PickLanguageCommand.ExecuteAsync(GeneralViewModel.Languages.Single(language => language.Code == "ru"));
            OffScreen.Flush(window);

            Assert.Equal("Начать слушать", ((SetupPage)window.Body.Content).StartButton.Content);
            Assert.Equal("Любимые песни", viewModel.Switches[0].Title);
            Assert.True(viewModel.Switches[1].IsOn);
            Assert.False(viewModel.NeedsRestart);
            Assert.Equal("3 песни", LibraryWord(3));
            Assert.Equal("No such text", Phrase.Of("No such text"));
        }
        finally
        {
            AppLanguage.English.Use();
        }
    });

    [Fact]
    public Task Start_ClosesTheWindow_AndConfirmingAsksNoMore() => RunAsync(async (window, viewModel, preferences) =>
    {
        var isClosed = false;
        window.Closed += (_, _) => isClosed = true;

        ((SetupPage)window.Body.Content).StartButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        await viewModel.ConfirmAsync();

        Assert.True(isClosed);
        Assert.True(preferences.AreChosen);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task DefaultPlayer_IsOfferedOnlyWhilePossible(bool isPossible) => wpf.RunAsync(() =>
    {
        var defaultPlayer = new FakeDefaultPlayer { CanBecome = isPossible };
        var viewModel = Create(TestPreferences.Create(), defaultPlayer);
        var window = new SetupWindow(viewModel);
        OffScreen.Show(window);
        OffScreen.Flush(window);

        Assert.Equal(isPossible, ((SetupPage)window.Body.Content).Choices.DefaultPlayerRow.IsVisible);
        viewModel.ChooseDefaultPlayerCommand.Execute(null);
        Assert.Equal(1, defaultPlayer.SettingsCount);
        window.Close();
        return Task.CompletedTask;
    });

    [Fact]
    public Task LanguagePickedInTheSettings_AsksForARestart() => wpf.RunAsync(async () =>
    {
        var viewModel = Create(TestPreferences.Create(new Preferences { Language = "en" }));

        await viewModel.PickLanguageCommand.ExecuteAsync(GeneralViewModel.Languages.Single(language => language.Code == "ja"));
        Assert.True(viewModel.NeedsRestart);
        Assert.Equal("Liked songs", viewModel.Switches[0].Title);

        await viewModel.PickLanguageCommand.ExecuteAsync(AppLanguage.English);
        Assert.False(viewModel.NeedsRestart);
    });

    [Fact]
    public Task Resources_FollowThePreferences() => wpf.RunAsync(async () =>
    {
        var preferences = TestPreferences.Create();
        var element = new Grid();
        new PreferenceApplier(preferences).Attach(element.Resources);
        Assert.Equal(Visibility.Visible, element.Resources[PreferenceApplier.LikesVisibilityKey]);
        Assert.Equal(Visibility.Collapsed, element.Resources[PreferenceApplier.StarsVisibilityKey]);
        Assert.False(Motion.IsReduced(element));

        await preferences.ChangeAsync(current => current with { ShowsLikes = false, ShowsStars = true, ReducesMotion = true });

        Assert.Equal(Visibility.Collapsed, element.Resources[PreferenceApplier.LikesVisibilityKey]);
        Assert.Equal(Visibility.Visible, element.Resources[PreferenceApplier.StarsVisibilityKey]);
        Assert.True(Motion.IsReduced(element));
        Assert.False(Motion.IsWanted(element));
    });

    [Fact]
    public Task SettingsFileIsLocked_ChoicesGoBack_AndThePageTellsWhy() => wpf.RunAsync(async () =>
    {
        var store = new InMemoryUserSettingsStore { IsLocked = true, Stored = new UserSettings { Preferences = new Preferences { Language = "en" } } };
        var viewModel = Create(new PreferencesService(new UserSettingsService(store)));
        var isLanguagePicked = false;
        viewModel.LanguagePicked += (_, _) => isLanguagePicked = true;
        var window = new SetupWindow(viewModel);
        OffScreen.Show(window);
        try
        {
            OffScreen.Flush(window);
            var box = OffScreen.Descendants<CheckBox>(window).First();
            var languages = OffScreen.Descendants<ComboBox>(window).Single();

            // A click moves the switch before the command runs.
            box.SetCurrentValue(ToggleButton.IsCheckedProperty, false);
            await viewModel.Switches[0].ToggleCommand.ExecuteAsync(null);
            Assert.Contains("The file is locked.", viewModel.Notice, StringComparison.Ordinal);
            Assert.True(box.IsChecked);

            languages.SetCurrentValue(Selector.SelectedIndexProperty, 1);
            await LibraryWindow.WaitUntilAsync(() => languages.SelectedIndex == 0);
            Assert.False(isLanguagePicked);

            store.IsLocked = false;
            await viewModel.Switches[0].ToggleCommand.ExecuteAsync(null);
            Assert.Empty(viewModel.Notice);
            Assert.False(box.IsChecked);
        }
        finally
        {
            window.Close();
        }
    });

    private static GeneralViewModel Create(PreferencesService preferences) => Create(preferences, new FakeDefaultPlayer());

    private static GeneralViewModel Create(PreferencesService preferences, FakeDefaultPlayer defaultPlayer) =>
        new(preferences, defaultPlayer, NullLogger<GeneralViewModel>.Instance);

    private static string LibraryWord(int count) => Phrase.Count("{0:N0} song", "{0:N0} songs", count);

    private Task RunAsync(Func<SetupWindow, GeneralViewModel, PreferencesService, Task> test) => wpf.RunAsync(async () =>
    {
        using var bindingErrors = BindingErrorListener.Attach();
        var preferences = TestPreferences.Create();
        var viewModel = Create(preferences);
        var window = new SetupWindow(viewModel);
        OffScreen.Show(window);
        try
        {
            OffScreen.Flush(window);
            await test(window, viewModel, preferences);
        }
        finally
        {
            window.Close();
        }

        bindingErrors.AssertNone();
    });
}
