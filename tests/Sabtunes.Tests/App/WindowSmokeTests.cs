using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.App.Services;
using Sabtunes.App.Theming;
using Sabtunes.App.ViewModels.Studio;
using Sabtunes.App.Views.Studio;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.App;

/// <summary>
/// Builds the Theme Studio from its real XAML, off screen. XAML and binding mistakes only show at run time,
/// so this is the check that the window opens at all and every editor binds.
/// </summary>
public sealed class WindowSmokeTests
{
    [Fact]
    public void ThemeStudio_OpensAndEverySectionBindsWithoutErrors()
    {
        var errors = RunOnStaThread(() =>
        {
            var application = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            application.Resources.MergedDictionaries.Add(
                (ResourceDictionary)Application.LoadComponent(new Uri($"/{typeof(ThemeStudioWindow).Assembly.GetName().Name};component/Themes/Theme.xaml", UriKind.Relative)));

            var themes = new ThemeService(new InMemoryThemeStore(), TimeProvider.System, NullLogger<ThemeService>.Instance);
            themes.Initialize();
            new ThemeApplier(themes).Attach(application.Resources);

            var bindingErrors = new BindingErrorListener();
            PresentationTraceSources.Refresh();
            PresentationTraceSources.DataBindingSource.Listeners.Add(bindingErrors);
            PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Warning;

            using var viewModel = new ThemeStudioViewModel(themes, new NoThemeFiles(), NullLogger<ThemeStudioViewModel>.Instance);
            var window = new ThemeStudioWindow(viewModel)
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -20000,
                Top = -20000,
                ShowActivated = false,
                ShowInTaskbar = false,
            };
            window.Show();
            try
            {
                foreach (var section in viewModel.Sections)
                {
                    viewModel.SelectedSection = section;
                    foreach (var group in viewModel.VisibleGroups)
                    {
                        group.IsExpanded = true;
                    }

                    Flush(window);
                }

                // Editing through the studio reaches the app's resources.
                viewModel.SetValue(ThemeKeys.GridArtSize, "200");
                Assert.Equal(200d, application.Resources["TileArtSize"]);

                viewModel.SearchText = "colour";
                Flush(window);
            }
            finally
            {
                window.Close();
                PresentationTraceSources.DataBindingSource.Listeners.Remove(bindingErrors);
            }

            return bindingErrors.Messages;
        });

        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors.Distinct()));
    }

    private static void Flush(Window window)
    {
        window.UpdateLayout();
        window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, () => { });
    }

    private static T RunOnStaThread<T>(Func<T> action)
    {
        T? result = default;
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                result = action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null)
        {
            throw new InvalidOperationException("The window failed to build: " + failure.Message, failure);
        }

        return result!;
    }

    private sealed class NoThemeFiles : IThemeFiles
    {
        public string? PickFileToImport() => null;

        public string? PickExportPath(string suggestedName) => null;

        public void OpenThemesFolder()
        {
        }
    }

    private sealed class BindingErrorListener : TraceListener
    {
        private readonly List<string> _messages = [];

        public IReadOnlyList<string> Messages => _messages;

        public override void Write(string? message)
        {
        }

        public override void WriteLine(string? message)
        {
            if (message is not null)
            {
                _messages.Add(message);
            }
        }
    }
}
