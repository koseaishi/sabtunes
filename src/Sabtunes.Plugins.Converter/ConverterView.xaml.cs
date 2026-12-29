using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Sabtunes.Plugins.Converter;

/// <summary>
/// What the converter window shows.
/// </summary>
public partial class ConverterView : UserControl
{
    public ConverterView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    // On the window: while converting, the keyboard may be on none of the controls here. The window goes away with this view.
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        if (Window.GetWindow(this) is { } window)
        {
            window.PreviewKeyDown += OnWindowKeyDown;
        }
    }

    // Escape closes the window, which would end a long conversion by accident.
    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && DataContext is ConverterViewModel { IsRunning: true })
        {
            e.Handled = true;
        }
    }
}
