using System.Windows.Controls;
using Sabtunes.App.ViewModels.Settings;

namespace Sabtunes.App.Views.Settings;

/// <summary>
/// The language and what else the user is asked at the first start.
/// </summary>
public partial class GeneralPage : UserControl
{
    public GeneralPage()
    {
        InitializeComponent();
    }

    private void OnLanguagePicked(object sender, SelectionChangedEventArgs e) =>
        (DataContext as GeneralViewModel)?.PickLanguageCommand.Execute(LanguageBox.SelectedItem);
}
