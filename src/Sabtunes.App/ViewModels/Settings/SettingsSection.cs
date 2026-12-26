namespace Sabtunes.App.ViewModels.Settings;

/// <summary>
/// One entry in the list of settings pages.
/// </summary>
/// <param name="Title">The page's name.</param>
/// <param name="Icon">Its symbol in the icon font.</param>
/// <param name="Page">The page's view model; its type decides how it looks.</param>
public sealed record SettingsSection(string Title, string Icon, object Page);
