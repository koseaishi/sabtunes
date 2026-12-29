using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Security.Principal;

namespace Sabtunes.Setup;

/// <summary>
/// Administrator rights, which an installation for everyone needs.
/// </summary>
internal static class Elevation
{
    // ERROR_CANCELLED: the user said no when Windows asked.
    private const int Cancelled = 1223;

    public static bool IsElevated
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }

    /// <summary>Starts this program again with administrator rights. Windows asks the user first.</summary>
    /// <param name="arguments">What it should do.</param>
    /// <param name="process">The new process, which the caller disposes.</param>
    /// <returns><see langword="false"/> when the user said no.</returns>
    public static bool TryRestart(string arguments, out Process? process)
    {
        process = null;
        try
        {
            process = Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, arguments)
            {
                UseShellExecute = true,
                Verb = "runas",
            });
            return true;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == Cancelled)
        {
            return false;
        }
    }
}
