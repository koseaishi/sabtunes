using Microsoft.Win32;

namespace Sabtunes.Setup;

/// <summary>
/// Where an installation puts its files, shortcuts and entry in the list of installed apps.
/// </summary>
public sealed class InstallPlaces
{
    private const string AppName = "Sabtunes";
    private const string UsualSoftwareKeyPath = "Software";
    private const string UninstallKeyPath = @"Microsoft\Windows\CurrentVersion\Uninstall\Sabtunes";

    /// <summary>Initializes a new instance of the <see cref="InstallPlaces"/> class.</summary>
    /// <param name="programFolder">For the app's files; used by nothing else.</param>
    /// <param name="startMenuFolder">For the shortcut in the start menu.</param>
    /// <param name="desktopFolder">For the shortcut on the desktop.</param>
    /// <param name="hive">Where Windows keeps the list of installed apps and the file types.</param>
    /// <param name="softwareKeyPath">The part of the hive that holds both.</param>
    public InstallPlaces(string programFolder, string startMenuFolder, string desktopFolder, RegistryHive hive, string softwareKeyPath)
    {
        ProgramFolder = programFolder;
        StartMenuFolder = startMenuFolder;
        DesktopFolder = desktopFolder;
        Hive = hive;
        SoftwareKeyPath = softwareKeyPath;
    }

    public string ProgramFolder { get; }

    public string StartMenuFolder { get; }

    public string DesktopFolder { get; }

    public RegistryHive Hive { get; }

    public string SoftwareKeyPath { get; }

    /// <summary>Gets the app's entry in the list of installed apps.</summary>
    public string RegistryKeyPath => $@"{SoftwareKeyPath}\{UninstallKeyPath}";

    /// <summary>Gets the usual places.</summary>
    /// <param name="scope">Who the app is for.</param>
    /// <returns>The places.</returns>
    public static InstallPlaces For(InstallScope scope) => scope == InstallScope.Everyone
        ? new InstallPlaces(
            Path.Combine(FolderOf(Environment.SpecialFolder.ProgramFiles), AppName),
            FolderOf(Environment.SpecialFolder.CommonPrograms),
            FolderOf(Environment.SpecialFolder.CommonDesktopDirectory),
            RegistryHive.LocalMachine,
            UsualSoftwareKeyPath)
        : new InstallPlaces(
            Path.Combine(FolderOf(Environment.SpecialFolder.LocalApplicationData), "Programs", AppName),
            FolderOf(Environment.SpecialFolder.Programs),
            FolderOf(Environment.SpecialFolder.DesktopDirectory),
            RegistryHive.CurrentUser,
            UsualSoftwareKeyPath);

    private static string FolderOf(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder);
}
