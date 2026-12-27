using System.Windows;
using Sabtunes.App.Services;
using Sabtunes.App.Views.Plugins;
using Sabtunes.Plugins;

namespace Sabtunes.Tests.App;

/// <summary>Opens the real plugin window where nobody sees it.</summary>
internal sealed class OffScreenPluginWindows : IPluginWindows
{
    public Window? Last { get; private set; }

    public IPluginWindow Open(PluginWindowOptions options, object content)
    {
        var window = new PluginWindow(options, content);
        OffScreen.Show(window);
        Last = window;
        return window;
    }
}
