using System.Diagnostics;
using System.IO.Compression;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32;
using Sabtunes.Infrastructure.Files;
using Sabtunes.Setup;

namespace Sabtunes.Tests.Setup;

/// <summary>
/// Installs made-up files into a temporary folder and a registry key of its own.
/// </summary>
public sealed class InstallationTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly string _softwareKey = $@"Software\Sabtunes.Tests-{Guid.NewGuid():N}";
    private readonly string _registryKey;
    private readonly Installation _installation;

    public InstallationTests()
    {
        var places = new InstallPlaces(
            ProgramFolder, PathOf("Иван 音楽", "start"), PathOf("desktop"), RegistryHive.CurrentUser, _softwareKey);
        _registryKey = places.RegistryKeyPath;
        _installation = new Installation(places);
        Directory.CreateDirectory(PathOf("desktop"));
    }

    private string ProgramFolder => PathOf("Иван 音楽", "Sabtunes");

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_softwareKey, throwOnMissingSubKey: false);
        _directory.Dispose();
    }

    [Fact]
    public void Install_PutsFilesShortcutAndEntryInPlace()
    {
        var progress = new RecordingProgress();

        Install(progress, "Sabtunes.exe", "plugins/cover-search/plugin.json");
        _installation.AddStartMenuShortcut();
        _installation.AddDesktopShortcut();

        Assert.True(_installation.Exists);
        Assert.Equal("Sabtunes.exe", File.ReadAllText(_installation.ProgramPath));
        Assert.True(File.Exists(Path.Join(ProgramFolder, "plugins", "cover-search", "plugin.json")));
        Assert.True(File.Exists(PathOf("Иван 音楽", "start", "Sabtunes.lnk")));
        Assert.True(File.Exists(PathOf("desktop", "Sabtunes.lnk")));
        Assert.False(Directory.Exists(ProgramFolder + ".new"));
        Assert.False(Directory.Exists(ProgramFolder + ".old"));
        Assert.Equal(1, progress.Last);
        using var key = Registry.CurrentUser.OpenSubKey(_registryKey);
        Assert.Equal("1.2.3", key?.GetValue("DisplayVersion"));
        Assert.Equal($"\"{Path.Join(ProgramFolder, Installation.UninstallerName)}\"", key?.GetValue("UninstallString"));
    }

    [Fact]
    public void Install_OverAnOlderVersion_TakesItsFilesAwayButNoOthers()
    {
        Install(new RecordingProgress(), "Sabtunes.exe", "old/gone.dll");
        File.WriteAllText(Path.Join(ProgramFolder, "mine.txt"), "mine");

        Install(new RecordingProgress(), "Sabtunes.exe", "new.dll");

        Assert.False(Directory.Exists(Path.Join(ProgramFolder, "old")));
        Assert.True(File.Exists(Path.Join(ProgramFolder, "new.dll")));
        Assert.True(File.Exists(Path.Join(ProgramFolder, "mine.txt")));
    }

    [Fact]
    public void Install_OffersTheAppForMusicFiles_UntilItIsUninstalled()
    {
        const string OtherType = "Other.Player";
        using (var openWith = Registry.CurrentUser.CreateSubKey($@"{_softwareKey}\Classes\.mp3\OpenWithProgids"))
        {
            openWith.SetValue(OtherType, "");
        }

        Install(new RecordingProgress(), "Sabtunes.exe");
        _installation.AddFileTypes();
        Assert.Equal($"\"{_installation.ProgramPath}\" \"%1\"", ReadValue(@"Classes\Sabtunes.AudioFile\shell\open\command", ""));
        Assert.Equal($@"{_softwareKey}\Sabtunes\Capabilities", ReadValue("RegisteredApplications", "Sabtunes"));
        Assert.All(InstalledFileTypes.Extensions, extension =>
        {
            Assert.Equal("Sabtunes.AudioFile", ReadValue(@"Sabtunes\Capabilities\FileAssociations", extension));
            Assert.Equal("", ReadValue($@"Classes\{extension}\OpenWithProgids", "Sabtunes.AudioFile"));
        });

        _installation.Uninstall();
        using var classes = Registry.CurrentUser.OpenSubKey($@"{_softwareKey}\Classes");
        Assert.Equal([".mp3"], classes?.GetSubKeyNames() ?? []);
        Assert.Null(ReadValue(@"Classes\.mp3\OpenWithProgids", "Sabtunes.AudioFile"));
        Assert.Equal("", ReadValue(@"Classes\.mp3\OpenWithProgids", OtherType));
        Assert.Null(ReadValue("RegisteredApplications", "Sabtunes"));
        Assert.Null(Registry.CurrentUser.OpenSubKey($@"{_softwareKey}\Sabtunes"));
    }

    // The setup cannot use the app's list, so it repeats it.
    [Fact]
    public void FileTypes_AreThoseOfTheLibrary_WithoutVideos() => Assert.Equal(
        AudioFileSource.AudioExtensions.Except([".mp4"]).Order(), InstalledFileTypes.Extensions.Order());

    [Fact]
    public void Install_IdStaysWithAnUpdate_AndIsNewAfterUninstalling()
    {
        Install(new RecordingProgress(), "Sabtunes.exe");
        var first = ReadId();
        Install(new RecordingProgress(), "Sabtunes.exe", "new.dll");
        Assert.Equal(first, ReadId());

        _installation.Uninstall();
        Assert.False(Directory.Exists(ProgramFolder));
        Install(new RecordingProgress(), "Sabtunes.exe");

        Assert.NotEmpty(first);
        Assert.NotEqual(first, ReadId());
    }

    [Fact]
    public void Install_OverAVersionWithoutAnId_WritesNone()
    {
        Install(new RecordingProgress(), "Sabtunes.exe");
        File.Delete(Path.Join(ProgramFolder, Installation.IdFileName));

        Install(new RecordingProgress(), "Sabtunes.exe");

        Assert.False(File.Exists(Path.Join(ProgramFolder, Installation.IdFileName)));
    }

    [Fact]
    public void Install_DamagedPayload_LeavesTheOldVersionAlone()
    {
        Install(new RecordingProgress(), "Sabtunes.exe");
        using var damaged = new MemoryStream([1, 2, 3]);

        Assert.Throws<InvalidDataException>(() => _installation.Install(damaged, "2.0.0", new RecordingProgress()));

        Assert.True(File.Exists(_installation.ProgramPath));
        Assert.True(_installation.Exists);
    }

    [Fact]
    public void Install_FileThatPointsElsewhere_IsRefused()
    {
        Assert.Throws<InvalidDataException>(() => Install(new RecordingProgress(), "../outside.txt"));

        Assert.False(File.Exists(PathOf("Иван 音楽", "outside.txt")));
        Assert.False(_installation.Exists);
    }

    [Fact]
    public void Uninstall_RemovesEverything()
    {
        Install(new RecordingProgress(), "Sabtunes.exe", "a/b/c.dll");
        _installation.AddStartMenuShortcut();
        _installation.AddDesktopShortcut();

        _installation.Uninstall();

        Assert.False(Directory.Exists(ProgramFolder));
        Assert.Empty(Directory.GetFiles(PathOf("Иван 音楽", "start")));
        Assert.Empty(Directory.GetFiles(PathOf("desktop")));
        Assert.Null(Registry.CurrentUser.OpenSubKey(_registryKey));
    }

    [Fact]
    public void Uninstall_KeepsFilesThatAreNotOurs()
    {
        Install(new RecordingProgress(), "Sabtunes.exe");
        File.WriteAllText(Path.Join(ProgramFolder, "mine.txt"), "mine");
        File.AppendAllText(Path.Join(ProgramFolder, "installed-files.txt"), @"..\outside.txt");
        File.WriteAllText(PathOf("Иван 音楽", "outside.txt"), "outside");

        _installation.Uninstall();

        Assert.Equal([Path.Join(ProgramFolder, "mine.txt")], Directory.GetFiles(ProgramFolder));
        Assert.True(File.Exists(PathOf("Иван 音楽", "outside.txt")));
    }

    [Fact]
    public void Install_OldFileInUse_LeavesTheOldVersionWhole()
    {
        Install(new RecordingProgress(), "Sabtunes.exe", "a.dll", "z.dll");
        using (File.OpenRead(Path.Join(ProgramFolder, "z.dll")))
        {
            Assert.Throws<IOException>(() => Install(new RecordingProgress(), "Sabtunes.exe", "new.dll"));
        }

        Assert.All(["Sabtunes.exe", "a.dll", "z.dll"], file => Assert.True(File.Exists(Path.Join(ProgramFolder, file))));
        Assert.False(File.Exists(Path.Join(ProgramFolder, "new.dll")));
        Assert.True(_installation.Exists);
    }

    [Fact]
    public void Install_EntryNotAllowed_LeavesTheOldVersionWhole()
    {
        Install(new RecordingProgress(), "Sabtunes.exe", "a.dll");
        using (var key = Registry.CurrentUser.OpenSubKey(_registryKey, writable: true)!)
        {
            var rights = key.GetAccessControl();
            rights.AddAccessRule(new RegistryAccessRule(WindowsIdentity.GetCurrent().User!, RegistryRights.SetValue, AccessControlType.Deny));
            key.SetAccessControl(rights);
        }

        Assert.ThrowsAny<Exception>(() => Install(new RecordingProgress(), "Sabtunes.exe", "new.dll"));

        Assert.True(File.Exists(Path.Join(ProgramFolder, "a.dll")));
        Assert.False(File.Exists(Path.Join(ProgramFolder, "new.dll")));
        Assert.True(_installation.Exists);
    }

    [Fact]
    public void Undo_OneFileInUse_StillMovesTheOthersBack()
    {
        string[] files = [PathOf("desktop", "1"), PathOf("desktop", "2"), PathOf("desktop", "3")];
        var moves = new FileMoves();
        foreach (var file in files)
        {
            File.WriteAllText(file, file);
            moves.Move(file, file + ".moved");
        }

        using (File.OpenRead(files[1] + ".moved"))
        {
            Assert.False(moves.TryUndo());
        }

        Assert.Equal([true, false, true], files.Select(File.Exists));
        Assert.True(File.Exists(files[1] + ".moved"));
    }

    [Fact]
    public void Uninstall_ShortcutCannotBeDeleted_RemovesTheRest()
    {
        Install(new RecordingProgress(), "Sabtunes.exe");
        _installation.AddStartMenuShortcut();
        _installation.AddDesktopShortcut();
        _installation.AddFileTypes();
        var stuck = PathOf("Иван 音楽", "start", "Sabtunes.lnk");
        File.SetAttributes(stuck, FileAttributes.ReadOnly);

        var isAllGone = _installation.Uninstall();
        File.SetAttributes(stuck, FileAttributes.Normal);

        Assert.False(isAllGone);
        Assert.False(Directory.Exists(ProgramFolder));
        Assert.Empty(Directory.GetFiles(PathOf("desktop")));
        Assert.Null(Registry.CurrentUser.OpenSubKey(_registryKey));
        Assert.Null(ReadValue("RegisteredApplications", "Sabtunes"));
    }

    [Fact]
    public void Uninstall_FileInUse_CanBeTriedAgain()
    {
        Install(new RecordingProgress(), "Sabtunes.exe", Installation.UninstallerName, "z.dll");
        using (File.OpenRead(Path.Join(ProgramFolder, "z.dll")))
        {
            Assert.Throws<IOException>(() => _installation.Uninstall());
        }

        Assert.True(File.Exists(Path.Join(ProgramFolder, Installation.UninstallerName)));

        _installation.Uninstall();

        Assert.False(Directory.Exists(ProgramFolder));
    }

    [Fact]
    public void Uninstall_WhileTheUninstallerRunsInItsFolder_StillFinishes()
    {
        Install(new RecordingProgress(), "Sabtunes.exe", Installation.UninstallerName);
        var uninstaller = Path.Join(ProgramFolder, Installation.UninstallerName);
        var leftBefore = FindMovedUninstallers();
        File.Copy(Path.Join(Environment.SystemDirectory, "cmd.exe"), uninstaller, overwrite: true);
        using var running = Process.Start(new ProcessStartInfo(uninstaller, "/c pause")
        {
            WorkingDirectory = ProgramFolder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true,
        })!;

        _installation.Uninstall();

        var isRunning = !running.HasExited;
        running.StandardInput.WriteLine();
        running.WaitForExit();
        foreach (var moved in FindMovedUninstallers().Except(leftBefore))
        {
            File.Delete(moved);
        }

        Assert.True(isRunning);
        Assert.False(File.Exists(uninstaller));
        Assert.Null(Registry.CurrentUser.OpenSubKey(_registryKey));
    }

    [Fact]
    public void Uninstall_KeepsAShortcutToAnotherCopy()
    {
        Install(new RecordingProgress(), "Sabtunes.exe");
        var shortcut = PathOf("desktop", "Sabtunes.lnk");
        Shortcut.Write(shortcut, Path.Join(Environment.SystemDirectory, "cmd.exe"));

        _installation.Uninstall();

        Assert.True(File.Exists(shortcut));
    }

    private object? ReadValue(string path, string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey($@"{_softwareKey}\{path}");
        return key?.GetValue(name);
    }

    private string ReadId() => File.ReadAllText(Path.Join(ProgramFolder, Installation.IdFileName));

    private static string[] FindMovedUninstallers() => Directory.GetFiles(Path.GetTempPath(), "sabtunes-*.tmp");

    private void Install(IProgress<double> progress, params string[] files)
    {
        using var payload = new MemoryStream();
        using (var archive = new ZipArchive(payload, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var file in files)
            {
                using var writer = new StreamWriter(archive.CreateEntry(file).Open());
                writer.Write(file);
            }
        }

        payload.Position = 0;
        _installation.Install(payload, "1.2.3", progress);
    }

    private string PathOf(params string[] names) => Path.Join([_directory.Path, .. names]);

    private sealed class RecordingProgress : IProgress<double>
    {
        public double Last { get; private set; }

        public void Report(double value) => Last = value;
    }
}
