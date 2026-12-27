using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Core.Application.Sound;

namespace Sabtunes.App.Controls;

/// <summary>
/// The song's loudness behind the seek bar: one colour up to the playing position, another after it.
/// </summary>
public sealed class SeekWave : FrameworkElement
{
    public static readonly DependencyProperty WaveformProperty = DependencyProperty.Register(
        nameof(Waveform),
        typeof(Waveform),
        typeof(SeekWave),
        new FrameworkPropertyMetadata(
            null, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((SeekWave)d).OnWaveformChanged()));

    public static readonly DependencyProperty IsNewProperty =
        DependencyProperty.Register(nameof(IsNew), typeof(bool), typeof(SeekWave));

    public static readonly DependencyProperty WaveStyleProperty = RegisterLook(nameof(WaveStyle), typeof(SeekStyle), SeekStyle.Bars);

    public static readonly DependencyProperty FillBrushProperty = RegisterLook(nameof(FillBrush), typeof(Brush), null);

    public static readonly DependencyProperty RestBrushProperty = RegisterLook(nameof(RestBrush), typeof(Brush), null);

    public static readonly DependencyProperty BassBrushProperty = RegisterLook(nameof(BassBrush), typeof(Brush), null);

    public static readonly DependencyProperty MiddleBrushProperty = RegisterLook(nameof(MiddleBrush), typeof(Brush), null);

    public static readonly DependencyProperty TrebleBrushProperty = RegisterLook(nameof(TrebleBrush), typeof(Brush), null);

    // Faded without drawing the wave again.
    public static readonly DependencyProperty PlayedOpacityProperty = DependencyProperty.Register(
        nameof(PlayedOpacity),
        typeof(double),
        typeof(SeekWave),
        new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MaximumProperty = RegisterPlace(nameof(Maximum));

    public static readonly DependencyProperty PositionProperty = RegisterPlace(nameof(Position));

    public static readonly DependencyProperty MarkerWidthProperty = RegisterPlace(nameof(MarkerWidth));

    /// <summary>How strongly the played part shows while nothing plays: still brighter than the rest.</summary>
    public const double PausedOpacity = 0.6;

    private const double RestLayerOpacity = 0.42;

    // Moved on every frame of a glide. Changing them spares drawing the wave again.
    private readonly RectangleGeometry _playedArea = new();
    private readonly RectangleGeometry _restArea = new();
    private readonly SweepFade _fade;

    private BitmapSource? _played;
    private BitmapSource? _rest;

    public SeekWave()
    {
        _fade = new SweepFade(this);

        // The pictures are made for the pixels they cover.
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        IsHitTestVisible = false;
    }

    /// <summary>Gets or sets the song; a flat line without one.</summary>
    public Waveform? Waveform
    {
        get => (Waveform?)GetValue(WaveformProperty);
        set => SetValue(WaveformProperty, value);
    }

    /// <summary>Gets or sets a value indicating whether the next song was measured just now, so it appears slowly.</summary>
    public bool IsNew
    {
        get => (bool)GetValue(IsNewProperty);
        set => SetValue(IsNewProperty, value);
    }

    public SeekStyle WaveStyle
    {
        get => (SeekStyle)GetValue(WaveStyleProperty);
        set => SetValue(WaveStyleProperty, value);
    }

    public Brush? FillBrush
    {
        get => (Brush?)GetValue(FillBrushProperty);
        set => SetValue(FillBrushProperty, value);
    }

    /// <summary>Gets or sets the colour of what has not been played.</summary>
    public Brush? RestBrush
    {
        get => (Brush?)GetValue(RestBrushProperty);
        set => SetValue(RestBrushProperty, value);
    }

    public Brush? BassBrush
    {
        get => (Brush?)GetValue(BassBrushProperty);
        set => SetValue(BassBrushProperty, value);
    }

    public Brush? MiddleBrush
    {
        get => (Brush?)GetValue(MiddleBrushProperty);
        set => SetValue(MiddleBrushProperty, value);
    }

    public Brush? TrebleBrush
    {
        get => (Brush?)GetValue(TrebleBrushProperty);
        set => SetValue(TrebleBrushProperty, value);
    }

    public double PlayedOpacity
    {
        get => (double)GetValue(PlayedOpacityProperty);
        set => SetValue(PlayedOpacityProperty, value);
    }

    /// <summary>Gets or sets the length of the song, in the unit of <see cref="Position"/>.</summary>
    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public double Position
    {
        get => (double)GetValue(PositionProperty);
        set => SetValue(PositionProperty, value);
    }

    /// <summary>Gets or sets the width of the seek bar's marker, which stays inside the bar at both ends.</summary>
    public double MarkerWidth
    {
        get => (double)GetValue(MarkerWidthProperty);
        set => SetValue(MarkerWidthProperty, value);
    }

    /// <summary>Gets where the played part ends.</summary>
    internal double PlayedWidth => _playedArea.Rect.Width;

    /// <summary>Gets a value indicating whether the wave is still appearing.</summary>
    internal bool IsAppearing => _fade.IsRunning;

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);

        var pixelScale = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var (width, height) = ((int)Math.Round(ActualWidth * pixelScale), (int)Math.Round(ActualHeight * pixelScale));
        if (width <= 0 || height <= 0 || WaveStyle == SeekStyle.Line)
        {
            return;
        }

        if (_played is null || _rest is null || _played.PixelWidth != width || _played.PixelHeight != height)
        {
            _played = Paint(width, height, pixelScale, FillBrush, layerOpacity: 1);
            _rest = Paint(width, height, pixelScale, RestBrush, RestLayerOpacity);
        }

        PlaceAreas();
        var area = new Rect(0, 0, width / pixelScale, height / pixelScale);
        _fade.Draw(drawingContext, () => DrawPictures(drawingContext, area));
    }

    private void DrawPictures(DrawingContext drawingContext, Rect area)
    {
        drawingContext.PushClip(_restArea);
        drawingContext.DrawImage(_rest, area);
        drawingContext.Pop();
        drawingContext.PushClip(_playedArea);
        drawingContext.PushOpacity(PlayedOpacity);
        drawingContext.DrawImage(_played, area);
        drawingContext.Pop();
        drawingContext.Pop();
    }

    private static DependencyProperty RegisterLook(string name, Type type, object? defaultValue) => DependencyProperty.Register(
        name,
        type,
        typeof(SeekWave),
        new FrameworkPropertyMetadata(
            defaultValue, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((SeekWave)d).ForgetPictures()));

    private static DependencyProperty RegisterPlace(string name) => DependencyProperty.Register(
        name, typeof(double), typeof(SeekWave), new PropertyMetadata(0d, (d, _) => ((SeekWave)d).PlaceAreas()));

    private static Color ColorOf(Brush? brush) => (brush as SolidColorBrush)?.Color ?? Colors.Transparent;

    private BitmapSource Paint(int width, int height, double pixelScale, Brush? fill, double layerOpacity)
    {
        var colors = new WaveColors(
            ColorOf(fill), ColorOf(BassBrush), ColorOf(MiddleBrush), ColorOf(TrebleBrush), layerOpacity);
        return WavePainter.Paint(Waveform ?? Waveform.Silence, WaveStyle, width, height, pixelScale, colors).ToBitmap();
    }

    private void OnWaveformChanged()
    {
        ForgetPictures();
        _fade.Stop();
        if (Waveform is not null && IsNew)
        {
            _fade.Start();
        }
    }

    private void ForgetPictures() => _played = _rest = null;

    private void PlaceAreas()
    {
        var share = Maximum > 0 ? Math.Clamp(Position / Maximum, 0, 1) : 0;
        var playedWidth = (MarkerWidth / 2) + (share * Math.Max(0, ActualWidth - MarkerWidth));
        _playedArea.Rect = new Rect(0, 0, playedWidth, ActualHeight);
        _restArea.Rect = new Rect(playedWidth, 0, Math.Max(0, ActualWidth - playedWidth), ActualHeight);
    }
}
