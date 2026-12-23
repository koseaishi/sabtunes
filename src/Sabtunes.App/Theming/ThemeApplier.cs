using System.Windows;
using System.Windows.Media;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.App.Theming;

/// <summary>
/// Keeps the application's resources in step with the theme in use, so every <c>DynamicResource</c>
/// in the views updates as the theme is edited.
/// </summary>
public sealed class ThemeApplier
{
    private readonly ThemeService _themeService;
    private readonly Dictionary<string, object> _applied = new(StringComparer.Ordinal);
    private ResourceDictionary? _resources;

    public ThemeApplier(ThemeService themeService)
    {
        _themeService = themeService;
    }

    /// <summary>Writes the theme into <paramref name="resources"/> now and after every change.</summary>
    /// <param name="resources">The application's resource dictionary.</param>
    public void Attach(ResourceDictionary resources)
    {
        ArgumentNullException.ThrowIfNull(resources);

        _resources = resources;
        _themeService.ThemeChanged += (_, _) => Apply();
        Apply();
    }

    // Only changed resources are replaced: each replacement makes every element using it update.
    private void Apply()
    {
        if (_resources is null)
        {
            return;
        }

        var theme = _themeService.Current;
        foreach (var (key, create) in ThemeResources.All)
        {
            var value = create(theme);
            if (_applied.TryGetValue(key, out var previous) && IsSame(previous, value))
            {
                continue;
            }

            _applied[key] = value;
            _resources[key] = value;
        }
    }

    private static bool IsSame(object previous, object value) =>
        previous is SolidColorBrush previousBrush && value is SolidColorBrush brush
            ? previousBrush.Color == brush.Color
            : previous.Equals(value);
}
