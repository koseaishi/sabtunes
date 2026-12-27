using CommunityToolkit.Mvvm.ComponentModel;
using Sabtunes.App.ViewModels.Plugins;
using Sabtunes.App.ViewModels.Scrobbling;

namespace Sabtunes.App.ViewModels.Settings;

/// <summary>
/// The settings window: a list of pages and the one that is open. Changes apply at once, so there is nothing to save.
/// Lives as long as the app: closing the window in the middle of connecting Last.fm loses nothing.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private const string LibraryIcon = "\uE8F1";
    private const string HotkeysIcon = "\uE765";
    private const string AppearanceIcon = "\uE790";
    private const string LastFmIcon = "\uE753";
    private const string PluginsIcon = "\uEA86";

    [ObservableProperty]
    private SettingsSection? _selectedSection;

    /// <summary>Initializes a new instance of the <see cref="SettingsViewModel"/> class.</summary>
    /// <param name="lastFm">The Last.fm page.</param>
    /// <param name="library">Holds the music folders and scans them.</param>
    /// <param name="hotkeys">The hotkeys page.</param>
    /// <param name="appearance">The appearance page.</param>
    /// <param name="plugins">The plugins page.</param>
    public SettingsViewModel(
        LastFmViewModel lastFm,
        MainViewModel library,
        HotkeysViewModel hotkeys,
        AppearanceViewModel appearance,
        PluginsViewModel plugins)
    {
        Sections =
        [
            new SettingsSection("Library", LibraryIcon, library),
            new SettingsSection("Hotkeys", HotkeysIcon, hotkeys),
            new SettingsSection("Appearance", AppearanceIcon, appearance),
            new SettingsSection("Last.fm", LastFmIcon, lastFm),
            new SettingsSection("Plugins", PluginsIcon, plugins),
        ];
        _selectedSection = Sections[0];
    }

    public IReadOnlyList<SettingsSection> Sections { get; }
}
