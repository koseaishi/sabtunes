using System.Windows;
using Sabtunes.App.ViewModels;

namespace Sabtunes.App.Views.Settings;

/// <summary>
/// Asks before a scan whether to listen to the songs as well.
/// </summary>
public partial class ScanQuestionWindow : ChromeWindow
{
    public ScanQuestionWindow(ListeningViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += (_, _) => ListenButton.Focus();
    }

    // A button's command runs after its click.
    private void OnAnswered(object sender, RoutedEventArgs e) => Close();
}
