namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// Keeps apart the queue entries that were played and those a jump went past.
/// </summary>
internal static class QueueHistory
{
    /// <summary>Records that an entry starts playing.</summary>
    /// <param name="queue">The queue.</param>
    /// <param name="previousIndex">The entry played until now, or -1 when it is not in this queue.</param>
    /// <param name="startedIndex">The entry that starts.</param>
    public static void MarkStarted(IReadOnlyList<QueueItem> queue, int previousIndex, int startedIndex)
    {
        // Only what the jump went past: a song the user put above the playing one meanwhile stays in the list.
        for (var i = previousIndex + 1; i < startedIndex; i++)
        {
            queue[i].IsPassedOver = !queue[i].WasStarted;
        }

        // Everything from here on is still to come, also after going back.
        for (var i = startedIndex; i < queue.Count; i++)
        {
            queue[i].IsPassedOver = false;
        }

        queue[startedIndex].WasStarted = true;
    }
}
