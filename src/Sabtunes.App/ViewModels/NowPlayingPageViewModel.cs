using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.Core.Application.Settings;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// Whether the page with nothing but the playing song is open, in front of the library or as a small window of its own.
/// </summary>
public sealed partial class NowPlayingPageViewModel : ObservableObject
{
    private readonly UserSettingsService _settings;

    [ObservableProperty]
    private bool _isOpen;

    // Never while the page is closed.
    [ObservableProperty]
    private bool _isCompact;

    // Whether the queue is up beside the song. Stays so when the page is opened again.
    [ObservableProperty]
    private bool _isQueueUp;

    // Whether the small window stays in front of other programs.
    [ObservableProperty]
    private bool _isPinned;

    public NowPlayingPageViewModel(UserSettingsService settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        _isPinned = settings.Current.IsSmallWindowPinned;
    }

    /// <summary>Opens the page in a small window.</summary>
    [RelayCommand]
    public void OpenCompact()
    {
        IsOpen = true;
        IsCompact = true;
    }

    /// <summary>Goes back to the library, in the whole window.</summary>
    public void Close()
    {
        IsCompact = false;
        IsOpen = false;
    }

    /// <summary>Opens the page. A small window stays small.</summary>
    [RelayCommand]
    public void Open() => IsOpen = true;

    /// <summary>Shows the queue beside the song, in the whole window: the small one has no room for it.</summary>
    public void ShowQueue()
    {
        IsCompact = false;
        IsQueueUp = true;
    }

    [RelayCommand]
    private void ToggleQueue() => IsQueueUp = !IsQueueUp;

    // From the small window back to the whole one, still on this page.
    [RelayCommand]
    private void LeaveCompact() => IsCompact = false;

    [RelayCommand]
    private async Task TogglePinAsync()
    {
        var isPinned = !IsPinned;
        IsPinned = isPinned;
        await Task.Run(() => _settings.Update(settings => settings with { IsSmallWindowPinned = isPinned }));
    }
}
