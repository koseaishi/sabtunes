using System.Windows;
using System.Windows.Input;

namespace Sabtunes.App.Views;

/// <summary>
/// Runs a command on every right click on an element. A mouse binding would miss all but the first of several quick
/// clicks, since it takes the others for double clicks.
/// </summary>
public static class RightClick
{
    /// <summary>Identifies the Command attached property.</summary>
    public static readonly DependencyProperty CommandProperty = DependencyProperty.RegisterAttached(
        "Command", typeof(ICommand), typeof(RightClick), new PropertyMetadata(null, OnCommandChanged));

    public static ICommand? GetCommand(DependencyObject element) => (ICommand?)element.GetValue(CommandProperty);

    public static void SetCommand(DependencyObject element, ICommand? value) => element.SetValue(CommandProperty, value);

    private static void OnCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is UIElement element)
        {
            element.MouseRightButtonDown -= OnPressed;
            element.MouseRightButtonDown += OnPressed;
        }
    }

    private static void OnPressed(object sender, MouseButtonEventArgs e)
    {
        if (GetCommand((DependencyObject)sender) is { } command && command.CanExecute(null))
        {
            command.Execute(null);
            e.Handled = true;
        }
    }
}
