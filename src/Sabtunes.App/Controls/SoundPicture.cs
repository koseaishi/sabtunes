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
            null, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((SoundPicture)d).OnSpectrumChanged((AudioSpectrum?)e.OldValue)));

    public static readonly DependencyProperty IsNewProperty =
        DependencyProperty.Register(nameof(IsNew), typeof(bool), typeof(SoundPicture));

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

    public static readonly DependencyProperty IsWaitingProperty = RegisterPlace(nameof(IsWaiting), typeof(bool), false);

    public static readonly DependencyProperty PositionSourceProperty =
        DependencyProperty.Register(nameof(PositionSource), typeof(Func<TimeSpan>), typeof(SoundPicture));

    private static readonly DependencyPropertyKey ReadoutPropertyKey =
        DependencyProperty.RegisterReadOnly(nameof(Readout), typeof(string), typeof(SoundPicture), new PropertyMetadata(""));

    public static readonly DependencyProperty ReadoutProperty = ReadoutPropertyKey.DependencyProperty;

    private const double MarkerWidth = 2;

    private const int UsualSampleRate = 44100;

    private const double ZoomPerNotch = 1.25;

    // Of what is shown, how much one notch of the wheel moves it sideways.
    private const double PanPerNotch = 0.1;

    // Wider pictures are stretched: more pixels would cost time on every frame and show nothing more.
    private const int WidestPicture = 1920;

    // In seconds. Dragging stops this far from the end, so the song ends by itself and the next one follows as usual.
    private const double EndMargin = 1;

    private readonly TranslateTransform _marker = new();
    private readonly VisibleFrames _frames;
    private readonly TimeWindow _shown = new();
    private readonly SeekPace _pace = new();
    private readonly PositionFollower _follower;
    private readonly SweepFade _fade;

    private SoundPicturePainter? _painter;

    // Of the last song until the next one is there, so the labels stay.
    private int _sampleRate = UsualSampleRate;

    // While the pointer is held down: where it is, in seconds.
    private double? _dragged;

    public SoundPicture()
    {
        _follower = new PositionFollower(_shown, _pace);
        _fade = new SweepFade(this);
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

    /// <summary>Gets or sets a value indicating whether the next song was measured just now, so it appears slowly.</summary>
    public bool IsNew
    {
        get => (bool)GetValue(IsNewProperty);
        set => SetValue(IsNewProperty, value);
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

    /// <summary>Gets or sets a value indicating whether another song plays already. The picture then stays as it is.</summary>
    public bool IsWaiting
    {
        get => (bool)GetValue(IsWaitingProperty);
        set => SetValue(IsWaitingProperty, value);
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

    /// <summary>Gets a value indicating whether the picture is still appearing.</summary>
    internal bool IsAppearing => _fade.IsRunning;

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
        if (PictureWidth < 1 || ActualHeight < 1)
        {
            return;
        }

        // There before the song is, so that only its sound seems to load.
        var area = new Rect(FrequencyLabels.Width, 0, PictureWidth, ActualHeight);
        drawingContext.DrawRectangle(SoundPalette.GetBackground(Colors), null, area);
        var pixelScale = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var look = new FrequencyLabels.LabelLook(TextElement.GetFontFamily(this), LabelBrush, pixelScale);
        FrequencyLabels.Draw(drawingContext, Kind, _sampleRate, ActualHeight, look);
        if (Spectrum is not { } spectrum)
        {
            return;
        }

        var width = Math.Clamp((int)Math.Round(PictureWidth * pixelScale), 1, WidestPicture);
        if (_painter?.Bitmap.PixelWidth != width)
        {
            _painter = new SoundPicturePainter(spectrum, Kind, Colors, width);
            _painter.Paint(_shown.Start, _shown.Seconds);
        }

        ShowPosition();
        _fade.Draw(drawingContext, () => drawingContext.DrawImage(_painter.Bitmap, area));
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

    private void OnSpectrumChanged(AudioSpectrum? last)
    {
        _painter = null;
        _sampleRate = Spectrum?.SampleRate ?? _sampleRate;
        _fade.Stop();
        Readout = "";

        // Another song may play now: the drag was meant for the last one, and so was the zoom.
        ReleaseMouseCapture();
        _shown.ShowAll();
        if (Spectrum is not null && IsNew)
        {
            _fade.Start();
        }

        // Coming out of nothing, the line does not glide from where that of an earlier song was.
        if (Spectrum is not null && last is null)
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
        if (IsVisible && !IsWaiting)
        {
            _painter?.Paint(_shown.Start, _shown.Seconds);
        }
    }

    private void FollowPosition()
    {
        if (_dragged is { } held)
        {
            _follower.Hold(held);
        }
        else if (IsActive)
        {
            _follower.Play(PlayedSeconds);
        }
        else
        {
            _follower.Rest(PlayedSeconds);
        }
    }

    private string Describe(Point pointer) =>
        Spectrum is null || pointer.X < FrequencyLabels.Width || Maximum <= 0
            ? ""
            : FrequencyLabels.Describe(TimeFormat.FormatSeconds(SecondsAt(pointer.X)), Kind, _sampleRate, 1 - (pointer.Y / ActualHeight));
}
