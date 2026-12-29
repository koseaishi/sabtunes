using System.Windows;
using System.Windows.Controls;

namespace Sabtunes.App.Views.Settings;

/// <summary>
/// What the user is asked at the first start. Its texts are in the language of the moment it was made.
/// </summary>
public partial class SetupPage : UserControl
{
    public SetupPage()
    {
        InitializeComponent();
    }

    private void OnStart(object sender, RoutedEventArgs e) => Window.GetWindow(this)?.Close();
}
