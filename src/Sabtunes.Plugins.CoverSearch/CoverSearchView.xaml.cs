using System.Windows.Controls;
using System.Windows.Input;

namespace Sabtunes.Plugins.CoverSearch;

/// <summary>
/// What the search window shows.
/// </summary>
public partial class CoverSearchView : UserControl
{
    public CoverSearchView()
    {
        InitializeComponent();
    }

    private void OnCoverDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && DataContext is CoverSearchViewModel viewModel && viewModel.UseCommand.CanExecute(null))
        {
            viewModel.UseCommand.Execute(null);
        }
    }
}
