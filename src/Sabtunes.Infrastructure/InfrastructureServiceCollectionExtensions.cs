using Microsoft.Extensions.DependencyInjection;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Settings;
using Sabtunes.Infrastructure.Artwork;
using Sabtunes.Infrastructure.Data;
using Sabtunes.Infrastructure.Files;
using Sabtunes.Infrastructure.Settings;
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
        services.AddSingleton<ITagReader, TagLibTagReader>();
        services.AddSingleton<IAudioFileSource, AudioFileSource>();
        services.AddSingleton<IArtworkReader, TagLibArtworkReader>();
        services.AddSingleton<IThumbnailStore, JpegThumbnailStore>();
        services.AddSingleton<IUserSettingsStore, JsonUserSettingsStore>();
        return services;
    }
}
