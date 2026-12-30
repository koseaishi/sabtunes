using System.Runtime.InteropServices;

namespace Sabtunes.App.Interop;

/// <summary>
/// The few Win32 calls the custom window chrome and the hotkeys need.
/// </summary>
internal static class NativeMethods
{
    /// <summary>Width of the sizing border, in pixels.</summary>
    public const int SmCxSizeFrame = 32;

    /// <summary>Height of the sizing border, in pixels.</summary>
    public const int SmCySizeFrame = 33;

    /// <summary>Extra border padding added around captioned windows, in pixels.</summary>
    public const int SmCxPaddedBorder = 92;

    /// <summary>Asks a window how much of its rectangle it draws itself.</summary>
    public const int WmNcCalcSize = 0x0083;

    /// <summary>Asks a window what lies under a point of the screen.</summary>
    public const int WmNcHitTest = 0x0084;

    /// <summary>Answer to <see cref="WmNcHitTest"/>: content that handles the mouse itself.</summary>
    public const int HtClient = 1;

    /// <summary>Answer to <see cref="WmNcHitTest"/>: the title bar, which drags the window.</summary>
    public const int HtCaption = 2;

    /// <summary>Answer to <see cref="WmNcCalcSize"/>: redraw the whole window when its size changes.</summary>
    public const int WvrRedraw = 0x0300;

    /// <summary>Tells a window that one of its hotkeys was pressed.</summary>
    public const int WmHotkey = 0x0312;

    /// <summary>Alt, in a hotkey.</summary>
    public const uint ModAlt = 0x0001;

    /// <summary>Ctrl, in a hotkey.</summary>
    public const uint ModControl = 0x0002;

    /// <summary>Shift, in a hotkey.</summary>
    public const uint ModShift = 0x0004;

    /// <summary>The Windows key, in a hotkey.</summary>
    public const uint ModWin = 0x0008;

    /// <summary>Holding a hotkey down does not press it again.</summary>
    public const uint ModNoRepeat = 0x4000;

    /// <summary>Makes <see cref="MapVirtualKey"/> give the character a key types.</summary>
    public const uint VirtualKeyToCharacter = 2;

    /// <summary>Makes <see cref="MonitorFromWindow"/> and <see cref="MonitorFromRect"/> find nothing where no screen is.</summary>
    public const uint MonitorOrNone = 0;

    /// <summary>Lets every process take the foreground from this one.</summary>
    public const int AnyProcess = -1;

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool AllowSetForegroundWindow(int processId);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint virtualKey);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnregisterHotKey(IntPtr window, int id);

    [DllImport("user32.dll", EntryPoint = "MapVirtualKeyW", CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static extern uint MapVirtualKey(uint code, uint mapping);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static extern int GetSystemMetricsForDpi(int index, uint dpi);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static extern uint GetDpiForWindow(IntPtr window);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsZoomed(IntPtr window);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsIconic(IntPtr window);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static extern IntPtr MonitorFromRect(ref PixelRect area, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    /// <summary>MONITORINFO: a screen, and the part of it that the taskbar leaves free.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct MonitorInfo
    {
        public int Size;
        public PixelRect Screen;
        public PixelRect WorkArea;
        public uint Flags;
    }

    /// <summary>A rectangle in pixels, laid out as Win32 expects it.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct PixelRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
