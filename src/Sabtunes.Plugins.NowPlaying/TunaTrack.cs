using System.Text.Json.Serialization;

namespace Sabtunes.Plugins.NowPlaying;

/// <summary>
/// What is playing, in the words of the Tuna plugin of OBS. Times are in milliseconds because Tuna's are.
/// </summary>
internal sealed record TunaTrack
{
    private const string Playing = "playing";
    private const string Paused = "paused";
    private const string Stopped = "stopped";

    [JsonPropertyName("status")]
    public required string Status { get; init; }

    [JsonPropertyName("title")]
    public string Title { get; init; } = "";

    [JsonPropertyName("artists")]
    public IReadOnlyList<string> Artists { get; init; } = [];

    [JsonPropertyName("album")]
    public string Album { get; init; } = "";

    [JsonPropertyName("progress")]
    public long Progress { get; init; }

    [JsonPropertyName("duration")]
    public long Duration { get; init; }

    /// <summary>Describes what a player is doing now. Call it on the UI thread.</summary>
    /// <param name="player">The player.</param>
    /// <returns>The current song, or only that there is none.</returns>
    public static TunaTrack From(IPluginPlayer player)
    {
        if (player.CurrentTrack is not { } track)
        {
            return new TunaTrack { Status = Stopped };
        }

        return new TunaTrack
        {
            // Also paused when the queue has ended: the last song stays current, as in Sabtunes itself.
            Status = player.IsPlaying ? Playing : Paused,
            Title = track.Title,
            Artists = [track.Artist],
            Album = track.Album,
            Progress = (long)player.Position.TotalMilliseconds,
            Duration = (long)track.Duration.TotalMilliseconds,
        };
    }
}
