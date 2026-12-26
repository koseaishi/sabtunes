using System.Windows;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Hotkeys;

namespace Sabtunes.App.Services;

/// <summary>
/// Keeps the hotkeys that work in every program registered, and says which one was pressed.
/// </summary>
public sealed partial class GlobalHotkeys
{
    private readonly HotkeyService _hotkeys;
    private readonly IHotkeyRegistrar _registrar;
    private readonly ILogger<GlobalHotkeys> _logger;
    private readonly HashSet<HotkeyAction> _registered = [];
    private readonly HashSet<HotkeyAction> _unavailable = [];
    private bool _isAttached;
    private bool _isPaused;

    public GlobalHotkeys(HotkeyService hotkeys, IHotkeyRegistrar registrar, ILogger<GlobalHotkeys> logger)
    {
        _hotkeys = hotkeys;
        _registrar = registrar;
        _logger = logger;
    }

    /// <summary>Raised on the UI thread when a hotkey is pressed, in any program.</summary>
    public event EventHandler<HotkeyAction>? Pressed;

    /// <summary>Raised when hotkeys were registered anew, which can change <see cref="IsUnavailable"/>.</summary>
    public event EventHandler? Registered;

    /// <summary>Tells whether an action's keys do not work because Windows or another program has them.</summary>
    /// <param name="action">The action.</param>
    /// <returns><see langword="true"/> when they do not work.</returns>
    public bool IsUnavailable(HotkeyAction action) => _unavailable.Contains(action);

    /// <summary>Registers the hotkeys. Call once the window's handle exists (after SourceInitialized).</summary>
    /// <param name="window">The main window.</param>
    public void Attach(Window window)
    {
        _registrar.Attach(window);
        _registrar.Pressed += (_, id) => Pressed?.Invoke(this, (HotkeyAction)id);
        _hotkeys.Changed += (_, _) => Register();
        _isAttached = true;
        Register();
    }

    /// <summary>Gives the keys back for a moment, so they can be pressed to choose them for something.</summary>
    public void Pause()
    {
        _isPaused = true;
        UnregisterAll();
    }

    /// <summary>Ends <see cref="Pause"/>.</summary>
    public void Resume()
    {
        if (_isPaused)
        {
            _isPaused = false;
            Register();
        }
    }

    private void Register()
    {
        if (!_isAttached || _isPaused)
        {
            return;
        }

        UnregisterAll();
        _unavailable.Clear();
        foreach (var definition in HotkeyCatalog.All)
        {
            if (_hotkeys.Get(new HotkeySlot(definition.Action, HotkeyScope.Anywhere)) is not { } chord)
            {
                continue;
            }

            if (_registrar.TryRegister((int)definition.Action, chord, definition.Repeats ? KeyHolding.Repeats : KeyHolding.PressesOnce))
            {
                _registered.Add(definition.Action);
            }
            else
            {
                _unavailable.Add(definition.Action);
                LogUnavailable(chord, definition.Action);
            }
        }

        Registered?.Invoke(this, EventArgs.Empty);
    }

    private void UnregisterAll()
    {
        foreach (var action in _registered)
        {
            _registrar.Unregister((int)action);
        }

        _registered.Clear();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Hotkey {Chord} for {Action} is taken by Windows or another program")]
    private partial void LogUnavailable(KeyChord chord, HotkeyAction action);
}
