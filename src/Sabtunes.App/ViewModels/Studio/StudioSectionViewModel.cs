namespace Sabtunes.App.ViewModels.Studio;

/// <summary>
/// One button on the Theme Studio rail: a section of parameters, or the Themes page.
/// </summary>
/// <param name="Name">The section name.</param>
/// <param name="Icon">The glyph from the icon font.</param>
/// <param name="Groups">The parameter groups; empty for the Themes page.</param>
/// <param name="IsThemesPage">Whether this is the page of presets and saved themes.</param>
public sealed record StudioSectionViewModel(
    string Name, string Icon, IReadOnlyList<ParameterGroupViewModel> Groups, bool IsThemesPage = false);
