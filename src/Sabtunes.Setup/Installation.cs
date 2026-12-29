using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using Microsoft.Win32;

namespace Sabtunes.Setup;

/// <summary>
/// Puts the app on the computer and takes it away again. It only ever deletes files it wrote itself, which it keeps a
/// list of. The user's library, playlists and settings are elsewhere and stay.
/// </summary>
public sealed class Installation
{
    /// <summary>The program that removes the app, part of the payload.</summary>
    public const string UninstallerName = "Uninstall Sabtunes.exe";

    /// <summary>Holds an id that is new with each installation and stays with updates. The app looks for it, to greet the user anew.</summary>
    public const string IdFileName = "installation-id.txt";

    private const string AppName = "Sabtunes";
    private const string FileListName = "installed-files.txt";
    private const int CopyBufferSize = 1 << 16;
    private const int BytesPerKilobyte = 1024;

    private readonly InstallPlaces _places;

    /// <summary>Initializes a new instance of the <see cref="Installation"/> class.</summary>
    /// <param name="places">Where it is or will be.</param>
    public Installation(InstallPlaces places)
    {
        _places = places;
    }

    public string ProgramPath => Path.Combine(_places.ProgramFolder, AppName + ".exe");

    public bool Exists => File.Exists(FileListPath);

    // Beside the program folder, so that files only have to be moved.
    private string NewFolder => _places.ProgramFolder + ".new";

    private string OldFolder => _places.ProgramFolder + ".old";

    private string FileListPath => Path.Combine(_places.ProgramFolder, FileListName);

    private string IdPath => Path.Combine(_places.ProgramFolder, IdFileName);

    private string StartMenuShortcut => Path.Combine(_places.StartMenuFolder, AppName + ".lnk");

    private string DesktopShortcut => Path.Combine(_places.DesktopFolder, AppName + ".lnk");

    /// <summary>Installs the app, or replaces the version that is there. When it fails, that version is as before.</summary>
    /// <param name="payload">A zip archive of the app's files.</param>
    /// <param name="version">The version, for the list of installed apps.</param>
    /// <param name="progress">Told how much is done, from 0 to 1.</param>
    public void Install(Stream payload, string version, IProgress<double> progress)
    {
        TryDeleteFolder(NewFolder);
        try
        {
            var size = Unpack(payload, NewFolder, progress);
            WriteId();
            var files = Directory.GetFiles(NewFolder, "*", SearchOption.AllDirectories)
                .Select(path => path.Substring(NewFolder.Length + 1))
                .ToList();
            var oldFiles = ReadFileList();
            File.WriteAllLines(Path.Combine(NewFolder, FileListName), files, Encoding.UTF8);
            files.Add(FileListName);
            Replace(oldFiles, files, () => Register(version, size));
            RemoveEmptyFolders(oldFiles);
        }
        finally
        {
            TryDeleteFolder(NewFolder);
        }
    }

    /// <summary>Has Windows offer the app for music files.</summary>
    public void AddFileTypes() => new InstalledFileTypes(_places).Register(ProgramPath);

    public void AddStartMenuShortcut()
    {
        Directory.CreateDirectory(_places.StartMenuFolder);
        Shortcut.Write(StartMenuShortcut, ProgramPath);
    }

    public void AddDesktopShortcut() => Shortcut.Write(DesktopShortcut, ProgramPath);

    /// <summary>
    /// Removes the app. When its files cannot be removed, it fails and everything is as before. It may be called by the
    /// uninstaller in the program folder: Windows does not delete a running program, but lets it be moved.
    /// </summary>
    /// <returns><see langword="false"/> when the app is gone but a shortcut or an entry in Windows is still there.</returns>
    public bool Uninstall()
    {
        var files = ReadFileList();
        Replace(files, [], () => { });
        RemoveEmptyFolders(files);

        // The app is gone by now, so each of these is done whether or not the others work.
        bool[] results =
        [
            TryRemove(() => DeleteShortcut(StartMenuShortcut)),
            TryRemove(() => DeleteShortcut(DesktopShortcut)),
            TryRemove(new InstalledFileTypes(_places).Unregister),
            TryRemove(DeleteEntry),
        ];
        MoveUninstallerToTemp();
        TryDeleteFolder(OldFolder);
        return results.All(isRemoved => isRemoved);
    }

    /// <summary>Tells whether a file belongs to this installation.</summary>
    /// <param name="path">The file.</param>
    /// <returns><see langword="true"/> when it is inside the program folder.</returns>
    public bool IsInProgramFolder(string path) =>
        Path.GetFullPath(path).StartsWith(_places.ProgramFolder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private static long Unpack(Stream payload, string folder, IProgress<double> progress)
    {
        using var archive = new ZipArchive(payload, ZipArchiveMode.Read, leaveOpen: true);
        var total = archive.Entries.Sum(entry => entry.Length);
        var done = 0L;
        var buffer = new byte[CopyBufferSize];
        Directory.CreateDirectory(folder);
        foreach (var entry in archive.Entries.Where(entry => entry.Name.Length > 0))
        {
            var path = Path.GetFullPath(Path.Combine(folder, entry.FullName));
            if (!path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"The setup file is damaged: {entry.FullName}");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var source = entry.Open();
            using var target = File.Create(path);
            int read;
            while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
            {
                target.Write(buffer, 0, read);
                done += read;
                progress.Report((double)done / total);
            }
        }

        return total;
    }

    private static bool TryRemove(Action remove)
    {
        try
        {
            remove();
            return true;
        }
        catch (Exception ex) when (ex is COMException or IOException or UnauthorizedAccessException or SecurityException)
        {
            return false;
        }
    }

    // Leftovers of this are in nobody's way, and the next installation tries again.
    private static void TryDeleteFolder(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Something in it is in use.
        }
    }

    // A version from before there were ids gets none, as its user has been greeted.
    private void WriteId()
    {
        var path = Path.Combine(NewFolder, IdFileName);
        if (!Exists)
        {
            File.WriteAllText(path, Guid.NewGuid().ToString("N"));
        }
        else if (File.Exists(IdPath))
        {
            File.Copy(IdPath, path, overwrite: true);
        }
    }

    // The paths come from a file, so nothing outside the program folder is believed.
    private List<string> ReadFileList() => !Exists
        ? []
        : File.ReadAllLines(FileListPath, Encoding.UTF8)
            .Append(FileListName)
            .Where(file => IsInProgramFolder(Path.Combine(_places.ProgramFolder, file)))
            .ToList();

    private void DeleteShortcut(string path)
    {
        if (Shortcut.PointsTo(path, ProgramPath))
        {
            File.Delete(path);
        }
    }

    private void DeleteEntry()
    {
        using var hive = OpenHive();
        hive.DeleteSubKeyTree(_places.RegistryKeyPath, throwOnMissingSubKey: false);
    }

    // Sets the old files aside, puts the new ones in their place and finishes, or leaves everything as it was.
    private void Replace(List<string> oldFiles, List<string> newFiles, Action finish)
    {
        TryDeleteFolder(OldFolder);
        var moves = new FileMoves();
        try
        {
            foreach (var file in oldFiles.Union(newFiles, StringComparer.OrdinalIgnoreCase))
            {
                var path = Path.Combine(_places.ProgramFolder, file);
                if (File.Exists(path))
                {
                    moves.Move(path, Path.Combine(OldFolder, file));
                }
            }

            foreach (var file in newFiles)
            {
                moves.Move(Path.Combine(NewFolder, file), Path.Combine(_places.ProgramFolder, file));
            }

            finish();
        }
        catch
        {
            // Otherwise the old folder holds the only copy of something.
            if (moves.TryUndo())
            {
                TryDeleteFolder(OldFolder);
            }

            throw;
        }

        TryDeleteFolder(OldFolder);
    }

    // Whatever else someone put into a folder is not ours, so only empty ones go.
    private void RemoveEmptyFolders(IEnumerable<string> files)
    {
        var folders = files
            .SelectMany(file => FoldersUpToProgram(Path.GetFullPath(Path.Combine(_places.ProgramFolder, file))))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(folder => folder.Length);
        foreach (var folder in folders)
        {
            try
            {
                if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
                {
                    Directory.Delete(folder);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Open in a terminal, for example. An empty folder is no reason to fail.
            }
        }
    }

    private IEnumerable<string> FoldersUpToProgram(string path)
    {
        for (var folder = Path.GetDirectoryName(path)!; IsInProgramFolder(folder); folder = Path.GetDirectoryName(folder)!)
        {
            yield return folder;
        }

        yield return _places.ProgramFolder;
    }

    // When it is still there, it is the running program. Moving only works within a drive; otherwise it stays beside the program folder.
    private void MoveUninstallerToTemp()
    {
        var uninstaller = Path.Combine(OldFolder, UninstallerName);
        try
        {
            if (File.Exists(uninstaller))
            {
                File.Move(uninstaller, Path.Combine(Path.GetTempPath(), $"sabtunes-{Guid.NewGuid():N}.tmp"));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // It is small, and the app is gone.
        }
    }

    private RegistryKey OpenHive() => RegistryKey.OpenBaseKey(_places.Hive, RegistryView.Registry64);

    private void Register(string version, long size)
    {
        using var hive = OpenHive();
        using var key = hive.CreateSubKey(_places.RegistryKeyPath);
        key.SetValue("DisplayName", AppName);
        key.SetValue("DisplayVersion", version);
        key.SetValue("DisplayIcon", ProgramPath);
        key.SetValue("Publisher", "koseaishi");
        key.SetValue("InstallLocation", _places.ProgramFolder);
        key.SetValue("UninstallString", $"\"{Path.Combine(_places.ProgramFolder, UninstallerName)}\"");
        key.SetValue("EstimatedSize", (int)(size / BytesPerKilobyte), RegistryValueKind.DWord);
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }
}
