using System.Collections;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.App.Plugins;
using Sabtunes.Core.Application.Plugins;
using Sabtunes.Plugins;

namespace Sabtunes.App.ViewModels.Plugins;

/// <summary>
/// One menu entry or button a plugin added.
/// </summary>
public sealed partial class PluginMenuEntryViewModel
{
    private readonly TrackResolver _resolver;
    private readonly PluginManifest _plugin;
    private readonly Func<IReadOnlyList<PluginTrack>, Task> _run;

    public PluginMenuEntryViewModel(
        TrackResolver resolver, PluginManifest plugin, string title, Func<IReadOnlyList<PluginTrack>, Task> run)
    {
        ArgumentNullException.ThrowIfNull(plugin);

        _resolver = resolver;
        _plugin = plugin;
        _run = run;
        Title = title;
    }

    public string PluginId => _plugin.Id;

    public string PluginName => _plugin.Name;

    public string Title { get; }

    // The selection holds the picked rows or albums; a button on the plugins page has none.
    [RelayCommand]
    private async Task RunAsync(object? selection)
    {
        var picked = (selection as IEnumerable)?.Cast<object>().ToList() ?? [];
        var tracks = await _resolver.ResolveAsync(picked);
        try
        {
            await _run(tracks.Select(PluginTracks.From).ToList());
        }
        catch (OperationCanceledException)
        {
            // Stopped on purpose, by the user or because the plugin was turned off: nothing went wrong.
        }
        catch (Exception ex)
        {
            // A boundary to other people's code. The app's error window shows it, saying whose mistake it was.
            throw new InvalidOperationException($"the plugin {PluginName} could not finish “{Title}”. {ex.Message}", ex);
        }
    }
}
