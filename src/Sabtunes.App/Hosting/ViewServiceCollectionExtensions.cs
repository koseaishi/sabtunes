using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Sabtunes.App.Services;
using Sabtunes.App.Theming;
using Sabtunes.App.ViewModels;
using Sabtunes.App.ViewModels.Studio;
using Sabtunes.App.Views;

namespace Sabtunes.App.Hosting;

/// <summary>
/// Registers the windows, their view models and the services behind them.
/// </summary>
internal static class ViewServiceCollectionExtensions
{
    public static IServiceCollection AddSabtunesViews(this IServiceCollection services)
    {
        services.AddSingleton<IMessenger>(WeakReferenceMessenger.Default);
        services.AddSingleton<IFolderPicker, WpfFolderPicker>();
        services.AddSingleton<ICoverFilePicker, WpfCoverFilePicker>();
        services.AddSingleton<IShell, WindowsShell>();
        services.AddSingleton<ThumbnailImageLoader>();
        services.AddSingleton<PlayerViewModel>();
        services.AddSingleton<CoverImageLoader>();
        services.AddSingleton<AlbumDetailsViewModel>();
        services.AddSingleton<NowPlayingViewModel>();
        services.AddSingleton<QueueViewModel>();
        services.AddSingleton<PanelLayoutViewModel>();
        services.AddSingleton<TrackResolver>();
        services.AddSingleton<IPlaylistFiles, WpfPlaylistFiles>();
        services.AddSingleton<PlaylistViewModel>();
        services.AddSingleton<PlaylistsViewModel>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();

        services.AddSingleton<ThemeApplier>();
        services.AddSingleton<ThemeAutoSave>();
        services.AddSingleton<IThemeFiles, WpfThemeFiles>();
        services.AddTransient<ThemeStudioViewModel>();
        services.AddSingleton<ThemeStudioLauncher>();
        services.AddSingleton<SystemMediaSession>();
        return services;
    }
}
