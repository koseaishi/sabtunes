using System.Windows;
using System.Windows.Controls;

namespace Sabtunes.App.Controls;

/// <summary>
/// A square cover, as large as it fits, and the names that belong to it. The two stay together in the middle: the names below
/// the cover, or beside it where there is little height.
/// </summary>
public sealed class CoverAndNames : Panel
{
    private const double Gap = 18;

    // A cover smaller than this below which the names would stand looks lost, and gets larger beside them.
    private const double SmallestAbove = 220;

    // What the names need beside a cover.
    private const double NarrowestNames = 140;

    private static readonly DependencyPropertyKey IsBesidePropertyKey =
        DependencyProperty.RegisterReadOnly(nameof(IsBeside), typeof(bool), typeof(CoverAndNames), new PropertyMetadata(false));

    public static readonly DependencyProperty IsBesideProperty = IsBesidePropertyKey.DependencyProperty;

    private double _side;
    private bool _isBeside;

    /// <summary>Gets a value indicating whether the names are beside the cover.</summary>
    public bool IsBeside => (bool)GetValue(IsBesideProperty);

    private UIElement Cover => InternalChildren[0];

    private UIElement Names => InternalChildren[1];

    protected override Size MeasureOverride(Size availableSize)
    {
        if (InternalChildren.Count != 2)
        {
            throw new InvalidOperationException($"{nameof(CoverAndNames)} needs exactly a cover and the names.");
        }

        Names.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        var above = Math.Max(0, Math.Min(availableSize.Width, availableSize.Height - Gap - Names.DesiredSize.Height));
        var beside = Math.Max(0, Math.Min(availableSize.Height, availableSize.Width - Gap - NarrowestNames));
        _isBeside = above < SmallestAbove && beside > above;
        _side = Math.Floor(_isBeside ? beside : above);
        if (_isBeside)
        {
            Names.Measure(new Size(availableSize.Width - Gap - _side, availableSize.Height));
        }

        Cover.Measure(new Size(_side, _side));
        var names = Names.DesiredSize;
        return _isBeside
            ? new Size(_side + Gap + names.Width, Math.Max(_side, names.Height))
            : new Size(Math.Max(_side, names.Width), Math.Min(availableSize.Height, _side + Gap + names.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var names = Names.DesiredSize;
        if (_isBeside)
        {
            var left = Math.Max(0, (finalSize.Width - _side - Gap - names.Width) / 2);
            Cover.Arrange(new Rect(left, (finalSize.Height - _side) / 2, _side, _side));
            Names.Arrange(new Rect(left + _side + Gap, (finalSize.Height - names.Height) / 2, names.Width, names.Height));
        }
        else
        {
            var top = Math.Max(0, (finalSize.Height - _side - Gap - names.Height) / 2);
            Cover.Arrange(new Rect((finalSize.Width - _side) / 2, top, _side, _side));
            Names.Arrange(new Rect((finalSize.Width - names.Width) / 2, top + _side + Gap, names.Width, names.Height));
        }

        // Only turns the text to the cover, which does not change its size.
        SetValue(IsBesidePropertyKey, _isBeside);
        return finalSize;
    }
}
