using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Sabtunes.App.Services;
using Sabtunes.App.ViewModels;
using Sabtunes.Core.Application.Hotkeys;

namespace Sabtunes.App.Views;

/// <summary>
/// Does what the hotkeys say, whether they were pressed in the main window or in another program.
/// </summary>
public sealed class WindowHotkeys
{
    private const double VolumeStepPercent = 5;

    private static readonly TimeSpan SeekStep = TimeSpan.FromSeconds(5);

    private readonly HotkeyService _hotkeys;
    private readonly GlobalHotkeys _globalHotkeys;
    private readonly SystemMediaSession _mediaSession;
    private readonly Dictionary<HotkeyAction, Action> _actions = [];

    public WindowHotkeys(HotkeyService hotkeys, GlobalHotkeys globalHotkeys, SystemMediaSession mediaSession)
    {
        _hotkeys = hotkeys;
        _globalHotkeys = globalHotkeys;
        _mediaSession = mediaSession;
    }

    /// <summary>Starts listening. Call once the window's handle exists (after SourceInitialized).</summary>
    /// <param name="window">The main window.</param>
    /// <param name="viewModel">Its view model.</param>
    public void Attach(MainWindow window, MainViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(viewModel);

        AddSongActions(viewModel.Player);
        AddWindowActions(window, viewModel);

        // Preview, because lists use Space and the arrows themselves and would swallow them.
        window.PreviewKeyDown += OnPreviewKeyDown;
        _globalHotkeys.Pressed += (_, action) => _actions[action]();
        _globalHotkeys.Attach(window);
    }

    private static void FocusList(ListBox list)
    {
        // The selected row, else the first one in view: focusing one that is scrolled away would move the list.
        var row = VisualTreeSearch.FindDescendants<ListBoxItem>(list).FirstOrDefault(candidate => candidate.IsVisible && candidate.IsSelected)
            ?? VisualTreeSearch.FindFirstInView(list);
        if (row is null)
        {
            list.Focus();
        }
        else
        {
            row.Focus();
        }
    }

    private void AddSongActions(PlayerViewModel player)
    {
        _actions[HotkeyAction.PlayPause] = () => player.PlayPauseCommand.Execute(null);
        _actions[HotkeyAction.NextTrack] = () => player.NextCommand.Execute(null);
        _actions[HotkeyAction.PreviousTrack] = () => player.PreviousCommand.Execute(null);
        _actions[HotkeyAction.SeekForward] = () => player.SeekBy(SeekStep);
        _actions[HotkeyAction.SeekBackward] = () => player.SeekBy(-SeekStep);
        _actions[HotkeyAction.VolumeUp] = () => player.ChangeVolume(VolumeStepPercent);
        _actions[HotkeyAction.VolumeDown] = () => player.ChangeVolume(-VolumeStepPercent);
        _actions[HotkeyAction.Mute] = player.ToggleMute;
        _actions[HotkeyAction.Shuffle] = () => player.ToggleShuffleCommand.Execute(null);
        _actions[HotkeyAction.Repeat] = () => player.CycleRepeatCommand.Execute(null);
    }

    private void AddWindowActions(MainWindow window, MainViewModel viewModel)
    {
        _actions[HotkeyAction.Like] = () =>
        {
            if (viewModel.Tools.Ratings.CanLike && viewModel.NowPlaying is { HasTrack: true, TrackPath: { } path })
            {
                viewModel.Tools.Ratings.For(path).ToggleLikeCommand.Execute(null);
            }
        };
        _actions[HotkeyAction.GoToSearch] = () =>
        {
            // The small window has no search box.
            viewModel.Pages.NowPlaying.LeaveCompactCommand.Execute(null);
            window.BringForward();
            window.SearchBox.Focus();
            window.SearchBox.SelectAll();
        };
        _actions[HotkeyAction.GoToAlbums] = () =>
        {
            viewModel.Playlists.ShowLibraryCommand.Execute(null);
            GoTo(window, window.AlbumGrid);
        };
        _actions[HotkeyAction.GoToPlaylists] = () =>
        {
            window.ShowLibraryPanel();
            GoTo(window, window.LibraryPanel.PlaylistList);
        };
        _actions[HotkeyAction.GoToQueue] = () => GoToQueue(window, viewModel);
        _actions[HotkeyAction.ToggleLibraryPanel] = window.ToggleLibraryPanel;
        _actions[HotkeyAction.TogglePlaylistGrid] = () => viewModel.Layout.TogglePlaylistGridCommand.Execute(null);
        _actions[HotkeyAction.ToggleRightPanel] = window.ToggleRightPanel;
        _actions[HotkeyAction.ToggleSoundPicture] = () => viewModel.Player.Sound.TogglePictureCommand.Execute(null);
        _actions[HotkeyAction.ShowOrHideWindow] = () => ShowOrHide(window);
        _actions[HotkeyAction.OpenSettings] = () => viewModel.Tools.OpenSettingsCommand.Execute(null);
        _actions[HotkeyAction.RescanLibrary] = () =>
        {
            if (viewModel.RescanCommand.CanExecute(null))
            {
                viewModel.Tools.Listening.AskToScanCommand.Execute(null);
            }
        };
    }

    private static void GoToQueue(MainWindow window, MainViewModel viewModel)
    {
        // The page with the playing song has the queue too.
        if (viewModel.Pages.NowPlaying.IsOpen)
        {
            viewModel.Pages.NowPlaying.ShowQueue();

            // While it is still coming up there is no row to go to.
            window.NowPlayingPage.SideQueueLayout.ShowAtOnce();
        }
        else
        {
            viewModel.Layout.UnfoldRightPanelCommand.Execute(null);
        }

        GoTo(window, window.QueueList);
    }

    private static void GoTo(MainWindow window, ListBox list)
    {
        window.BringForward();

        // A list that was hidden until now has no rows before it is laid out.
        window.UpdateLayout();
        FocusList(list);
    }

    private static void ShowOrHide(MainWindow window)
    {
        if (window.IsActive)
        {
            SystemCommands.MinimizeWindow(window);
        }
        else
        {
            window.BringForward();
        }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Keys an input method is using, such as Ctrl+M while composing Japanese, belong to the text as well.
        // Letters also pick an entry in an open drop-down list.
        var isTyping = e.OriginalSource is TextBox or ComboBoxItem or ComboBox { IsDropDownOpen: true };
        if ((isTyping && e.Key == Key.ImeProcessed)
            || KeyChords.FromPress(e) is not { } chord
            || (isTyping && chord.BelongsToTextBox))
        {
            return;
        }

        if ((_hotkeys.Find(HotkeyScope.InApp, chord) ?? FindMediaKey(e.Key)) is not { } action)
        {
            return;
        }

        e.Handled = true;
        if (!e.IsRepeat || HotkeyCatalog.Get(action).Repeats)
        {
            _actions[action]();
        }
    }

    // Windows routes media keys to the media session when it is connected; these cover the case it is not.
    private HotkeyAction? FindMediaKey(Key key) => key switch
    {
        _ when _mediaSession.IsConnected => null,
        Key.MediaPlayPause => HotkeyAction.PlayPause,
        Key.MediaNextTrack => HotkeyAction.NextTrack,
        Key.MediaPreviousTrack => HotkeyAction.PreviousTrack,
        _ => null,
    };
}
