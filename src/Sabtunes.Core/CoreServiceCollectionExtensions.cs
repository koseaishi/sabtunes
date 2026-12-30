using Microsoft.Extensions.DependencyInjection;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Hotkeys;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Application.Plugins;
using Sabtunes.Core.Application.Ratings;
using Sabtunes.Core.Application.Scrobbling;
using Sabtunes.Core.Application.Settings;
using Sabtunes.Core.Application.Sound;
using Sabtunes.Core.Application.Tagging;
using Sabtunes.Core.Application.Tags;

namespace Sabtunes.Core;

/// <summary>
/// Registers Core services.
/// </summary>
public static class CoreServiceCollectionExtensions
{
    /// <summary>Adds the Core application services.</summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddSabtunesCore(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<LibraryScanService>();
        services.AddSingleton<ArtistReadingService>();
        services.AddSingleton<PinnedAlbumFollower>();
        services.AddSingleton<ArtworkService>();
        services.AddSingleton<TagEditService>();
        services.AddOptions<PlaybackOptions>();
        services.AddSingleton<PlaybackService>();
        services.AddSingleton<PlaybackSessionService>();
        services.AddSingleton<OpenedFileService>();
        services.AddSingleton<SoundOutputService>();
        services.AddSingleton<SoundAnalysisService>();
        services.AddSingleton<SoundGraphExpiry>();
        services.AddSingleton<UpcomingSoundService>();
        services.AddSingleton<LowStorageService>();
        services.AddSingleton<SongTagService>();
        services.AddSingleton<SongSoundService>();
        services.AddSingleton<SongRatingService>();
        services.AddSingleton<PlaylistService>();
        services.AddSingleton<SongMoodService>();
        services.AddSingleton<LikeService>();
        services.AddSingleton<ToListenService>();
        services.AddSingleton<PageViewService>();
        services.AddSingleton<PlaylistCoverService>();
        services.AddSingleton<PlayStatsRecorder>();
        services.AddSingleton<ScrobbleService>();
        services.AddSingleton<ThemeService>();
        services.AddSingleton<UserSettingsService>();
        services.AddSingleton<PreferencesService>();
        services.AddSingleton<WelcomeService>();
        services.AddSingleton<HotkeyService>();
        services.AddSingleton<PluginService>();
        return services;
    }
}
