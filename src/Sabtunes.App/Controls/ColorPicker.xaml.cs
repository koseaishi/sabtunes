using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.App.Controls;

/// <summary>
/// An HSV colour picker with opacity and a hex field. Hue is kept separately, so dragging through greys
/// and black does not lose it.
/// </summary>
public partial class ColorPicker : UserControl
{
    /// <summary>Identifies the <see cref="SelectedColor"/> property.</summary>
    public static readonly DependencyProperty SelectedColorProperty = DependencyProperty.Register(
        nameof(SelectedColor),
        typeof(Color),
        typeof(ColorPicker),
        new FrameworkPropertyMetadata(Colors.White, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSelectedColorChanged));

    private const double MaxHue = 360;
    private const double MarkerRadius = 7;
    private const double BarMarkerHalfWidth = 4;
    private const double PercentScale = 100;

    private double _hue;
    private double _saturation;
    private double _brightness;
    private byte _alpha = byte.MaxValue;
    private bool _isUpdating;

    public ColorPicker()
    {
        InitializeComponent();
        SizeChanged += (_, _) => UpdateVisuals();
        Loaded += (_, _) => TakeColor(SelectedColor);
    }

    /// <summary>Gets or sets the colour.</summary>
    public Color SelectedColor
    {
        get => (Color)GetValue(SelectedColorProperty);
        set => SetValue(SelectedColorProperty, value);
    }

    private static void OnSelectedColorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var picker = (ColorPicker)d;
        if (!picker._isUpdating)
        {
            picker.TakeColor((Color)e.NewValue);
        }
    }

    // Takes a colour set from outside (a swatch, the theme, undo) into the HSV state.
    private void TakeColor(Color color)
    {
        var (hue, saturation, brightness) = new ThemeColor(color.A, color.R, color.G, color.B).ToHsv();

        // Greys have no hue; keep the one the user had.
        if (saturation > 0 && brightness > 0)
        {
            _hue = hue;
        }

        _saturation = saturation;
        _brightness = brightness;
        _alpha = color.A;
        UpdateVisuals();
    }

    private void Publish()
    {
        var color = ThemeColor.FromHsv(_hue, _saturation, _brightness, _alpha);
        _isUpdating = true;
        try
        {
            SelectedColor = Color.FromArgb(color.A, color.R, color.G, color.B);
        }
        finally
        {
            _isUpdating = false;
        }

        UpdateVisuals();
    }

    private void UpdateVisuals()
    {
        var pure = ThemeColor.FromHsv(_hue, 1, 1);
        HueLayer.Background = Frozen(new SolidColorBrush(Color.FromRgb(pure.R, pure.G, pure.B)));

        var current = ThemeColor.FromHsv(_hue, _saturation, _brightness, _alpha);
        var opaque = Color.FromRgb(current.R, current.G, current.B);
        AlphaLayer.Background = Frozen(new LinearGradientBrush(Color.FromArgb(0, opaque.R, opaque.G, opaque.B), opaque, 0));
        Preview.Background = Frozen(new SolidColorBrush(Color.FromArgb(current.A, current.R, current.G, current.B)));

        Canvas.SetLeft(FieldMarker, (_saturation * ColorField.ActualWidth) - MarkerRadius);
        Canvas.SetTop(FieldMarker, ((1 - _brightness) * ColorField.ActualHeight) - MarkerRadius);
        Canvas.SetLeft(HueMarker, (_hue / MaxHue * HueBar.ActualWidth) - BarMarkerHalfWidth);
        Canvas.SetLeft(AlphaMarker, (_alpha / (double)byte.MaxValue * AlphaBar.ActualWidth) - BarMarkerHalfWidth);

        if (!HexBox.IsKeyboardFocusWithin)
        {
            HexBox.Text = current.ToString();
        }

        AlphaText.Text = string.Create(CultureInfo.CurrentCulture, $"{Math.Round(_alpha / (double)byte.MaxValue * PercentScale)}%");
    }

    private static Brush Frozen(Brush brush)
    {
        brush.Freeze();
        return brush;
    }

    private void OnFieldMouseDown(object sender, MouseButtonEventArgs e)
    {
        ColorField.CaptureMouse();
        PickFromField(e.GetPosition(ColorField));
    }

    private void OnFieldMouseMove(object sender, MouseEventArgs e)
    {
        if (ColorField.IsMouseCaptured)
        {
            PickFromField(e.GetPosition(ColorField));
        }
    }

    private void PickFromField(Point point)
    {
        _saturation = Fraction(point.X, ColorField.ActualWidth);
        _brightness = 1 - Fraction(point.Y, ColorField.ActualHeight);
        Publish();
    }

    private void OnHueMouseDown(object sender, MouseButtonEventArgs e)
    {
        HueBar.CaptureMouse();
        PickHue(e.GetPosition(HueBar));
    }

    private void OnHueMouseMove(object sender, MouseEventArgs e)
    {
        if (HueBar.IsMouseCaptured)
        {
            PickHue(e.GetPosition(HueBar));
        }
    }

    private void PickHue(Point point)
    {
        _hue = Fraction(point.X, HueBar.ActualWidth) * MaxHue;

        // Picking a hue while the colour is grey would change nothing visible; give it some colour.
        if (_saturation == 0)
        {
            _saturation = 1;
        }

        Publish();
    }

    private void OnAlphaMouseDown(object sender, MouseButtonEventArgs e)
    {
        AlphaBar.CaptureMouse();
        PickAlpha(e.GetPosition(AlphaBar));
    }

    private void OnAlphaMouseMove(object sender, MouseEventArgs e)
    {
        if (AlphaBar.IsMouseCaptured)
        {
            PickAlpha(e.GetPosition(AlphaBar));
        }
    }

    private void PickAlpha(Point point)
    {
        _alpha = (byte)Math.Round(Fraction(point.X, AlphaBar.ActualWidth) * byte.MaxValue);
        Publish();
    }

    private void OnBarMouseUp(object sender, MouseButtonEventArgs e) => ((UIElement)sender).ReleaseMouseCapture();

    private void OnHexKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ApplyHex();
            HexBox.SelectAll();
            e.Handled = true;
        }
    }

    private void OnHexLostFocus(object sender, KeyboardFocusChangedEventArgs e) => ApplyHex();

    private void ApplyHex()
    {
        if (ThemeColor.TryParse(HexBox.Text, out var typed))
        {
            TakeColor(Color.FromArgb(typed.A, typed.R, typed.G, typed.B));
            Publish();
        }
        else
        {
            UpdateVisuals();
        }
    }

    private static double Fraction(double position, double length) => length <= 0 ? 0 : Math.Clamp(position / length, 0, 1);
}
