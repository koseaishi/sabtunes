using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace Sabtunes.Setup;

/// <summary>
/// Reads and writes shortcuts through the Windows shell, which takes every name, unlike the script host.
/// </summary>
internal static class Shortcut
{
    private const int LongestPath = 1024;

    // SLGP_RAWPATH: as it was written, without looking for the target.
    private const int RawPath = 4;

    [ComImport]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLink
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int length, IntPtr findData, int flags);

        void GetIdList(out IntPtr idList);

        void SetIdList(IntPtr idList);

        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int length);

        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);

        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder folder, int length);

        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string folder);

        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments, int length);

        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);

        void GetHotkey(out short hotkey);

        void SetHotkey(short hotkey);

        void GetShowCommand(out int command);

        void SetShowCommand(int command);

        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int length, out int index);

        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);

        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, int reserved);

        void Resolve(IntPtr window, int flags);

        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }

    /// <summary>Writes a shortcut, over the one that is there.</summary>
    /// <param name="path">The shortcut's file.</param>
    /// <param name="target">The program it starts.</param>
    public static void Write(string path, string target) => Use(link =>
    {
        link.SetPath(target);
        link.SetWorkingDirectory(Path.GetDirectoryName(target)!);
        ((IPersistFile)link).Save(path, fRemember: true);
        return true;
    });

    /// <summary>Tells whether a shortcut starts a program.</summary>
    /// <param name="path">The shortcut's file.</param>
    /// <param name="target">The program.</param>
    /// <returns><see langword="false"/> also when there is no such shortcut.</returns>
    public static bool PointsTo(string path, string target) => File.Exists(path) && Use(link =>
    {
        ((IPersistFile)link).Load(path, dwMode: 0);
        var found = new StringBuilder(LongestPath);
        link.GetPath(found, found.Capacity, IntPtr.Zero, RawPath);
        return string.Equals(found.ToString(), target, StringComparison.OrdinalIgnoreCase);
    });

    private static bool Use(Func<IShellLink, bool> use)
    {
        var link = (IShellLink)new ShellLink();
        try
        {
            return use(link);
        }
        finally
        {
            Marshal.FinalReleaseComObject(link);
        }
    }

    [ComImport]
    [Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink
    {
    }
}
