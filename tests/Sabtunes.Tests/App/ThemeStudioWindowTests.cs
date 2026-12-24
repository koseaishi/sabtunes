using System.Windows;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.App.Services;
using Sabtunes.App.ViewModels.Studio;
using Sabtunes.App.Views.Studio;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.Tests.App;

/// <summary>
/// Builds the Theme Studio from its real XAML, off screen. XAML and binding mistakes only show at run time,
/// so this is the check that the window opens at all and every editor binds.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class ThemeStudioWindowTests(WpfApplicationFixture wpf)
{
    [Fact]
    public Task ThemeStudio_OpensAndEverySectionBindsWithoutErrors() => wpf.RunAsync(() =>
    {
        using var bindingErrors = BindingErrorListener.Attach();
        using var viewModel = new ThemeStudioViewModel(wpf.Themes, new NoThemeFiles(), NullLogger<ThemeStudioViewModel>.Instance);
        var artSize = wpf.Themes.Current.GetValue(ThemeKeys.GridArtSize);
        var window = new ThemeStudioWindow(viewModel);
        OffScreen.Show(window);
        try
        {
            foreach (var section in viewModel.Sections)
            {
                viewModel.SelectedSection = section;
                foreach (var group in viewModel.VisibleGroups)
                {
                    group.IsExpanded = true;
                }

                OffScreen.Flush(window);
            }

            // Editing through the studio reaches the app's resources.
            viewModel.SetValue(ThemeKeys.GridArtSize, "200");
            Assert.Equal(200d, Application.Current.Resources["TileArtSize"]);

            viewModel.SearchText = "colour";
            OffScreen.Flush(window);
        }
        finally
        {
            // The theme is shared with the other window tests.
            viewModel.SetValue(ThemeKeys.GridArtSize, artSize);
            window.Close();
        }

        bindingErrors.AssertNone();
        return Task.CompletedTask;
    });

    private sealed class NoThemeFiles : IThemeFiles
    {
        public string? PickFileToImport() => null;

        public string? PickExportPath(string suggestedName) => null;

        public void OpenThemesFolder()
        {
        }
    }
}
