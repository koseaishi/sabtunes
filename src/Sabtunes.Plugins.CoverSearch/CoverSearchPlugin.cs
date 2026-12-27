namespace Sabtunes.Plugins.CoverSearch;

/// <summary>
/// Adds "Search for cover…" to the menu of albums.
/// </summary>
public sealed class CoverSearchPlugin : IPlugin
{
    private static readonly PluginWindowOptions WindowOptions = new("Search for cover", Width: 760, Height: 620);

    private readonly MusicBrainzCoverArchive _archive = new();
    private IPluginWindow? _window;

    public void Start(IPluginHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.AddMenuEntry(PluginMenu.Albums, "Search for cover…", tracks =>
        {
            Open(host, AlbumToCover.From(tracks));
            return Task.CompletedTask;
        });
    }

    public void Dispose()
    {
        _window?.Close();
        _archive.Dispose();
    }

    private void Open(IPluginHost host, IReadOnlyList<AlbumToCover> albums)
    {
        if (albums.Count == 0)
        {
            return;
        }

        // One search at a time: asking for other albums replaces the window.
        _window?.Close();
        var viewModel = new CoverSearchViewModel(
            _archive, new CoverFiles(host.DataFolder, host.Library, host.Logger), host.Library, albums);
        var window = host.OpenWindow(WindowOptions, new CoverSearchView { DataContext = viewModel });
        _window = window;
        viewModel.Finished += (_, _) => window.Close();
        window.Closed += (_, _) =>
        {
            viewModel.Dispose();
            if (_window == window)
            {
                _window = null;
            }
        };
        viewModel.Start();
    }
}
