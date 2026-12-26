using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using Sabtunes.App.Interop;
using Sabtunes.Core.Application.Hotkeys;

namespace Sabtunes.App.Services;

/// <summary>
/// <see cref="IHotkeyRegistrar"/> with the hotkeys of Windows. Windows gives them back when the window closes.
/// </summary>
internal sealed class WindowsHotkeyRegistrar : IHotkeyRegistrar
{
    private IntPtr _window;

    public event EventHandler<int>? Pressed;

    public void Attach(Window window)
    {
        _window = new WindowInteropHelper(window).Handle;
        HwndSource.FromHwnd(_window)?.AddHook(OnWindowMessage);
    }

    public bool TryRegister(int id, KeyChord chord, KeyHolding holding)
    {
        if (KeyChords.KeyOf(chord) is not { } key)
        {
            return false;
        }

        var modifiers = ToNative(chord.Modifiers) | (holding == KeyHolding.PressesOnce ? NativeMethods.ModNoRepeat : 0);
        return NativeMethods.RegisterHotKey(_window, id, modifiers, (uint)KeyInterop.VirtualKeyFromKey(key));
    }

    public void Unregister(int id) => NativeMethods.UnregisterHotKey(_window, id);

    private static uint ToNative(KeyModifiers modifiers) =>
        (modifiers.HasFlag(KeyModifiers.Alt) ? NativeMethods.ModAlt : 0)
        | (modifiers.HasFlag(KeyModifiers.Ctrl) ? NativeMethods.ModControl : 0)
        | (modifiers.HasFlag(KeyModifiers.Shift) ? NativeMethods.ModShift : 0)
        | (modifiers.HasFlag(KeyModifiers.Win) ? NativeMethods.ModWin : 0);

    private IntPtr OnWindowMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == NativeMethods.WmHotkey)
        {
            handled = true;
            Pressed?.Invoke(this, wParam.ToInt32());
        }

        return IntPtr.Zero;
    }
}
