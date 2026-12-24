using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.App.Theming;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.App;

/// <summary>
/// The one WPF application of the test run, with the real theme, on a UI thread of its own. There can only be one
/// per process, so every test that opens a real window shares it.
/// </summary>
public sealed class WpfApplicationFixture : IAsyncLifetime
{
    private Dispatcher? _dispatcher;
    private ThemeService? _themes;

    internal ThemeService Themes => _themes ?? throw NotStarted();

    public async Task InitializeAsync()
    {
        var started = new TaskCompletionSource<Dispatcher>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            started.SetResult(Dispatcher.CurrentDispatcher);
            Dispatcher.Run();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        _dispatcher = await started.Task;
        _themes = await _dispatcher.InvokeAsync(CreateApplication);
    }

    /// <summary>Runs a test body on the UI thread; its awaits resume there.</summary>
    public Task RunAsync(Func<Task> body) =>
        (_dispatcher ?? throw NotStarted()).InvokeAsync(body).Task.Unwrap();

    public Task DisposeAsync()
    {
        _dispatcher?.InvokeShutdown();
        return Task.CompletedTask;
    }

    private static InvalidOperationException NotStarted() => new("The WPF application has not started.");

    private static ThemeService CreateApplication()
    {
        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        application.Resources.MergedDictionaries.Add((ResourceDictionary)Application.LoadComponent(
            new Uri($"/{typeof(MainWindow).Assembly.GetName().Name};component/Themes/Theme.xaml", UriKind.Relative)));

        var themes = new ThemeService(new InMemoryThemeStore(), TimeProvider.System, NullLogger<ThemeService>.Instance);
        themes.Initialize();
        new ThemeApplier(themes).Attach(application.Resources);
        return themes;
    }
}
