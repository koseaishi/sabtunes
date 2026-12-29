using System.Windows;

namespace Sabtunes.App.Views;

/// <summary>
/// Whether things may move on screen. Windows has a switch for that, and so do the settings of Sabtunes.
/// </summary>
internal static class Motion
{
    /// <summary>The application resource that is true while the user wants less motion.</summary>
    public const string ReducedResourceKey = "ReducesMotion";

    /// <summary>Tells whether to animate.</summary>
    /// <param name="element">What is to move, or something near it.</param>
    /// <returns><see langword="false"/> when it is to change at once.</returns>
    public static bool IsWanted(FrameworkElement element) => SystemParameters.ClientAreaAnimation && !IsReduced(element);

    /// <summary>Tells whether the user wants less motion in Sabtunes, whatever Windows says.</summary>
    /// <param name="element">What is to move, or something near it.</param>
    /// <returns><see langword="true"/> when it is to change at once.</returns>
    public static bool IsReduced(FrameworkElement element) => element.TryFindResource(ReducedResourceKey) is true;
}
