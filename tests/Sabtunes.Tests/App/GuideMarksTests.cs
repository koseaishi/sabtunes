using Sabtunes.App.Controls;

namespace Sabtunes.Tests.App;

/// <summary>
/// Where the names of a list's groups go beside its scroll bar.
/// </summary>
public sealed class GuideMarksTests
{
    [Fact]
    public void Place_AtTheTop_SpreadsTheGroupsOverTheBar()
    {
        var marks = GuideMarks.Place([100, 300, 100], current: 0, scrolledPast: 0, thumbTop: 0, barLength: 500, spacing: 20);

        Assert.Equal([new GuideMark(0, 0), new GuideMark(1, 100), new GuideMark(2, 400)], marks);
    }

    [Fact]
    public void Place_InsideAGroup_KeepsThePlacesTheyHadAtTheTop()
    {
        var marks = GuideMarks.Place([100, 300, 100], current: 1, scrolledPast: 100, thumbTop: 200, barLength: 500, spacing: 20);

        Assert.Equal([new GuideMark(0, 0), new GuideMark(1, 100), new GuideMark(2, 400)], marks);
    }

    // The list has guessed heights, so its thumb is not where these say it should be.
    [Fact]
    public void Place_ThumbElsewhereThanExpected_KeepsTheOrderAndTheEnds()
    {
        var marks = GuideMarks.Place([100, 100, 100, 100], current: 1, scrolledPast: 0, thumbTop: 200, barLength: 400, spacing: 20);

        Assert.Equal([0, 200, 200 + (200d / 3), 200 + (400d / 3)], marks.Select(mark => mark.Y));
    }

    [Fact]
    public void Place_ManySmallGroups_LeavesOutThoseThatWouldOverlap()
    {
        var marks = GuideMarks.Place(
            Enumerable.Repeat(10d, 100).ToList(), current: 50, scrolledPast: 0, thumbTop: 250, barLength: 500, spacing: 20);

        Assert.All(marks.Zip(marks.Skip(1)), pair => Assert.True(pair.Second.Y - pair.First.Y >= 19.99));
        Assert.Equal(25, marks.Count);
    }

    [Fact]
    public void Place_AnywhereInTheList_NamesTheSameGroups()
    {
        var heights = Enumerable.Range(0, 60).Select(i => 50d + (i % 7 * 40)).ToList();
        var total = heights.Sum();
        List<int> NamedAt(int current, double past) => GuideMarks
            .Place(heights, current, past, (heights.Take(current).Sum() + past) / total * 600, 600, 20)
            .Select(mark => mark.Group).ToList();

        Assert.All(Enumerable.Range(0, 60), current => Assert.Equal(NamedAt(0, 0), NamedAt(current, 30)));
    }
}
