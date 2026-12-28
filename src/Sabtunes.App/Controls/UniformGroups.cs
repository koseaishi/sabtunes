using System.Reflection;
using System.Windows.Controls;

namespace Sabtunes.App.Controls;

/// <summary>
/// Stops a panel from taking all groups to be as high as the first ones. While those it has laid out are equally high,
/// it does not even ask for the height of the others.
/// </summary>
internal static class UniformGroups
{
    // Private, and without a public counterpart. In a version of WPF without it, the panel would be back to guessing.
    private static readonly PropertyInfo? IsUniform = typeof(VirtualizingStackPanel).GetProperty(
        "AreContainersUniformlySized", BindingFlags.Instance | BindingFlags.NonPublic);

    /// <summary>Makes a panel ask for every group's height.</summary>
    /// <param name="panel">The panel.</param>
    /// <returns>Whether it did not do so before.</returns>
    public static bool Disregard(VirtualizingStackPanel panel)
    {
        // Null as long as the panel has seen no difference, which it takes for true.
        if (IsUniform is not { CanWrite: true } || IsUniform.GetValue(panel) is false)
        {
            return false;
        }

        IsUniform.SetValue(panel, false);
        return true;
    }
}
