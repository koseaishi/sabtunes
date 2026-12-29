using System.Windows;

namespace Sabtunes.Setup;

/// <summary>
/// Opens the one window of the setup.
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Explorer starts the uninstaller in its own folder, and Windows keeps the folder a program is started in.
        Environment.CurrentDirectory = Environment.SystemDirectory;
        var viewModel = new SetupViewModel(e.Args, SetupViewModel.HasPayload, InstallPlaces.For);
        new SetupWindow(viewModel).Show();
        if (e.Args.Contains(SetupViewModel.EveryoneArgument))
        {
            viewModel.Start();
        }
    }
}
