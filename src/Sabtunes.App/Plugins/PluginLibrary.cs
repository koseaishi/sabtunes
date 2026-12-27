using System.Windows.Threading;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Sabtunes.App.Messages;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Settings;
using Sabtunes.Core.Domain;
using Sabtunes.Plugins;

namespace Sabtunes.App.Plugins;

/// <summary>
/// The library for one plugin, until it is turned off.
/// </summary>
internal sealed class PluginLibrary : IPluginLibrary, IDisposable
{
    private readonly ILibraryRepository _repository;
    private readonly UserSettingsService _settings;
    private readonly CoverChoiceService _covers;
    private readonly IMessenger _messenger;

    // Where it was made: messages must be sent there, and plugins often call from a background thread.
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private bool _isDisposed;

    public PluginLibrary(
        ILibraryRepository repository,
        UserSettingsService settings,
        CoverChoiceService covers,
        IMessenger messenger,
        ILogger logger)
    {
        _repository = repository;
        _settings = settings;
        _covers = covers;
        _messenger = messenger;
        _messenger.Register<PluginLibrary, LibraryChangedMessage>(
            this, (self, _) => PluginEvents.Raise(self.Changed, self, logger));
    }

    public event EventHandler? Changed;

    public IReadOnlyList<string> MusicFolders => _settings.Current.MusicFolders;

    public async Task<IReadOnlyList<PluginTrack>> GetTracksAsync(CancellationToken cancellationToken) =>
        await Task.Run(() => _repository.GetAllTracks().Select(PluginTracks.From).ToList(), cancellationToken);

    public void RequestScan() => SendLater(new ScanRequestedMessage());

    public async Task SetAlbumCoverAsync(IReadOnlyList<PluginTrack> tracks, string imagePath)
    {
        ArgumentNullException.ThrowIfNull(tracks);

        var keys = tracks.Select(track => AlbumKeys.Create(track.AlbumArtist, track.Album)).ToHashSet(StringComparer.Ordinal);
        await _covers.ChooseAsync(await _covers.FindAlbumsAsync(keys), imagePath);
        SendLater(new CoverChosenMessage());
    }

    public void Dispose()
    {
        _isDisposed = true;
        _messenger.UnregisterAll(this);
    }

    private void SendLater<TMessage>(TMessage message)
        where TMessage : class =>
        _dispatcher.InvokeAsync(() =>
        {
            if (!_isDisposed)
            {
                _messenger.Send(message);
            }
        });
}
