using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Sabtunes.App.Views;

namespace Sabtunes.App.Controls;

/// <summary>
/// Names the groups of a list beside its scroll bar while the user scrolls: the one at the top where the thumb is, and
/// the others where they come up. For the template of a list with a <see cref="GuidedScrollBar"/>; it shows nothing in
/// a list without groups.
/// </summary>
public sealed class ScrollGuide : FrameworkElement
{
    /// <summary>Identifies the <see cref="TextBrush"/> property.</summary>
    public static readonly DependencyProperty TextBrushProperty = RegisterBrush(nameof(TextBrush));

    /// <summary>Identifies the <see cref="CurrentBrush"/> property.</summary>
    public static readonly DependencyProperty CurrentBrushProperty = RegisterBrush(nameof(CurrentBrush));

    /// <summary>Identifies the <see cref="BackBrush"/> property.</summary>
    public static readonly DependencyProperty BackBrushProperty = RegisterBrush(nameof(BackBrush));

    private const double FontSize = 12;
    private const double CurrentFontSize = 15;
    private const double BarGap = 10;

    // The background is as wide as most names. This much of it, on the left, is its soft edge.
    private const double FadeWidth = 12;
    private const double BackOpacity = 0.6;

    // Fainter than this cannot be seen.
    private const double LeastOpacity = 0.01;

    private static readonly Duration AppearDuration = TimeSpan.FromMilliseconds(150);
    private static readonly Duration DisappearDuration = TimeSpan.FromMilliseconds(400);

    // Writing them anew is a large part of the work for each frame. Kept until the guide appears the next time.
    private readonly Dictionary<(int Group, bool IsCurrent), FormattedText> _texts = [];

    private readonly GuideNames _names = new();
    private readonly VisibleFrames _frames;

    // The groups the names belong to.
    private IReadOnlyList<object> _groups = [];
    private double _thumbTop;

    // Null until it is needed, and when the names are written anew.
    private double? _usualWidth;

    private ScrollViewer? _scroller;
    private GuidedScrollBar? _bar;

    public ScrollGuide()
    {
        IsHitTestVisible = false;
        Opacity = 0;
        ClipToBounds = true;
        _frames = new VisibleFrames(this, () => _bar is { IsLit: true } && HasGroups, Advance);
        Loaded += OnLoaded;
        Unloaded += (_, _) => Detach();
    }

    /// <summary>Gets or sets the colour of the names.</summary>
    public Brush? TextBrush
    {
        get => (Brush?)GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    /// <summary>Gets or sets the colour of the current group's name.</summary>
    public Brush? CurrentBrush
    {
        get => (Brush?)GetValue(CurrentBrushProperty);
        set => SetValue(CurrentBrushProperty, value);
    }

    /// <summary>Gets or sets what the names are read on, over the tiles.</summary>
    public Brush? BackBrush
    {
        get => (Brush?)GetValue(BackBrushProperty);
        set => SetValue(BackBrushProperty, value);
    }

    /// <summary>Gets the names along the bar, from top to bottom.</summary>
    internal IReadOnlyList<string> Names => _names.Names.OrderBy(name => name.Group).Select(name => NameOf(_groups[name.Group])).ToList();

    /// <summary>Gets the name at the thumb.</summary>
    internal string Current => _names.Headings.Count > 0 ? NameOf(_groups[_names.Headings.MaxBy(heading => heading.Value).Key]) : "";

    private bool HasGroups => TemplatedParent is ItemsControl { Items.Groups.Count: > 1 };

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        if (_names.Headings.Count == 0 || _bar is not { Track: { } track })
        {
            return;
        }

        var corner = track.TranslatePoint(default, this);
        var right = corner.X - BarGap;
        DrawBack(drawingContext, right - (_usualWidth ??= FindUsualWidth()), corner.X);

        foreach (var name in _names.Names)
        {
            Draw(TextOf(name.Group, isCurrent: false), name.Y, name.Opacity);
        }

        foreach (var (group, opacity) in _names.Headings)
        {
            Draw(TextOf(group, isCurrent: true), _thumbTop, opacity);
        }

        void Draw(FormattedText text, double y, double opacity)
        {
            if (opacity >= LeastOpacity)
            {
                var top = Math.Clamp(y - (text.Height / 2), 0, Math.Max(0, track.ActualHeight - text.Height));
                drawingContext.PushOpacity(opacity);
                drawingContext.DrawText(text, new Point(right - text.Width, corner.Y + top));
                drawingContext.Pop();
            }
        }
    }

    // The middle one of all widths: a single long name, such as "Unknown year" among the years, would widen the background for all.
    private double FindUsualWidth()
    {
        var widths = Enumerable.Range(0, _groups.Count).Select(group => TextOf(group, isCurrent: true).Width).Order().ToList();
        return widths[widths.Count / 2];
    }

    // Drawn again too: what was drawn last would otherwise stay, over a list it has nothing to do with.
    private void Clear()
    {
        _names.Reset();
        InvalidateVisual();
    }

    private void ForgetTexts()
    {
        _texts.Clear();
        _usualWidth = null;
    }

    private void Advance(TimeSpan elapsed)
    {
        // Stays as it is while fading out, and for good once that is over.
        if (_bar is not { IsLit: true, Track: { } track })
        {
            _frames.Stop();
            return;
        }

        if (_scroller is not { ScrollableHeight: > 0 } scroller
            || TemplatedParent is not ItemsControl { Items.Groups: { Count: > 1 } groups } list
            || FindPosition(list, scroller) is not { } position)
        {
            Clear();
            return;
        }

        // Another search or order: these are other names.
        if (!groups.SequenceEqual(_groups))
        {
            _names.Reset();
            ForgetTexts();
            _groups = groups.ToList();
        }

        _thumbTop = scroller.VerticalOffset / scroller.ScrollableHeight * (track.ActualHeight - (track.Thumb?.ActualHeight ?? 0));
        var spacing = TextOf(position.Group, isCurrent: true).Height;
        var marks = GuideMarks.Place(position.Heights, position.Group, position.ScrolledPast, _thumbTop, track.ActualHeight, spacing);
        _names.Advance(marks, position.Group, _thumbTop, spacing, elapsed);
        InvalidateVisual();
    }

    private static Position? FindPosition(ItemsControl list, ScrollViewer scroller)
    {
        if (TileGroupLayout.Read(list) is not { } layout)
        {
            return null;
        }

        var heights = list.Items.Groups!.Cast<CollectionViewGroup>().Select(layout.HeightOf).ToList();
        var past = scroller.VerticalOffset;
        var group = 0;
        while (group < heights.Count - 1 && past >= heights[group])
        {
            past -= heights[group++];
        }

        return new Position(heights, group, past);
    }

    private static string NameOf(object group) => ((CollectionViewGroup)group).Name as string ?? "";

    private static DependencyProperty RegisterBrush(string name) => DependencyProperty.Register(
        name, typeof(Brush), typeof(ScrollGuide), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private FormattedText TextOf(int group, bool isCurrent)
    {
        if (!_texts.TryGetValue((group, isCurrent), out var text))
        {
            var name = NameOf(_groups[group]);
            text = isCurrent
                ? Write(name, CurrentFontSize, CurrentBrush, FontWeights.SemiBold)
                : Write(name, FontSize, TextBrush, FontWeights.Normal);
            _texts.Add((group, isCurrent), text);
        }

        return text;
    }

    private FormattedText Write(string text, double size, Brush? brush, FontWeight weight) => new(
        text,
        CultureInfo.CurrentUICulture,
        FlowDirection.LeftToRight,
        new Typeface(TextBlock.GetFontFamily(this), FontStyles.Normal, weight, FontStretches.Normal),
        size,
        brush,
        VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private void DrawBack(DrawingContext drawingContext, double left, double right)
    {
        left = Math.Max(0, left);
        if (right <= left)
        {
            return;
        }

        var fade = new LinearGradientBrush(Colors.Transparent, Colors.Black, 0);
        fade.GradientStops[1].Offset = Math.Min(1, FadeWidth / (right - left));
        drawingContext.PushOpacity(BackOpacity);
        drawingContext.PushOpacityMask(fade);
        drawingContext.DrawRectangle(BackBrush, null, new Rect(left, 0, right - left, ActualHeight));
        drawingContext.Pop();
        drawingContext.Pop();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Detach();
        if (TemplatedParent is not ItemsControl list || VisualTreeSearch.FindDescendant<ScrollViewer>(list) is not { } scroller)
        {
            return;
        }

        _scroller = scroller;
        _bar = VisualTreeSearch.FindDescendants<GuidedScrollBar>(scroller).FirstOrDefault(bar => bar.Orientation == Orientation.Vertical);
        if (_bar is not null)
        {
            _bar.LitChanged += OnLitChanged;
        }
    }

    private void Detach()
    {
        if (_bar is not null)
        {
            _bar.LitChanged -= OnLitChanged;
        }

        _scroller = null;
        _bar = null;
        BeginAnimation(OpacityProperty, null);
        Opacity = 0;
    }

    // Fading out it keeps what it showed last.
    private void OnLitChanged(object? sender, EventArgs e)
    {
        var isLit = _bar is { IsLit: true };
        if (isLit)
        {
            // The theme, or the screen it is on, may be another one since.
            ForgetTexts();
            Clear();
            _frames.Update();
        }

        var duration = !Motion.IsWanted(this) ? TimeSpan.Zero : isLit ? AppearDuration : DisappearDuration;
        BeginAnimation(OpacityProperty, new DoubleAnimation(isLit ? 1 : 0, duration));
    }

    /// <param name="Heights">Every group's height.</param>
    /// <param name="Group">The group at the top of the visible area.</param>
    /// <param name="ScrolledPast">How much of it is above the visible area.</param>
    private sealed record Position(IReadOnlyList<double> Heights, int Group, double ScrolledPast);
}
