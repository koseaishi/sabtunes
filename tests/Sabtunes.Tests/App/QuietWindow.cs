using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Sabtunes.Tests.App;

/// <summary>
/// Minimizes windows and brings them back without making them the active one, which setting
/// <see cref="Window.WindowState"/> does. Whoever is at the computer can go on typing.
/// </summary>
internal static class QuietWindow
{
    private const int ShowWithoutActivating = 4;
    private const int MinimizeWithoutActivating = 7;
    private const int RestoreToMaximized = 2;

    public static void Minimize(Window window) => ShowWindow(HandleOf(window), MinimizeWithoutActivating);

    /// <summary>Brings a minimized window back as it was before.</summary>
    public static void Restore(Window window) => ShowWindow(HandleOf(window), ShowWithoutActivating);

    /// <summary>Maximizes a window, by way of minimizing it: Windows has no way to do it directly.</summary>
    public static void Maximize(Window window)
    {
        var placement = new Placement { Length = Marshal.SizeOf<Placement>() };
        Assert.True(GetWindowPlacement(HandleOf(window), ref placement));
        placement.ShowCommand = MinimizeWithoutActivating;
        placement.Flags = RestoreToMaximized;
        Assert.True(SetWindowPlacement(HandleOf(window), ref placement));
        Restore(window);
    }

    private static IntPtr HandleOf(Window window) => new WindowInteropHelper(window).Handle;

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr window, int command);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowPlacement(IntPtr window, ref Placement placement);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPlacement(IntPtr window, ref Placement placement);

    /// <summary>WINDOWPLACEMENT, with its points and rectangle as single numbers.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Placement
    {
        public int Length;
        public int Flags;
        public int ShowCommand;
        public int MinimizedX;
        public int MinimizedY;
        public int MaximizedX;
        public int MaximizedY;
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
