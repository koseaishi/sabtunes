using System.Windows;
using System.Windows.Media;

namespace Sabtunes.App.Controls;

/// <summary>
/// One of the lights behind the cover: a soft round glow that wanders. It is drawn once, and then only moved and coloured.
/// </summary>
internal sealed class Light
{
    private const int LightCount = SoundBands.Count;

    // As a share of the shorter side of the room.
    private const double Radius = 0.62;

    // How bright it stays while its part of the sound is silent.
    private const double QuietShare = 0.45;

    // Its up and down take longer than its left and right, so its path does not repeat soon.
    private const double SlowerUpAndDown = 0.73;

    private static readonly TimeSpan ColorDuration = TimeSpan.FromSeconds(1.2);

    private readonly GradientStop _middle = new(Colors.Transparent, 0);
    private readonly GradientStop _rim = new(Colors.Transparent, 1);
    private readonly RadialGradientBrush _brush;
    private readonly MatrixTransform _place = new();

    private double _angle;
    private Color _from;
    private Color _to;
    private double _colorShare = 1;
    private bool _hasColor;

    /// <summary>Initializes a new instance of the <see cref="Light"/> class.</summary>
    /// <param name="number">Which one it is, from 0.</param>
    public Light(int number)
    {
        _angle = Math.Tau * number / LightCount;
        _brush = new RadialGradientBrush(new GradientStopCollection([_middle, _rim]));
    }

    /// <summary>Gets the colour it has now.</summary>
    public Color Color => _middle.Color;

    /// <summary>Gets a value indicating whether it is on the way to another colour.</summary>
    public bool IsFading => _colorShare < 1;

    /// <summary>Goes to another colour.</summary>
    /// <param name="color">The colour.</param>
    /// <param name="isAtOnce">Without the fade that <see cref="FadeToColor"/> does.</param>
    public void ChangeColor(Color color, bool isAtOnce)
    {
        _from = Color;
        _to = color;

        // The first one has nothing to come from.
        _colorShare = isAtOnce || !_hasColor ? 1 : 0;
        _hasColor = true;
        ShowColor();
    }

    /// <summary>Goes on to the new colour.</summary>
    /// <param name="elapsed">The time since the last step.</param>
    public void FadeToColor(TimeSpan elapsed)
    {
        if (IsFading)
        {
            _colorShare = Math.Min(1, _colorShare + (elapsed / ColorDuration));
            ShowColor();
        }
    }

    /// <summary>Goes on along its path.</summary>
    /// <param name="motion">How the lights move.</param>
    /// <param name="elapsed">The time since the last step.</param>
    public void Wander(LightMotion motion, TimeSpan elapsed) => _angle += Math.Tau * motion.Speed * elapsed.TotalMinutes;

    /// <summary>Puts it where it is on its path, as large and bright as the sound makes it.</summary>
    /// <param name="motion">How the lights move.</param>
    /// <param name="strength">How strong its part of the sound is, from 0 to 1.</param>
    /// <param name="room">The room for all lights.</param>
    public void Place(LightMotion motion, double strength, Size room)
    {
        var radius = Math.Min(room.Width, room.Height) * Radius * (1 + (motion.Beat * strength));
        var x = room.Width * (0.5 + (motion.Reach * Math.Cos(_angle)));
        var y = room.Height * (0.5 + (motion.Reach * Math.Sin(_angle * SlowerUpAndDown)));
        _place.Matrix = new Matrix(radius, 0, 0, radius, x, y);
        _brush.Opacity = motion.Glow * (QuietShare + ((1 - QuietShare) * strength));
    }

    /// <summary>Draws it. What it does later shows without drawing it again.</summary>
    /// <param name="drawingContext">Where to draw.</param>
    public void Draw(DrawingContext drawingContext)
    {
        drawingContext.PushTransform(_place);
        drawingContext.DrawEllipse(_brush, null, default, 1, 1);
        drawingContext.Pop();
    }

    // The rim has the same colour without strength: plain transparent is white to a gradient, and would look like fog.
    private void ShowColor()
    {
        var color = Color.FromRgb(Mix(_from.R, _to.R), Mix(_from.G, _to.G), Mix(_from.B, _to.B));
        _middle.Color = color;
        _rim.Color = Color.FromArgb(0, color.R, color.G, color.B);
    }

    private byte Mix(byte from, byte to) => (byte)Math.Round(from + ((to - from) * _colorShare));
}
