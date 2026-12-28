using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Data;

namespace Sabtunes.App.Controls;

/// <summary>
/// What a list's panels remember about its items. For groups that were not laid out yet, WPF would guess their height
/// from the others, so that the list's length changes while it is scrolled for the first time. These are calculated.
/// </summary>
internal sealed class TileGroupSizes
{
    // The name of the private property under which VirtualizingStackPanel keeps the size of a container. With another
    // name in another version of WPF, it would be back to guessing.
    private const string ContainerSize = "ContainerSize";

    private ConditionalWeakTable<object, Dictionary<DependencyProperty, object>> _values = [];

    /// <summary>Gets how the groups are laid out, once one was.</summary>
    public TileGroupLayout? Layout { get; private set; }

    /// <summary>Takes over another layout. Heights from the one before are forgotten.</summary>
    /// <param name="layout">The layout.</param>
    /// <returns>Whether the groups have other heights in it.</returns>
    public bool Update(TileGroupLayout layout)
    {
        var hasSameHeights = layout.HasSameHeights(Layout);
        Layout = layout;
        if (hasSameHeights)
        {
            return false;
        }

        foreach (var (_, values) in _values)
        {
            foreach (var property in values.Keys.Where(IsContainerSize).ToList())
            {
                values.Remove(property);
            }
        }

        return true;
    }

    /// <summary>
    /// Goes over to another width before the groups are laid out at it. Finding out afterwards, the list would have been
    /// scrolled to a place that is not right any more.
    /// </summary>
    /// <param name="change">How much wider the groups get.</param>
    public void Widen(double change)
    {
        if (Layout is not null && Layout.Width + change > 0)
        {
            Update(Layout with { Width = Layout.Width + change });
        }
    }

    public void Store(object item, DependencyProperty property, object value) => _values.GetOrCreateValue(item)[property] = value;

    public object? Read(object item, DependencyProperty property)
    {
        if (_values.TryGetValue(item, out var values) && values.TryGetValue(property, out var value))
        {
            return value;
        }

        return IsContainerSize(property) && item is CollectionViewGroup group && Layout is not null
            ? new Size(Layout.Width, Layout.HeightOf(group))
            : null;
    }

    public void Clear(object item, DependencyProperty property)
    {
        if (_values.TryGetValue(item, out var values))
        {
            values.Remove(property);
        }
    }

    public void Clear(DependencyProperty property)
    {
        foreach (var (_, values) in _values)
        {
            values.Remove(property);
        }
    }

    public void Clear() => _values = [];

    private static bool IsContainerSize(DependencyProperty property) => property.Name == ContainerSize;
}
