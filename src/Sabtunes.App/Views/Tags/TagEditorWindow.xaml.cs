using System.ComponentModel;
using System.Windows;
using Sabtunes.App.ViewModels.Tags;

namespace Sabtunes.App.Views.Tags;

/// <summary>
/// The tag editor window.
/// </summary>
public partial class TagEditorWindow : ChromeWindow
{
    public TagEditorWindow(TagEditorViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        InitializeComponent();
        ViewModel = viewModel;
        DataContext = viewModel;
        viewModel.Saved += (_, _) => Close();
    }

    public TagEditorViewModel ViewModel { get; }

    // Files are being written: the window stays until that is done, so failures are not missed.
    protected override void OnClosing(CancelEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        e.Cancel |= ViewModel.IsSaving;
        base.OnClosing(e);
    }

    private void OnCancel(object sender, RoutedEventArgs e) => Close();
}
