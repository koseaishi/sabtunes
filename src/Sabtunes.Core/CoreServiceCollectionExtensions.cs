using Microsoft.Extensions.DependencyInjection;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Application.Settings;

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
        services.AddSingleton<ArtworkService>();
        services.AddOptions<PlaybackOptions>();
        services.AddSingleton<PlaybackService>();
        services.AddSingleton<PlaybackSessionService>();
        services.AddSingleton<PlaylistService>();
        services.AddSingleton<PlayStatsRecorder>();
        services.AddSingleton<ThemeService>();
        services.AddSingleton<UserSettingsService>();
        return services;
    }
}
