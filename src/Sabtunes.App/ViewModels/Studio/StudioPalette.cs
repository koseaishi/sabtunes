using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.App.ViewModels.Studio;

/// <summary>
/// The swatches every colour picker in the Theme Studio offers: the theme's own colours and recent picks.
/// </summary>
public sealed partial class StudioPalette : ObservableObject
{
    private const int MaxRecentColors = 14;

    [ObservableProperty]
    private IReadOnlyList<ThemeColor> _themeColors = [];

    public ObservableCollection<ThemeColor> RecentColors { get; } = [];

    /// <summary>Puts a colour first in the recent list.</summary>
    /// <param name="color">The colour.</param>
    public void Remember(ThemeColor color)
    {
        RecentColors.Remove(color);
        RecentColors.Insert(0, color);
        while (RecentColors.Count > MaxRecentColors)
        {
            RecentColors.RemoveAt(RecentColors.Count - 1);
        }
    }
}
