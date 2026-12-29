using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// What the queue entries remember: which were played, which a jump went past, and their tags.
/// </summary>
internal static class QueueHistory
{
    /// <summary>Records what was played before the app was closed.</summary>
    /// <param name="queue">The queue.</param>
    /// <param name="currentIndex">The entry that was current.</param>
    /// <param name="passedOver">The entries that were passed over, by index.</param>
    public static void MarkRestored(IReadOnlyList<QueueItem> queue, int currentIndex, IReadOnlySet<int> passedOver)
    {
        for (var i = 0; i <= currentIndex; i++)
        {
            queue[i].IsPassedOver = i < currentIndex && passedOver.Contains(i);
            queue[i].WasStarted = !queue[i].IsPassedOver;
        }
    }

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

    /// <summary>Gives entries the tags their files have now.</summary>
    /// <param name="queue">The queue.</param>
    /// <param name="tracks">The tracks as they are now.</param>
    /// <returns>Whether any entry changed.</returns>
    public static bool TakeOver(IReadOnlyList<QueueItem> queue, IEnumerable<Track> tracks)
    {
        var byPath = tracks.DistinctBy(track => track.Path, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(track => track.Path, StringComparer.OrdinalIgnoreCase);
        var hasChanged = false;
        foreach (var item in queue)
        {
            if (byPath.TryGetValue(item.Track.Path, out var track) && track != item.Track)
            {
                item.Track = track;
                hasChanged = true;
            }
        }

        return hasChanged;
    }
}
