using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.App.Services;
using Sabtunes.Core.Application.Plugins;

namespace Sabtunes.App.ViewModels.Plugins;

/// <summary>
/// The plugins page: every installed plugin with its switch, and the way to the folder for more.
/// </summary>
public sealed partial class PluginsViewModel
{
    private readonly PluginService _plugins;
    private readonly PluginMenus _menus;
    private readonly IShell _shell;
    private readonly IPluginSource _source;

    public PluginsViewModel(PluginService plugins, PluginMenus menus, IShell shell, IPluginSource source)
    {
        _plugins = plugins;
        _menus = menus;
        _shell = shell;
        _source = source;

        // Both live as long as the app, so the subscription is never removed.
        _plugins.Changed += (_, _) => ShowPlugins();
        ShowPlugins();
    }

    public ObservableCollection<PluginRowViewModel> Rows { get; } = [];

    // Rows stay the same objects, so a switch keeps the keyboard while its plugin starts. None ever goes away:
    // the folders are only looked through when the app starts.
    private void ShowPlugins()
    {
        foreach (var state in _plugins.Plugins)
        {
            var row = Rows.FirstOrDefault(row => row.Id == state.Plugin.Manifest.Id);
            if (row is null)
            {
                row = new PluginRowViewModel(state.Plugin.Manifest, state.Plugin.Origin, _plugins, _menus);
                Rows.Add(row);
            }

            row.Update(state);
        }
    }

    [RelayCommand]
    private void OpenFolder() => _shell.OpenFolder(_source.UserFolder);
}
