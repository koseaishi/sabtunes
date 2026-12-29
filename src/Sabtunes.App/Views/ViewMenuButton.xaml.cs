using System.Windows;
using System.Windows.Controls;

namespace Sabtunes.App.Views;

/// <summary>
/// The button that opens the menu with a page's order, formats and headers.
/// </summary>
public partial class ViewMenuButton : UserControl
{
    public ViewMenuButton()
    {
        InitializeComponent();
    }

    // A right click opens it too, once the button is up again: the menu would take that for a click beside it.
    private void OnOpen(object sender, RoutedEventArgs e) => Menu.IsOpen = true;

    // The page was left, for example with a key.
    private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (!IsVisible)
        {
            Menu.IsOpen = false;
        }
    }
}
