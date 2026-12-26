using System.Windows.Controls;
using System.Windows.Input;
using Sabtunes.App.ViewModels.Settings;

namespace Sabtunes.App.Views.Settings;

/// <summary>
/// The settings window: pages on the left, the open one beside them.
/// </summary>
public partial class SettingsWindow : ChromeWindow
{
    public SettingsWindow(SettingsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += (_, _) => FocusOpenSection();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);
        if (!e.Handled && e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    // Ctrl+click takes the selection away in a list; one page always stays open.
    private void OnSectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SectionList.SelectedItem is null && e.RemovedItems.Count > 0)
        {
            SectionList.SelectedItem = e.RemovedItems[0];
        }
    }

    // So the arrow keys change pages right away.
    private void FocusOpenSection() =>
        (SectionList.ItemContainerGenerator.ContainerFromItem(SectionList.SelectedItem) as ListBoxItem)?.Focus();
}
