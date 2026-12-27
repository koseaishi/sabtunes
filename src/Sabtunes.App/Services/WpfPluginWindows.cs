using System.Windows;
using Sabtunes.App.Views.Plugins;
using Sabtunes.Plugins;

namespace Sabtunes.App.Services;

/// <summary>
/// <see cref="IPluginWindows"/> with real windows over the main window.
/// </summary>
internal sealed class WpfPluginWindows : IPluginWindows
{
    public IPluginWindow Open(PluginWindowOptions options, object content)
    {
        var window = new PluginWindow(options, content) { Owner = Application.Current.MainWindow };
        window.Show();
        return window;
    }
}
