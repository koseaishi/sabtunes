using System.Collections.ObjectModel;
using Sabtunes.Core.Application.Plugins;
using Sabtunes.Plugins;

namespace Sabtunes.App.ViewModels.Plugins;

/// <summary>
/// The menu entries of all running plugins, by where they appear.
/// </summary>
public sealed class PluginMenus
{
    private readonly TrackResolver _resolver;

    public PluginMenus(TrackResolver resolver)
    {
        _resolver = resolver;
    }

    /// <summary>Gets the entries for right-clicked albums.</summary>
    public ObservableCollection<PluginMenuEntryViewModel> AlbumEntries { get; } = [];

    /// <summary>Gets the entries for right-clicked songs.</summary>
    public ObservableCollection<PluginMenuEntryViewModel> TrackEntries { get; } = [];

    /// <summary>Gets the entries for a right-clicked playlist.</summary>
    public ObservableCollection<PluginMenuEntryViewModel> PlaylistEntries { get; } = [];

    /// <summary>Gets the buttons on the plugins page.</summary>
    public ObservableCollection<PluginMenuEntryViewModel> PageEntries { get; } = [];

    /// <summary>Adds an entry.</summary>
    /// <param name="plugin">Whose it is.</param>
    /// <param name="menu">Where it appears.</param>
    /// <param name="title">Its text.</param>
    /// <param name="run">What it does with the selected songs.</param>
    public void Add(PluginManifest plugin, PluginMenu menu, string title, Func<IReadOnlyList<PluginTrack>, Task> run) =>
        EntriesOf(menu).Add(new PluginMenuEntryViewModel(_resolver, plugin, title, run));

    /// <summary>Removes everything a plugin added.</summary>
    /// <param name="pluginId">The plugin.</param>
    public void RemoveAll(string pluginId)
    {
        foreach (var entries in new[] { AlbumEntries, TrackEntries, PlaylistEntries, PageEntries })
        {
            foreach (var entry in entries.Where(entry => entry.PluginId == pluginId).ToList())
            {
                entries.Remove(entry);
            }
        }
    }

    private ObservableCollection<PluginMenuEntryViewModel> EntriesOf(PluginMenu menu) => menu switch
    {
        PluginMenu.Albums => AlbumEntries,
        PluginMenu.Tracks => TrackEntries,
        PluginMenu.Playlists => PlaylistEntries,
        PluginMenu.Plugin => PageEntries,
        _ => throw new ArgumentOutOfRangeException(nameof(menu), menu, "There is no such menu."),
    };
}
