using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
using System.Windows.Input;

namespace Sabtunes.Setup;

/// <summary>
/// The one window of the setup. With a payload built in it installs, updates or removes the app, otherwise it only removes it.
/// </summary>
internal sealed class SetupViewModel : INotifyPropertyChanged
{
    /// <summary>Goes on at once for everyone, after the program started itself again with administrator rights.</summary>
    public const string EveryoneArgument = "--everyone";

    /// <summary>Like <see cref="EveryoneArgument"/>, without a shortcut on the desktop.</summary>
    public const string NoDesktopArgument = "--no-desktop-shortcut";

    /// <summary>Removes the app, even with a payload built in.</summary>
    public const string UninstallArgument = "--uninstall";

    // Exit code of the elevated setup when the user wants the app opened. The setup that waits for it does that, as an
    // administrator may be another user with a library of their own.
    private const int OpenRequested = 2;

    private const string PayloadName = "payload.zip";

    private static readonly Assembly Program = Assembly.GetExecutingAssembly();

    private readonly Func<InstallScope, InstallPlaces> _findPlaces;
    private readonly bool _canInstall;
    private readonly bool _isRestarted;

    private InstallScope _scope;

    /// <summary>Initializes a new instance of the <see cref="SetupViewModel"/> class.</summary>
    /// <param name="arguments">The command line.</param>
    /// <param name="canInstall">Whether there is a payload.</param>
    /// <param name="findPlaces">Tells where the app goes.</param>
    public SetupViewModel(IReadOnlyCollection<string> arguments, bool canInstall, Func<InstallScope, InstallPlaces> findPlaces)
    {
        _canInstall = canInstall;
        _findPlaces = findPlaces;
        FolderForMe = findPlaces(InstallScope.CurrentUser).ProgramFolder;
        FolderForEveryone = findPlaces(InstallScope.Everyone).ProgramFolder;
        IsInstalling = canInstall && !arguments.Contains(UninstallArgument);
        HasDesktopShortcut = !arguments.Contains(NoDesktopArgument);
        _isRestarted = arguments.Contains(EveryoneArgument);
        _scope = _isRestarted || IsOnlyInstalledForEveryone() ? InstallScope.Everyone : InstallScope.CurrentUser;
        StartCommand = new SetupCommand(Start);
        SwitchCommand = new SetupCommand(SwitchBetweenInstallingAndUninstalling);
        OpenCommand = new SetupCommand(Open);
        CloseCommand = new SetupCommand(() => CloseRequested?.Invoke(this, EventArgs.Empty));
        if (!IsInstalling && !Target.Exists)
        {
            Step = SetupStep.Done;
            Heading = Phrase.Of("Sabtunes is not installed");
        }
        else
        {
            DescribeChoice();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public event EventHandler? CloseRequested;

    /// <summary>Raised when the setup goes on in the window of another process.</summary>
    public event EventHandler? HideRequested;

    /// <summary>Raised when the window has something to say after all.</summary>
    public event EventHandler? ShowRequested;

    /// <summary>Gets a value indicating whether the app is built into this program.</summary>
    public static bool HasPayload => Program.GetManifestResourceNames().Contains(PayloadName);

    public bool IsInstalling { get; private set; }

    public bool IsUninstalling => !IsInstalling;

    public SetupStep Step { get; private set; }

    public string Heading { get; private set; } = "";

    public string Version { get; } = Program.GetName().Version.ToString(fieldCount: 3);

    public bool IsForMe
    {
        get => _scope == InstallScope.CurrentUser;
        set
        {
            _scope = value ? InstallScope.CurrentUser : InstallScope.Everyone;
            DescribeChoice();
            Refresh();
        }
    }

    public bool IsForEveryone
    {
        get => !IsForMe;
        set => IsForMe = !value;
    }

    /// <summary>Gets a value indicating whether the user can still decide. With administrator rights, "me" may be somebody else.</summary>
    public bool CanChooseScope => !_isRestarted;

    public bool HasDesktopShortcut { get; set; }

    public string FolderForMe { get; }

    public string FolderForEveryone { get; }

    /// <summary>Gets how much is done, from 0 to 1.</summary>
    public double Progress { get; private set; }

    /// <summary>Gets what went wrong; empty while all is well.</summary>
    public string Notice { get; private set; } = "";

    public bool CanOpen => IsInstalling && Step == SetupStep.Done;

    public string StartText =>
        !IsInstalling ? Phrase.Of("Uninstall")
        : Target.Exists ? Phrase.Of("Update or repair")
        : Phrase.Of("Install");

    /// <summary>Gets a value indicating whether <see cref="SwitchCommand"/> has something to offer.</summary>
    public bool CanSwitch => _canInstall && Step == SetupStep.Choosing && Target.Exists;

    public string SwitchText => IsInstalling ? Phrase.Of("Uninstall…") : Phrase.Of("Back");

    public ICommand StartCommand { get; }

    /// <summary>Gets the command that goes to the page for uninstalling and back. Nothing is removed yet.</summary>
    public ICommand SwitchCommand { get; }

    public ICommand OpenCommand { get; }

    public ICommand CloseCommand { get; }

    /// <summary>Gets what the program tells whoever started it.</summary>
    public int ExitCode { get; private set; }

    private Installation Target => new(_findPlaces(_scope));

    /// <summary>Does what the button says. async void: called by a command; whatever goes wrong is shown.</summary>
    public async void Start()
    {
        if (Step != SetupStep.Choosing)
        {
            return;
        }

        try
        {
            Notice = "";
            if (_scope == InstallScope.Everyone && !Elevation.IsElevated)
            {
                await RestartElevatedAsync();
                return;
            }

            await RunAsync();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            Fail(ex.Message);
        }
        catch (Exception ex)
        {
            // Nothing else would tell the user, and there is no log to look into.
            Fail(ex.ToString());
        }
    }

    private void SwitchBetweenInstallingAndUninstalling()
    {
        IsInstalling = !IsInstalling;
        DescribeChoice();
        Refresh();
    }

    private void DescribeChoice()
    {
        Heading = !IsInstalling ? Phrase.Of("Uninstall Sabtunes")
            : Target.Exists ? Phrase.Of("Sabtunes is already installed")
            : Phrase.Of("Install Sabtunes");
        var other = new Installation(_findPlaces(IsForMe ? InstallScope.Everyone : InstallScope.CurrentUser));
        Notice = IsInstalling && !Target.Exists && other.Exists
            ? Phrase.Of("Sabtunes is already installed the other way. This adds a second copy.")
            : "";
    }

    // The uninstaller belongs to the installation it lies in, and the setup updates the one that is there.
    private bool IsOnlyInstalledForEveryone()
    {
        var everyone = new Installation(_findPlaces(InstallScope.Everyone));
        return _canInstall
            ? everyone.Exists && !new Installation(_findPlaces(InstallScope.CurrentUser)).Exists
            : everyone.IsInProgramFolder(Program.Location);
    }

    private async Task RestartElevatedAsync()
    {
        List<string> arguments = [EveryoneArgument];
        if (!HasDesktopShortcut)
        {
            arguments.Add(NoDesktopArgument);
        }

        if (!IsInstalling)
        {
            arguments.Add(UninstallArgument);
        }

        if (_isRestarted || !Elevation.TryRestart(string.Join(" ", arguments), out var process))
        {
            Fail(IsInstalling
                ? Phrase.Of("Windows needs your permission for that. Installing only for you works without.")
                : Phrase.Of("Windows needs your permission for that."));
            return;
        }

        if (process is not null)
        {
            HideRequested?.Invoke(this, EventArgs.Empty);
            using (process)
            {
                await Task.Run(process.WaitForExit);
                if (process.ExitCode == OpenRequested)
                {
                    using var app = Process.Start(Target.ProgramPath);
                }
            }
        }

        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private async Task RunAsync()
    {
        var target = Target;
        Step = SetupStep.Working;
        Heading = IsInstalling ? Phrase.Of("Installing…") : Phrase.Of("Uninstalling…");
        Refresh();
        if (!await RunningApp.TryCloseAsync(target))
        {
            Fail(Phrase.Of("Sabtunes is still open. Close it and try again."));
            return;
        }

        if (IsInstalling)
        {
            // Created here, so that it reports to the UI thread.
            var progress = new Progress<double>(ShowProgress);
            Notice = await Task.Run(() => Install(target, progress));
        }
        else
        {
            var isAllGone = await Task.Run(target.Uninstall);
            Notice = isAllGone ? "" : Phrase.Of("A shortcut or an entry in Windows could not be removed.");
        }

        FileTypeNotice.Send();
        Step = SetupStep.Done;
        Heading = IsInstalling ? Phrase.Of("Sabtunes is installed") : Phrase.Of("Sabtunes is uninstalled");
        Refresh();
    }

    // Returns what Windows did not allow. The app is installed all the same.
    private string Install(Installation target, IProgress<double> progress)
    {
        using (var payload = Program.GetManifestResourceStream(PayloadName))
        {
            target.Install(payload, Version, progress);
        }

        var notices = new List<string>();
        try
        {
            target.AddStartMenuShortcut();
            if (HasDesktopShortcut)
            {
                target.AddDesktopShortcut();
            }
        }
        catch (Exception ex) when (ex is COMException or IOException or UnauthorizedAccessException)
        {
            notices.Add(Phrase.Of("Windows did not allow a shortcut."));
        }

        try
        {
            target.AddFileTypes();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            notices.Add(Phrase.Of("Windows did not allow Sabtunes to be offered for music files."));
        }

        return string.Join(Environment.NewLine, notices);
    }

    // Through Explorer when the setup was started as administrator, so that the app does not inherit that.
    private void Open()
    {
        if (_isRestarted)
        {
            ExitCode = OpenRequested;
        }
        else
        {
            using var process = Process.Start("explorer.exe", $"\"{Target.ProgramPath}\"");
        }

        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private void ShowProgress(double progress)
    {
        Progress = progress;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Progress)));
    }

    private void Fail(string reason)
    {
        Step = SetupStep.Choosing;
        DescribeChoice();
        Notice = reason;
        Refresh();
        ShowRequested?.Invoke(this, EventArgs.Empty);
    }

    private void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}
