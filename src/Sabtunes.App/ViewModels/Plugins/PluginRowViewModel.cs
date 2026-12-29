using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Plugins;

namespace Sabtunes.App.ViewModels.Plugins;

/// <summary>
/// One plugin on the plugins page, with its switch.
/// </summary>
public sealed partial class PluginRowViewModel : ObservableObject
{
    private readonly PluginService _plugins;
    private readonly PluginMenus _menus;

    // The switch sets it on a click; the plugin's real state follows.
    [ObservableProperty]
    private bool _isOn;

    [ObservableProperty]
    private string _problem = "";

    [ObservableProperty]
    private IReadOnlyList<PluginMenuEntryViewModel> _actions = [];

    public PluginRowViewModel(PluginManifest manifest, PluginOrigin origin, PluginService plugins, PluginMenus menus)
    {
        ArgumentNullException.ThrowIfNull(manifest);

        _plugins = plugins;
        _menus = menus;
        // All three live as long as the app, so the subscription is never removed.
        _menus.PageEntries.CollectionChanged += (_, _) => ShowActions();
        Id = manifest.Id;

        // Those of the built-in plugins have translations.
        Name = Phrase.Of(manifest.Name);
        Description = Phrase.Of(manifest.Description);
        Details = origin == PluginOrigin.BuiltIn
            ? Phrase.With("Version {0}", manifest.Version)
            : Phrase.With("Version {0} · added by you", manifest.Version);
    }

    public string Id { get; }

    public string Name { get; }

    public string Description { get; }

    /// <summary>Gets the version and where it came from.</summary>
    public string Details { get; }

    /// <summary>Shows how the plugin is doing.</summary>
    /// <param name="state">The plugin's state.</param>
    public void Update(PluginState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        Problem = state.Problem ?? "";

        // While its own click is carried out, the switch keeps showing what was asked for.
        if (!ToggleCommand.IsRunning)
        {
            IsOn = state.IsRunning;
        }
    }

    [RelayCommand]
    private async Task ToggleAsync()
    {
        await (IsOn ? _plugins.TurnOnAsync(Id) : _plugins.TurnOffAsync(Id));
        IsOn = _plugins.Plugins.Any(state => state.IsRunning && state.Plugin.Manifest.Id == Id);
    }

    private void ShowActions() => Actions = _menus.PageEntries.Where(entry => entry.PluginId == Id).ToList();
}
