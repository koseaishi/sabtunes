using Sabtunes.App.Controls;

namespace Sabtunes.Tests.App;

/// <summary>
/// Names beside a scroll bar that fade instead of popping in and out.
/// </summary>
public sealed class GuideNamesTests
{
    private const double Spacing = 20;
    private const double BarLength = 600;

    // At 16 ms a frame, a change this large or smaller is seen as movement and not as a jump.
    private const double LargestStep = 0.35;

    private static readonly TimeSpan Frame = TimeSpan.FromMilliseconds(16);

    [Fact]
    public void Advance_ScrollingThroughEverything_NoNamePopsInOrOut()
    {
        var heights = Enumerable.Range(0, 40).Select(i => 100d + (i % 5 * 90)).ToList();
        var total = heights.Sum();
        var names = new GuideNames();
        Dictionary<int, double>? before = null;

        for (var position = 0d; position < total; position += total / 300)
        {
            var current = 0;
            var start = 0d;
            while (start + heights[current] <= position)
            {
                start += heights[current++];
            }

            var thumbTop = position / total * BarLength;
            var marks = GuideMarks.Place(heights, current, position - start, thumbTop, BarLength, Spacing);
            names.Advance(marks, current, thumbTop, Spacing, Frame);

            var now = names.Names.ToDictionary(name => name.Group, name => name.Opacity);
            if (before is not null)
            {
                Assert.All(now, name => Assert.InRange(Math.Abs(name.Value - before.GetValueOrDefault(name.Key)), 0, LargestStep));
            }

            before = now;
        }
    }

    [Fact]
    public void Advance_FirstFrame_HasEverythingInPlace()
    {
        var names = new GuideNames();

        names.Advance([new GuideMark(0, 0), new GuideMark(1, 300)], current: 0, thumbTop: 0, Spacing, Frame);

        Assert.Equal([new GuideName(0, 0, 0), new GuideName(1, 300, 1)], names.Names);
        Assert.Equal(1, names.Headings[0]);
    }

    [Fact]
    public void Advance_AnotherGroup_FadesFromOneHeadingToTheOther()
    {
        var names = new GuideNames();
        GuideMark[] marks = [new GuideMark(0, 0), new GuideMark(1, 300)];
        names.Advance(marks, current: 0, thumbTop: 290, Spacing, Frame);

        names.Advance(marks, current: 1, thumbTop: 300, Spacing, Frame);

        Assert.InRange(names.Headings[0], 0.5, 0.9);
        Assert.Equal(1, names.Headings[0] + names.Headings[1], 3);
    }

    // The list corrects its height while it is scrolled, which moves every place at once.
    [Fact]
    public void Advance_PlacesMoved_DriftsThere()
    {
        var names = new GuideNames();
        names.Advance([new GuideMark(0, 0), new GuideMark(1, 300)], current: 0, thumbTop: 0, Spacing, Frame);

        names.Advance([new GuideMark(0, 0), new GuideMark(1, 340)], current: 0, thumbTop: 0, Spacing, Frame);

        Assert.InRange(names.Names.Single(name => name.Group == 1).Y, 301, 320);
    }
}
