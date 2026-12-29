using System.ComponentModel;
using System.Windows;
using System.Windows.Input;

namespace Sabtunes.Setup;

/// <summary>
/// The window of the setup, drawn like those of the app.
/// </summary>
public partial class SetupWindow : Window
{
    private readonly SetupViewModel _viewModel;

    internal SetupWindow(SetupViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        viewModel.HideRequested += (_, _) => Hide();
        viewModel.ShowRequested += (_, _) => Show();
        viewModel.CloseRequested += (_, _) => Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        Application.Current.Shutdown(_viewModel.ExitCode);
    }

    // Halfway through, neither the old version nor the new one would work.
    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        e.Cancel = _viewModel.Step == SetupStep.Working;
    }

    private void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    // As in the app, the right button switches too.
    private void OnSwitchRightClicked(object sender, MouseButtonEventArgs e) => DesktopSwitch.IsChecked = DesktopSwitch.IsChecked != true;
}
