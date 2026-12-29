using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Sabtunes.App.Messages;
using Sabtunes.App.Services;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Sound;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// Shows how far listening to the songs for moods is, and asks before a scan whether to do it.
/// </summary>
public sealed partial class ListeningViewModel : ObservableObject, IDisposable
{
    private readonly SongSoundService _sounds;
    private readonly IToolWindows _windows;
    private readonly IMessenger _messenger;

    // Brings the news from the background to the UI thread this was created on.
    private readonly IProgress<EventArgs> _progress;

    [ObservableProperty]
    private bool _isListening;

    [ObservableProperty]
    private string _status = "";

    [ObservableProperty]
    private string _details = "";

    [ObservableProperty]
    private string _missingSummary = "";

    public ListeningViewModel(SongSoundService sounds, IToolWindows windows, IMessenger messenger)
    {
        _sounds = sounds;
        _windows = windows;
        _messenger = messenger;
        _progress = new Progress<EventArgs>(_ => Show(_sounds.Progress));
        _sounds.ProgressChanged += OnProgressChanged;
        _messenger.Register<ListeningViewModel, LibraryChangedMessage>(this, (listener, _) => listener._sounds.LookForNewSongs());
    }

    public void Dispose()
    {
        _sounds.ProgressChanged -= OnProgressChanged;
        _messenger.UnregisterAll(this);
    }

    [RelayCommand]
    private async Task AskToScanAsync()
    {
        // As long as the text that follows, so the window keeps its size.
        MissingSummary = Phrase.Of("Counting the songs not heard yet…");
        _windows.ShowScanQuestion();
        var summary = "";
        try
        {
            summary = Describe(await Task.Run(_sounds.CountMissing));
        }
        finally
        {
            MissingSummary = summary;
        }
    }

    // Listens after the scan, so that songs it finds are heard too. Cancelling the scan does not take back the listening.
    [RelayCommand]
    private void ScanAndListen() => _messenger.Send(new ScanRequestedMessage(_sounds.ListenNow));

    [RelayCommand]
    private void ScanOnly()
    {
        _sounds.Pause();
        _messenger.Send(new ScanRequestedMessage());
    }

    private static string Describe(int missingCount) => missingCount == 0
        ? Phrase.Of("Every song in the library has been heard.")
        : Phrase.Count("{0:N0} song has not been heard yet.", "{0:N0} songs have not been heard yet.", missingCount);

    private void OnProgressChanged(object? sender, EventArgs e) => _progress.Report(e);

    private void Show(ListeningProgress? progress)
    {
        IsListening = progress is not null;
        if (progress is not null)
        {
            // Rounded down: 100 % would look done.
            var percent = 100 * progress.HeardCount / progress.SongCount;
            Status = Phrase.With("Listening · {0}%", percent);
            Details = Phrase.With(
                "Listening to your songs for moods and tags: {0:N0} of {1:N0}. You can keep using Sabtunes.",
                progress.HeardCount,
                progress.SongCount);
        }
    }
}
