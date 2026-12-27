using System.Globalization;
using Sabtunes.Plugins;

namespace Sabtunes.SamplePlugin;

/// <summary>
/// Uses each part of the plugin contract once, and leaves files behind that tests can look at.
/// </summary>
public sealed class SamplePlugin : IPlugin
{
    /// <summary>The file with the number of songs last counted.</summary>
    public const string CountFile = "count.txt";

    private IPluginHost? _host;

    /// <inheritdoc/>
    public void Start(IPluginHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        _host = host;
        host.AddMenuEntry(PluginMenu.Albums, "Count songs", tracks => WriteCountAsync(tracks.Count));
        host.AddMenuEntry(PluginMenu.Tracks, "Fail", _ => throw new InvalidOperationException("It broke."));
        host.AddMenuEntry(PluginMenu.Plugin, "Count library", _ => CountLibraryAsync(host.Library));
        host.Library.Changed += OnLibraryChanged;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_host is not null)
        {
            _host.Library.Changed -= OnLibraryChanged;
        }
    }

    private void OnLibraryChanged(object? sender, EventArgs e) => throw new InvalidOperationException("It broke.");

    private async Task CountLibraryAsync(IPluginLibrary library)
    {
        var tracks = await library.GetTracksAsync(CancellationToken.None).ConfigureAwait(false);
        await WriteCountAsync(tracks.Count).ConfigureAwait(false);
    }

    private Task WriteCountAsync(int count) =>
        File.WriteAllTextAsync(Path.Join(_host!.DataFolder, CountFile), count.ToString(CultureInfo.InvariantCulture));
}
