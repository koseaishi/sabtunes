using Sabtunes.Core.Application.Settings;

namespace Sabtunes.Core.Application.Hotkeys;

/// <summary>
/// Knows which keys do what, and changes and saves them. No two slots ever have the same keys.
/// </summary>
/// <remarks>Use from the UI thread. Only what differs from the defaults is saved, so new defaults reach everyone.</remarks>
public sealed class HotkeyService
{
    private const string NoKeys = "";

    private static readonly IReadOnlyList<HotkeySlot> Slots =
    [
        .. HotkeyCatalog.All.SelectMany(definition => Enum.GetValues<HotkeyScope>(), (definition, scope) => new HotkeySlot(definition.Action, scope)),
    ];

    private readonly UserSettingsService _settings;
    private IReadOnlyDictionary<string, string> _changes;
    private Dictionary<HotkeySlot, KeyChord> _keys;

    /// <summary>Initializes a new instance of the <see cref="HotkeyService"/> class.</summary>
    /// <param name="settings">Keeps the changed hotkeys.</param>
    public HotkeyService(UserSettingsService settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        _settings = settings;
        _changes = settings.Current.Hotkeys;
        _keys = Resolve(_changes);
    }

    /// <summary>Raised after any hotkey changed.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets the keys in a slot.</summary>
    /// <param name="slot">The slot.</param>
    /// <returns>The keys, or <see langword="null"/> for none.</returns>
    public KeyChord? Get(HotkeySlot slot) => _keys.GetValueOrDefault(slot);

    /// <summary>Tells whether a slot has other keys than it started out with.</summary>
    /// <param name="slot">The slot.</param>
    /// <returns><see langword="true"/> when it was changed.</returns>
    public bool IsChanged(HotkeySlot slot) => Get(slot) != DefaultFor(slot);

    /// <summary>Finds what keys do.</summary>
    /// <param name="scope">Where they were pressed.</param>
    /// <param name="chord">The keys.</param>
    /// <returns>The action, or <see langword="null"/> when they do nothing.</returns>
    public HotkeyAction? Find(HotkeyScope scope, KeyChord chord) =>
        FindSlot(chord) is { } slot && slot.Scope == scope ? slot.Action : null;

    /// <summary>Finds the slot that has the keys.</summary>
    /// <param name="chord">The keys.</param>
    /// <returns>The slot, or <see langword="null"/> when the keys are free.</returns>
    public HotkeySlot? FindSlot(KeyChord chord)
    {
        foreach (var (slot, keys) in _keys)
        {
            if (keys == chord)
            {
                return slot;
            }
        }

        return null;
    }

    /// <summary>Puts keys in a slot, taking them from the slot that has them now.</summary>
    /// <param name="slot">The slot.</param>
    /// <param name="chord">The keys, or <see langword="null"/> to leave it empty.</param>
    /// <returns>A task that completes once the change is saved. It works right away.</returns>
    public Task AssignAsync(HotkeySlot slot, KeyChord? chord)
    {
        if (slot.Scope == HotkeyScope.Anywhere && chord is { IsUsableAnywhere: false })
        {
            throw new ArgumentException($"{chord} cannot be taken from every other program.", nameof(chord));
        }

        var changes = new Dictionary<string, string>(_changes, StringComparer.Ordinal);
        if (chord is not null && FindSlot(chord) is { } previous && previous != slot)
        {
            Write(changes, previous, null);
        }

        Write(changes, slot, chord);
        return ApplyAsync(changes);
    }

    /// <summary>Gives a slot back the keys it started out with.</summary>
    /// <param name="slot">The slot.</param>
    /// <returns>A task that completes once the change is saved.</returns>
    public Task ResetAsync(HotkeySlot slot) => AssignAsync(slot, DefaultFor(slot));

    /// <summary>Gives every slot back the keys it started out with.</summary>
    /// <returns>A task that completes once the change is saved.</returns>
    public Task ResetAllAsync() => ApplyAsync(new Dictionary<string, string>());

    private static KeyChord? DefaultFor(HotkeySlot slot) => HotkeyCatalog.Get(slot.Action).DefaultFor(slot.Scope);

    private static string NameOf(HotkeySlot slot) => $"{slot.Action}.{slot.Scope}";

    private static void Write(Dictionary<string, string> changes, HotkeySlot slot, KeyChord? chord)
    {
        if (chord == DefaultFor(slot))
        {
            changes.Remove(NameOf(slot));
        }
        else
        {
            changes[NameOf(slot)] = chord?.ToString() ?? NoKeys;
        }
    }

    // The user's own keys go first: a default added by a later version must not take keys the user gave to something else.
    private static Dictionary<HotkeySlot, KeyChord> Resolve(IReadOnlyDictionary<string, string> changes)
    {
        var keys = new Dictionary<HotkeySlot, KeyChord>();
        var taken = new HashSet<KeyChord>();
        var unchanged = new List<HotkeySlot>();
        foreach (var slot in Slots)
        {
            if (!changes.TryGetValue(NameOf(slot), out var text))
            {
                unchanged.Add(slot);
            }
            else if (KeyChord.Parse(text) is { } chord && (slot.Scope == HotkeyScope.InApp || chord.IsUsableAnywhere) && taken.Add(chord))
            {
                keys[slot] = chord;
            }
        }

        foreach (var slot in unchanged)
        {
            if (DefaultFor(slot) is { } chord && taken.Add(chord))
            {
                keys[slot] = chord;
            }
        }

        return keys;
    }

    private async Task ApplyAsync(Dictionary<string, string> changes)
    {
        _changes = changes;
        _keys = Resolve(changes);
        Changed?.Invoke(this, EventArgs.Empty);

        // Reads the field when it gets its turn: of two quick changes, the last one saved is then always the newest.
        await Task.Run(() => _settings.Update(settings => settings with { Hotkeys = _changes })).ConfigureAwait(true);
    }
}
