using Sabtunes.Core.Application.Playlists;

namespace Sabtunes.Tests.Core.Playlists;

public sealed class PlaylistEditsTests
{
    private static readonly string[] Entries = ["a", "b", "c", "d", "e"];

    [Fact]
    public void Insert_AtIndexAndPastTheEnd()
    {
        Assert.Equal(["a", "x", "y", "b", "c", "d", "e"], PlaylistEdits.Insert(Entries, ["x", "y"], 1));
        Assert.Equal(["a", "b", "c", "d", "e", "x"], PlaylistEdits.Insert(Entries, ["x"], 99));
    }

    [Fact]
    public void Remove_IgnoresPositionsOutOfRange() =>
        Assert.Equal(["a", "c", "e"], PlaylistEdits.Remove(Entries, [1, 3, 42]));

    [Theory]
    [InlineData("4", 1, "a,e,b,c,d")]
    [InlineData("0", 5, "b,c,d,e,a")]
    [InlineData("0,2", 4, "b,d,a,c,e")]
    [InlineData("3,1", 0, "b,d,a,c,e")]
    [InlineData("2", 2, "a,b,c,d,e")]
    [InlineData("2", 3, "a,b,c,d,e")]
    public void Move_KeepsOrderAndAccountsForTheGap(string positions, int index, string expected) =>
        Assert.Equal(
            expected.Split(','),
            PlaylistEdits.Move(Entries, positions.Split(',').Select(int.Parse).ToList(), index));

    [Fact]
    public void Move_DuplicatePaths_MoveByPosition() =>
        Assert.Equal(["a", "b", "a"], PlaylistEdits.Move(["a", "a", "b"], [0], 3));
}
