using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Sabtunes.App.Views;
using WpfToolkit.Controls;

namespace Sabtunes.App.Controls;

/// <summary>
/// A list of tiles that glide to their new places one after the other when the list changes width, instead of
/// jumping there.
/// </summary>
/// <remarks>
/// The list is laid out once, at its new width. The tiles are then drawn away from their places, where they were
/// before, and catch up. Only what is inside a tile's container moves; the containers themselves are always where the
/// layout put them, so scrolling to a tile is not misled.
/// </remarks>
public sealed class GlidingTileListView : ListView, IContainItemStorage
{
    // Less than this up or down, in pixels, is not a change of rows.
    private const double SameRowTolerance = 1;

    // A little over one frame at 60 Hz. The frames right after the width changed are slow, with new tiles being
    // created; they delay the tiles rather than making them leap ahead to catch up.
    private static readonly TimeSpan LongestStep = TimeSpan.FromMilliseconds(20);

    // Between one tile setting off and the next. Shorter when many are in view, so the last never waits too long.
    private static readonly TimeSpan LongestTurn = TimeSpan.FromMilliseconds(30);
    private static readonly TimeSpan LongestWait = TimeSpan.FromMilliseconds(285);

    // By item, not by container: containers are reused for other items while the tiles move.
    private readonly Dictionary<object, TileShift> _shifts = [];

    private readonly TileGroupSizes _groupSizes = new();

    // The contents of tiles that are not at rest, including those of containers no longer in use.
    private readonly List<UIElement> _shifted = [];

    // Where the tiles were drawn before the width changed. Set until the first frame after it: the list may be laid
    // out and scrolled several times before that.
    private Dictionary<object, Point>? _startingPlaces;

    // How the tiles were spaced then, and whether that is different now.
    private SpacingMode? _startingSpacing;
    private bool _hasSpacingChanged;

    // Whether the last change of width was a drag; the drag may be over by the time the tiles move.
    private bool _isFollowing;

    private double? _measuredWidth;
    private bool _isGliding;

    // How much of the usual waiting between tiles the next glide keeps.
    private double _nextWaitShare = 1;
    private TimeSpan? _lastFrameAt;

    public GlidingTileListView()
    {
        // Shown again, the tiles appear in place: nobody saw where they were.
        IsVisibleChanged += (_, _) => Reset();

        // The rendering event is static: staying subscribed would keep this control alive.
        Unloaded += (_, _) =>
        {
            Reset();
            LayoutUpdated -= OnGroupsLaidOut;
        };
        Loaded += (_, _) =>
        {
            LayoutUpdated -= OnGroupsLaidOut;
            LayoutUpdated += OnGroupsLaidOut;
        };
    }

    /// <summary>
    /// Gets or sets whether the width is being dragged with the mouse. The tiles then stay close behind it, all at once;
    /// only those that change rows or their spacing take their time.
    /// </summary>
    public bool IsFollowingDrag { get; set; }

    /// <summary>
    /// Makes the tiles follow each other more quickly the next time the width changes, for a change the user makes often.
    /// </summary>
    /// <param name="waitShare">How much of the usual waiting between tiles is left, from 0 to 1.</param>
    public void HurryNextGlide(double waitShare) => _nextWaitShare = waitShare;

    protected override Size MeasureOverride(Size constraint)
    {
        if (constraint.Width != _measuredWidth)
        {
            // The tiles are still where the last layout put them.
            if (_measuredWidth is not null && IsLoaded && IsVisible && SystemParameters.ClientAreaAnimation)
            {
                StartGliding();
            }

            if (_measuredWidth is { } width)
            {
                _groupSizes.Widen(constraint.Width - width);
            }

            _measuredWidth = constraint.Width;
            _isFollowing = IsFollowingDrag;
        }

        return base.MeasureOverride(constraint);
    }

    void IContainItemStorage.StoreItemValue(object item, DependencyProperty dp, object value) => _groupSizes.Store(item, dp, value);

    object? IContainItemStorage.ReadItemValue(object item, DependencyProperty dp) => _groupSizes.Read(item, dp);

    void IContainItemStorage.ClearItemValue(object item, DependencyProperty dp) => _groupSizes.Clear(item, dp);

    void IContainItemStorage.ClearValue(DependencyProperty dp) => _groupSizes.Clear(dp);

    void IContainItemStorage.Clear() => _groupSizes.Clear();

    // Before the frame is drawn, so the guessed heights are never seen.
    private void OnGroupsLaidOut(object? sender, EventArgs e)
    {
        if (IsVisible && IsGrouping && TileGroupLayout.Read(this) is { } layout
            && VisualTreeSearch.FindDescendant<VirtualizingStackPanel>(this) is { } groups)
        {
            // Both in any case: the panel can be a new one while the layout is still the same.
            var isOtherLayout = _groupSizes.Update(layout);
            if (UniformGroups.Disregard(groups) || isOtherLayout)
            {
                groups.InvalidateMeasure();
            }
        }
    }

    private void StartGliding()
    {
        if (_startingPlaces is not null || Window.GetWindow(this) is not { } window)
        {
            return;
        }

        _startingPlaces = [];
        _startingSpacing = FindSpacing();
        foreach (var tile in FindTiles())
        {
            _startingPlaces[tile.Content] = PlaceOf(tile, window) + (_shifts.GetValueOrDefault(tile.Content)?.Offset ?? default);
        }

        if (!_isGliding)
        {
            _isGliding = true;
            _lastFrameAt = null;
            LayoutUpdated += OnLayoutUpdated;
            CompositionTarget.Rendering += OnRendering;
        }
    }

    private void Reset()
    {
        _measuredWidth = null;
        _nextWaitShare = 1;
        StopGliding();
    }

    private void StopGliding()
    {
        if (!_isGliding)
        {
            return;
        }

        _isGliding = false;
        LayoutUpdated -= OnLayoutUpdated;
        CompositionTarget.Rendering -= OnRendering;
        _startingPlaces = null;
        _shifts.Clear();
        ApplyShifts();
    }

    private void OnLayoutUpdated(object? sender, EventArgs e)
    {
        if (_startingPlaces is not null && Window.GetWindow(this) is { } window)
        {
            foreach (var tile in FindTiles())
            {
                if (_startingPlaces.TryGetValue(tile.Content, out var start))
                {
                    ShiftOf(tile.Content).Offset = start - PlaceOf(tile, window);
                }
            }
        }

        ApplyShifts();
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        if (_startingPlaces is not null)
        {
            _startingPlaces = null;
            _hasSpacingChanged = FindSpacing() != _startingSpacing;
            SetTilesOff();
        }

        // The first frame only starts the clock.
        var now = ((RenderingEventArgs)e).RenderingTime;
        var elapsed = now - (_lastFrameAt ?? now);
        _lastFrameAt = now;
        var gliding = elapsed > LongestStep ? LongestStep : elapsed;

        var isFinished = true;
        foreach (var shift in _shifts.Values)
        {
            shift.Advance(shift.SpringRate == TileShift.FollowRate ? elapsed : gliding);
            isFinished &= shift.IsFinished;
        }

        if (isFinished)
        {
            StopGliding();
        }
        else
        {
            ApplyShifts();
        }
    }

    // In reading order. Tiles already on their way carry on: a panel edge being dragged changes the width all the
    // time, and waiting again after each change they would never move.
    private void SetTilesOff()
    {
        var waiting = KeepTilesInView()
            .Where(tile => !tile.Shift.HasSetOff && !tile.Shift.IsFinished)
            .OrderBy(tile => Math.Round(tile.Place.Y))
            .ThenBy(tile => tile.Place.X)
            .Select(tile => tile.Shift)
            .ToList();

        var turn = LongestWait / Math.Max(1, waiting.Count);
        if (turn > LongestTurn)
        {
            turn = LongestTurn;
        }

        turn *= _isFollowing ? 0 : _nextWaitShare;
        _nextWaitShare = 1;
        for (var i = 0; i < waiting.Count; i++)
        {
            waiting[i].SetOff(turn * i);
        }
    }

    // Tiles that neither start nor end in view are put in their places at once.
    private List<(TileShift Shift, Point Place)> KeepTilesInView()
    {
        var kept = new List<(TileShift Shift, Point Place)>();
        var shifts = new Dictionary<object, TileShift>(_shifts);
        _shifts.Clear();
        foreach (var tile in FindTiles())
        {
            if (!shifts.TryGetValue(tile.Content, out var shift))
            {
                continue;
            }

            var place = tile.TranslatePoint(default, this);
            var startsInView = IsInView(place.Y + shift.Offset.Y, tile.ActualHeight);
            var endsInView = IsInView(place.Y, tile.ActualHeight);
            if (startsInView || endsInView)
            {
                // One that is still fading in on its way into view goes on doing so, or it would flash up.
                var isComingIntoView = !startsInView || (shift.HasSetOff && shift.Travel == TileTravel.IntoView);
                shift.Travel = !endsInView ? TileTravel.OutOfView
                    : isComingIntoView ? TileTravel.IntoView
                    : TileTravel.WithinView;
                SetPace(shift);
                _shifts[tile.Content] = shift;
                kept.Add((shift, place));
            }
        }

        return kept;
    }

    private void SetPace(TileShift shift)
    {
        if (!_isFollowing)
        {
            shift.SpringRate = TileShift.GlideRate;
        }
        else if (Math.Abs(shift.Offset.Y) > SameRowTolerance)
        {
            shift.SpringRate = TileShift.RowChangeRate;
        }
        else if (_hasSpacingChanged)
        {
            shift.ChangeSpacing();
        }
        else if (!shift.IsChangingSpacing)
        {
            // The drag goes on while tiles move to their new spacing, and must not make them leap there.
            shift.SpringRate = TileShift.FollowRate;
        }
    }

    private SpacingMode? FindSpacing() => VisualTreeSearch.FindDescendant<TilePanel>(this)?.SpacingMode;

    private bool IsInView(double top, double height) => top + height > 0 && top < ActualHeight;

    private void ApplyShifts()
    {
        foreach (var content in _shifted)
        {
            Draw(content, default, opacity: 1);
        }

        _shifted.Clear();
        if (_shifts.Count == 0)
        {
            return;
        }

        foreach (var tile in FindTiles())
        {
            if (_shifts.TryGetValue(tile.Content, out var shift)
                && VisualTreeHelper.GetChildrenCount(tile) > 0
                && VisualTreeHelper.GetChild(tile, 0) is UIElement content)
            {
                Draw(content, shift.Offset, shift.FindOpacity(tile.ActualWidth));
                _shifted.Add(content);
            }
        }
    }

    private TileShift ShiftOf(object item)
    {
        if (!_shifts.TryGetValue(item, out var shift))
        {
            shift = new TileShift();
            _shifts.Add(item, shift);
        }

        return shift;
    }

    private IEnumerable<ListViewItem> FindTiles() =>
        VisualTreeSearch.FindDescendants<ListViewItem>(this).Where(tile => tile.Content is not null);

    private static Point PlaceOf(ListViewItem tile, Window window) => tile.TranslatePoint(default, window);

    private static void Draw(UIElement content, Vector offset, double opacity)
    {
        if (content.RenderTransform is not TranslateTransform { IsFrozen: false } transform)
        {
            transform = new TranslateTransform();
            content.RenderTransform = transform;
        }

        transform.X = offset.X;
        transform.Y = offset.Y;
        content.Opacity = opacity;
    }
}
