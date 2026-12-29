using System.Windows.Controls;
using Sabtunes.App.ViewModels.Settings;

namespace Sabtunes.App.Views.Settings;

/// <summary>
/// Playlists of other music players.
/// </summary>
public partial class ImportPage : UserControl
{
    public ImportPage()
    {
        InitializeComponent();
        Loaded += (_, _) => (DataContext as ImportViewModel)?.OpenCommand.Execute(null);
    }
}
