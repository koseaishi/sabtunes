using System.Runtime.InteropServices;

namespace Sabtunes.Setup;

/// <summary>
/// Has Windows look at the file types again, which it otherwise does at the next sign-in.
/// </summary>
internal static class FileTypeNotice
{
    // SHCNE_ASSOCCHANGED, which comes without any details (SHCNF_IDLIST).
    private const int TypesChanged = 0x08000000;
    private const uint NoDetails = 0;

    public static void Send() => SHChangeNotify(TypesChanged, NoDetails, IntPtr.Zero, IntPtr.Zero);

    [DllImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern void SHChangeNotify(int what, uint flags, IntPtr first, IntPtr second);
}
