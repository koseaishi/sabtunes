using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Sabtunes.App.Services;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Core.Application.Languages;

namespace Sabtunes.App.ViewModels.Studio;

/// <summary>
/// The Theme Studio: every theme parameter by section, search, undo/redo, presets, saved themes and import/export.
/// Edits apply to the running app at once.
/// </summary>
public sealed partial class ThemeStudioViewModel : ObservableObject, IThemeEditor, IDisposable
{
    private const string ThemesPageIcon = "\uE8F1";
    private static readonly TimeSpan NoticeDuration = TimeSpan.FromSeconds(3);

    private static readonly Dictionary<string, string> SectionIcons = new(StringComparer.Ordinal)
    {
        [ThemeCatalog.ColorsSection] = "\uE790",
        [ThemeCatalog.TextSection] = "\uE8D2",
        [ThemeCatalog.GridSection] = "\uECA5",
        [ThemeCatalog.LayoutSection] = "\uE80A",
        [ThemeCatalog.ListsSection] = "\uE8FD",
        [ThemeCatalog.ControlsSection] = "\uE713",
    };

    private readonly ThemeService _themes;
    private readonly IThemeFiles _files;
    private readonly ILogger<ThemeStudioViewModel> _logger;
    private readonly List<ParameterViewModel> _parameters = [];

    // The theme as it was last opened or saved; the name shows a dot while the theme in use differs from it.
    private Theme _baseline;
    private int _noticeVersion;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VisibleGroups))]
    [NotifyPropertyChangedFor(nameof(IsThemesPageVisible))]
    [NotifyPropertyChangedFor(nameof(DrawerTitle))]
    private StudioSectionViewModel _selectedSection;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VisibleGroups))]
    [NotifyPropertyChangedFor(nameof(IsThemesPageVisible))]
    [NotifyPropertyChangedFor(nameof(DrawerTitle))]
    [NotifyPropertyChangedFor(nameof(IsSearching))]
    private string _searchText = "";

    [ObservableProperty]
    private string _themeName = "";

    [ObservableProperty]
    private bool _isDirty;

    [ObservableProperty]
    private string? _notice;

    [ObservableProperty]
    private bool _isSaveAsOpen;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmSaveAsCommand))]
    private string _saveAsName = "";

    public ThemeStudioViewModel(ThemeService themes, IThemeFiles files, ILogger<ThemeStudioViewModel> logger)
    {
        _themes = themes;
        _files = files;
        _logger = logger;
        _baseline = FindStoredVersion(themes.Current) ?? themes.Current;

        Sections = BuildSections(themes.Current);
        _selectedSection = Sections[0];
        BuiltInThemes = Core.Application.Appearance.BuiltInThemes.All.Select(theme => new ThemeCardViewModel(theme, isBuiltIn: true)).ToList();
        RefreshSavedThemes();
        OnThemeChanged(this, EventArgs.Empty);

        _themes.ThemeChanged += OnThemeChanged;
        _themes.HistoryChanged += OnHistoryChanged;
    }

    /// <summary>Gets the rail: the parameter sections, then the Themes page.</summary>
    public IReadOnlyList<StudioSectionViewModel> Sections { get; }

    public IReadOnlyList<ThemeCardViewModel> BuiltInThemes { get; }

    public ObservableCollection<ThemeCardViewModel> SavedThemes { get; } = [];

    public StudioPalette Palette { get; } = new();

    public bool IsSearching => !string.IsNullOrWhiteSpace(SearchText);

    public bool IsThemesPageVisible => !IsSearching && SelectedSection.IsThemesPage;

    public string DrawerTitle => IsSearching ? Phrase.Of("Search") : SelectedSection.Name;

    /// <summary>Gets the groups the drawer shows: the selected section's, or every match of the search.</summary>
    public IReadOnlyList<ParameterGroupViewModel> VisibleGroups => IsSearching ? Search(SearchText) : SelectedSection.Groups;

    public void SetValue(string key, string value) => _themes.Set(key, value);

    public void ResetValue(string key) => _themes.Reset(key);

    public void Dispose()
    {
        _themes.ThemeChanged -= OnThemeChanged;
        _themes.HistoryChanged -= OnHistoryChanged;
        _themes.SaveActive();
    }

    // Picking a rail section leaves the search.
    partial void OnSelectedSectionChanged(StudioSectionViewModel value) => SearchText = "";

    [RelayCommand]
    private void ClearSearch() => SearchText = "";

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => _themes.Undo();

    private bool CanUndo() => _themes.CanUndo;

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => _themes.Redo();

    private bool CanRedo() => _themes.CanRedo;

    [RelayCommand]
    private void Save()
    {
        // Presets stay as they ship: saving one asks for a name for the user's copy.
        if (IsBuiltInName(_themes.Current.Name))
        {
            OpenSaveAs();
            return;
        }

        SaveUnder(_themes.Current.Name);
    }

    [RelayCommand]
    private void OpenSaveAs()
    {
        var name = _themes.Current.Name;
        SaveAsName = IsBuiltInName(name) ? Phrase.With("My {0}", name) : name;
        IsSaveAsOpen = true;
    }

    [RelayCommand(CanExecute = nameof(CanConfirmSaveAs))]
    private void ConfirmSaveAs()
    {
        IsSaveAsOpen = false;
        SaveUnder(SaveAsName.Trim());
    }

    private bool CanConfirmSaveAs() => !string.IsNullOrWhiteSpace(SaveAsName) && !IsBuiltInName(SaveAsName);

    [RelayCommand]
    private void CancelSaveAs() => IsSaveAsOpen = false;

    [RelayCommand]
    private void UseTheme(ThemeCardViewModel card)
    {
        if (card.IsBuiltIn)
        {
            _themes.Use(card.Theme);
            _baseline = card.Theme;
        }
        else if (_themes.OpenSaved(card.Name))
        {
            _baseline = _themes.Current;
        }
        else
        {
            ShowNotice(Phrase.With("\"{0}\" could not be opened.", card.Name));
            RefreshSavedThemes();
            return;
        }

        UpdateDirty();
        ShowNotice(Phrase.With("Using \"{0}\". Ctrl+Z goes back.", card.Name));
    }

    [RelayCommand]
    private void DeleteTheme(ThemeCardViewModel card)
    {
        if (card.IsBuiltIn)
        {
            return;
        }

        if (!card.IsConfirmingDelete)
        {
            card.IsConfirmingDelete = true;
            ShowNotice(Phrase.With("Click Delete again to remove \"{0}\".", card.Name));
            return;
        }

        TryFileAction(() => _themes.DeleteSaved(card.Name), Phrase.With("Deleted \"{0}\". The theme in use is unchanged.", card.Name));
        RefreshSavedThemes();
    }

    [RelayCommand]
    private void Import()
    {
        if (_files.PickFileToImport() is not { } path)
        {
            return;
        }

        if (_themes.Import(path))
        {
            _baseline = _themes.Current;
            UpdateDirty();
            ShowNotice(Phrase.With("Imported \"{0}\". Save it to keep it in your themes.", _themes.Current.Name));
        }
        else
        {
            ShowNotice(Phrase.Of("That file is not a Sabtunes theme."));
        }
    }

    [RelayCommand]
    private void Export()
    {
        if (_files.PickExportPath(_themes.Current.Name) is { } path)
        {
            TryFileAction(() => _themes.Export(path), Phrase.Of("Exported."));
        }
    }

    [RelayCommand]
    private void ResetAll()
    {
        _themes.Use(Theme.Default.WithName(_themes.Current.Name));
        ShowNotice(Phrase.Of("Everything is back to the defaults. Ctrl+Z goes back."));
    }

    [RelayCommand]
    private void OpenThemesFolder() => _files.OpenThemesFolder();

    private void SaveUnder(string name)
    {
        if (TryFileAction(() => _themes.SaveAs(name), Phrase.With("Saved \"{0}\".", name)))
        {
            _baseline = _themes.Current;
            UpdateDirty();
            RefreshSavedThemes();
        }
    }

    private bool TryFileAction(Action action, string successNotice)
    {
        try
        {
            action();
            ShowNotice(successNotice);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogThemeFileFailed(ex);
            ShowNotice(Phrase.With("That did not work: {0}", ex.Message));
            return false;
        }
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        var theme = _themes.Current;
        foreach (var parameter in _parameters)
        {
            parameter.Refresh(theme);
        }

        ThemeName = theme.Name;
        Palette.ThemeColors = ThemeCatalog.Parameters
            .Where(parameter => parameter.Kind == ThemeParameterKind.Color)
            .Select(parameter => theme.GetColor(parameter.Key))
            .Where(color => color.A > 0)
            .Distinct()
            .ToList();
        UpdateDirty();
    }

    private void OnHistoryChanged(object? sender, EventArgs e)
    {
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
    }

    private void UpdateDirty() => IsDirty = !_themes.Current.HasSameValues(_baseline);

    private void RefreshSavedThemes()
    {
        SavedThemes.Clear();
        foreach (var theme in _themes.GetSavedThemes())
        {
            SavedThemes.Add(new ThemeCardViewModel(theme, isBuiltIn: false));
        }
    }

    private Theme? FindStoredVersion(Theme theme) =>
        Core.Application.Appearance.BuiltInThemes.Find(theme.Name) ?? _themes.PeekSaved(theme.Name);

    private static bool IsBuiltInName(string name) => Core.Application.Appearance.BuiltInThemes.Find(name) is not null;

    private List<StudioSectionViewModel> BuildSections(Theme theme)
    {
        var sections = new List<StudioSectionViewModel>();
        foreach (var sectionName in ThemeCatalog.Sections)
        {
            var groups = ThemeCatalog.Parameters
                .Where(parameter => parameter.Section == sectionName)
                .GroupBy(parameter => parameter.Group)
                .Select(group => new ParameterGroupViewModel(Phrase.Of(group.Key), group.Select(parameter => CreateEditor(parameter, theme)).ToList()))
                .ToList();
            sections.Add(new StudioSectionViewModel(Phrase.Of(sectionName), SectionIcons.GetValueOrDefault(sectionName, "\uE713"), groups));
        }

        sections.Add(new StudioSectionViewModel(Phrase.Of("Themes"), ThemesPageIcon, [], IsThemesPage: true));
        return sections;
    }

    private ParameterViewModel CreateEditor(ThemeParameter parameter, Theme theme)
    {
        ParameterViewModel editor = parameter.Kind switch
        {
            ThemeParameterKind.Color => new ColorParameterViewModel(parameter, this, theme),
            ThemeParameterKind.Number => new NumberParameterViewModel(parameter, this, theme),
            ThemeParameterKind.Toggle => new ToggleParameterViewModel(parameter, this, theme),
            ThemeParameterKind.Choice => new ChoiceParameterViewModel(parameter, this, theme),
            _ => new FontParameterViewModel(parameter, this, theme),
        };
        _parameters.Add(editor);
        return editor;
    }

    private List<ParameterGroupViewModel> Search(string text)
    {
        var terms = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return _parameters
            .Where(parameter => terms.All(term => parameter.SearchText.Contains(term, StringComparison.CurrentCultureIgnoreCase)))
            .GroupBy(parameter => parameter.Headline)
            .Select(group => new ParameterGroupViewModel(group.Key, group.ToList()))
            .ToList();
    }

    // async void: fire-and-forget timer that hides the notice; failures are logged, never thrown.
    private async void ShowNotice(string message)
    {
        var version = ++_noticeVersion;
        Notice = message;
        try
        {
            await Task.Delay(NoticeDuration);
            if (version == _noticeVersion)
            {
                Notice = null;
            }
        }
        catch (Exception ex)
        {
            LogNoticeFailed(ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Hiding the studio notice failed")]
    private partial void LogNoticeFailed(Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "A theme file action failed")]
    private partial void LogThemeFileFailed(Exception exception);
}
