using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Sabtunes.App.Views;

namespace Sabtunes.App.Controls;

/// <summary>
/// A scroll bar that lights up while the user scrolls or points at it. Scrolling the app does by itself leaves it dark.
/// A quiet one is not even there, except in a very long list that the user scrolls or points at.
/// </summary>
public sealed class GuidedScrollBar : ScrollBar
{
    private static readonly DependencyPropertyKey IsLitPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(IsLit), typeof(bool), typeof(GuidedScrollBar), new PropertyMetadata(false, OnIsLitChanged));

    /// <summary>Identifies the <see cref="IsLit"/> property.</summary>
    public static readonly DependencyProperty IsLitProperty = IsLitPropertyKey.DependencyProperty;

    /// <summary>
    /// Identifies the IsQuiet attached property. Inherited, so it can be set on a list for the scroll bar in its template.
    /// </summary>
    public static readonly DependencyProperty IsQuietProperty = DependencyProperty.RegisterAttached(
        "IsQuiet", typeof(bool), typeof(GuidedScrollBar), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

    // A list is very long when it is more than this many times as high as what can be seen of it.
    private const double VeryLong = 2;

    private static readonly Duration AppearDuration = TimeSpan.FromMilliseconds(150);
    private static readonly Duration DisappearDuration = TimeSpan.FromMilliseconds(400);

    // How long after the wheel or a key scrolling still counts as the user's, as it glides on.
    private static readonly TimeSpan TouchMemory = TimeSpan.FromSeconds(1);

    // How long it stays lit after the last movement.
    private static readonly TimeSpan Afterglow = TimeSpan.FromMilliseconds(900);

    private readonly DispatcherTimer _afterglow;
    private ScrollViewer? _viewer;
    private long _touchedAt = long.MinValue;
    private bool _isShown = true;

    public GuidedScrollBar()
    {
        _afterglow = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = Afterglow };
        _afterglow.Tick += (_, _) =>
        {
            _afterglow.Stop();
            Update();
        };
        IsMouseCaptureWithinChanged += (_, _) => Update();
        Loaded += OnLoaded;
        Unloaded += (_, _) => Detach();
    }

    /// <summary>Raised when <see cref="IsLit"/> changed.</summary>
    public event EventHandler? LitChanged;

    /// <summary>Gets a value indicating whether the user is scrolling, has just scrolled, or points at the bar.</summary>
    public bool IsLit => (bool)GetValue(IsLitProperty);

    /// <summary>Gets a value indicating whether it can be seen, or is about to be.</summary>
    internal bool IsShown => _isShown;

    public static bool GetIsQuiet(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (bool)element.GetValue(IsQuietProperty);
    }

    public static void SetIsQuiet(DependencyObject element, bool value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(IsQuietProperty, value);
    }

    // A quiet one may be needed now, or no longer.
    protected override void OnMaximumChanged(double oldMaximum, double newMaximum)
    {
        base.OnMaximumChanged(oldMaximum, newMaximum);
        Update();
    }

    protected override void OnValueChanged(double oldValue, double newValue)
    {
        base.OnValueChanged(oldValue, newValue);
        if (IsMouseCaptureWithin || (_touchedAt != long.MinValue && Environment.TickCount64 - _touchedAt < TouchMemory.TotalMilliseconds))
        {
            _afterglow.Stop();
            _afterglow.Start();
            Update();
        }
    }

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        Update();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        Update();
    }

    private static void OnIsLitChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((GuidedScrollBar)d).LitChanged?.Invoke(d, EventArgs.Empty);

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Detach();
        _viewer = TemplatedParent as ScrollViewer;
        if (_viewer is not null)
        {
            _viewer.PreviewMouseWheel += OnWheel;
            _viewer.PreviewKeyDown += OnKeyDown;
            _viewer.MouseEnter += OnViewerMouseEnterOrLeave;
            _viewer.MouseLeave += OnViewerMouseEnterOrLeave;
        }

        Update();
    }

    private void Detach()
    {
        _afterglow.Stop();
        if (_viewer is not null)
        {
            _viewer.PreviewMouseWheel -= OnWheel;
            _viewer.PreviewKeyDown -= OnKeyDown;
            _viewer.MouseEnter -= OnViewerMouseEnterOrLeave;
            _viewer.MouseLeave -= OnViewerMouseEnterOrLeave;
            _viewer = null;
        }

        Update();
    }

    private void OnWheel(object sender, MouseWheelEventArgs e) => _touchedAt = Environment.TickCount64;

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Up or Key.Down or Key.Left or Key.Right or Key.PageUp or Key.PageDown or Key.Home or Key.End)
        {
            _touchedAt = Environment.TickCount64;
        }
    }

    private void OnViewerMouseEnterOrLeave(object sender, MouseEventArgs e) => Update();

    private void Update()
    {
        var isUsed = IsMouseOver || IsMouseCaptureWithin || _afterglow.IsEnabled;
        SetValue(IsLitPropertyKey, isUsed);
        Show(!GetIsQuiet(this) || (IsVeryLong() && (isUsed || _viewer is { IsMouseOver: true })));
    }

    private bool IsVeryLong()
    {
        // The queue leaves room below its last song, which does not make it longer.
        var height = _viewer is { TemplatedParent: ItemsControl list, Content: ItemsPresenter presenter }
            && VisualTreeHelper.GetChildrenCount(presenter) > 0
            && VisualTreeHelper.GetChild(presenter, 0) is RestingRowsPanel { RowHeight: > 0 } rows
            ? rows.RowHeight * list.Items.Count
            : _viewer?.ExtentHeight;
        return height > VeryLong * _viewer?.ViewportHeight;
    }

    private void Show(bool isShown)
    {
        if (isShown == _isShown)
        {
            return;
        }

        _isShown = isShown;
        IsHitTestVisible = isShown;
        var duration = !IsLoaded || !Motion.IsWanted(this) ? TimeSpan.Zero : isShown ? AppearDuration : DisappearDuration;
        BeginAnimation(OpacityProperty, new DoubleAnimation(isShown ? 1 : 0, duration));
    }
}
