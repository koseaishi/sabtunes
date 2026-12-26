using Sabtunes.Core.Application.Artwork;

namespace Sabtunes.Tests.Core;

public sealed class FibonacciSpiralTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(7)]
    [InlineData(10)]
    public void Create_FillsTheSquareWithoutGapsOrOverlap(int count)
    {
        var spiral = FibonacciSpiral.Create(count);

        Assert.Equal(count, spiral.Tiles.Count);
        Assert.All(spiral.Tiles, tile => Assert.True(tile.Width > 0 && tile.Height > 0));
        var cells = spiral.Tiles
            .SelectMany(tile => Enumerable.Range(tile.X, tile.Width)
                .SelectMany(x => Enumerable.Range(tile.Y, tile.Height).Select(y => (x, y))))
            .ToList();
        Assert.Equal(spiral.Size * spiral.Size, cells.Count);
        Assert.Equal(cells.Count, cells.Distinct().Count());
        Assert.All(cells, cell => Assert.True(cell.x >= 0 && cell.x < spiral.Size && cell.y >= 0 && cell.y < spiral.Size));
    }

    [Fact]
    public void Create_OnlyTheFirstTileIsCut()
    {
        var tiles = FibonacciSpiral.Create(7).Tiles;

        Assert.Equal((5, 13), (tiles[0].Width, tiles[0].Height));
        Assert.Equal([8, 5, 3, 2, 1, 1], tiles.Skip(1).Select(tile => tile.Width));
        Assert.All(tiles.Skip(1), tile => Assert.Equal(tile.Width, tile.Height));
    }
}
