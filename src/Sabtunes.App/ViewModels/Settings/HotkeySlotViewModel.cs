using CommunityToolkit.Mvvm.ComponentModel;
using Sabtunes.Core.Application.Hotkeys;
using Sabtunes.Core.Application.Languages;

namespace Sabtunes.App.ViewModels.Settings;

/// <summary>
/// One hotkey on the hotkeys page: a button that shows the keys and waits for new ones when clicked.
/// </summary>
public sealed partial class HotkeySlotViewModel : ObservableObject
{
    private const string Empty = "–";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Label))]
    private string? _keys;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Label))]
    private bool _isWaiting;

    public HotkeySlotViewModel(HotkeySlot slot)
    {
        Slot = slot;
    }

    public HotkeySlot Slot { get; }

    /// <summary>Gets what the button says.</summary>
    public string Label => IsWaiting ? Phrase.Of("Press keys…") : Keys ?? Empty;
}
