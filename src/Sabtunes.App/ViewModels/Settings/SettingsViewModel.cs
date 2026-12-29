using CommunityToolkit.Mvvm.ComponentModel;
using Sabtunes.App.ViewModels.Plugins;
using Sabtunes.App.ViewModels.Scrobbling;
using Sabtunes.Core.Application.Languages;

namespace Sabtunes.App.ViewModels.Settings;

/// <summary>
/// The settings window: a list of pages and the one that is open. Changes apply at once, so there is nothing to save.
/// Lives as long as the app: closing the window in the middle of connecting Last.fm loses nothing.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private const string GeneralIcon = "\uE713";
    private const string PlaybackIcon = "\uE767";
    private const string LibraryIcon = "\uE8F1";
    private const string ImportIcon = "\uE8B5";
    private const string HotkeysIcon = "\uE765";
    private const string AppearanceIcon = "\uE790";
    private const string LastFmIcon = "\uE753";
    private const string PluginsIcon = "\uEA86";

    [ObservableProperty]
    private SettingsSection? _selectedSection;

    /// <summary>Initializes a new instance of the <see cref="SettingsViewModel"/> class.</summary>
    /// <param name="general">The language and the choices of the first start.</param>
    /// <param name="output">The device and what may change the sound.</param>
    /// <param name="lastFm">The Last.fm page.</param>
    /// <param name="library">Holds the music folders and scans them.</param>
    /// <param name="import">Brings over playlists.</param>
    /// <param name="hotkeys">The hotkeys page.</param>
    /// <param name="appearance">The appearance page.</param>
    /// <param name="plugins">The plugins page.</param>
    public SettingsViewModel(
        GeneralViewModel general,
        SoundOutputViewModel output,
        LastFmViewModel lastFm,
        MainViewModel library,
        ImportViewModel import,
        HotkeysViewModel hotkeys,
        AppearanceViewModel appearance,
        PluginsViewModel plugins)
    {
        Sections =
        [
            new SettingsSection(Phrase.Of("General"), GeneralIcon, general),
            new SettingsSection(Phrase.Of("Playback"), PlaybackIcon, output),
            new SettingsSection(Phrase.Of("Library"), LibraryIcon, library),
            new SettingsSection(Phrase.Of("Import"), ImportIcon, import),
            new SettingsSection(Phrase.Of("Hotkeys"), HotkeysIcon, hotkeys),
            new SettingsSection(Phrase.Of("Appearance"), AppearanceIcon, appearance),
            new SettingsSection("Last.fm", LastFmIcon, lastFm),
            new SettingsSection(Phrase.Of("Plugins"), PluginsIcon, plugins),
        ];
        _selectedSection = Sections[0];
    }

    public IReadOnlyList<SettingsSection> Sections { get; }
}
