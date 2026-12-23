using System.Runtime.InteropServices;

namespace Sabtunes.App.Interop;

/// <summary>
/// The few Win32 calls the custom window chrome needs.
/// </summary>
internal static class NativeMethods
{
    /// <summary>Width of the sizing border, in pixels.</summary>
    public const int SmCxSizeFrame = 32;

    /// <summary>Height of the sizing border, in pixels.</summary>
    public const int SmCySizeFrame = 33;

    /// <summary>Extra border padding added around captioned windows, in pixels.</summary>
    public const int SmCxPaddedBorder = 92;

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static extern int GetSystemMetrics(int index);
}
