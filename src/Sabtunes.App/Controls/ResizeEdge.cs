using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace Sabtunes.App.Controls;

/// <summary>
/// An edge that is dragged to resize something. It shows that only once the pointer has rested on it for a moment, so
/// that nothing flashes up when the pointer just passes over it. It can be dragged at any time.
/// </summary>
public sealed class ResizeEdge : Thumb
{
    private static readonly DependencyPropertyKey IsHintedPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(IsHinted), typeof(bool), typeof(ResizeEdge), new PropertyMetadata(false));

    /// <summary>Identifies the <see cref="IsHinted"/> property.</summary>
    public static readonly DependencyProperty IsHintedProperty = IsHintedPropertyKey.DependencyProperty;

    private static readonly TimeSpan HintDelay = TimeSpan.FromMilliseconds(240);

    private readonly DispatcherTimer _rest = new() { Interval = HintDelay };

    public ResizeEdge()
    {
        _rest.Tick += (_, _) =>
        {
            _rest.Stop();
            SetValue(IsHintedPropertyKey, true);
        };
        Unloaded += (_, _) => EndHint();
    }

    /// <summary>Gets a value indicating whether it shows that it can be dragged.</summary>
    public bool IsHinted => (bool)GetValue(IsHintedProperty);

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        _rest.Start();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (!IsDragging)
        {
            EndHint();
        }
    }

    protected override void OnDraggingChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnDraggingChanged(e);
        if (IsDragging)
        {
            _rest.Stop();
            SetValue(IsHintedPropertyKey, true);
        }
        else if (!IsMouseOver)
        {
            EndHint();
        }
    }

    private void EndHint()
    {
        _rest.Stop();
        SetValue(IsHintedPropertyKey, false);
    }
}
