using System.Windows.Input;
using Sabtunes.App.Services;
using Sabtunes.Plugins;

namespace Sabtunes.App.Views.Plugins;

/// <summary>
/// A plugin's content in a window that looks like the others.
/// </summary>
public partial class PluginWindow : ChromeWindow, IPluginWindow
{
    public PluginWindow(PluginWindowOptions options, object content)
    {
        ArgumentNullException.ThrowIfNull(options);

        InitializeComponent();
        Title = options.Title;
        Width = options.Width;
        Height = options.Height;
        PluginContent.Content = content;
    }

    void IPluginWindow.BringForward() => WindowActivation.BringForward(this);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);
        if (!e.Handled && e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }
}
