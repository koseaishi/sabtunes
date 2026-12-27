using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using Sabtunes.App.Services;
using Sabtunes.App.ViewModels.Plugins;
using Sabtunes.Core.Application.Plugins;
using Sabtunes.Plugins;

namespace Sabtunes.App.Plugins;

/// <summary>
/// What one plugin may use of Sabtunes. Disposing it takes the plugin's menu entries away, closes its windows and
/// ends its events.
/// </summary>
internal sealed partial class PluginHost : IOwnedPluginHost
{
    private readonly PluginManifest _plugin;
    private readonly PluginMenus _menus;
    private readonly IPluginWindows _windows;
    private readonly PluginLibrary _library;
    private readonly PluginPlayer _player;
    private readonly List<IPluginWindow> _openWindows = [];
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private bool _isDisposed;

    public PluginHost(
        PluginManifest plugin,
        string dataFolder,
        PluginMenus menus,
        IPluginWindows windows,
        PluginLibrary library,
        PluginPlayer player,
        ILogger logger)
    {
        _plugin = plugin;
        _menus = menus;
        _windows = windows;
        _library = library;
        _player = player;
        DataFolder = dataFolder;
        Logger = logger;
    }

    public string DataFolder { get; }

    public ILogger Logger { get; }

    public IPluginLibrary Library => _library;

    public IPluginPlayer Player => _player;

    public void AddMenuEntry(PluginMenu menu, string title, Func<IReadOnlyList<PluginTrack>, Task> run)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(run);

        VerifyUsable();
        _menus.Add(_plugin, menu, title, run);
    }

    public IPluginWindow OpenWindow(PluginWindowOptions options, object content)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(content);
        VerifyUsable();

        var window = _windows.Open(options, content);
        _openWindows.Add(window);
        window.Closed += (_, _) => _openWindows.Remove(window);
        return window;
    }

    public void Dispose()
    {
        _isDisposed = true;
        _menus.RemoveAll(_plugin.Id);
        _library.Dispose();
        _player.Dispose();

        // Copied: each window leaves the list as it closes.
        foreach (var window in _openWindows.ToList())
        {
            CloseSafely(window);
        }
    }

    private void CloseSafely(IPluginWindow window)
    {
        try
        {
            window.Close();
        }
        catch (Exception ex)
        {
            // A boundary: closing runs the plugin's own code, and one window must not keep the others open.
            LogCloseFailed(Logger, ex);
        }
    }

    // Checked before anything changes: menus half changed from another thread would fail much later, elsewhere. And a
    // plugin may still be busy when it is turned off; what it added then would never go away.
    private void VerifyUsable()
    {
        _dispatcher.VerifyAccess();
        ObjectDisposedException.ThrowIf(_isDisposed, this);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "A window of the plugin failed while closing")]
    private static partial void LogCloseFailed(ILogger logger, Exception exception);
}
