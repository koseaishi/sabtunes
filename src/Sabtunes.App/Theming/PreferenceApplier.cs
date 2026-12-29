using System.Windows;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Settings;

namespace Sabtunes.App.Theming;

/// <summary>
/// Keeps the application's resources in step with the preferences that change how the views look or move.
/// </summary>
public sealed class PreferenceApplier
{
    /// <summary>Whether hearts and what belongs to them are shown.</summary>
    public const string LikesVisibilityKey = "LikesVisibility";

    /// <summary>Whether stars and what belongs to them are shown.</summary>
    public const string StarsVisibilityKey = "StarsVisibility";

    private readonly PreferencesService _preferences;

    public PreferenceApplier(PreferencesService preferences)
    {
        _preferences = preferences;
    }

    /// <summary>Writes the preferences into <paramref name="resources"/> now and after every change.</summary>
    /// <param name="resources">The application's resource dictionary.</param>
    public void Attach(ResourceDictionary resources)
    {
        ArgumentNullException.ThrowIfNull(resources);

        _preferences.Changed += (_, _) => Apply(resources);
        Apply(resources);
    }

    private void Apply(ResourceDictionary resources)
    {
        var preferences = _preferences.Current;
        resources[LikesVisibilityKey] = ToVisibility(preferences.ShowsLikes);
        resources[StarsVisibilityKey] = ToVisibility(preferences.ShowsStars);
        resources[Motion.ReducedResourceKey] = preferences.ReducesMotion;
    }

    private static Visibility ToVisibility(bool isShown) => isShown ? Visibility.Visible : Visibility.Collapsed;
}
