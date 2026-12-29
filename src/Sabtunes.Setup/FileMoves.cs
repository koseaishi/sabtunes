namespace Sabtunes.Setup;

/// <summary>
/// Moves files and can take all of it back, so that a file that is in use does not leave half an installation.
/// </summary>
internal sealed class FileMoves
{
    private readonly Stack<KeyValuePair<string, string>> _done = new();

    /// <summary>Moves a file within its drive, which works for running programs too.</summary>
    /// <param name="source">The file.</param>
    /// <param name="target">Its new path, where nothing is yet.</param>
    public void Move(string source, string target)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Move(source, target);
        _done.Push(new KeyValuePair<string, string>(source, target));
    }

    /// <summary>Moves everything back, the last file first. A file that does not go back does not keep the others.</summary>
    /// <returns><see langword="false"/> when one is still where it was moved to.</returns>
    public bool TryUndo()
    {
        var isComplete = true;
        while (_done.Count > 0)
        {
            var move = _done.Pop();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(move.Key)!);
                File.Move(move.Value, move.Key);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                isComplete = false;
            }
        }

        return isComplete;
    }
}
