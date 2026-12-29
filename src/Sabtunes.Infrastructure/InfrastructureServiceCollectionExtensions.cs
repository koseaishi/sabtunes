using Microsoft.Extensions.DependencyInjection;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Core.Application.Artwork;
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
using Sabtunes.Infrastructure.Appearance;
using Sabtunes.Infrastructure.Artwork;
using Sabtunes.Infrastructure.Audio;
using Sabtunes.Infrastructure.Audio.Output;
using Sabtunes.Infrastructure.Data;
using Sabtunes.Infrastructure.Files;
using Sabtunes.Infrastructure.Playlists;
using Sabtunes.Infrastructure.Plugins;
using Sabtunes.Infrastructure.Scrobbling;
using Sabtunes.Infrastructure.Settings;
using Sabtunes.Infrastructure.Tagging;
using Sabtunes.Infrastructure.Tags;

namespace Sabtunes.Infrastructure;

/// <summary>
/// Registers Infrastructure implementations of the Core interfaces.
/// </summary>
public static class InfrastructureServiceCollectionExtensions
{
    /// <summary>Adds SQLite storage, tag reading, file scanning, artwork and settings.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="paths">Where app data is stored.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddSabtunesInfrastructure(this IServiceCollection services, StoragePaths paths)
    {
        services.AddSingleton(paths);
        services.AddSingleton<SqliteConnectionFactory>();
        services.AddSingleton<ILibraryRepository, LibraryRepository>();
        services.AddSingleton<IArtistReadingRepository, ArtistReadingRepository>();
        services.AddSingleton<PlaylistRepository>();
        services.AddSingleton<IPlaylistRepository>(provider => provider.GetRequiredService<PlaylistRepository>());
        services.AddSingleton<IPlayStatsRepository>(provider => provider.GetRequiredService<PlaylistRepository>());
        services.AddSingleton<IToListenRepository, ToListenRepository>();
        services.AddSingleton<ISongRatingRepository, SongRatingRepository>();
        services.AddSingleton<ISongSoundRepository, SongSoundRepository>();
        services.AddSingleton<ISongTagEditRepository, SongTagEditRepository>();
        services.AddSingleton<ITagModel, OnnxTagModel>();
        services.AddSingleton<ITagReader, TagLibTagReader>();
        services.AddSingleton<ITagStore, TagLibTagStore>();
        services.AddSingleton<IPendingScrobbles, PendingScrobbleRepository>();
        services.AddSingleton<ILastFmAccountStore, ProtectedLastFmAccountStore>();
        services.AddSingleton<ILastFmClient, LastFmClient>();
        services.AddSingleton<IAudioFileSource, AudioFileSource>();
        services.AddSingleton<ICoverOverrideStore, CoverOverrideRepository>();
        services.AddSingleton<CoverChoiceService>();
        services.AddSingleton<IArtworkReader, TagLibArtworkReader>();
        services.AddSingleton<IThumbnailStore, JpegThumbnailStore>();
        services.AddSingleton<IPlaylistCoverStore, PlaylistCoverStore>();
        services.AddSingleton<IUserSettingsStore, JsonUserSettingsStore>();
        services.AddSingleton<IInstallation, InstallationFile>();
        services.AddSingleton(MusicBeeFolders.CreateDefault());
        services.AddSingleton<IMusicBeePlaylists, MusicBeePlaylists>();
        services.AddSingleton<IThemeStore, JsonThemeStore>();
        services.AddSingleton<IPluginSource, FolderPluginSource>();
        services.AddSingleton<IAudioPropertiesReader, TagLibAudioPropertiesReader>();

        // Resolve first on the UI thread: the engine posts its events to the context it was created on.
        services.AddSingleton<IAudioEngine, BassAudioEngine>();
        services.AddSingleton<BassRuntime>();
        services.AddSingleton<AsioDrivers>();
        services.AddSingleton<IDeviceWatcher, DeviceWatcher>();
        services.AddSingleton<IAudioOutputFactory, BassOutputFactory>();
        services.AddSingleton<IOutputDevices, BassOutputDevices>();
        services.AddSingleton<IAudioDecoder, BassAudioDecoder>();
        services.AddSingleton<ISoundGraphStore, SoundGraphStore>();
        return services;
    }
}
