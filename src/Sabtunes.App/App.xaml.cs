using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Sabtunes.App.Hosting;
using Sabtunes.App.Services;
using Sabtunes.App.Theming;
using Sabtunes.App.ViewModels;
using Sabtunes.App.ViewModels.Studio;
using Sabtunes.App.Views;
using Sabtunes.Core;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Infrastructure;

namespace Sabtunes.App;

/// <summary>
/// Composition root: builds the host, wires services and shows the main window.
/// </summary>
public partial class App : Application
{
    private const string ErrorDialogTitle = "Sabtunes";

    private IHost? _host;
    private ILogger<App>? _logger;

    // The exception handlers using this are registered only after OnStartup assigns _logger.
    private ILogger<App> Logger => _logger!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // The host supplies DI, configuration and logging. It is not started because the app has no
        // hosted services yet; start and stop it here once one is added.
        _host = BuildHost();
        _logger = _host.Services.GetRequiredService<ILogger<App>>();
        RegisterGlobalExceptionHandlers();
        LogStarting(_logger, typeof(App).Assembly.GetName().Version?.ToString() ?? "unknown");

        // The theme's resources must exist before any window is built from them.
        _host.Services.GetRequiredService<ThemeService>().Initialize();
        _host.Services.GetRequiredService<ThemeApplier>().Attach(Resources);
        _host.Services.GetRequiredService<ThemeAutoSave>().Start();
        _host.Services.GetRequiredService<PlayStatsRecorder>();

        var window = _host.Services.GetRequiredService<MainWindow>();
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_logger is not null)
        {
            LogExiting(_logger, e.ApplicationExitCode);
        }

        _host?.Services.GetService<ThemeService>()?.SaveActive();

        // Disposing the host flushes and closes the log file.
        _host?.Dispose();
        base.OnExit(e);
    }

    private static IHost BuildHost()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.AddSabtunesFileLogging();

        builder.Services.AddSabtunesCore();
        builder.Services.AddSabtunesInfrastructure(StoragePaths.CreateDefault());

        builder.Services.AddSingleton<IMessenger>(WeakReferenceMessenger.Default);
        builder.Services.AddSingleton<IFolderPicker, WpfFolderPicker>();
        builder.Services.AddSingleton<ICoverFilePicker, WpfCoverFilePicker>();
        builder.Services.AddSingleton<IShell, WindowsShell>();
        builder.Services.AddSingleton<ThumbnailImageLoader>();
        builder.Services.AddSingleton<PlayerViewModel>();
        builder.Services.AddSingleton<CoverImageLoader>();
        builder.Services.AddSingleton<AlbumDetailsViewModel>();
        builder.Services.AddSingleton<NowPlayingViewModel>();
        builder.Services.AddSingleton<QueueViewModel>();
        builder.Services.AddSingleton<PanelLayoutViewModel>();
        builder.Services.AddSingleton<TrackResolver>();
        builder.Services.AddSingleton<IPlaylistFiles, WpfPlaylistFiles>();
        builder.Services.AddSingleton<PlaylistViewModel>();
        builder.Services.AddSingleton<PlaylistsViewModel>();
        builder.Services.AddSingleton<MainViewModel>();
        builder.Services.AddSingleton<MainWindow>();

        builder.Services.AddSingleton<ThemeApplier>();
        builder.Services.AddSingleton<ThemeAutoSave>();
        builder.Services.AddSingleton<IThemeFiles, WpfThemeFiles>();
        builder.Services.AddTransient<ThemeStudioViewModel>();
        builder.Services.AddSingleton<ThemeStudioLauncher>();
        builder.Services.AddSingleton<SystemMediaSession>();

        return builder.Build();
    }

    private void RegisterGlobalExceptionHandlers()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogUnhandledUiException(Logger, e.Exception);
        MessageBox.Show(
            $"Something went wrong: {e.Exception.Message}\n\nDetails were written to the log.",
            ErrorDialogTitle,
            MessageBoxButton.OK,
            MessageBoxImage.Error);

        // Keep the player running; the error is logged and the user has been told.
        e.Handled = true;
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
        {
            LogUnhandledFatalException(Logger, exception);
        }
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        LogUnobservedTaskException(Logger, e.Exception);
        e.SetObserved();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Sabtunes {Version} starting")]
    private static partial void LogStarting(ILogger logger, string version);

    [LoggerMessage(Level = LogLevel.Information, Message = "Sabtunes exiting with code {ExitCode}")]
    private static partial void LogExiting(ILogger logger, int exitCode);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception on the UI thread")]
    private static partial void LogUnhandledUiException(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Critical, Message = "Unhandled exception, the process will terminate")]
    private static partial void LogUnhandledFatalException(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unobserved task exception")]
    private static partial void LogUnobservedTaskException(ILogger logger, Exception exception);
}
