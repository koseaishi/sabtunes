using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using Sabtunes.App.Views;

namespace Sabtunes.App.Controls;

/// <summary>
/// The playing song, and the queue that comes up at its right from below. The song stays in the middle and gives way at both
/// sides.
/// </summary>
public sealed class SideQueueLayout : Panel
{
    public static readonly DependencyProperty IsUpProperty = DependencyProperty.Register(
        nameof(IsUp), typeof(bool), typeof(SideQueueLayout), new PropertyMetadata(false, (sender, _) => ((SideQueueLayout)sender).Move()));

    public static readonly DependencyProperty QueueWidthProperty = DependencyProperty.Register(
        nameof(QueueWidth), typeof(double), typeof(SideQueueLayout), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty RiseProperty = DependencyProperty.Register(
        nameof(Rise), typeof(double), typeof(SideQueueLayout), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    // As much stays free at the other side, so the song keeps at least this share too.
    private const double LargestQueueShare = 1 / 3d;

    private static readonly Duration MoveDuration = new(TimeSpan.FromMilliseconds(220));

    // The move under way; an earlier one that ends has nothing to say any more.
    private DoubleAnimation? _moving;

    public SideQueueLayout()
    {
        ClipToBounds = true;
        Loaded += (_, _) => ShowAtOnce();
    }

    /// <summary>Gets or sets a value indicating whether the queue is up.</summary>
    public bool IsUp
    {
        get => (bool)GetValue(IsUpProperty);
        set => SetValue(IsUpProperty, value);
    }

    /// <summary>Gets or sets how wide the queue is where there is room for it.</summary>
    public double QueueWidth
    {
        get => (double)GetValue(QueueWidthProperty);
        set => SetValue(QueueWidthProperty, value);
    }

    /// <summary>Gets or sets how far up the queue has come, from 0 to 1.</summary>
    public double Rise
    {
        get => (double)GetValue(RiseProperty);
        set => SetValue(RiseProperty, value);
    }

    private UIElement Song => InternalChildren[0];

    private UIElement Queue => InternalChildren[1];

    /// <summary>Puts the queue where it belongs without moving it there, for who needs its rows now.</summary>
    public void ShowAtOnce()
    {
        BeginAnimation(RiseProperty, null);
        Rise = IsUp ? 1 : 0;

        // Below the edge it would still take the keyboard.
        Queue.Visibility = IsUp ? Visibility.Visible : Visibility.Collapsed;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (InternalChildren.Count != 2)
        {
            throw new InvalidOperationException($"{nameof(SideQueueLayout)} needs exactly a song and a queue.");
        }

        var side = FindSide(availableSize.Width);
        Queue.Measure(new Size(side, availableSize.Height));
        Song.Measure(new Size(availableSize.Width - (2 * side * Rise), availableSize.Height));
        return availableSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var side = FindSide(finalSize.Width);
        Queue.Arrange(new Rect(finalSize.Width - side, finalSize.Height * (1 - Rise), side, finalSize.Height));
        Song.Arrange(new Rect(side * Rise, 0, finalSize.Width - (2 * side * Rise), finalSize.Height));
        return finalSize;
    }

    private double FindSide(double width) => Math.Min(QueueWidth, width * LargestQueueShare);

    private void Move()
    {
        if (!IsUp && Queue.IsKeyboardFocusWithin)
        {
            // Else Delete would still remove songs from a queue nobody sees.
            Focus();
        }

        if (!IsVisible || !Motion.IsWanted(this))
        {
            ShowAtOnce();
            return;
        }

        var move = new DoubleAnimation(Rise, IsUp ? 1 : 0, MoveDuration, FillBehavior.Stop)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        move.Completed += (_, _) => OnMoved(move);
        _moving = move;
        Queue.Visibility = Visibility.Visible;
        Rise = IsUp ? 1 : 0;
        BeginAnimation(RiseProperty, move);
    }

    private void OnMoved(DoubleAnimation move)
    {
        if (move == _moving && !IsUp)
        {
            ShowAtOnce();
        }
    }
}
