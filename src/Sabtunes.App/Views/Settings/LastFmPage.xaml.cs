using System.Windows.Controls;
using Sabtunes.App.ViewModels.Scrobbling;

namespace Sabtunes.App.Views.Settings;

/// <summary>
/// Connects a Last.fm profile.
/// </summary>
public partial class LastFmPage : UserControl
{
    public LastFmPage()
    {
        InitializeComponent();
    }

    private void OnModePicked(object sender, SelectionChangedEventArgs e) =>
        (DataContext as LastFmViewModel)?.PickModeCommand.Execute(ModeBox.SelectedItem);
}
