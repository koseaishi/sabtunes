using System.Windows.Input;

namespace Sabtunes.Tests.Fakes;

/// <summary>
/// A keyboard nobody touches: with the real one, a Ctrl or Shift held while the tests run would change the keys they press.
/// </summary>
internal sealed class FakeKeyboard() : KeyboardDevice(InputManager.Current)
{
    public HashSet<Key> Held { get; init; } = [];

    protected override KeyStates GetKeyStatesFromSystem(Key key) => Held.Contains(key) ? KeyStates.Down : KeyStates.None;
}
