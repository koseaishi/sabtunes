using System.ComponentModel;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Sabtunes.App.ViewModels;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.App.Services;

/// <summary>
/// Plays the files that are opened with Sabtunes, once the last session is back, and shows the page with the playing song.
/// </summary>
internal sealed partial class FileOpening
{
    private readonly OpenedFileService _opened;
    private readonly MainViewModel _main;
    private readonly ILogger<FileOpening> _logger;

    public FileOpening(OpenedFileService opened, MainViewModel main, ILogger<FileOpening> logger)
    {
        _opened = opened;
        _main = main;
        _logger = logger;
    }

    /// <summary>Plays files as they come in. Call it on the UI thread.</summary>
    /// <param name="files">The files; the task ends with them.</param>
    /// <param name="showWindow">Brings the main window to the front.</param>
    /// <returns>A task that never fails.</returns>
    public async Task RunAsync(ChannelReader<IReadOnlyList<string>> files, Action showWindow)
    {
        await WaitForSessionAsync();
        await foreach (var paths in files.ReadAllAsync())
        {
            try
            {
                _main.Pages.NowPlaying.Open();
                showWindow();
                await _opened.OpenAsync(paths);
            }
            catch (Exception ex)
            {
                // The next file may well open.
                LogNotOpened(ex);
            }
        }
    }

    // Restoring the last session would replace a queue that is there already.
    private async Task WaitForSessionAsync()
    {
        var ready = new TaskCompletionSource();
        _main.PropertyChanged += OnChanged;
        OnChanged(this, new PropertyChangedEventArgs(nameof(MainViewModel.IsInitialized)));
        await ready.Task;
        _main.PropertyChanged -= OnChanged;

        void OnChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (_main.IsInitialized)
            {
                ready.TrySetResult();
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not play the opened files")]
    private partial void LogNotOpened(Exception exception);
}
