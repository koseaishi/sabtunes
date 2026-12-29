using Sabtunes.App.ViewModels.Settings;

namespace Sabtunes.App.Views.Settings;

/// <summary>
/// The first thing a new user sees: the language and a few choices. Closing it in any way goes on with what is shown.
/// </summary>
public partial class SetupWindow : ChromeWindow
{
    private readonly GeneralViewModel _viewModel;

    public SetupWindow(GeneralViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Body.Content = new SetupPage();
        _viewModel.LanguagePicked += OnLanguagePicked;
        Closed += (_, _) => _viewModel.LanguagePicked -= OnLanguagePicked;
    }

    // Texts are read once, when a page is made.
    private void OnLanguagePicked(object? sender, EventArgs e)
    {
        _viewModel.UseLanguage();
        var page = new SetupPage();
        Body.Content = page;
        page.Choices.LanguageBox.Focus();
    }
}
