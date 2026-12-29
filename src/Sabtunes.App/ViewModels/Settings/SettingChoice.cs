namespace Sabtunes.App.ViewModels.Settings;

/// <summary>
/// One of the values a setting can have, as the user reads it.
/// </summary>
/// <typeparam name="T">The type of the setting.</typeparam>
/// <param name="Value">The value.</param>
/// <param name="Title">What it is called.</param>
/// <param name="Description">What it does.</param>
public sealed record SettingChoice<T>(T Value, string Title, string Description = "");
