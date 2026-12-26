using System.Windows;
using Sabtunes.App.Services;
using Sabtunes.Core.Application.Hotkeys;

namespace Sabtunes.Tests.Fakes;

/// <summary>
/// Takes no real keys: tests must not steal them from the computer they run on.
/// </summary>
internal sealed class FakeHotkeyRegistrar : IHotkeyRegistrar
{
    public event EventHandler<int>? Pressed;

    public Dictionary<int, KeyChord> Registered { get; } = [];

    public HashSet<KeyChord> TakenByOthers { get; } = [];

    public void Attach(Window window)
    {
    }

    public bool TryRegister(int id, KeyChord chord, KeyHolding holding) => !TakenByOthers.Contains(chord) && Registered.TryAdd(id, chord);

    public void Unregister(int id) => Registered.Remove(id);

    /// <summary>Presses keys in another program.</summary>
    public void Press(string keys)
    {
        var chord = KeyChord.Parse(keys);
        Pressed?.Invoke(this, Registered.Single(entry => entry.Value == chord).Key);
    }
}
