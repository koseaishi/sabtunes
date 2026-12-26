using System.Windows;
using System.Windows.Controls;

namespace Sabtunes.App.Controls;

/// <summary>
/// Makes its child square, as wide as there is room for.
/// </summary>
/// <remarks>
/// The height follows during measuring. Binding it to the width instead updates it one layout later, and a
/// scrollbar that comes and goes with that height then never settles.
/// </remarks>
public sealed class SquareBox : Decorator
{
    protected override Size MeasureOverride(Size constraint)
    {
        var side = double.IsInfinity(constraint.Width) ? 0 : constraint.Width;
        var size = new Size(side, side);
        Child?.Measure(size);
        return size;
    }
}
