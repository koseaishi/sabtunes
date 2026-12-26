namespace Sabtunes.Core.Application.Artwork;

/// <summary>
/// One tile of a <see cref="FibonacciSpiral"/>.
/// </summary>
/// <param name="X">The left edge.</param>
/// <param name="Y">The top edge.</param>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
public readonly record struct SpiralTile(int X, int Y, int Width, int Height);

/// <summary>
/// Tiles with the sides of the Fibonacci sequence (1, 1, 2, 3, 5, …), winding inwards and filling a square.
/// </summary>
/// <remarks>
/// Whole squares would fill a wide rectangle. The largest one is made narrower to leave a square; the others keep
/// their shape.
/// </remarks>
/// <param name="Size">The side of the square they fill.</param>
/// <param name="Tiles">The tiles, winding inwards from the largest of the sequence.</param>
public sealed record FibonacciSpiral(int Size, IReadOnlyList<SpiralTile> Tiles)
{
    // Left, top, right, bottom, and around again.
    private const int Sides = 4;

    /// <summary>Lays out a number of tiles.</summary>
    /// <param name="count">How many; at least one.</param>
    /// <returns>The layout, with the smallest tiles one unit wide.</returns>
    public static FibonacciSpiral Create(int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);

        // Two equal squares: making only one narrower would leave nothing of it.
        return count switch
        {
            1 => new FibonacciSpiral(1, [new SpiralTile(0, 0, 1, 1)]),
            2 => new FibonacciSpiral(2, [new SpiralTile(0, 0, 1, 2), new SpiralTile(1, 0, 1, 2)]),
            _ => Wind(count),
        };
    }

    private static FibonacciSpiral Wind(int count)
    {
        var (size, smaller) = (1, 0);
        for (var i = 1; i < count; i++)
        {
            (size, smaller) = (size + smaller, size);
        }

        var side = size;
        var (left, top, right, bottom) = (side - smaller, 0, side, side);
        var tiles = new SpiralTile[count];
        tiles[0] = new SpiralTile(0, 0, left, side);
        for (var i = 1; i < count; i++)
        {
            // The sequence backwards; it ends in two squares of one unit.
            (size, smaller) = (smaller, size - smaller);

            // Each square takes one whole side of what is left.
            switch (i % Sides)
            {
                case 0:
                    tiles[i] = new SpiralTile(left, top, size, size);
                    left += size;
                    break;
                case 1:
                    tiles[i] = new SpiralTile(left, top, size, size);
                    top += size;
                    break;
                case 2:
                    tiles[i] = new SpiralTile(right - size, top, size, size);
                    right -= size;
                    break;
                default:
                    tiles[i] = new SpiralTile(left, bottom - size, size, size);
                    bottom -= size;
                    break;
            }
        }

        return new FibonacciSpiral(side, tiles);
    }
}
