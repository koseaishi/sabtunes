namespace Sabtunes.App.Controls;

/// <summary>
/// How the names beside a scroll bar look from one frame to the next. Nothing appears, disappears or jumps: names fade
/// and drift, and make room for the thumb by getting fainter the closer it is.
/// </summary>
internal sealed class GuideNames
{
    private const double PassedOpacity = 0.4;

    // Fainter than this cannot be seen.
    private const double LeastOpacity = 0.01;

    // As shares of the spacing: closer to the thumb than the first a name is gone, further than the second it is whole.
    private const double HiddenDistance = 0.8;
    private const double WholeDistance = 2;

    // The time in which about two thirds of a change are done.
    private static readonly TimeSpan NamePace = TimeSpan.FromMilliseconds(90);
    private static readonly TimeSpan HeadingPace = TimeSpan.FromMilliseconds(45);

    private readonly Dictionary<int, GuideName> _names = [];
    private readonly Dictionary<int, double> _headings = [];
    private bool _isNew = true;

    /// <summary>Gets the names along the bar.</summary>
    public IReadOnlyCollection<GuideName> Names => _names.Values;

    /// <summary>Gets the groups named at the thumb with their opacity: the current one, and those before it fading out.</summary>
    public IReadOnlyDictionary<int, double> Headings => _headings;

    /// <summary>Forgets everything, so that the next frame starts with all names in place.</summary>
    public void Reset()
    {
        _names.Clear();
        _headings.Clear();
        _isNew = true;
    }

    /// <summary>Moves on by one frame.</summary>
    /// <param name="marks">Where the names belong now.</param>
    /// <param name="current">The group at the top of the visible area.</param>
    /// <param name="thumbTop">Where the thumb starts.</param>
    /// <param name="spacing">The least distance between two names.</param>
    /// <param name="elapsed">The time since the last frame.</param>
    public void Advance(IReadOnlyList<GuideMark> marks, int current, double thumbTop, double spacing, TimeSpan elapsed)
    {
        var share = _isNew ? 1 : ShareOf(elapsed, NamePace);
        foreach (var mark in marks)
        {
            var distance = Math.Abs(mark.Y - thumbTop) / spacing;
            var nearness = Math.Clamp((distance - HiddenDistance) / (WholeDistance - HiddenDistance), 0, 1);
            var opacity = nearness * (mark.Group < current ? PassedOpacity : 1);
            var name = _names.GetValueOrDefault(mark.Group, new GuideName(mark.Group, mark.Y, Opacity: 0));
            _names[mark.Group] = name with
            {
                Y = name.Y + ((mark.Y - name.Y) * share),
                Opacity = name.Opacity + ((opacity - name.Opacity) * share),
            };
        }

        // Others are kept only when the list is laid out differently, as when the window gets lower.
        var kept = marks.Select(mark => mark.Group).ToHashSet();
        foreach (var name in _names.Values.Where(name => !kept.Contains(name.Group)).ToList())
        {
            _names[name.Group] = name with { Opacity = name.Opacity * (1 - share) };
        }

        var headingShare = _isNew ? 1 : ShareOf(elapsed, HeadingPace);
        _headings.TryAdd(current, 0);
        foreach (var (group, opacity) in _headings.ToList())
        {
            _headings[group] = opacity + (((group == current ? 1 : 0) - opacity) * headingShare);
            if (group != current && _headings[group] < LeastOpacity)
            {
                _headings.Remove(group);
            }
        }

        _isNew = false;
    }

    private static double ShareOf(TimeSpan elapsed, TimeSpan pace) => 1 - Math.Exp(-elapsed / pace);
}
