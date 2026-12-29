namespace Sabtunes.Plugins.Converter;

/// <summary>
/// Adds "Convert…" to the menus of albums, songs and playlists, and a button that opens the converter for folders.
/// </summary>
public sealed class ConverterPlugin : IPlugin
{
    private IPluginWindow? _window;
    private ConverterViewModel? _viewModel;

    public void Start(IPluginHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        foreach (var menu in new[] { PluginMenu.Albums, PluginMenu.Tracks, PluginMenu.Playlists })
        {
            host.AddMenuEntry(menu, ConverterPhrase.Of("Convert…"), tracks => OpenAsync(host, tracks));
        }

        host.AddMenuEntry(PluginMenu.Plugin, ConverterPhrase.Of("Open converter"), tracks => OpenAsync(host, tracks));
    }

    public void Dispose()
    {
        _window?.Close();
        _viewModel?.Dispose();
    }

    // One window: songs picked while it is open join its list.
    private async Task OpenAsync(IPluginHost host, IReadOnlyList<PluginTrack> tracks)
    {
        if (_window is not null && _viewModel is not null)
        {
            _viewModel.Add(tracks);
            _window.BringForward();
            return;
        }

        var viewModel = new ConverterViewModel(
            new FfmpegLocator(),
            new WindowsConverterDialogs(host.Logger),
            new ConverterSettingsFile(host.DataFolder, host.Logger),
            host.Library,
            host.Logger);
        var window = host.OpenWindow(
            new PluginWindowOptions(ConverterPhrase.Of("Converter"), Width: 760, Height: 620), new ConverterView { DataContext = viewModel });
        _viewModel = viewModel;
        _window = window;
        window.Closed += (_, _) =>
        {
            viewModel.Dispose();
            _window = null;
            _viewModel = null;
        };
        viewModel.Add(tracks);
        await viewModel.FindFfmpegCommand.ExecuteAsync(null);
    }
}
