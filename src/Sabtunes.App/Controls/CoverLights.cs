using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sabtunes.Core.Application.Sound;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.Controls;

/// <summary>
/// Soft lights in the colours of a cover. Each follows its own part of the sound (deep, middle or high) as the audio picture
/// has it, and the mood of the song decides how they move.
/// </summary>
public sealed class CoverLights : FrameworkElement
{
    public static readonly DependencyProperty CoverProperty = DependencyProperty.Register(
        nameof(Cover), typeof(ImageSource), typeof(CoverLights), new PropertyMetadata(null, (d, _) => ((CoverLights)d).UpdateColors()));

    public static readonly DependencyProperty NoCoverBrushProperty = DependencyProperty.Register(
        nameof(NoCoverBrush), typeof(Brush), typeof(CoverLights), new PropertyMetadata(null, (d, _) => ((CoverLights)d).UpdateColors()));

    public static readonly DependencyProperty MoodProperty = DependencyProperty.Register(
        nameof(Mood), typeof(SongMood), typeof(CoverLights), new PropertyMetadata(SongMood.Any));

    public static readonly DependencyProperty SpectrumProperty =
        DependencyProperty.Register(nameof(Spectrum), typeof(AudioSpectrum), typeof(CoverLights));

    public static readonly DependencyProperty PositionSourceProperty =
        DependencyProperty.Register(nameof(PositionSource), typeof(Func<TimeSpan>), typeof(CoverLights));

    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(
        nameof(IsActive), typeof(bool), typeof(CoverLights), new PropertyMetadata(false, (d, _) => ((CoverLights)d)._frames.Update()));

    public static readonly DependencyProperty IsStillProperty = DependencyProperty.Register(
        nameof(IsStill), typeof(bool), typeof(CoverLights), new PropertyMetadata(false, (d, _) => ((CoverLights)d)._frames.Update()));

    // Smooth for something this soft, at half the work of every frame.
    private static readonly TimeSpan StepDuration = TimeSpan.FromMilliseconds(30);

    // After a pause of the whole app the lights must not jump.
    private static readonly TimeSpan LongestStep = TimeSpan.FromMilliseconds(100);

    // How much of the way to the motion of another mood is gone in a tenth of a second: about two seconds in all.
    private const double MoodChange = 0.15;

    // Weaker than this, a light has come to rest after the music stopped.
    private const double Rest = 0.01;

    private readonly Light[] _lights = Enumerable.Range(0, SoundBands.Count).Select(number => new Light(number)).ToArray();
    private readonly double[] _strengths = new double[SoundBands.Count];
    private readonly VisibleFrames _frames;
    private LightMotion _motion = LightMotion.Of(SongMood.Any);
    private TimeSpan _waited;

    public CoverLights()
    {
        IsHitTestVisible = false;
        IsVisibleChanged += (_, _) => UpdateColors();
        ClipToBounds = true;
        _frames = new VisibleFrames(this, () => IsActive && !IsStill && SystemParameters.ClientAreaAnimation, OnFrame);
    }

    /// <summary>Gets or sets the cover whose colours are used. </summary>
    public ImageSource? Cover
    {
        get => (ImageSource?)GetValue(CoverProperty);
        set => SetValue(CoverProperty, value);
    }

    /// <summary>Gets or sets what to shine in without a cover.</summary>
    public Brush? NoCoverBrush
    {
        get => (Brush?)GetValue(NoCoverBrushProperty);
        set => SetValue(NoCoverBrushProperty, value);
    }

    /// <summary>Gets or sets the mood of the song.</summary>
    public SongMood Mood
    {
        get => (SongMood)GetValue(MoodProperty);
        set => SetValue(MoodProperty, value);
    }

    /// <summary>Gets or sets the song's audio picture. Without one the lights only wander.</summary>
    public AudioSpectrum? Spectrum
    {
        get => (AudioSpectrum?)GetValue(SpectrumProperty);
        set => SetValue(SpectrumProperty, value);
    }

    /// <summary>Gets or sets how to read where the song is.</summary>
    public Func<TimeSpan>? PositionSource
    {
        get => (Func<TimeSpan>?)GetValue(PositionSourceProperty);
        set => SetValue(PositionSourceProperty, value);
    }

    /// <summary>Gets or sets a value indicating whether music plays.</summary>
    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    /// <summary>Gets or sets a value indicating whether the lights stay where they are, for less motion.</summary>
    public bool IsStill
    {
        get => (bool)GetValue(IsStillProperty);
        set => SetValue(IsStillProperty, value);
    }

    /// <summary>Gets a value indicating whether the lights are moving.</summary>
    internal bool IsMoving => _frames.IsRunning;

    /// <summary>Gets how strongly each light shines with its part of the sound, deep sounds first.</summary>
    internal IReadOnlyList<double> Strengths => _strengths;

    /// <summary>Moves the lights on.</summary>
    /// <param name="elapsed">The time since the last step.</param>
    internal void Advance(TimeSpan elapsed)
    {
        Span<double> heard = stackalloc double[SoundBands.Count];
        if (IsActive && Spectrum is { } spectrum && PositionSource is { } position)
        {
            SoundBands.Read(spectrum, position(), heard);
        }

        // The same way in the same time, however long the steps are.
        _motion = _motion.Towards(LightMotion.Of(Mood), ShareIn(elapsed, MoodChange));
        var share = ShareIn(elapsed, _motion.Attack);
        for (var i = 0; i < _strengths.Length; i++)
        {
            _strengths[i] += (heard[i] - _strengths[i]) * share;
            _lights[i].Wander(_motion, IsActive ? elapsed : TimeSpan.Zero);
            _lights[i].FadeToColor(elapsed);
        }

        Place();
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var size = base.ArrangeOverride(finalSize);
        Place(size);
        return size;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        foreach (var light in _lights)
        {
            light.Draw(drawingContext);
        }
    }

    private static double ShareIn(TimeSpan elapsed, double shareInLongestStep) =>
        1 - Math.Pow(1 - shareInLongestStep, elapsed / LongestStep);

    private void OnFrame(TimeSpan elapsed)
    {
        _waited += elapsed;
        if (_waited < StepDuration)
        {
            return;
        }

        Advance(_waited < LongestStep ? _waited : LongestStep);
        _waited = TimeSpan.Zero;
        if (IsStill || (!IsActive && _strengths.All(strength => strength < Rest) && !_lights.Any(light => light.IsFading)))
        {
            _frames.Stop();
        }
    }

    // Only when seen: another window may show the same cover, and finding its colours takes a moment.
    private void UpdateColors()
    {
        if (!IsVisible)
        {
            return;
        }

        if (Cover is BitmapSource cover)
        {
            var colors = CoverColors.Find(cover, _lights.Length);
            for (var i = 0; i < _lights.Length; i++)
            {
                _lights[i].ChangeColor(colors[i], isAtOnce: !_frames.IsRunning);
            }
        }
        else if (NoCoverBrush is SolidColorBrush brush)
        {
            foreach (var light in _lights)
            {
                light.ChangeColor(brush.Color, isAtOnce: !_frames.IsRunning);
            }
        }
    }

    private void Place() => Place(RenderSize);

    private void Place(Size room)
    {
        for (var i = 0; i < _lights.Length; i++)
        {
            _lights[i].Place(_motion, _strengths[i], room);
        }
    }
}
