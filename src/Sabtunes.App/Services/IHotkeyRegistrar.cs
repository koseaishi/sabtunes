using System.Windows;
using Sabtunes.Core.Application.Hotkeys;

namespace Sabtunes.App.Services;

/// <summary>
/// Takes keys from every program, so they reach Sabtunes wherever they are pressed.
/// </summary>
public interface IHotkeyRegistrar
{
    /// <summary>Raised on the UI thread with the id of the keys that were pressed.</summary>
    event EventHandler<int>? Pressed;

    /// <summary>Connects to the window that receives the keys. Call once its handle exists (after SourceInitialized).</summary>
    /// <param name="window">The main window.</param>
    void Attach(Window window);

    /// <summary>Takes the keys.</summary>
    /// <param name="id">Identifies them in <see cref="Pressed"/>.</param>
    /// <param name="chord">The keys.</param>
    /// <param name="holding">What holding them down does.</param>
    /// <returns><see langword="false"/> when Windows or another program has them.</returns>
    bool TryRegister(int id, KeyChord chord, KeyHolding holding);

    /// <summary>Gives keys back.</summary>
    /// <param name="id">The id they were registered with.</param>
    void Unregister(int id);
}

/// <summary>
/// What holding keys down does.
/// </summary>
public enum KeyHolding
{
    /// <summary>Nothing after the first press.</summary>
    PressesOnce,

    /// <summary>Presses them again and again.</summary>
    Repeats,
}
