using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Sabtunes.App.Services;
using Sabtunes.App.ViewModels.Plugins;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Plugins;
using Sabtunes.Core.Application.Settings;
using Sabtunes.Infrastructure;

namespace Sabtunes.App.Plugins;

/// <summary>
/// Connects each plugin to the real library, player and menus.
/// </summary>
internal sealed class PluginHostFactory : IPluginHostFactory
{
    private const string LogCategoryPrefix = "Plugin.";

    private readonly StoragePaths _paths;
    private readonly PluginMenus _menus;
    private readonly IPluginWindows _windows;
    private readonly ILibraryRepository _repository;
    private readonly CoverChoiceService _covers;
    private readonly UserSettingsService _settings;
    private readonly PlaybackService _playback;
    private readonly IMessenger _messenger;
    private readonly ILoggerFactory _loggers;

    public PluginHostFactory(
        StoragePaths paths,
        PluginMenus menus,
        IPluginWindows windows,
        ILibraryRepository repository,
        CoverChoiceService covers,
        UserSettingsService settings,
        PlaybackService playback,
        IMessenger messenger,
        ILoggerFactory loggers)
    {
        _paths = paths;
        _menus = menus;
        _windows = windows;
        _repository = repository;
        _covers = covers;
        _settings = settings;
        _playback = playback;
        _messenger = messenger;
        _loggers = loggers;
    }

    public IOwnedPluginHost Create(PluginManifest plugin)
    {
        ArgumentNullException.ThrowIfNull(plugin);

        var dataFolder = Directory.CreateDirectory(Path.Join(_paths.PluginDataRoot, plugin.Id)).FullName;
        var logger = _loggers.CreateLogger(LogCategoryPrefix + plugin.Id);
        return new PluginHost(
            plugin,
            dataFolder,
            _menus,
            _windows,
            new PluginLibrary(_repository, _settings, _covers, _messenger, logger),
            new PluginPlayer(_playback, logger),
            logger);
    }
}
