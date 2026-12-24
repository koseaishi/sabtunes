namespace Sabtunes.App.ViewModels;

/// <summary>
/// A playlist entry whose file is no longer in the library: moved, renamed, deleted, or outside the music folders.
/// </summary>
/// <remarks>Not a record: a playlist can hold the same file twice, and a list needs to tell the rows apart.</remarks>
public sealed class MissingFileRow(string path)
{
    public string Path { get; } = path;

    public string FileName => System.IO.Path.GetFileName(Path);

    public string Folder => System.IO.Path.GetDirectoryName(Path) ?? "";
}
