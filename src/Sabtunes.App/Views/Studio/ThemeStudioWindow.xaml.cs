using System.Windows;
using System.Windows.Input;
using Sabtunes.App.ViewModels.Studio;

namespace Sabtunes.App.Views.Studio;

/// <summary>
/// The Theme Studio window. It floats over the main window, which is its live preview.
/// </summary>
public partial class ThemeStudioWindow : ChromeWindow
{
    public ThemeStudioWindow(ThemeStudioViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        PreviewKeyDown += OnPreviewKeyDown;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            FindBox.Focus();
            FindBox.SelectAll();
            e.Handled = true;
        }
    }

    // Partial hex stays as typed while editing; leaving the field shows the colour's tidy form.
    private void OnHexLostFocus(object sender, KeyboardFocusChangedEventArgs e) =>
        ((sender as FrameworkElement)?.DataContext as ColorParameterViewModel)?.FinishHexEdit();

    private void OnSaveAsOpened(object? sender, EventArgs e)
    {
        // Wait for the popup to show before focusing its text box.
        Dispatcher.BeginInvoke(() =>
        {
            SaveAsNameBox.Focus();
            SaveAsNameBox.SelectAll();
        });
    }
}
