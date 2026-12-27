namespace Sabtunes.Plugins;

/// <summary>
/// A window a plugin opened.
/// </summary>
public interface IPluginWindow
{
    /// <summary>Raised once the window is closed, by the user, the plugin or Sabtunes.</summary>
    event EventHandler? Closed;

    /// <summary>Brings the window to the front.</summary>
    void BringForward();

    /// <summary>Closes the window; does nothing when it is closed already.</summary>
    void Close();
}
