using System.Diagnostics;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Sabtunes.App.ViewModels;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Core.Application.Sound;

namespace Sabtunes.App.Controls;

/// <summary>
/// The full picture of a song's sound: time from left to right, deep to high sounds from bottom to top, and brighter
/// where it is stronger. Click or drag to go to another moment. The wheel zooms, and with Shift it moves sideways.
/// </summary>
public sealed class SoundPicture : FrameworkElement
{
    public static readonly DependencyProperty SpectrumProperty = DependencyProperty.Register(
        nameof(Spectrum),
        typeof(AudioSpectrum),
        typeof(SoundPicture),
        new FrameworkPropertyMetadata(
            null, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((SoundPicture)d).OnSpectrumChanged()));

    public static readonly DependencyProperty KindProperty = RegisterLook(nameof(Kind), typeof(SoundPictureKind), SoundPictureKind.Musical);

    public static readonly DependencyProperty ColorsProperty = RegisterLook(nameof(Colors), typeof(SoundPictureColors), SoundPictureColors.Heat);

    public static readonly DependencyProperty LabelBrushProperty = RegisterLook(nameof(LabelBrush), typeof(Brush), Brushes.Gray);

    public static readonly DependencyProperty MarkerBrushProperty = RegisterLook(nameof(MarkerBrush), typeof(Brush), Brushes.White);

    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum),
        typeof(double),
        typeof(SoundPicture),
        new PropertyMetadata(0d, (d, _) => ((SoundPicture)d).OnMaximumChanged()));

    public static readonly DependencyProperty PositionProperty = RegisterPlace(nameof(Position), typeof(double), 0d);

    public static readonly DependencyProperty IsActiveProperty = RegisterPlace(nameof(IsActive), typeof(bool), false);

    public static readonly DependencyProperty PositionSourceProperty =
        DependencyProperty.Register(nameof(PositionSource), typeof(Func<TimeSpan>), typeof(SoundPicture));

    private static readonly DependencyPropertyKey ReadoutPropertyKey =
        DependencyProperty.RegisterReadOnly(nameof(Readout), typeof(string), typeof(SoundPicture), new PropertyMetadata(""));

    public static readonly DependencyProperty ReadoutProperty = ReadoutPropertyKey.DependencyProperty;

    private const double MarkerWidth = 2;

    private const double ZoomPerNotch = 1.25;

    // Of what is shown, how much one notch of the wheel moves it sideways.
    private const double PanPerNotch = 0.1;

    // Wider pictures are stretched: more pixels would cost time on every frame and show nothing more.
    private const int WidestPicture = 1920;

    // In seconds. Dragging stops this far from the end, so the song ends by itself and the next one follows as usual.
    private const double EndMargin = 1;

    // The position moves on in small steps of its own. Anything further from the time that has passed is a seek.
    private const double PlayingTolerance = 0.1;

    // A smaller step can come from the position being read in another way when the music pauses or goes on.
    private const double SmallestSeek = 0.5;

    // When a new song takes longer than this to appear, its line does not glide from where the last one was.
    private static readonly TimeSpan LongestWait = TimeSpan.FromMilliseconds(150);

    private readonly TranslateTransform _marker = new();
    private readonly VisibleFrames _frames;
    private readonly TimeWindow _shown = new();
    private readonly SeekPace _pace = new();

    private SoundPicturePainter? _painter;

    // While the pointer is held down: where it is, in seconds.
    private double? _dragged;

    private long _lookedAt;
    private long _clearedAt;

    public SoundPicture()
    {
        _frames = new VisibleFrames(this, () => NeedsFrames, OnFrame);
        IsVisibleChanged += OnIsVisibleChanged;
        ClipToBounds = true;

        // Smoothing over many pixels is too slow for a picture that is new on every frame.
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.Linear);
        Cursor = Cursors.Hand;
    }

    /// <summary>Raised when the user presses on a moment. <see cref="Position"/> is there already, and follows the drag.</summary>
    public event EventHandler? SeekStarted;

    /// <summary>Raised when the user lets go: the music should go on from <see cref="Position"/>.</summary>
    public event EventHandler? SeekCompleted;

    /// <summary>Raised when a drag was interrupted: the music should go on as if nothing happened.</summary>
    public event EventHandler? SeekCancelled;

    public AudioSpectrum? Spectrum
    {
        get => (AudioSpectrum?)GetValue(SpectrumProperty);
        set => SetValue(SpectrumProperty, value);
    }

    public SoundPictureKind Kind
    {
        get => (SoundPictureKind)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public SoundPictureColors Colors
    {
        get => (SoundPictureColors)GetValue(ColorsProperty);
        set => SetValue(ColorsProperty, value);
    }

    public Brush? LabelBrush
    {
        get => (Brush?)GetValue(LabelBrushProperty);
        set => SetValue(LabelBrushProperty, value);
    }

    public Brush? MarkerBrush
    {
        get => (Brush?)GetValue(MarkerBrushProperty);
        set => SetValue(MarkerBrushProperty, value);
    }

    /// <summary>Gets or sets the length of the song in seconds.</summary>
    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    /// <summary>Gets or sets the position in seconds. While playing, <see cref="PositionSource"/> is more exact.</summary>
    public double Position
    {
        get => (double)GetValue(PositionProperty);
        set => SetValue(PositionProperty, value);
    }

    /// <summary>Gets or sets a value indicating whether music plays.</summary>
    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    /// <summary>Gets or sets how to read the position right now. Asked on every frame while music plays.</summary>
    public Func<TimeSpan>? PositionSource
    {
        get => (Func<TimeSpan>?)GetValue(PositionSourceProperty);
        set => SetValue(PositionSourceProperty, value);
    }

    /// <summary>Gets the time and pitch under the pointer.</summary>
    public string Readout
    {
        get => (string)GetValue(ReadoutProperty);
        private set => SetValue(ReadoutPropertyKey, value);
    }

    /// <summary>Gets a value indicating whether the picture moves on every frame.</summary>
    internal bool IsFollowing => _frames.IsRunning;

    /// <summary>Gets which part of the song is drawn: the place of its left edge, in pixels from the start.</summary>
    internal double? FirstShownPixel => _painter?.FirstPixel;

    /// <summary>Gets where the line at the playing position is.</summary>
    internal double MarkerPlace => _marker.X;

    private bool NeedsFrames => Spectrum is not null && (IsActive || _shown.IsGliding);

    private double PictureWidth => Math.Max(0, ActualWidth - FrequencyLabels.Width);

    private double PlayedSeconds => IsActive && PositionSource is { } read ? read().TotalSeconds : Position;

    /// <summary>Gets the moment at a place in the picture.</summary>
    /// <param name="x">The place, from the left edge of the control.</param>
    /// <returns>The moment in seconds, within the song.</returns>
    internal double SecondsAt(double x)
    {
        if (PictureWidth <= 0)
        {
            return 0;
        }

        var share = Math.Clamp((x - FrequencyLabels.Width) / PictureWidth, 0, 1);
        return _shown.Start + (share * _shown.Seconds);
    }

    /// <summary>Shows more or less of the song around a moment.</summary>
    /// <param name="moment">The moment, which stays where it is in the picture.</param>
    /// <param name="factor">How many times more is shown; below 1 for less.</param>
    internal void LookAt(double moment, double factor)
    {
        _shown.Zoom(moment, factor);
        ShowPosition();
    }

    /// <summary>Takes hold of the position.</summary>
    /// <param name="x">Where, from the left edge of the control.</param>
    internal void BeginDrag(double x)
    {
        _pace.Press(x);
        HoldAt(x);
        SeekStarted?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Moves the position that is held.</summary>
    /// <param name="x">Where to, from the left edge of the control.</param>
    internal void DragTo(double x)
    {
        _pace.Drag(x);
        HoldAt(x);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);

        // Catches the mouse also where nothing is drawn.
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        if (Spectrum is not { } spectrum || PictureWidth < 1 || ActualHeight < 1)
        {
            return;
        }

        var pixelScale = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var look = new FrequencyLabels.LabelLook(TextElement.GetFontFamily(this), LabelBrush, pixelScale);
        FrequencyLabels.Draw(drawingContext, Kind, spectrum.SampleRate, ActualHeight, look);
        var width = (int)Math.Round(PictureWidth * pixelScale);
        width = Math.Clamp(width, 1, WidestPicture);
        if (_painter?.Bitmap.PixelWidth != width)
        {
            _painter = new SoundPicturePainter(spectrum, Kind, Colors, width);
        }

        ShowPosition();
        drawingContext.DrawImage(_painter.Bitmap, new Rect(FrequencyLabels.Width, 0, PictureWidth, ActualHeight));
        drawingContext.PushTransform(_marker);
        drawingContext.DrawRectangle(MarkerBrush, null, new Rect(-MarkerWidth / 2, 0, MarkerWidth, ActualHeight));
        drawingContext.Pop();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonDown(e);
        if (Spectrum is null || Maximum <= 0)
        {
            return;
        }

        e.Handled = true;
        if (CaptureMouse())
        {
            BeginDrag(e.GetPosition(this).X);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        var pointer = e.GetPosition(this);
        if (_dragged is not null)
        {
            DragTo(pointer.X);
        }

        Readout = Describe(pointer);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_dragged is not null)
        {
            EndDrag(SeekCompleted);
        }
    }

    // Taken away in the middle of a drag, by Alt+Tab for example: stay where the song is.
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (_dragged is not null)
        {
            EndDrag(SeekCancelled);
        }
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        Readout = "";
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseWheel(e);
        if (Spectrum is null)
        {
            return;
        }

        e.Handled = true;
        var notches = e.Delta / (double)Mouse.MouseWheelDeltaForOneLine;
        var pointer = e.GetPosition(this);
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            _shown.Pan(-notches * PanPerNotch * _shown.Seconds);
        }
        else
        {
            LookAt(SecondsAt(pointer.X), Math.Pow(ZoomPerNotch, -notches));
        }

        if (_dragged is not null)
        {
            HoldAt(pointer.X);
        }

        ShowPosition();
        Readout = Describe(pointer);
    }

    private static DependencyProperty RegisterLook(string name, Type type, object? defaultValue) => DependencyProperty.Register(
        name,
        type,
        typeof(SoundPicture),
        new FrameworkPropertyMetadata(
            defaultValue, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((SoundPicture)d).OnLookChanged()));

    private static DependencyProperty RegisterPlace(string name, Type type, object defaultValue) => DependencyProperty.Register(
        name, type, typeof(SoundPicture), new PropertyMetadata(defaultValue, (d, _) => ((SoundPicture)d).OnPlaceChanged()));

    private void OnLookChanged() => _painter = null;

    private void OnSpectrumChanged()
    {
        _painter = null;

        // Another song may play now: the drag was meant for the last one, and so was the zoom.
        ReleaseMouseCapture();
        _shown.ShowAll();
        if (Spectrum is null)
        {
            _clearedAt = Stopwatch.GetTimestamp();
        }
        else if (Stopwatch.GetElapsedTime(_clearedAt) > LongestWait)
        {
            FollowPosition();
            _shown.Settle();
        }

        _frames.Update();
    }

    // Not drawn while hidden, and the song may have gone on since.
    private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible)
        {
            ShowPosition();
            _shown.Settle();
            ShowPosition();
        }
    }

    private void OnMaximumChanged()
    {
        _shown.Resize(Maximum);
        OnPlaceChanged();
    }

    private void HoldAt(double x)
    {
        _dragged = Math.Min(SecondsAt(x), Math.Max(0, Maximum - EndMargin));
        SetCurrentValue(PositionProperty, _dragged);
    }

    // Tells first, so the line does not start on its way back to where the song was.
    private void EndDrag(EventHandler? ended)
    {
        ended?.Invoke(this, EventArgs.Empty);
        _dragged = null;
        _shown.PutAt(PlayedSeconds);
        OnPlaceChanged();
        ReleaseMouseCapture();
    }

    private void OnPlaceChanged()
    {
        if (!_frames.IsRunning)
        {
            ShowPosition();
        }

        _frames.Update();
    }

    private void OnFrame(TimeSpan elapsed)
    {
        _shown.Advance(elapsed, _pace.Friction);
        ShowPosition();

        // The picture may move under a pointer that stands still.
        if (IsMouseOver)
        {
            Readout = Describe(Mouse.GetPosition(this));
        }

        if (!NeedsFrames)
        {
            _frames.Stop();
        }
    }

    private void ShowPosition()
    {
        FollowPosition();
        if (!IsVisible || !SystemParameters.ClientAreaAnimation)
        {
            _shown.Settle();
        }

        // The left edge is the labels', so a line that is not in the picture has to go elsewhere.
        var isShown = _shown.Seconds > 0 && _shown.Contains(_shown.Position);
        _marker.X = isShown
            ? FrequencyLabels.Width + ((_shown.Position - _shown.Start) / _shown.Seconds * PictureWidth)
            : -MarkerWidth;
        if (IsVisible)
        {
            _painter?.Paint(_shown.Start, _shown.Seconds);
        }
    }

    // Playing on moves the line as it is; to anywhere else it glides like the knob of the seek bar.
    private void FollowPosition()
    {
        var now = Stopwatch.GetTimestamp();
        var elapsed = Stopwatch.GetElapsedTime(_lookedAt, now);
        _lookedAt = now;

        var position = _dragged ?? PlayedSeconds;
        var step = position - _shown.PlayingPosition;
        if (_dragged is null && IsActive && Math.Abs(step - elapsed.TotalSeconds) < PlayingTolerance)
        {
            _shown.PlayTo(position);
            return;
        }

        if (_dragged is null && _shown.Seconds > 0)
        {
            _pace.Seek(step / _shown.Seconds);
        }

        // The user may be looking at another part, and only a seek takes them away from there.
        if (_dragged is null && Math.Abs(step) >= SmallestSeek)
        {
            _shown.SeekTo(position);
        }
        else
        {
            _shown.PutAt(position);
        }
    }

    private string Describe(Point pointer)
    {
        if (Spectrum is not { } spectrum || pointer.X < FrequencyLabels.Width || Maximum <= 0)
        {
            return "";
        }

        var time = TimeFormat.FormatSeconds(SecondsAt(pointer.X));
        var share = 1 - (pointer.Y / ActualHeight);
        if (share is < 0 or > 1)
        {
            return time;
        }

        return $"{time}  ·  {FrequencyLabels.Format(FrequencyLabels.FrequencyAt(Kind, spectrum.SampleRate, share))}";
    }
}
