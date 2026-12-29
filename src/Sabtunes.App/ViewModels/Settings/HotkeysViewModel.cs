using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Sabtunes.App.Services;
using Sabtunes.Core.Application.Hotkeys;
using Sabtunes.Core.Application.Languages;

namespace Sabtunes.App.ViewModels.Settings;

/// <summary>
/// The hotkeys page: shows every hotkey and changes them.
/// </summary>
public sealed partial class HotkeysViewModel : ObservableObject
{
    private readonly HotkeyService _hotkeys;
    private readonly GlobalHotkeys _globalHotkeys;
    private readonly ILogger<HotkeysViewModel> _logger;
    private readonly IReadOnlyList<HotkeyRowViewModel> _rows;
    private HotkeySlotViewModel? _waiting;

    public HotkeysViewModel(HotkeyService hotkeys, GlobalHotkeys globalHotkeys, ILogger<HotkeysViewModel> logger)
    {
        _hotkeys = hotkeys;
        _globalHotkeys = globalHotkeys;
        _logger = logger;
        Groups = HotkeyCatalog.All
            .GroupBy(definition => definition.Group, definition => new HotkeyRowViewModel(definition))
            .Select(group => new HotkeyGroup(Phrase.Of(group.Key), group.ToList()))
            .ToList();
        _rows = Groups.SelectMany(group => group.Rows).ToList();

        // Both live as long as the app, like this page.
        _hotkeys.Changed += (_, _) => Refresh();
        _globalHotkeys.Registered += (_, _) => Refresh();
        Refresh();
    }

    public IReadOnlyList<HotkeyGroup> Groups { get; }

    /// <summary>Gets a value indicating whether the next keys pressed go into a hotkey.</summary>
    public bool IsWaiting => _waiting is not null;

    /// <summary>Leaves the hotkey that waits for keys as it was.</summary>
    public void StopWaiting()
    {
        if (_waiting is { } slot)
        {
            slot.IsWaiting = false;
            _waiting = null;
            _globalHotkeys.Resume();
        }
    }

    // Puts the pressed keys in the hotkey that waits for them; null leaves it empty.
    [RelayCommand]
    private async Task ChooseAsync(KeyChord? chord)
    {
        if (_waiting is not { Slot: var slot })
        {
            return;
        }

        var row = RowOf(slot);
        if (chord is not null && FindProblem(slot.Scope, chord) is { } problem)
        {
            row.Notice = problem;
            return;
        }

        var previous = chord is null ? null : _hotkeys.FindSlot(chord);
        StopWaiting();
        if (previous is { } taken && taken != slot)
        {
            row.Notice = taken.Action == slot.Action
                ? Phrase.Of("Moved here from the other column.")
                : Phrase.With("Taken from “{0}”.", RowOf(taken).Title);
        }

        await SaveAsync(row, () => _hotkeys.AssignAsync(slot, chord));
    }

    [RelayCommand]
    private void Change(HotkeySlotViewModel slot)
    {
        StopWaiting();
        ClearNotices();
        _waiting = slot;
        slot.IsWaiting = true;
        _globalHotkeys.Pause();
    }

    [RelayCommand]
    private Task ResetAsync(HotkeyRowViewModel row)
    {
        StopWaiting();
        ClearNotices();
        return SaveAsync(row, async () =>
        {
            await _hotkeys.ResetAsync(row.InApp.Slot);
            await _hotkeys.ResetAsync(row.Anywhere.Slot);
        });
    }

    [RelayCommand]
    private Task ResetAllAsync()
    {
        StopWaiting();
        ClearNotices();
        return SaveAsync(_rows[0], _hotkeys.ResetAllAsync);
    }

    private static string? FindProblem(HotkeyScope scope, KeyChord chord)
    {
        // Windows sends these to Sabtunes already (SystemMediaSession); as hotkeys they would act twice.
        if (chord.Key is "MediaPlayPause" or "MediaNextTrack" or "MediaPreviousTrack")
        {
            return Phrase.Of("The media keys already work everywhere, so they need no hotkey.");
        }

        return scope == HotkeyScope.Anywhere && !chord.IsUsableAnywhere
            ? Phrase.With("Other programs need {0} for typing and editing. Add Alt or Windows.", KeyChords.Describe(chord))
            : null;
    }

    private async Task SaveAsync(HotkeyRowViewModel row, Func<Task> save)
    {
        try
        {
            await save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            row.Notice = Phrase.Of("This works until Sabtunes closes, but it could not be saved.");
            LogSaveFailed(ex);
        }
    }

    private HotkeyRowViewModel RowOf(HotkeySlot slot) => _rows.First(row => row.Action == slot.Action);

    private void ClearNotices()
    {
        foreach (var row in _rows)
        {
            row.Notice = null;
        }
    }

    private void Refresh()
    {
        foreach (var row in _rows)
        {
            row.InApp.Keys = Describe(row.InApp.Slot);
            row.Anywhere.Keys = Describe(row.Anywhere.Slot);
            row.IsChanged = _hotkeys.IsChanged(row.InApp.Slot) || _hotkeys.IsChanged(row.Anywhere.Slot);
            row.IsTaken = _globalHotkeys.IsUnavailable(row.Action);
        }
    }

    private string? Describe(HotkeySlot slot) => _hotkeys.Get(slot) is { } chord ? KeyChords.Describe(chord) : null;

    [LoggerMessage(Level = LogLevel.Error, Message = "Saving the hotkeys failed")]
    private partial void LogSaveFailed(Exception exception);
}
