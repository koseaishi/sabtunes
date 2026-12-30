using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Sabtunes.App.Plugins;
using Sabtunes.App.Services;
using Sabtunes.App.Theming;
using Sabtunes.App.ViewModels;
using Sabtunes.App.ViewModels.Plugins;
using Sabtunes.App.ViewModels.Scrobbling;
using Sabtunes.App.ViewModels.Settings;
using Sabtunes.App.ViewModels.Studio;
using Sabtunes.App.ViewModels.Tags;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Plugins;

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
        services.AddSingleton<IDefaultPlayer, WindowsDefaultPlayer>();
        services.AddSingleton<FileOpening>();
        services.AddSingleton<INameReader, WindowsNameReader>();
        services.AddSingleton<ThumbnailImageLoader>();
        services.AddSingleton<SoundViewModel>();
        services.AddSingleton<PlayerViewModel>();
        services.AddSingleton<CoverImageLoader>();
        services.AddSingleton<AlbumDetailsViewModel>();
        services.AddSingleton<NowPlayingViewModel>();
        services.AddSingleton<QueueViewModel>();
        services.AddSingleton<PanelLayoutViewModel>();
        services.AddSingleton<TrackResolver>();
        services.AddSingleton<IPlaylistFiles, WpfPlaylistFiles>();
        services.AddSingleton<PlaylistShuffle>();
        services.AddTransient<ViewMenuViewModel>();
        services.AddSingleton<PlaylistBannerLoader>();
        services.AddSingleton<PlaylistViewModel>();
        services.AddSingleton<PlaylistsViewModel>();
        services.AddSingleton<PlaylistCoverUpdater>();
        services.AddTransient<ShownCoverViewModel>();
        services.AddTransient<SongTagsViewModel>();
        services.AddTransient<TagEditorViewModel>();
        services.AddSingleton<IHotkeyRegistrar, WindowsHotkeyRegistrar>();
        services.AddSingleton<GlobalHotkeys>();
        services.AddSingleton<WindowHotkeys>();
        services.AddSingleton<IToolWindows>(provider => new WpfToolWindows(
            provider.GetRequiredService<TagEditorViewModel>,
            provider.GetRequiredService<SettingsViewModel>,
            provider.GetRequiredService<ListeningViewModel>,
            provider.GetRequiredService<ThemeStudioLauncher>()));
        services.AddSingleton<AlbumCatalog>();
        services.AddSingleton<AlbumPageHeaderViewModel>();
        services.AddSingleton<NowPlayingPageViewModel>();
        services.AddSingleton<LightsViewModel>();
        services.AddSingleton<LibraryPagesViewModel>();
        services.AddSingleton<PinsViewModel>();
        services.AddSingleton<SessionSaver>();
        services.AddSingleton<SongRatingsViewModel>();
        services.AddSingleton<ListeningViewModel>();
        services.AddSingleton<LibraryToolsViewModel>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();
        services.AddSingleton<SystemMediaSession>();
        return services.AddSettingsPages().AddPluginViews().AddThemes();
    }

    private static IServiceCollection AddSettingsPages(this IServiceCollection services)
    {
        services.AddSingleton<GeneralViewModel>();
        services.AddSingleton<SoundOutputViewModel>();
        services.AddSingleton<ImportViewModel>();
        services.AddSingleton<AppearanceViewModel>();
        services.AddSingleton<HotkeysViewModel>();
        services.AddSingleton<LastFmViewModel>();
        services.AddSingleton<SettingsViewModel>();
        return services;
    }

    private static IServiceCollection AddPluginViews(this IServiceCollection services)
    {
        services.AddSingleton<PluginMenus>();
        services.AddSingleton<IPluginWindows, WpfPluginWindows>();
        services.AddSingleton<IPluginHostFactory, PluginHostFactory>();
        services.AddSingleton<PluginStartup>();
        services.AddSingleton<PluginsViewModel>();
        return services;
    }

    private static IServiceCollection AddThemes(this IServiceCollection services)
    {
        services.AddSingleton<ThemeApplier>();
        services.AddSingleton<ThemeAutoSave>();
        services.AddSingleton<PreferenceApplier>();
        services.AddSingleton<IThemeFiles, WpfThemeFiles>();
        services.AddTransient<ThemeStudioViewModel>();
        services.AddSingleton<ThemeStudioLauncher>();
        return services;
    }
}
