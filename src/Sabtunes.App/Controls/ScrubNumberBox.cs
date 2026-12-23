using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Sabtunes.App.Controls;

/// <summary>
/// A number field you drag left or right to change (Shift: ten times faster, Ctrl: finer), or click to type in.
/// Up and Down step it while typing.
/// </summary>
public sealed class ScrubNumberBox : TextBox
{
    /// <summary>Identifies the <see cref="Value"/> property.</summary>
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value),
        typeof(double),
        typeof(ScrubNumberBox),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnDisplayChanged));

    /// <summary>Identifies the <see cref="Minimum"/> property.</summary>
    public static readonly DependencyProperty MinimumProperty =
        DependencyProperty.Register(nameof(Minimum), typeof(double), typeof(ScrubNumberBox), new PropertyMetadata(double.MinValue));

    /// <summary>Identifies the <see cref="Maximum"/> property.</summary>
    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(nameof(Maximum), typeof(double), typeof(ScrubNumberBox), new PropertyMetadata(double.MaxValue));

    /// <summary>Identifies the <see cref="Step"/> property.</summary>
    public static readonly DependencyProperty StepProperty =
        DependencyProperty.Register(nameof(Step), typeof(double), typeof(ScrubNumberBox), new PropertyMetadata(1.0));

    /// <summary>Identifies the <see cref="Unit"/> property.</summary>
    public static readonly DependencyProperty UnitProperty =
        DependencyProperty.Register(nameof(Unit), typeof(string), typeof(ScrubNumberBox), new PropertyMetadata("", OnDisplayChanged));

    // Mouse travel per step while dragging, and how far the mouse must move before a press becomes a drag.
    private const double PixelsPerStep = 2;
    private const double DragThreshold = 3;
    private const double FastFactor = 10;
    private const double FineFactor = 0.1;

    private Point _pressPoint;
    private double _pressValue;
    private bool _isPressed;
    private bool _isScrubbing;

    public ScrubNumberBox()
    {
        Cursor = Cursors.SizeWE;
        TextAlignment = TextAlignment.Right;
        UpdateText();
    }

    /// <summary>Gets or sets the value.</summary>
    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>Gets or sets the smallest value.</summary>
    public double Minimum
    {
        get => (double)GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    /// <summary>Gets or sets the largest value.</summary>
    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    /// <summary>Gets or sets the step values snap to.</summary>
    public double Step
    {
        get => (double)GetValue(StepProperty);
        set => SetValue(StepProperty, value);
    }

    /// <summary>Gets or sets the unit shown after the value when not typing, e.g. "px".</summary>
    public string Unit
    {
        get => (string)GetValue(UnitProperty);
        set => SetValue(UnitProperty, value);
    }

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonDown(e);
        if (IsKeyboardFocusWithin)
        {
            // Typing: clicks place the caret as usual.
            return;
        }

        _isPressed = true;
        _isScrubbing = false;
        _pressPoint = e.GetPosition(this);
        _pressValue = Value;
        CaptureMouse();
        e.Handled = true;
    }

    protected override void OnPreviewMouseMove(MouseEventArgs e)
    {
        base.OnPreviewMouseMove(e);
        if (!_isPressed || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var distance = e.GetPosition(this).X - _pressPoint.X;
        if (!_isScrubbing && Math.Abs(distance) < DragThreshold)
        {
            return;
        }

        _isScrubbing = true;
        var factor = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? FastFactor
            : Keyboard.Modifiers.HasFlag(ModifierKeys.Control) ? FineFactor
            : 1;
        Value = Coerce(_pressValue + (Math.Round(distance / PixelsPerStep) * Step * factor));
        e.Handled = true;
    }

    protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonUp(e);
        if (!_isPressed)
        {
            return;
        }

        // Read before releasing: losing capture resets the drag state.
        var wasScrubbing = _isScrubbing;
        _isPressed = false;
        _isScrubbing = false;
        ReleaseMouseCapture();
        if (!wasScrubbing)
        {
            // A click without dragging: type a value.
            Focus();
            SelectAll();
        }

        e.Handled = true;
    }

    // Capture taken away mid-drag (Alt+Tab, a popup): end the drag, or hovering later would still scrub.
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _isPressed = false;
        _isScrubbing = false;
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        Cursor = Cursors.IBeam;
        UpdateText();
        SelectAll();
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        CommitText();
        Cursor = Cursors.SizeWE;
        UpdateText();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        switch (e.Key)
        {
            case Key.Enter:
                CommitText();
                UpdateText();
                SelectAll();
                e.Handled = true;
                break;
            case Key.Escape:
                UpdateText();
                Keyboard.ClearFocus();
                e.Handled = true;
                break;
            case Key.Up:
            case Key.Down:
                CommitText();
                var factor = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? FastFactor : 1;
                Value = Coerce(Value + ((e.Key == Key.Up ? 1 : -1) * Step * factor));
                UpdateText();
                SelectAll();
                e.Handled = true;
                break;
            default:
                base.OnPreviewKeyDown(e);
                break;
        }
    }

    private static void OnDisplayChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((ScrubNumberBox)d).UpdateText();

    private void CommitText()
    {
        var text = string.IsNullOrEmpty(Unit) ? Text.Trim() : Text.Replace(Unit, "", StringComparison.Ordinal).Trim();
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out var typed)
            || double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out typed))
        {
            Value = Coerce(typed);
        }
    }

    private double Coerce(double value)
    {
        var snapped = Step > 0 ? Math.Round(value / Step) * Step : value;
        return Math.Clamp(snapped, Minimum, Maximum);
    }

    private void UpdateText()
    {
        var number = Value.ToString("0.##", CultureInfo.CurrentCulture);
        Text = IsKeyboardFocusWithin || string.IsNullOrEmpty(Unit) ? number : $"{number} {Unit}";
    }
}
