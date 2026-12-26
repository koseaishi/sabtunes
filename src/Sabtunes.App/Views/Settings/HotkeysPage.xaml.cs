using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Sabtunes.App.Services;
using Sabtunes.App.ViewModels.Settings;
using Sabtunes.Core.Application.Hotkeys;

namespace Sabtunes.App.Views.Settings;

/// <summary>
/// Shows every hotkey, and catches the keys pressed for a new one.
/// </summary>
public partial class HotkeysPage : UserControl
{
    private KeyChord? _pressed;
    private Key _pressedKey;

    public HotkeysPage()
    {
        InitializeComponent();
        IsKeyboardFocusWithinChanged += OnKeyboardFocusWithinChanged;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPreviewKeyDown(e);
        if (DataContext is not HotkeysViewModel { IsWaiting: true })
        {
            return;
        }

        e.Handled = true;

        // A repeat is the Enter that clicked the button, still held down.
        if (!e.IsRepeat && KeyChords.FromPress(e) is { } chord)
        {
            _pressed = chord;
            _pressedKey = KeyChords.MainKeyOf(e);
        }
    }

    // Only the release chooses the keys: if they worked while still held down, they would start repeating right away.
    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPreviewKeyUp(e);
        if (_pressed is not { } chord || KeyChords.MainKeyOf(e) != _pressedKey || DataContext is not HotkeysViewModel viewModel)
        {
            return;
        }

        e.Handled = true;
        _pressed = null;
        switch (chord)
        {
            case { Modifiers: KeyModifiers.None, Key: nameof(Key.Escape) }:
                viewModel.StopWaiting();
                break;
            case { Modifiers: KeyModifiers.None, Key: nameof(Key.Back) or nameof(Key.Delete) }:
                viewModel.ChooseCommand.Execute(null);
                break;
            default:
                viewModel.ChooseCommand.Execute(chord);
                break;
        }
    }

    // Clicking elsewhere, another page or another program: the keys pressed next are not meant for this.
    private void OnKeyboardFocusWithinChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (!IsKeyboardFocusWithin)
        {
            _pressed = null;
            (DataContext as HotkeysViewModel)?.StopWaiting();
        }
    }
}
