using System.ComponentModel;
using Microsoft.Extensions.Logging;
using Sabtunes.App.ViewModels;
using Sabtunes.Core.Application.Plugins;

namespace Sabtunes.App.Plugins;

/// <summary>
/// Starts the plugins once the library is loaded, so they never see it half ready and never hold the window up.
/// </summary>
public sealed partial class PluginStartup
{
    private readonly MainViewModel _library;
    private readonly PluginService _plugins;
    private readonly ILogger<PluginStartup> _logger;

    public PluginStartup(MainViewModel library, PluginService plugins, ILogger<PluginStartup> logger)
    {
        _library = library;
        _plugins = plugins;
        _logger = logger;
    }

    /// <summary>Waits for the library in the background. Call it before the window is shown.</summary>
    public void Attach() => _library.PropertyChanged += OnLibraryPropertyChanged;

    // async void: an event handler. Errors are logged, because the player works without plugins.
    private async void OnLibraryPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.IsInitialized) || !_library.IsInitialized)
        {
            return;
        }

        _library.PropertyChanged -= OnLibraryPropertyChanged;
        try
        {
            await _plugins.StartAsync();
        }
        catch (Exception ex)
        {
            LogStartFailed(ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Looking for plugins failed")]
    private partial void LogStartFailed(Exception exception);
}
