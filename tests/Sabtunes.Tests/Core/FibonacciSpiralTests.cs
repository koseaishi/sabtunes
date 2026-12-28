using Sabtunes.Core.Application.Artwork;

namespace Sabtunes.Tests.Core;

public sealed class FibonacciSpiralTests
{
    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(2, 2, 1)]
    [InlineData(3, 3, 2)]
    [InlineData(9, 55, 34)]
    public void CreateWide_FillsARectangleWithSquares(int count, int width, int height)
    {
        var spiral = FibonacciSpiral.CreateWide(count);

        Assert.Equal((width, height, count), (spiral.Width, spiral.Height, spiral.Tiles.Count));
        Assert.All(spiral.Tiles, tile => Assert.Equal(tile.Width, tile.Height));
        Assert.All(spiral.Tiles, tile => Assert.True(tile.X >= 0 && tile.X + tile.Width <= width && tile.Y >= 0 && tile.Y + tile.Height <= height));
        Assert.Equal(width * height, spiral.Tiles.Sum(tile => tile.Width * tile.Height));
    }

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
        Assert.Equal(spiral.Height * spiral.Height, cells.Count);
        Assert.Equal(cells.Count, cells.Distinct().Count());
        Assert.All(cells, cell => Assert.True(cell.x >= 0 && cell.x < spiral.Height && cell.y >= 0 && cell.y < spiral.Height));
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
