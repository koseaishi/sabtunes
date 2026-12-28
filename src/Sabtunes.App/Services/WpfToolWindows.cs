using System.Windows;
using Sabtunes.App.ViewModels;
using Sabtunes.App.ViewModels.Settings;
using Sabtunes.App.ViewModels.Tags;
using Sabtunes.App.Views.Settings;
using Sabtunes.App.Views.Tags;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.Services;

/// <summary>
/// <see cref="IToolWindows"/> with real windows over the main window.
/// </summary>
internal sealed class WpfToolWindows : IToolWindows
{
    private readonly Func<TagEditorViewModel> _createTagEditor;
    private readonly Func<SettingsViewModel> _getSettings;
    private readonly Func<ListeningViewModel> _getListening;
    private readonly ThemeStudioLauncher _themeStudio;
    private TagEditorWindow? _tagEditor;
    private SettingsWindow? _settings;
    private ScanQuestionWindow? _scanQuestion;

    public WpfToolWindows(
        Func<TagEditorViewModel> createTagEditor,
        Func<SettingsViewModel> getSettings,
        Func<ListeningViewModel> getListening,
        ThemeStudioLauncher themeStudio)
    {
        _createTagEditor = createTagEditor;
        _getSettings = getSettings;
        _getListening = getListening;
        _themeStudio = themeStudio;
    }

    public void ShowTagEditor(IReadOnlyList<Track> tracks)
    {
        if (_tagEditor is { } open)
        {
            if (!open.ViewModel.HasChanges && !open.ViewModel.IsBusy)
            {
                open.ViewModel.LoadCommand.Execute(tracks);
            }

            open.BringForward();
            return;
        }

        var viewModel = _createTagEditor();
        _tagEditor = new TagEditorWindow(viewModel) { Owner = Application.Current.MainWindow };
        _tagEditor.Closed += (_, _) => _tagEditor = null;
        _tagEditor.Show();
        viewModel.LoadCommand.Execute(tracks);
    }

    public bool ShowRunningSave()
    {
        if (_tagEditor is not { ViewModel.IsSaving: true } saving)
        {
            return false;
        }

        saving.BringForward();
        return true;
    }

    public void ShowSettings()
    {
        if (_settings is { } open)
        {
            open.BringForward();
            return;
        }

        _settings = new SettingsWindow(_getSettings()) { Owner = Application.Current.MainWindow };
        _settings.Closed += (_, _) => _settings = null;
        _settings.Show();
    }

    public void ShowScanQuestion()
    {
        if (_scanQuestion is { } open)
        {
            open.BringForward();
            return;
        }

        // Over the settings when they are open, where the scan button is.
        _scanQuestion = new ScanQuestionWindow(_getListening()) { Owner = _settings ?? Application.Current.MainWindow };
        _scanQuestion.Closed += (_, _) => _scanQuestion = null;
        _scanQuestion.Show();
    }

    public void ShowThemeStudio() => _themeStudio.Show(Application.Current.MainWindow);
}
