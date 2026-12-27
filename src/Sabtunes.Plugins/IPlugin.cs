namespace Sabtunes.Plugins;

/// <summary>
/// An optional add-on. Its DLL holds exactly one public class that implements this and has a constructor without
/// parameters.
/// </summary>
/// <remarks>
/// Everything is called on the UI thread, so long work belongs in tasks. <see cref="IDisposable.Dispose"/> is called
/// when the plugin is turned off or the app closes: stop running work and close the plugin's windows there. Turning
/// the plugin on again makes a new instance. Sabtunes catches what goes wrong in the calls it makes, but not on
/// threads the plugin starts itself: an exception nobody catches there ends the whole app.
/// </remarks>
public interface IPlugin : IDisposable
{
    /// <summary>Starts the plugin, which usually means adding its menu entries.</summary>
    /// <param name="host">What the plugin may use of Sabtunes, until it is disposed.</param>
    void Start(IPluginHost host);
}
