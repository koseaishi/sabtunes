using Microsoft.Win32;

namespace Sabtunes.Setup;

/// <summary>
/// Tells Windows that the app opens music files, so that the user can pick it for them. Nothing opens with it before that.
/// </summary>
public sealed class InstalledFileTypes
{
    private const string AppName = "Sabtunes";
    private const string FileTypeName = "Sabtunes.AudioFile";
    private const string OpenWithKeyName = "OpenWithProgids";

    private readonly RegistryHive _hive;
    private readonly string _classesPath;
    private readonly string _appPath;
    private readonly string _capabilitiesPath;
    private readonly string _registeredAppsPath;

    /// <summary>Initializes a new instance of the <see cref="InstalledFileTypes"/> class.</summary>
    /// <param name="places">Where the installation is.</param>
    public InstalledFileTypes(InstallPlaces places)
    {
        _hive = places.Hive;
        _classesPath = $@"{places.SoftwareKeyPath}\Classes";
        _appPath = $@"{places.SoftwareKeyPath}\{AppName}";
        _capabilitiesPath = $@"{_appPath}\Capabilities";
        _registeredAppsPath = $@"{places.SoftwareKeyPath}\RegisteredApplications";
    }

    /// <summary>Gets the kinds of files the app plays, without .mp4: most of those are videos.</summary>
    public static IReadOnlyList<string> Extensions { get; } =
    [
        ".mp3", ".flac", ".m4a", ".aac", ".ogg", ".oga", ".opus",
        ".wav", ".wma", ".ape", ".wv", ".aif", ".aiff", ".dsf",
    ];

    /// <summary>Adds the app to what Windows offers for music files.</summary>
    /// <param name="programPath">The app.</param>
    public void Register(string programPath)
    {
        using var hive = OpenHive();
        Write(hive, $@"{_classesPath}\{FileTypeName}", "", AppName);
        Write(hive, $@"{_classesPath}\{FileTypeName}\DefaultIcon", "", $"\"{programPath}\",0");
        Write(hive, $@"{_classesPath}\{FileTypeName}\shell\open\command", "", $"\"{programPath}\" \"%1\"");
        Write(hive, _capabilitiesPath, "ApplicationName", AppName);
        Write(hive, _capabilitiesPath, "ApplicationDescription", AppName);
        foreach (var extension in Extensions)
        {
            Write(hive, $@"{_classesPath}\{extension}\{OpenWithKeyName}", FileTypeName, "");
            Write(hive, $@"{_capabilitiesPath}\FileAssociations", extension, FileTypeName);
        }

        Write(hive, _registeredAppsPath, AppName, _capabilitiesPath);
    }

    /// <summary>Takes the app out again. What other apps wrote stays.</summary>
    public void Unregister()
    {
        using var hive = OpenHive();
        using (var registered = hive.OpenSubKey(_registeredAppsPath, writable: true))
        {
            registered?.DeleteValue(AppName, throwOnMissingValue: false);
        }

        foreach (var extension in Extensions)
        {
            using (var openWith = hive.OpenSubKey($@"{_classesPath}\{extension}\{OpenWithKeyName}", writable: true))
            {
                openWith?.DeleteValue(FileTypeName, throwOnMissingValue: false);
            }

            DeleteIfEmpty(hive, $@"{_classesPath}\{extension}\{OpenWithKeyName}");
            DeleteIfEmpty(hive, $@"{_classesPath}\{extension}");
        }

        hive.DeleteSubKeyTree($@"{_classesPath}\{FileTypeName}", throwOnMissingSubKey: false);
        hive.DeleteSubKeyTree(_capabilitiesPath, throwOnMissingSubKey: false);
        DeleteIfEmpty(hive, _appPath);
    }

    private static void Write(RegistryKey hive, string path, string name, string value)
    {
        using var key = hive.CreateSubKey(path);
        key.SetValue(name, value);
    }

    private static void DeleteIfEmpty(RegistryKey hive, string path)
    {
        bool isEmpty;
        using (var key = hive.OpenSubKey(path))
        {
            isEmpty = key is { ValueCount: 0, SubKeyCount: 0 };
        }

        if (isEmpty)
        {
            hive.DeleteSubKey(path, throwOnMissingSubKey: false);
        }
    }

    private RegistryKey OpenHive() => RegistryKey.OpenBaseKey(_hive, RegistryView.Registry64);
}
