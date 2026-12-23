namespace Sabtunes.Core.Application.Appearance;

/// <summary>
/// Undo and redo for theme edits. A run of edits to the same parameter in quick succession (dragging a
/// number, moving through the colour field) becomes one step.
/// </summary>
public sealed class ThemeHistory
{
    /// <summary>The longest pause between edits to one parameter that still merge into one step.</summary>
    public static readonly TimeSpan MergeWindow = TimeSpan.FromSeconds(1);

    private const int Capacity = 200;

    private readonly TimeProvider _timeProvider;
    private readonly LinkedList<Theme> _undo = new();
    private readonly Stack<Theme> _redo = new();
    private string? _lastMergeKey;
    private DateTimeOffset _lastEditTime;

    /// <summary>Initializes a new instance of the <see cref="ThemeHistory"/> class.</summary>
    /// <param name="timeProvider">The clock that decides when edits merge.</param>
    public ThemeHistory(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    /// <summary>Gets whether there is a step to undo.</summary>
    public bool CanUndo => _undo.Count > 0;

    /// <summary>Gets whether there is a step to redo.</summary>
    public bool CanRedo => _redo.Count > 0;

    /// <summary>Records the theme as it was before an edit.</summary>
    /// <param name="previous">The theme before the edit.</param>
    /// <param name="mergeKey">
    /// Edits with the same key within <see cref="MergeWindow"/> of each other merge into one step;
    /// <see langword="null"/> never merges.
    /// </param>
    public void Record(Theme previous, string? mergeKey)
    {
        ArgumentNullException.ThrowIfNull(previous);

        var now = _timeProvider.GetUtcNow();
        var merges = mergeKey is not null
            && mergeKey == _lastMergeKey
            && _undo.Count > 0
            && now - _lastEditTime <= MergeWindow;

        if (!merges)
        {
            _undo.AddLast(previous);
            if (_undo.Count > Capacity)
            {
                _undo.RemoveFirst();
            }
        }

        _redo.Clear();
        _lastMergeKey = mergeKey;
        _lastEditTime = now;
    }

    /// <summary>Steps back.</summary>
    /// <param name="current">The theme in use now, kept for redo.</param>
    /// <returns>The theme to go back to, or <see langword="null"/> when there is nothing to undo.</returns>
    public Theme? Undo(Theme current)
    {
        if (_undo.Last is not { } last)
        {
            return null;
        }

        _undo.RemoveLast();
        _redo.Push(current);
        _lastMergeKey = null;
        return last.Value;
    }

    /// <summary>Steps forward again.</summary>
    /// <param name="current">The theme in use now, kept for undo.</param>
    /// <returns>The theme to go forward to, or <see langword="null"/> when there is nothing to redo.</returns>
    public Theme? Redo(Theme current)
    {
        if (!_redo.TryPop(out var next))
        {
            return null;
        }

        _undo.AddLast(current);
        _lastMergeKey = null;
        return next;
    }

    /// <summary>Forgets every step.</summary>
    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
        _lastMergeKey = null;
    }
}
