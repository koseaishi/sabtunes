namespace Sabtunes.Core.Application.Settings;

/// <summary>
/// What the user is asked when Sabtunes starts for the first time, and can change on the first page of the settings.
/// </summary>
public sealed record Preferences
{
    /// <summary>Gets the two letters of the language, or empty for that of Windows.</summary>
    public string Language { get; init; } = "";

    /// <summary>Gets a value indicating whether songs can be liked.</summary>
    public bool ShowsLikes { get; init; } = true;

    /// <summary>Gets a value indicating whether songs can be rated with stars.</summary>
    public bool ShowsStars { get; init; }

    /// <summary>Gets a value indicating whether things change place at once instead of gliding.</summary>
    public bool ReducesMotion { get; init; }

    /// <summary>Gets a value indicating whether audio pictures are only kept for the song that plays and the next one.</summary>
    public bool SavesStorage { get; init; }

    /// <summary>Gets a value indicating whether Sabtunes listens to the songs by itself to find their moods.</summary>
    public bool FindsMoods { get; init; }
}
