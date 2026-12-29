using CommunityToolkit.Mvvm.ComponentModel;
using Sabtunes.Core.Application.Hotkeys;
using Sabtunes.Core.Application.Languages;

namespace Sabtunes.App.ViewModels.Settings;

/// <summary>
/// One action on the hotkeys page.
/// </summary>
public sealed partial class HotkeyRowViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isChanged;

    [ObservableProperty]
    private string? _notice;

    [ObservableProperty]
    private bool _isTaken;

    public HotkeyRowViewModel(HotkeyDefinition definition)
    {
        Title = Phrase.Of(definition.Title);
        Action = definition.Action;
        InApp = new HotkeySlotViewModel(new HotkeySlot(definition.Action, HotkeyScope.InApp));
        Anywhere = new HotkeySlotViewModel(new HotkeySlot(definition.Action, HotkeyScope.Anywhere));
    }

    public string Title { get; }

    public HotkeyAction Action { get; }

    public HotkeySlotViewModel InApp { get; }

    public HotkeySlotViewModel Anywhere { get; }
}
