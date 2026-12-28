namespace Sabtunes.Core.Application.Artwork;

/// <summary>
/// One tile of a <see cref="FibonacciSpiral"/>.
/// </summary>
/// <param name="X">The left edge.</param>
/// <param name="Y">The top edge.</param>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
public readonly record struct SpiralTile(int X, int Y, int Width, int Height);
