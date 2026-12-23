namespace Sabtunes.App.ViewModels;

/// <summary>
/// Points at an album thumbnail on disk for <see cref="Views.AlbumArt"/> to load.
/// </summary>
/// <remarks>
/// A class with reference equality on purpose: a new instance makes a recycled Image reload even when the
/// path is unchanged (e.g. after the artwork pass rewrote the file).
/// </remarks>
public sealed class ThumbnailReference
{
    public ThumbnailReference(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        Path = path;
    }

    public string Path { get; }
}
